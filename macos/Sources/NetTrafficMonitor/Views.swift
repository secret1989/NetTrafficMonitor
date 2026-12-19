import SwiftUI
import AppKit

struct MainDashboardView: View {
    @ObservedObject var store: MonitorStore
    @Environment(\.colorScheme) private var systemScheme

    @State private var selectedTab: Int = 0
    @State private var liveSearch: String = ""
    @State private var historySearch: String = ""
    @State private var connectionsTarget: ProcessTrafficItem?

    private var theme: ThemePalette { ThemePalette.resolve(store.settings.theme, systemScheme: systemScheme) }
    private var lang: AppLanguage { store.settings.language }

    private var filteredLive: [ProcessTrafficItem] {
        let q = liveSearch.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !q.isEmpty else { return store.liveItems }
        return store.liveItems.filter {
            $0.name.lowercased().contains(q) || "\($0.id)".contains(q) || $0.path.lowercased().contains(q)
        }
    }

    private var filteredHistory: [AppHistoryRow] {
        let q = historySearch.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !q.isEmpty else { return store.appHistoryRows }
        return store.appHistoryRows.filter { $0.appName.lowercased().contains(q) }
    }

    var body: some View {
        VStack(spacing: 10) {
            headerBar
            summaryCards
            statsBar
            if store.settings.showSpeedGraph {
                LiveSpeedGraphView(
                    dlSamples: store.dlHistory,
                    ulSamples: store.ulHistory,
                    speedInBits: store.settings.speedInBits,
                    theme: theme,
                    lang: lang
                )
            }
            tabsAndActionsBar
            Group {
                if selectedTab == 0 {
                    liveTabView
                } else if selectedTab == 1 {
                    historyTabView
                } else {
                    settingsTabView
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(14)
        .background(theme.bgPrimary)
        .foregroundColor(theme.textPrimary)
        .sheet(item: $connectionsTarget) { target in
            ConnectionsSheetView(target: target, theme: theme, lang: lang)
        }
    }

    private var headerBar: some View {
        HStack {
            VStack(alignment: .leading, spacing: 2) {
                HStack(spacing: 6) {
                    Text("NetTrafficMonitor")
                        .font(.system(size: 20, weight: .bold))
                    Text("macOS")
                        .font(.system(size: 10, weight: .bold))
                        .padding(.horizontal, 6).padding(.vertical, 2)
                        .background(theme.bgSecondary)
                        .foregroundColor(theme.accentBlue)
                        .cornerRadius(4)
                }
                Text(L10n.t("AppSubtitle", lang))
                    .font(.system(size: 11.5))
                    .foregroundColor(theme.textSecondary)
            }
            Spacer()
            HStack(spacing: 6) {
                Circle()
                    .fill(store.isPaused ? theme.accentAmber : theme.accentGreen)
                    .frame(width: 8, height: 8)
                Text(store.isPaused ? L10n.t("StatusPaused", lang) : L10n.t("StatusRunning", lang))
                    .font(.system(size: 11.5))
            }
            .padding(.horizontal, 10).padding(.vertical, 5)
            .background(theme.bgSecondary)
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(theme.border, lineWidth: 1))
            .cornerRadius(8)
        }
    }

    private var summaryCards: some View {
        HStack(spacing: 8) {
            metricCard(title: L10n.t("CardLiveDl", lang), value: FormatHelper.formatSpeed(store.liveDownloadSpeed, inBits: store.settings.speedInBits), accent: theme.accentGreen)
            metricCard(title: L10n.t("CardLiveUl", lang), value: FormatHelper.formatSpeed(store.liveUploadSpeed, inBits: store.settings.speedInBits), accent: theme.accentBlue)
            metricCard(title: L10n.t("CardSession", lang), value: FormatHelper.formatBytes(store.sessionTotalBytes), accent: theme.accentAmber)
            metricCard(title: L10n.t("CardSystem", lang), value: "↓ \(FormatHelper.formatBytes(store.systemRxBytes)) | ↑ \(FormatHelper.formatBytes(store.systemTxBytes))", accent: Color(hex: 0xA78BFA))
        }
    }

    private func metricCard(title: String, value: String, accent: Color) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            RoundedRectangle(cornerRadius: 1).fill(accent).frame(width: 24, height: 2)
            Text(title).font(.system(size: 10.5)).foregroundColor(theme.textSecondary).lineLimit(1)
            Text(value).font(.system(size: 14, weight: .bold)).foregroundColor(accent).lineLimit(1)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 10).padding(.vertical, 7)
        .background(theme.bgCard)
        .overlay(RoundedRectangle(cornerRadius: 8).stroke(theme.cardAccentBorder, lineWidth: 1))
        .cornerRadius(8)
    }

