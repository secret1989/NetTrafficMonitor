import Foundation
import Darwin

enum AppPaths {
    static var appSupportDir: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = base.appendingPathComponent("NetTrafficMonitor", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    static var settingsFile: URL { appSupportDir.appendingPathComponent("settings.json") }
    static var trafficFile: URL { appSupportDir.appendingPathComponent("daily_traffic.json") }
}

enum SettingsPersistence {
    static func load() -> AppSettings {
        guard let data = try? Data(contentsOf: AppPaths.settingsFile),
              let decoded = try? JSONDecoder().decode(AppSettings.self, from: data) else {
            return AppSettings()
        }
        return decoded
    }

    static func save(_ settings: AppSettings) {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted]
        guard let data = try? encoder.encode(settings) else { return }
        let tmp = AppPaths.settingsFile.appendingPathExtension("tmp")
        try? data.write(to: tmp, options: .atomic)
        _ = try? FileManager.default.replaceItemAt(AppPaths.settingsFile, withItemAt: tmp)
    }
}

final class SystemMetricsService {
    private var prevUser: UInt64 = 0
    private var prevSystem: UInt64 = 0
    private var prevIdle: UInt64 = 0
    private var prevNice: UInt64 = 0
    private var hasPrev = false

    func sample() -> (cpuPct: Double, ramPct: Double, usedGb: Double, totalGb: Double) {
        let cpu = sampleCpu()
        let (ramPct, usedGb, totalGb) = sampleRam()
        return (cpu, ramPct, usedGb, totalGb)
    }

    private func sampleCpu() -> Double {
        var cpuInfo = host_cpu_load_info_data_t()
        var count = mach_msg_type_number_t(MemoryLayout<host_cpu_load_info_data_t>.stride / MemoryLayout<integer_t>.stride)
        let result = withUnsafeMutablePointer(to: &cpuInfo) { ptr in
            ptr.withMemoryRebound(to: integer_t.self, capacity: Int(count)) { intPtr in
                host_statistics(mach_host_self(), HOST_CPU_LOAD_INFO, intPtr, &count)
            }
        }
        guard result == KERN_SUCCESS else { return 0 }

        let user = UInt64(cpuInfo.cpu_ticks.0)
        let sys = UInt64(cpuInfo.cpu_ticks.1)
        let idle = UInt64(cpuInfo.cpu_ticks.2)
        let nice = UInt64(cpuInfo.cpu_ticks.3)

        defer {
            prevUser = user; prevSystem = sys; prevIdle = idle; prevNice = nice; hasPrev = true
        }
        guard hasPrev else { return 0 }

        let dUser = user >= prevUser ? user - prevUser : 0
        let dSys = sys >= prevSystem ? sys - prevSystem : 0
        let dIdle = idle >= prevIdle ? idle - prevIdle : 0
        let dNice = nice >= prevNice ? nice - prevNice : 0
        let total = dUser + dSys + dIdle + dNice
        guard total > 0 else { return 0 }
        return min(100, max(0, Double(dUser + dSys + dNice) / Double(total) * 100.0))
    }

    private func sampleRam() -> (pct: Double, usedGb: Double, totalGb: Double) {
        let totalBytes = Double(ProcessInfo.processInfo.physicalMemory)
        let gb = 1024.0 * 1024.0 * 1024.0
        let totalGb = totalBytes / gb

        var vmStats = vm_statistics64_data_t()
        var count = mach_msg_type_number_t(MemoryLayout<vm_statistics64_data_t>.stride / MemoryLayout<integer_t>.stride)
        let result = withUnsafeMutablePointer(to: &vmStats) { ptr in
            ptr.withMemoryRebound(to: integer_t.self, capacity: Int(count)) { intPtr in
                host_statistics64(mach_host_self(), HOST_VM_INFO64, intPtr, &count)
            }
        }
        guard result == KERN_SUCCESS, totalBytes > 0 else { return (0, 0, totalGb) }

        let pageSize = Double(vm_kernel_page_size)
        let active = Double(vmStats.active_count) * pageSize
        let wired = Double(vmStats.wire_count) * pageSize
        let compressed = Double(vmStats.compressor_page_count) * pageSize
        let usedBytes = active + wired + compressed
        let pct = min(100, max(0, (usedBytes / totalBytes) * 100.0))
        return (pct, usedBytes / gb, totalGb)
    }
}

struct InterfaceSample {
    let name: String
    let rxBytes: Int64
    let txBytes: Int64
    let isWifi: Bool
}

enum InterfaceTrafficReader {
    private static let ignoredPrefixes = ["lo", "utun", "awdl", "llw", "anpi", "bridge", "gif", "stf", "ap", "XHC"]

