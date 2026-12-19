import SwiftUI

enum AppLanguage: String, Codable, CaseIterable, Identifiable {
    case fa = "fa"
    case en = "en"
    case ckb = "ckb"

    var id: String { rawValue }
    var displayName: String {
        switch self {
        case .fa: return "فارسی (Persian)"
        case .en: return "English"
        case .ckb: return "کوردی سۆرانی (Kurdish Sorani)"
        }
    }
}

enum AppThemeMode: Int, Codable, CaseIterable, Identifiable {
    case autoSystem = 0
    case dark = 1
    case light = 2
    case oceanBlue = 3
    case emeraldNight = 4
    case cosmicPurple = 5
    case amoledBlack = 6
    case nordicFrost = 7

    var id: Int { rawValue }
}

struct ThemePalette {
    let bgPrimary: Color
    let bgSecondary: Color
    let bgCard: Color
    let border: Color
    let cardAccentBorder: Color
    let textPrimary: Color
    let textSecondary: Color
    let statsBarBg: Color
    let accentGreen: Color
    let accentBlue: Color
    let accentAmber: Color

    static func resolve(_ mode: AppThemeMode, systemScheme: ColorScheme) -> ThemePalette {
        let effective: AppThemeMode = (mode == .autoSystem)
            ? (systemScheme == .light ? .light : .dark)
            : mode

        switch effective {
        case .light:
            return ThemePalette(
                bgPrimary: Color(hex: 0xF1F5F9), bgSecondary: Color(hex: 0xE2E8F0),
                bgCard: Color(hex: 0xFFFFFF), border: Color(hex: 0xCBD5E1),
                cardAccentBorder: Color(hex: 0xBFDBFE), textPrimary: Color(hex: 0x0F172A),
                textSecondary: Color(hex: 0x475569), statsBarBg: Color(hex: 0xF8FAFC),
                accentGreen: Color(hex: 0x059669), accentBlue: Color(hex: 0x0284C7), accentAmber: Color(hex: 0xD97706))
        case .oceanBlue:
            return ThemePalette(
                bgPrimary: Color(hex: 0x061826), bgSecondary: Color(hex: 0x0B253A),
                bgCard: Color(hex: 0x0E314D), border: Color(hex: 0x1C4E72),
                cardAccentBorder: Color(hex: 0x22709E), textPrimary: Color(hex: 0xF0F9FF),
                textSecondary: Color(hex: 0x7DD3FC), statsBarBg: Color(hex: 0x091F31),
                accentGreen: Color(hex: 0x2DD4BF), accentBlue: Color(hex: 0x22D3EE), accentAmber: Color(hex: 0xFBBF24))
        case .emeraldNight:
            return ThemePalette(
                bgPrimary: Color(hex: 0x071A15), bgSecondary: Color(hex: 0x0C2921),
                bgCard: Color(hex: 0x11352B), border: Color(hex: 0x1E5243),
                cardAccentBorder: Color(hex: 0x107D60), textPrimary: Color(hex: 0xECFDF5),
                textSecondary: Color(hex: 0x6EE7B7), statsBarBg: Color(hex: 0x0A211B),
                accentGreen: Color(hex: 0x34D399), accentBlue: Color(hex: 0x38BDF8), accentAmber: Color(hex: 0xFACC15))
        case .cosmicPurple:
            return ThemePalette(
                bgPrimary: Color(hex: 0x130D24), bgSecondary: Color(hex: 0x1E1538),
                bgCard: Color(hex: 0x261B47), border: Color(hex: 0x443375),
                cardAccentBorder: Color(hex: 0x6D4AB3), textPrimary: Color(hex: 0xF5F3FF),
                textSecondary: Color(hex: 0xC4B5FD), statsBarBg: Color(hex: 0x19112F),
                accentGreen: Color(hex: 0x34D399), accentBlue: Color(hex: 0xC084FC), accentAmber: Color(hex: 0xFBBF24))
        case .amoledBlack:
            return ThemePalette(
                bgPrimary: Color(hex: 0x000000), bgSecondary: Color(hex: 0x121216),
                bgCard: Color(hex: 0x0E0E12), border: Color(hex: 0x2A2A32),
                cardAccentBorder: Color(hex: 0x38465C), textPrimary: Color(hex: 0xFAFAFA),
                textSecondary: Color(hex: 0xA1A1AA), statsBarBg: Color(hex: 0x0A0A0D),
                accentGreen: Color(hex: 0x34D399), accentBlue: Color(hex: 0x38BDF8), accentAmber: Color(hex: 0xFBBF24))
        case .nordicFrost:
            return ThemePalette(
                bgPrimary: Color(hex: 0x2E3440), bgSecondary: Color(hex: 0x3B4252),
                bgCard: Color(hex: 0x434C5E), border: Color(hex: 0x4C566A),
                cardAccentBorder: Color(hex: 0x5E81AC), textPrimary: Color(hex: 0xECEFF4),
                textSecondary: Color(hex: 0xD8DEE9), statsBarBg: Color(hex: 0x363D4B),
                accentGreen: Color(hex: 0xA3BE8C), accentBlue: Color(hex: 0x88C0D0), accentAmber: Color(hex: 0xEBCB8B))
        default: // Midnight Slate (Dark)
            return ThemePalette(
                bgPrimary: Color(hex: 0x0F172A), bgSecondary: Color(hex: 0x1E293B),
                bgCard: Color(hex: 0x162032), border: Color(hex: 0x334155),
                cardAccentBorder: Color(hex: 0x1E3A5F), textPrimary: Color(hex: 0xF8FAFC),
                textSecondary: Color(hex: 0x94A3B8), statsBarBg: Color(hex: 0x111A2B),
                accentGreen: Color(hex: 0x34D399), accentBlue: Color(hex: 0x38BDF8), accentAmber: Color(hex: 0xFBBF24))
        }
    }
}

