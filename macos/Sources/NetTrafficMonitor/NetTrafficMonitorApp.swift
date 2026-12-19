import SwiftUI
import AppKit

@main
struct NetTrafficMonitorApp: App {
    @StateObject private var store = MonitorStore()
    @Environment(\.openWindow) private var openWindow

    var body: some Scene {
        Window("NetTrafficMonitor", id: "main") {
            MainDashboardView(store: store)
                .frame(minWidth: 740, minHeight: 520)
        }
        .defaultSize(width: 1080, height: 680)

        MenuBarExtra {
            Button(L10n.t("OpenMain", store.settings.language)) {
                openWindow(id: "main")
                NSApp.activate(ignoringOtherApps: true)
            }
            Button(store.isPaused ? L10n.t("BtnResume", store.settings.language) : L10n.t("BtnPause", store.settings.language)) {
                store.isPaused.toggle()
            }
            Divider()
            Button(L10n.t("QuitApp", store.settings.language)) {
                NSApplication.shared.terminate(nil)
            }
        } label: {
            Text(store.menuBarTitle)
                .font(.system(size: 11.5, weight: .medium, design: .monospaced))
        }
    }
}