    private var statsBar: some View {
        HStack(spacing: 8) {
            miniStat(L10n.t("CardCpu", lang), "\(Int(store.cpuPercent))%", theme.accentAmber)
            miniStat(L10n.t("CardRam", lang), String(format: "%d%% (%.1f/%.0f GB)", Int(store.ramPercent), store.usedRamGb, store.totalRamGb), Color(hex: 0xA78BFA))
            if store.settings.showPing {
                let pingText = store.pingMs < 0 ? L10n.t("PingOffline", lang) : "\(store.pingMs) ms"
                let pingColor: Color = store.pingMs < 0 ? .red : (store.pingMs < 80 ? theme.accentGreen : (store.pingMs < 160 ? theme.accentAmber : .red))
                miniStat(L10n.t("CardPing", lang), pingText, pingColor)
            }
            miniStat(L10n.t("CardToday", lang), FormatHelper.formatBytes(store.todayBytes), theme.accentGreen)
                .help("Wi-Fi: \(FormatHelper.formatBytes(store.wifiTodayBytes)) | LAN/Other: \(FormatHelper.formatBytes(store.wiredTodayBytes))")
            miniStat(L10n.t("CardMonth", lang), FormatHelper.formatBytes(store.monthBytes), theme.accentBlue)
        }
    }

    private func miniStat(_ label: String, _ value: String, _ color: Color) -> some View {
        HStack {
            Text(label).font(.system(size: 10.5)).foregroundColor(theme.textSecondary).lineLimit(1)
            Spacer()
            Text(value).font(.system(size: 12, weight: .bold)).foregroundColor(color).lineLimit(1)
        }
        .padding(.horizontal, 10).padding(.vertical, 6)
        .frame(maxWidth: .infinity)
        .background(theme.statsBarBg)
        .overlay(RoundedRectangle(cornerRadius: 8).stroke(theme.border, lineWidth: 1))
        .cornerRadius(8)
    }

    private var tabsAndActionsBar: some View {
        HStack {
            HStack(spacing: 4) {
                tabButton(L10n.t("TabLive", lang), index: 0)
                tabButton(L10n.t("TabHistory", lang), index: 1)
                tabButton(L10n.t("TabSettings", lang), index: 2)
            }
            .padding(4)
            .background(theme.bgCard)
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.border, lineWidth: 1))
            .cornerRadius(10)

            Spacer()