    static func readActiveInterfaces(selected: String = "") -> [InterfaceSample] {
        var ifaddrPtr: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&ifaddrPtr) == 0, let first = ifaddrPtr else { return [] }
        defer { freeifaddrs(first) }

        var results: [InterfaceSample] = []
        var cursor: UnsafeMutablePointer<ifaddrs>? = first
        while let current = cursor {
            let iface = current.pointee
            let flags = Int32(iface.ifa_flags)
            let isUp = (flags & IFF_UP) != 0 && (flags & IFF_RUNNING) != 0
            if isUp, let addr = iface.ifa_addr, addr.pointee.sa_family == UInt8(AF_LINK),
               let dataPtr = iface.ifa_data {
                let name = String(cString: iface.ifa_name)
                let shouldInclude: Bool
                if !selected.isEmpty {
                    shouldInclude = (name == selected)
                } else {
                    shouldInclude = !ignoredPrefixes.contains(where: { name.hasPrefix($0) })
                }
                if shouldInclude {
                    let netData = dataPtr.assumingMemoryBound(to: if_data.self).pointee
                    let rx = Int64(netData.ifi_ibytes)
                    let tx = Int64(netData.ifi_obytes)
                    let isWifi = (name == "en0")
                    results.append(InterfaceSample(name: name, rxBytes: rx, txBytes: tx, isWifi: isWifi))
                }
            }
            cursor = iface.ifa_next
        }
        return results
    }

    static func listInterfaceNames() -> [String] {
        readActiveInterfaces(selected: "").map(\.name).sorted()
    }
}

final class PerProcessTrafficReader {
    private struct Snapshot {
        let name: String
        let rx: Int64
        let tx: Int64
    }

    private var prevByPid: [Int32: Snapshot] = [:]
    private var sessionByPid: [Int32: (name: String, path: String, rx: Int64, tx: Int64)] = [:]
    private var archivedSessionBytes: Int64 = 0

    func reset() {
        prevByPid.removeAll()
        sessionByPid.removeAll()
        archivedSessionBytes = 0
    }

    func sample(elapsedSec: Double) -> (items: [ProcessTrafficItem], totalDlSpeed: Double, totalUlSpeed: Double, sessionTotal: Int64) {
        let raw = runNettop()
        var items: [ProcessTrafficItem] = []
        var totalDl = 0.0
        var totalUl = 0.0
        var activePids = Set<Int32>()

        for (pid, snap) in raw {
            activePids.insert(pid)
            var dRx: Int64 = 0
            var dTx: Int64 = 0

            if let prev = prevByPid[pid], prev.name == snap.name {
                dRx = snap.rx >= prev.rx ? snap.rx - prev.rx : 0
                dTx = snap.tx >= prev.tx ? snap.tx - prev.tx : 0
            }
            prevByPid[pid] = snap

            var sess = sessionByPid[pid] ?? (name: snap.name, path: resolvePath(pid: pid), rx: 0, tx: 0)
            if sess.name != snap.name {
                archivedSessionBytes += sess.rx + sess.tx
                sess = (name: snap.name, path: resolvePath(pid: pid), rx: 0, tx: 0)
            }
            sess.rx += dRx
            sess.tx += dTx
            sessionByPid[pid] = sess

            let dlSpeed = Double(dRx) / max(0.2, elapsedSec)
            let ulSpeed = Double(dTx) / max(0.2, elapsedSec)
            totalDl += dlSpeed
            totalUl += ulSpeed

            if sess.rx > 0 || sess.tx > 0 || dRx > 0 || dTx > 0 {
                items.append(ProcessTrafficItem(
                    id: pid,
                    name: sess.name,
                    path: sess.path,
                    downloadSpeed: dlSpeed,
                    uploadSpeed: ulSpeed,
                    totalDownload: sess.rx,
                    totalUpload: sess.tx
                ))
            }
        }

        // Archive exited processes so session total never drops.
        for pid in sessionByPid.keys where !activePids.contains(pid) {
            if let old = sessionByPid.removeValue(forKey: pid) {
                archivedSessionBytes += old.rx + old.tx
            }
            prevByPid.removeValue(forKey: pid)
        }

        let liveSessionSum = sessionByPid.values.reduce(Int64(0)) { $0 + $1.rx + $1.tx }
        items.sort { $0.totalCombined > $1.totalCombined }
        return (items, totalDl, totalUl, archivedSessionBytes + liveSessionSum)
    }