extension Color {
    init(hex: UInt32, opacity: Double = 1.0) {
        let r = Double((hex >> 16) & 0xFF) / 255.0
        let g = Double((hex >> 8) & 0xFF) / 255.0
        let b = Double(hex & 0xFF) / 255.0
        self.init(.sRGB, red: r, green: g, blue: b, opacity: opacity)
    }
}

struct AppSettings: Codable {
    var language: AppLanguage = .fa
    var theme: AppThemeMode = .autoSystem
    var speedInBits: Bool = false
    var showCpuInBar: Bool = true
    var showRamInBar: Bool = true
    var showTotalInBar: Bool = true
    var showSpeedGraph: Bool = true
    var showPing: Bool = true
    var dailyLimitGb: Double = 0
    var monthlyLimitGb: Double = 0
    var selectedInterface: String = ""
}

struct ProcessTrafficItem: Identifiable, Hashable {
    let id: Int32
    var name: String
    var path: String
    var downloadSpeed: Double
    var uploadSpeed: Double
    var totalDownload: Int64
    var totalUpload: Int64

    var totalCombined: Int64 { totalDownload + totalUpload }
}

struct ActiveConnectionItem: Identifiable, Hashable {
    let id = UUID()
    let protocolName: String
    let localAddress: String
    let remoteAddress: String
    let state: String
}

struct DailyUsageRow: Identifiable, Hashable {
    var id: String { date }
    let date: String
    let bytes: Int64
}

struct AppHistoryRow: Identifiable, Hashable {
    var id: String { appName }
    let appName: String
    let bytesReceived: Int64
    let bytesSent: Int64
    var totalBytes: Int64 { bytesReceived + bytesSent }
}

enum FormatHelper {
    static func formatBytes(_ bytes: Int64) -> String {
        let val = max(0, bytes)
        let units = ["B", "KB", "MB", "GB", "TB"]
        var v = Double(val)
        var idx = 0
        while v >= 1024 && idx < units.count - 1 {
            v /= 1024
            idx += 1
        }
        return idx == 0 ? String(format: "%.0f %@", v, units[idx]) : String(format: "%.2f %@", v, units[idx])
    }

    static func formatSpeed(_ bytesPerSec: Double, inBits: Bool = false) -> String {
        if inBits {
            let bps = max(0, bytesPerSec * 8.0)
            if bps < 1 { return "0 bps" }
            let units = ["bps", "Kbps", "Mbps", "Gbps"]
            var v = bps
            var idx = 0
            while v >= 1000 && idx < units.count - 1 {
                v /= 1000
                idx += 1
            }
            return idx == 0 ? String(format: "%.0f %@", v, units[idx]) : String(format: "%.2f %@", v, units[idx])
        }
        let b = max(0, bytesPerSec)
        if b < 1 { return "0 B/s" }
        let units = ["B/s", "KB/s", "MB/s", "GB/s"]
        var v = b
        var idx = 0
        while v >= 1024 && idx < units.count - 1 {
            v /= 1024
            idx += 1
        }
        return idx == 0 ? String(format: "%.0f %@", v, units[idx]) : String(format: "%.2f %@", v, units[idx])
    }
}