            HStack(spacing: 6) {
                actionButton(store.isPaused ? L10n.t("BtnResume", lang) : L10n.t("BtnPause", lang)) {
                    store.isPaused.toggle()
                }
                actionButton(L10n.t("BtnReset", lang)) { store.resetSession() }
                actionButton(L10n.t("BtnExportCsv", lang)) { store.exportLiveCsv() }
            }
        }
    }

    private func tabButton(_ title: String, index: Int) -> some View {
        Button {
            selectedTab = index
        } label: {
            Text(title)
                .font(.system(size: 12, weight: selectedTab == index ? .semibold : .regular))
                .foregroundColor(selectedTab == index ? .white : theme.textSecondary)
                .padding(.horizontal, 14).padding(.vertical, 6)
                .background(selectedTab == index ? Color(hex: 0x0EA5E9) : Color.clear)
                .cornerRadius(7)
        }
        .buttonStyle(.plain)
    }

    private func actionButton(_ title: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 12))
                .foregroundColor(theme.textPrimary)
                .padding(.horizontal, 10).padding(.vertical, 6)
                .background(theme.bgSecondary)
                .overlay(RoundedRectangle(cornerRadius: 6).stroke(theme.border, lineWidth: 1))
                .cornerRadius(6)
        }
        .buttonStyle(.plain)
    }

    private var liveTabView: some View {
        VStack(spacing: 8) {
            HStack {
                HStack(spacing: 6) {
                    Image(systemName: "magnifyingglass").foregroundColor(theme.textSecondary)
                    TextField(L10n.t("SearchHint", lang), text: $liveSearch)
                        .textFieldStyle(.plain)
                        .frame(width: 200)
                }
                .padding(.horizontal, 10).padding(.vertical, 6)
                .background(theme.bgSecondary)
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(theme.border, lineWidth: 1))
                .cornerRadius(8)
                Spacer()
            }

            VStack(spacing: 0) {
                HStack {
                    Text(L10n.t("ColApp", lang)).frame(width: 170, alignment: .leading)
                    Text("PID").frame(width: 60, alignment: .leading)
                    Text(L10n.t("ColDlSpeed", lang)).frame(width: 95, alignment: .leading)
                    Text(L10n.t("ColUlSpeed", lang)).frame(width: 95, alignment: .leading)
                    Text(L10n.t("ColTotalDl", lang)).frame(width: 95, alignment: .leading)
                    Text(L10n.t("ColTotalUl", lang)).frame(width: 95, alignment: .leading)
                    Text(L10n.t("ColTotal", lang)).frame(width: 90, alignment: .leading)
                    Text(L10n.t("ColPath", lang)).frame(maxWidth: .infinity, alignment: .leading)
                }
                .font(.system(size: 11.5, weight: .semibold))
                .foregroundColor(theme.textSecondary)
                .padding(.horizontal, 10).padding(.vertical, 7)
                .background(theme.bgSecondary)

                ScrollView {
                    LazyVStack(spacing: 0) {
                        ForEach(filteredLive) { item in
                            HStack {
                                Text(item.name).fontWeight(.semibold).lineLimit(1).frame(width: 170, alignment: .leading)
                                Text("\(item.id)").foregroundColor(theme.textSecondary).frame(width: 60, alignment: .leading)
                                Text(FormatHelper.formatSpeed(item.downloadSpeed, inBits: store.settings.speedInBits))
                                    .foregroundColor(theme.accentGreen).fontWeight(.semibold).frame(width: 95, alignment: .leading)
                                Text(FormatHelper.formatSpeed(item.uploadSpeed, inBits: store.settings.speedInBits))
                                    .foregroundColor(theme.accentBlue).fontWeight(.semibold).frame(width: 95, alignment: .leading)
                                Text(FormatHelper.formatBytes(item.totalDownload)).frame(width: 95, alignment: .leading)
                                Text(FormatHelper.formatBytes(item.totalUpload)).frame(width: 95, alignment: .leading)
                                Text(FormatHelper.formatBytes(item.totalCombined)).frame(width: 90, alignment: .leading)
                                Text(item.path).foregroundColor(theme.textSecondary).lineLimit(1).truncationMode(.middle)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                            }
                            .font(.system(size: 12))
                            .padding(.horizontal, 10).padding(.vertical, 6)
                            .contentShape(Rectangle())
                            .onTapGesture(count: 2) { connectionsTarget = item }
                            .contextMenu {
                                Button(L10n.t("MenuConnections", lang)) { connectionsTarget = item }
                                Divider()
                                Button(L10n.t("MenuKill", lang)) { store.killProcess(item) }
                                if !item.path.isEmpty {
                                    Button(L10n.t("MenuReveal", lang)) {
                                        NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: item.path)])
                                    }
                                    Button(L10n.t("MenuCopyPath", lang)) {
                                        NSPasteboard.general.clearContents()
                                        NSPasteboard.general.setString(item.path, forType: .string)
                                    }
                                }
                            }
                            Divider().background(theme.border.opacity(0.4))
                        }
                    }
                }
            }
            .background(theme.bgCard)
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.border, lineWidth: 1))
            .cornerRadius(10)
        }
    }

    private var historyTabView: some View {
        VStack(spacing: 8) {
            HStack {
                HStack(spacing: 6) {
                    Image(systemName: "magnifyingglass").foregroundColor(theme.textSecondary)
                    TextField(L10n.t("SearchHint", lang), text: $historySearch)
                        .textFieldStyle(.plain)
                        .frame(width: 200)
                }
                .padding(.horizontal, 10).padding(.vertical, 6)
                .background(theme.bgSecondary)
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(theme.border, lineWidth: 1))
                .cornerRadius(8)
                Spacer()
                actionButton(L10n.t("BtnExportCsv", lang)) { store.exportHistoryCsv() }
            }

            HStack(spacing: 12) {
                VStack(alignment: .leading, spacing: 6) {
                    Text(L10n.t("AppHistoryTitle", lang)).font(.system(size: 13, weight: .bold)).padding(.horizontal, 8).padding(.top, 8)
                    ScrollView {
                        LazyVStack(spacing: 0) {
                            ForEach(filteredHistory) { app in
                                HStack {
                                    Text(app.appName).fontWeight(.semibold).frame(maxWidth: .infinity, alignment: .leading)
                                    Text("↓ \(FormatHelper.formatBytes(app.bytesReceived))").foregroundColor(theme.accentGreen).frame(width: 100, alignment: .trailing)
                                    Text("↑ \(FormatHelper.formatBytes(app.bytesSent))").foregroundColor(theme.accentBlue).frame(width: 100, alignment: .trailing)
                                    Text(FormatHelper.formatBytes(app.totalBytes)).fontWeight(.bold).frame(width: 90, alignment: .trailing)
                                }
                                .font(.system(size: 12))
                                .padding(.horizontal, 10).padding(.vertical, 6)
                                Divider().background(theme.border.opacity(0.4))
                            }
                        }
                    }
                }
                .frame(maxWidth: .infinity)
                .background(theme.bgCard)
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.border, lineWidth: 1))
                .cornerRadius(10)

                VStack(alignment: .leading, spacing: 6) {
                    Text(L10n.t("DailyTitle", lang)).font(.system(size: 13, weight: .bold)).padding(.horizontal, 8).padding(.top, 8)
                    ScrollView {
                        LazyVStack(spacing: 0) {
                            ForEach(store.dailyRows) { row in
                                HStack {
                                    Text(row.date).foregroundColor(theme.textSecondary)
                                    Spacer()
                                    Text(FormatHelper.formatBytes(row.bytes)).fontWeight(.semibold)
                                }
                                .font(.system(size: 12))
                                .padding(.horizontal, 10).padding(.vertical, 6)
                                Divider().background(theme.border.opacity(0.4))
                            }
                        }
                    }
                }
                .frame(width: 240)
                .background(theme.bgCard)
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.border, lineWidth: 1))
                .cornerRadius(10)
            }
        }
    }

    private var settingsTabView: some View {
        ScrollView {
            HStack(alignment: .top, spacing: 14) {
                VStack(alignment: .leading, spacing: 12) {
                    Text(L10n.t("SettingsMenuBar", lang)).font(.system(size: 14, weight: .bold))
                    Toggle(L10n.t("ShowCpuBar", lang), isOn: $store.settings.showCpuInBar)
                    Toggle(L10n.t("ShowRamBar", lang), isOn: $store.settings.showRamInBar)
                    Toggle(L10n.t("ShowTotalBar", lang), isOn: $store.settings.showTotalInBar)
                    Divider()
                    Toggle(L10n.t("ShowGraph", lang), isOn: $store.settings.showSpeedGraph)
                    Toggle(L10n.t("ShowPing", lang), isOn: $store.settings.showPing)
                    Toggle(L10n.t("SpeedInBits", lang), isOn: $store.settings.speedInBits)
                }
                .padding(16)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(theme.bgCard)
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.border, lineWidth: 1))
                .cornerRadius(10)

                VStack(alignment: .leading, spacing: 12) {
                    Text(L10n.t("SettingsGeneral", lang)).font(.system(size: 14, weight: .bold))

                    Picker(L10n.t("LanguageLabel", lang), selection: $store.settings.language) {
                        ForEach(AppLanguage.allCases) { item in
                            Text(item.displayName).tag(item)
                        }
                    }

                    Picker(L10n.t("ThemeLabel", lang), selection: $store.settings.theme) {
                        ForEach(AppThemeMode.allCases) { mode in
                            Text(L10n.t("Theme\(mode.rawValue)", lang)).tag(mode)
                        }
                    }

                    Picker(L10n.t("AdapterLabel", lang), selection: $store.settings.selectedInterface) {
                        Text(L10n.t("AllAdapters", lang)).tag("")
                        ForEach(store.interfaces, id: \.self) { iface in
                            Text(iface).tag(iface)
                        }
                    }

                    Toggle(L10n.t("AutoStart", lang), isOn: Binding(
                        get: { store.launchAtLogin },
                        set: { store.toggleAutoStart($0) }
                    ))

                    HStack(spacing: 12) {
                        VStack(alignment: .leading, spacing: 4) {
                            Text(L10n.t("DailyLimit", lang)).font(.system(size: 11)).foregroundColor(theme.textSecondary)
                            TextField("0", value: $store.settings.dailyLimitGb, format: .number)
                                .textFieldStyle(.roundedBorder)
                        }
                        VStack(alignment: .leading, spacing: 4) {
                            Text(L10n.t("MonthlyLimit", lang)).font(.system(size: 11)).foregroundColor(theme.textSecondary)
                            TextField("0", value: $store.settings.monthlyLimitGb, format: .number)
                                .textFieldStyle(.roundedBorder)
                        }
                    }

                    HStack(spacing: 8) {
                        actionButton(L10n.t("BtnResetAll", lang)) { store.resetAllSettings() }
                        actionButton(L10n.t("BtnResetDaily", lang)) { store.resetDailyHistory() }
                    }
                }
                .padding(16)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(theme.bgCard)
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.border, lineWidth: 1))
                .cornerRadius(10)
            }
        }
    }
}

