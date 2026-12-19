import Foundation
import AppKit

@MainActor
final class MonitorStore: ObservableObject {
    @Published var settings: AppSettings {
        didSet { SettingsPersistence.save(settings) }
    }
    @Published var isPaused: Bool = false
    @Published var liveItems: [ProcessTrafficItem] = []
    @Published var liveDownloadSpeed: Double = 0
    @Published var liveUploadSpeed: Double = 0
    @Published var sessionTotalBytes: Int64 = 0
    @Published var systemRxBytes: Int64 = 0
    @Published var systemTxBytes: Int64 = 0
    @Published var cpuPercent: Double = 0
    @Published var ramPercent: Double = 0
    @Published var usedRamGb: Double = 0
    @Published var totalRamGb: Double = 0
    @Published var pingMs: Int = -1
    @Published var todayBytes: Int64 = 0
    @Published var monthBytes: Int64 = 0
    @Published var wifiTodayBytes: Int64 = 0
    @Published var wiredTodayBytes: Int64 = 0
    @Published var dlHistory: [Double] = []
    @Published var ulHistory: [Double] = []
    @Published var dailyRows: [DailyUsageRow] = []
    @Published var appHistoryRows: [AppHistoryRow] = []
    @Published var interfaces: [String] = []
    @Published var launchAtLogin: Bool = LaunchAgentService.isEnabled()

    private let sysMetrics = SystemMetricsService()
    private let procReader = PerProcessTrafficReader()
    private let dailyStore = DailyTrafficStore()
    private let workerQueue = DispatchQueue(label: "nettrafficmonitor.worker", qos: .utility)

    private var timer: Timer?
    private var lastTick = Date()
    private var tickCount = 0
    private var lastDailyAlertDate = ""
    private var lastMonthlyAlertMonth = ""
    private var isSampling = false

    private static let protectedProcesses: Set<String> = [
        "kernel_task", "launchd", "WindowServer", "loginwindow", "mds", "NetTrafficMonitor"
    ]

    init() {
        self.settings = SettingsPersistence.load()
        self.interfaces = InterfaceTrafficReader.listInterfaceNames()
        self.dailyRows = dailyStore.recentDays()
        self.appHistoryRows = dailyStore.appHistory()
        startTimer()
    }

    var menuBarTitle: String {
        var parts: [String] = []
        let ul = FormatHelper.formatSpeed(liveUploadSpeed, inBits: settings.speedInBits)
        let dl = FormatHelper.formatSpeed(liveDownloadSpeed, inBits: settings.speedInBits)
        parts.append("↑\(ul) ↓\(dl)")
        if settings.showCpuInBar { parts.append("CPU \(Int(cpuPercent))%") }
        if settings.showRamInBar { parts.append("RAM \(Int(ramPercent))%") }
        if settings.showTotalInBar { parts.append("Σ \(FormatHelper.formatBytes(todayBytes))") }
        return parts.joined(separator: " | ")
    }

    func toggleAutoStart(_ enabled: Bool) {
        LaunchAgentService.setEnabled(enabled)
        launchAtLogin = LaunchAgentService.isEnabled()
    }

    func resetSession() {
        workerQueue.async { [weak self] in
            self?.procReader.reset()
        }
        liveItems.removeAll()
        liveDownloadSpeed = 0
        liveUploadSpeed = 0
        sessionTotalBytes = 0
        dlHistory.removeAll()
        ulHistory.removeAll()
    }

    func resetDailyHistory() {
        dailyStore.clearAll()
        todayBytes = 0
        monthBytes = 0
        wifiTodayBytes = 0
        wiredTodayBytes = 0
        dailyRows = []
        appHistoryRows = []
    }

    func resetAllSettings() {
        settings = AppSettings()
        dailyStore.resetBaseline()
    }

    func refreshInterfaces() {
        interfaces = InterfaceTrafficReader.listInterfaceNames()
    }

    func killProcess(_ item: ProcessTrafficItem) {
        guard item.id > 1,
              item.id != ProcessInfo.processInfo.processIdentifier,
              !Self.protectedProcesses.contains(item.name) else { return }
        kill(item.id, SIGTERM)
    }

    func exportLiveCsv() {
        let panel = NSSavePanel()
        panel.nameFieldStringValue = "NetTraffic_Live.csv"
        guard panel.runModal() == .OK, let url = panel.url else { return }
        var csv = "ProcessName,PID,DownloadBytesPerSec,UploadBytesPerSec,TotalDownload,TotalUpload,Path\n"
        for item in liveItems {
            let n = item.name.replacingOccurrences(of: "\"", with: "\"\"")
            let p = item.path.replacingOccurrences(of: "\"", with: "\"\"")
            csv += "\"\(n)\",\(item.id),\(Int(item.downloadSpeed)),\(Int(item.uploadSpeed)),\(item.totalDownload),\(item.totalUpload),\"\(p)\"\n"
        }
        try? csv.write(to: url, atomically: true, encoding: .utf8)
    }