    private func runNettop() -> [Int32: Snapshot] {
        let proc = Process()
        proc.executableURL = URL(fileURLWithPath: "/usr/bin/nettop")
        proc.arguments = ["-P", "-L", "1", "-J", "bytes_in,bytes_out", "-x"]
        let pipe = Pipe()
        proc.standardOutput = pipe
        proc.standardError = Pipe()

        do {
            try proc.run()
        } catch {
            return [:]
        }

        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        proc.waitUntilExit()

        guard let output = String(data: data, encoding: .utf8) else { return [:] }
        var result: [Int32: Snapshot] = [:]

        for line in output.split(separator: "\n").dropFirst() {
            let parts = line.split(separator: ",", omittingEmptySubsequences: false)
            guard parts.count >= 3 else { continue }
            let procField = String(parts[0]).trimmingCharacters(in: .whitespaces)
            guard let dotIdx = procField.lastIndex(of: ".") else { continue }
            let name = String(procField[..<dotIdx])
            let pidStr = String(procField[procField.index(after: dotIdx)...])
            guard let pid = Int32(pidStr), pid > 0 else { continue }

            let rx = Int64(parts[1].trimmingCharacters(in: .whitespaces)) ?? 0
            let tx = Int64(parts[2].trimmingCharacters(in: .whitespaces)) ?? 0
            result[pid] = Snapshot(name: name.isEmpty ? "Process (\(pid))" : name, rx: rx, tx: tx)
        }
        return result
    }

    private func resolvePath(pid: Int32) -> String {
        var buffer = [CChar](repeating: 0, count: 4096)
        let ret = proc_pidpath(pid, &buffer, UInt32(buffer.count))
        return ret > 0 ? String(cString: buffer) : ""
    }
}

final class DailyTrafficStore {
    private struct DiskModel: Codable {
        var dailyBytes: [String: Int64] = [:]
        var wifiDailyBytes: [String: Int64] = [:]
        var wiredDailyBytes: [String: Int64] = [:]
        var appTotals: [String: [Int64]] = [:]
    }

    private var store: DiskModel
    private var lastByIface: [String: Int64] = [:]
    private var lastSave = Date()

    init() {
        if let data = try? Data(contentsOf: AppPaths.trafficFile),
           let decoded = try? JSONDecoder().decode(DiskModel.self, from: data) {
            store = decoded
        } else {
            store = DiskModel()
        }
    }

    func resetBaseline() {
        lastByIface.removeAll()
    }

    func clearAll() {
        store.dailyBytes.removeAll()
        store.wifiDailyBytes.removeAll()
        store.wiredDailyBytes.removeAll()
        store.appTotals.removeAll()
        lastByIface.removeAll()
        save()
    }

    func update(interfaces: [InterfaceSample], appDeltas: [(name: String, rx: Int64, tx: Int64)]) -> (today: Int64, month: Int64, wifiToday: Int64, wiredToday: Int64) {
        var totalDelta: Int64 = 0
        var wifiDelta: Int64 = 0
        var wiredDelta: Int64 = 0
        var seen = Set<String>()

        for iface in interfaces {
            seen.insert(iface.name)
            let cur = max(0, iface.rxBytes) + max(0, iface.txBytes)
            if let prev = lastByIface[iface.name], cur >= prev {
                let d = cur - prev
                totalDelta += d
                if iface.isWifi { wifiDelta += d } else { wiredDelta += d }
            }
            lastByIface[iface.name] = cur
        }
        for key in lastByIface.keys where !seen.contains(key) {
            lastByIface.removeValue(forKey: key)
        }

        let todayKey = Self.dateString(Date())
        if totalDelta > 0 { store.dailyBytes[todayKey, default: 0] += totalDelta }
        if wifiDelta > 0 { store.wifiDailyBytes[todayKey, default: 0] += wifiDelta }
        if wiredDelta > 0 { store.wiredDailyBytes[todayKey, default: 0] += wiredDelta }

        for app in appDeltas where app.rx > 0 || app.tx > 0 {
            var pair = store.appTotals[app.name] ?? [0, 0]
            pair[0] += app.rx
            pair[1] += app.tx
            store.appTotals[app.name] = pair
        }

        if Date().timeIntervalSince(lastSave) >= 15 {
            save()
            lastSave = Date()
        }

        let monthPrefix = String(todayKey.prefix(7))
        let today = store.dailyBytes[todayKey] ?? 0
        let month = store.dailyBytes.filter { $0.key.hasPrefix(monthPrefix) }.values.reduce(0, +)
        return (today, month, store.wifiDailyBytes[todayKey] ?? 0, store.wiredDailyBytes[todayKey] ?? 0)
    }

    func recentDays(limit: Int = 30) -> [DailyUsageRow] {
        store.dailyBytes
            .sorted { $0.key > $1.key }
            .prefix(limit)
            .map { DailyUsageRow(date: $0.key, bytes: $0.value) }
    }