struct LiveSpeedGraphView: View {
    let dlSamples: [Double]
    let ulSamples: [Double]
    let speedInBits: Bool
    let theme: ThemePalette
    let lang: AppLanguage

    var body: some View {
        let maxVal = max(1024.0, (dlSamples + ulSamples).max() ?? 1024.0)
        VStack(spacing: 5) {
            HStack {
                Text(L10n.t("GraphTitle", lang))
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundColor(theme.textSecondary)
                Spacer()
                Text(L10n.t("GraphDl", lang))
                    .font(.system(size: 10.5, weight: .semibold))
                    .foregroundColor(Color(hex: 0x22C55E))
                    .padding(.horizontal, 7).padding(.vertical, 2)
                    .background(Color(hex: 0x22C55E, opacity: 0.14))
                    .cornerRadius(5)
                Text(L10n.t("GraphUl", lang))
                    .font(.system(size: 10.5, weight: .semibold))
                    .foregroundColor(Color(hex: 0xFB923C))
                    .padding(.horizontal, 7).padding(.vertical, 2)
                    .background(Color(hex: 0xFB923C, opacity: 0.14))
                    .cornerRadius(5)
                Text("Peak: \(FormatHelper.formatSpeed(maxVal, inBits: speedInBits))")
                    .font(.system(size: 10.5))
                    .foregroundColor(theme.textSecondary)
                    .padding(.horizontal, 7).padding(.vertical, 2)
                    .background(theme.bgSecondary)
                    .cornerRadius(5)
            }

            GeometryReader { geo in
                ZStack {
                    theme.statsBarBg
                    sparkline(samples: dlSamples, maxVal: maxVal, size: geo.size, color: Color(hex: 0x22C55E))
                    sparkline(samples: ulSamples, maxVal: maxVal, size: geo.size, color: Color(hex: 0xFB923C))
                }
            }
            .frame(height: 52)
            .clipShape(RoundedRectangle(cornerRadius: 6))
            .overlay(RoundedRectangle(cornerRadius: 6).stroke(theme.border, lineWidth: 1))
        }
        .padding(.horizontal, 12).padding(.vertical, 8)
        .background(theme.bgCard)
        .overlay(RoundedRectangle(cornerRadius: 10).stroke(theme.cardAccentBorder, lineWidth: 1))
        .cornerRadius(10)
    }