    func exportHistoryCsv() {
        let panel = NSSavePanel()
        panel.nameFieldStringValue = "NetTraffic_History.csv"
        guard panel.runModal() == .OK, let url = panel.url else { return }
        var csv = "--- Daily Traffic (Last 30 Days) ---\nDate,Bytes,Formatted\n"
        for row in dailyRows {
            csv += "\(row.date),\(row.bytes),\"\(FormatHelper.formatBytes(row.bytes))\"\n"
        }
        csv += "\n--- Per-App Cumulative Usage ---\nAppName,Received,Sent,Total\n"
        for app in appHistoryRows {
            let n = app.appName.replacingOccurrences(of: "\"", with: "\"\"")
            csv += "\"\(n)\",\(app.bytesReceived),\(app.bytesSent),\(app.totalBytes)\n"
        }
        try? csv.write(to: url, atomically: true, encoding: .utf8)
    }

    private func startTimer() {
        timer = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] _ in
            Task { @MainActor in
                self?.tick()
            }
        }
    }

    private func tick() {
        guard !isSampling else { return }
        isSampling = true
        let now = Date()
        let elapsed = max(0.2, now.timeIntervalSince(lastTick))
        lastTick = now
        tickCount += 1

        let paused = isPaused
        let selectedIface = settings.selectedInterface
        let doPing = settings.showPing && (tickCount % 3 == 1)

        workerQueue.async { [weak self] in
            guard let self else { return }
            let sys = self.sysMetrics.sample()
            let ifaces = InterfaceTrafficReader.readActiveInterfaces(selected: selectedIface)
            let sysRx = ifaces.reduce(Int64(0)) { $0 + $1.rxBytes }
            let sysTx = ifaces.reduce(Int64(0)) { $0 + $1.txBytes }

            let procSample = paused
                ? (items: [ProcessTrafficItem](), totalDlSpeed: 0.0, totalUlSpeed: 0.0, sessionTotal: Int64(0))
                : self.procReader.sample(elapsedSec: elapsed)

            let pingResult: Int? = doPing ? PingService.probe() : nil

            Task { @MainActor in
                self.cpuPercent = sys.cpuPct
                self.ramPercent = sys.ramPct
                self.usedRamGb = sys.usedGb
                self.totalRamGb = sys.totalGb
                self.systemRxBytes = sysRx
                self.systemTxBytes = sysTx

                if !paused {
                    self.liveItems = procSample.items
                    self.liveDownloadSpeed = procSample.totalDlSpeed
                    self.liveUploadSpeed = procSample.totalUlSpeed
                    self.sessionTotalBytes = procSample.sessionTotal

                    self.dlHistory.append(procSample.totalDlSpeed)
                    self.ulHistory.append(procSample.totalUlSpeed)
                    if self.dlHistory.count > 60 { self.dlHistory.removeFirst() }
                    if self.ulHistory.count > 60 { self.ulHistory.removeFirst() }
                }

                let appDeltas = procSample.items.map { ($0.name, Int64($0.downloadSpeed * elapsed), Int64($0.uploadSpeed * elapsed)) }
                let daily = self.dailyStore.update(interfaces: ifaces, appDeltas: paused ? [] : appDeltas)
                self.todayBytes = daily.today
                self.monthBytes = daily.month
                self.wifiTodayBytes = daily.wifiToday
                self.wiredTodayBytes = daily.wiredToday

                if let p = pingResult { self.pingMs = p }
                if self.tickCount % 5 == 0 {
                    self.dailyRows = self.dailyStore.recentDays()
                    self.appHistoryRows = self.dailyStore.appHistory()
                }
                self.checkLimits()
                self.isSampling = false
            }
        }
    }

    private func checkLimits() {
        let gb = 1024.0 * 1024.0 * 1024.0
        let f = DateFormatter(); f.dateFormat = "yyyy-MM-dd"
        let todayKey = f.string(from: Date())
        let monthKey = String(todayKey.prefix(7))

        if settings.dailyLimitGb > 0, Double(todayBytes) >= settings.dailyLimitGb * gb, lastDailyAlertDate != todayKey {
            lastDailyAlertDate = todayKey
            LaunchAgentService.sendNotification(title: "NetTrafficMonitor", message: "Daily data limit (\(settings.dailyLimitGb) GB) reached!")
        }
        if settings.monthlyLimitGb > 0, Double(monthBytes) >= settings.monthlyLimitGb * gb, lastMonthlyAlertMonth != monthKey {
            lastMonthlyAlertMonth = monthKey
            LaunchAgentService.sendNotification(title: "NetTrafficMonitor", message: "Monthly data limit (\(settings.monthlyLimitGb) GB) reached!")
        }
    }
}