    func appHistory() -> [AppHistoryRow] {
        store.appTotals
            .map { AppHistoryRow(appName: $0.key, bytesReceived: $0.value.first ?? 0, bytesSent: $0.value.dropFirst().first ?? 0) }
            .sorted { $0.totalBytes > $1.totalBytes }
    }

    func save() {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted]
        guard let data = try? encoder.encode(store) else { return }
        let tmp = AppPaths.trafficFile.appendingPathExtension("tmp")
        try? data.write(to: tmp, options: .atomic)
        _ = try? FileManager.default.replaceItemAt(AppPaths.trafficFile, withItemAt: tmp)
    }

    private static func dateString(_ d: Date) -> String {
        let f = DateFormatter()
        f.dateFormat = "yyyy-MM-dd"
        return f.string(from: d)
    }
}

enum PingService {
    static func probe() -> Int {
        for host in ["1.1.1.1", "8.8.8.8"] {
            let proc = Process()
            proc.executableURL = URL(fileURLWithPath: "/sbin/ping")
            proc.arguments = ["-c", "1", "-t", "2", host]
            let pipe = Pipe()
            proc.standardOutput = pipe
            proc.standardError = Pipe()
            do {
                try proc.run()
                let data = pipe.fileHandleForReading.readDataToEndOfFile()
                proc.waitUntilExit()
                if proc.terminationStatus == 0, let text = String(data: data, encoding: .utf8),
                   let range = text.range(of: "time=") {
                    let after = text[range.upperBound...]
                    let numStr = after.prefix { $0.isNumber || $0 == "." }
                    if let val = Double(numStr) { return Int(val.rounded()) }
                }
            } catch {
                continue
            }
        }
        return -1
    }
}

enum ConnectionScannerService {
    static func scan(pid: Int32) -> [ActiveConnectionItem] {
        let proc = Process()
        proc.executableURL = URL(fileURLWithPath: "/usr/sbin/lsof")
        proc.arguments = ["-nP", "-i", "-a", "-p", "\(pid)"]
        let pipe = Pipe()
        proc.standardOutput = pipe
        proc.standardError = Pipe()
        do {
            try proc.run()
            let data = pipe.fileHandleForReading.readDataToEndOfFile()
            proc.waitUntilExit()
            guard let text = String(data: data, encoding: .utf8) else { return [] }
            var list: [ActiveConnectionItem] = []
            for line in text.split(separator: "\n").dropFirst() {
                let cols = line.split(whereSeparator: { $0 == " " || $0 == "\t" })
                guard cols.count >= 9 else { continue }
                let proto = String(cols[7])
                let nameCol = String(cols[8])
                let state = cols.count >= 10 ? String(cols[9]).trimmingCharacters(in: CharacterSet(charactersIn: "()")) : "ACTIVE"
                if let arrow = nameCol.range(of: "->") {
                    let local = String(nameCol[..<arrow.lowerBound])
                    let remote = String(nameCol[arrow.upperBound...])
                    list.append(ActiveConnectionItem(protocolName: proto, localAddress: local, remoteAddress: remote, state: state))
                } else {
                    list.append(ActiveConnectionItem(protocolName: proto, localAddress: nameCol, remoteAddress: "*:*", state: state))
                }
            }
            return list
        } catch {
            return []
        }
    }
}

enum LaunchAgentService {
    private static var plistURL: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/LaunchAgents/com.nettrafficmonitor.app.plist")
    }

    static func isEnabled() -> Bool {
        FileManager.default.fileExists(atPath: plistURL.path)
    }

    static func setEnabled(_ enabled: Bool) {
        if enabled {
            let exePath = Bundle.main.executablePath ?? ProcessInfo.processInfo.arguments[0]
            let xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>Label</key><string>com.nettrafficmonitor.app</string>
                <key>ProgramArguments</key>
                <array><string>\(exePath)</string></array>
                <key>RunAtLoad</key><true/>
            </dict>
            </plist>
            """
            try? FileManager.default.createDirectory(at: plistURL.deletingLastPathComponent(), withIntermediateDirectories: true)
            try? xml.write(to: plistURL, atomically: true, encoding: .utf8)
        } else {
            try? FileManager.default.removeItem(at: plistURL)
        }
    }

    static func sendNotification(title: String, message: String) {
        let escapedTitle = title.replacingOccurrences(of: "\"", with: "\\\"")
        let escapedMsg = message.replacingOccurrences(of: "\"", with: "\\\"")
        let proc = Process()
        proc.executableURL = URL(fileURLWithPath: "/usr/bin/osascript")
        proc.arguments = ["-e", "display notification \"\(escapedMsg)\" with title \"\(escapedTitle)\""]
        try? proc.run()
    }
}