    private func sparkline(samples: [Double], maxVal: Double, size: CGSize, color: Color) -> some View {
        let maxCount = 60
        let stepX = size.width / CGFloat(max(1, maxCount - 1))
        let offset = maxCount - samples.count

        let points: [CGPoint] = samples.enumerated().map { idx, val in
            let x = CGFloat(offset + idx) * stepX
            let ratio = min(1, max(0, val / maxVal))
            let y = size.height - CGFloat(ratio) * (size.height - 4) - 2
            return CGPoint(x: x, y: y)
        }

        return ZStack {
            if let first = points.first, let last = points.last {
                Path { path in
                    path.move(to: CGPoint(x: first.x, y: size.height))
                    for pt in points { path.addLine(to: pt) }
                    path.addLine(to: CGPoint(x: last.x, y: size.height))
                    path.closeSubpath()
                }
                .fill(LinearGradient(colors: [color.opacity(0.35), color.opacity(0.03)], startPoint: .top, endPoint: .bottom))

                Path { path in
                    path.move(to: first)
                    for pt in points.dropFirst() { path.addLine(to: pt) }
                }
                .stroke(color, style: StrokeStyle(lineWidth: 1.8, lineJoin: .round))
            }
        }
    }
}

struct ConnectionsSheetView: View {
    let target: ProcessTrafficItem
    let theme: ThemePalette
    let lang: AppLanguage
    @Environment(\.dismiss) private var dismiss
    @State private var connections: [ActiveConnectionItem] = []

