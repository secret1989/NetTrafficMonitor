# NetTrafficMonitor

A modern, lightweight Windows per-application network traffic & system monitor built with **WPF (.NET 8)** and **ETW (Event Tracing for Windows)**.

## Features

- **Real-Time Per-Process Traffic (ETW):** Live download/upload speeds and session totals per process with app icons, search, pause/reset, and CSV export.
- **Taskbar Floating Widget:** Compact 2×2, horizontal, or vertical floating overlay showing Upload/Download speeds, CPU %, RAM %, and Today's total traffic — with transparent, auto-taskbar, glass, cyber, or custom-color skins, position lock, and click-through mode.
- **Live Speed Graph:** 60-second dual-area sparkline for download and upload speeds.
- **System Metrics & Ping:** Real-time CPU %, RAM usage, and asynchronous internet latency (Ping).
- **Daily, Monthly & SRUM History:** Tracks daily/monthly usage (with Wi-Fi vs LAN breakdown), last 30 days table, and Windows SRUM per-app history (`powercfg /srumutil`) with CSV export.
- **Active Connections Viewer:** Double-click any running process to inspect its active TCP/UDP IP addresses and ports.
- **Data Limit Alerts:** Configurable daily and monthly GB thresholds with tray notifications.
- **8 Modern Themes:** Auto (syncs with Windows Light/Dark theme), Midnight Slate, Clean Light, Ocean Blue, Emerald Night, Cosmic Purple, AMOLED Black, and Nordic Frost.
- **Multi-Language UI:** Live switching between **English**, **فارسی (Persian)**, and **کوردی سۆرانی (Kurdish Sorani)**.
- **Windows Integration:** System Tray icon, global hotkey (`Ctrl+Alt+N`), Task Scheduler auto-start (elevated without UAC prompt), and one-click install to Program Files / Start Menu / Installed Apps.

## Requirements

- Windows 10 / 11 (x64)
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)
- Administrator privileges (required by Windows ETW kernel network tracing)

## Build & Publish

```powershell
dotnet publish NetTrafficMonitor.csproj -c Release -r win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --self-contained false -o publish
```

## License

[MIT](LICENSE)