    var body: some View {
        VStack(spacing: 10) {
            HStack {
                Text("\(L10n.t("ConnTitle", lang)) — \(target.name) (PID: \(target.id))")
                    .font(.system(size: 14, weight: .bold))
                Spacer()
                Button(L10n.t("Refresh", lang)) { reload() }
                Button(L10n.t("Close", lang)) { dismiss() }
            }

            ScrollView {
                LazyVStack(spacing: 0) {
                    ForEach(connections) { conn in
                        HStack {
                            Text(conn.protocolName).fontWeight(.bold).frame(width: 55, alignment: .leading)
                            Text(conn.localAddress).frame(maxWidth: .infinity, alignment: .leading)
                            Text(conn.remoteAddress).frame(maxWidth: .infinity, alignment: .leading)
                            Text(conn.state).foregroundColor(theme.accentBlue).frame(width: 100, alignment: .trailing)
                        }
                        .font(.system(size: 12))
                        .padding(.horizontal, 10).padding(.vertical, 6)
                        Divider()
                    }
                }
            }
            .background(theme.bgCard)
            .cornerRadius(8)
        }
        .padding(14)
        .frame(width: 640, height: 380)
        .background(theme.bgPrimary)
        .foregroundColor(theme.textPrimary)
        .onAppear { reload() }
    }

    private func reload() {
        DispatchQueue.global(qos: .userInitiated).async {
            let list = ConnectionScannerService.scan(pid: target.id)
            DispatchQueue.main.async { self.connections = list }
        }
    }
}
