<p align="center">
  <b>English</b> | <a href="README.fa.md">فارسی (Persian)</a>
</p>

# NetTrafficMonitor

[![Latest Release](https://img.shields.io/github/v/release/secret1989/NetTrafficMonitor?style=for-the-badge&color=0EA5E9)](https://github.com/secret1989/NetTrafficMonitor/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/secret1989/NetTrafficMonitor/total?style=for-the-badge&color=10B981)](https://github.com/secret1989/NetTrafficMonitor/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20macOS%20(Universal)-0284C7?style=for-the-badge)](https://github.com/secret1989/NetTrafficMonitor/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-22C55E?style=for-the-badge)](LICENSE)

A modern, lightweight Windows per-application network traffic & system monitor built with **WPF (.NET 8)** and **ETW (Event Tracing for Windows)**, plus a native **macOS (SwiftUI Universal)** edition.

![NetTrafficMonitor Main Window](docs/screenshot-main.png)

## Intro Video

https://github.com/user-attachments/assets/8d96c318-1720-4232-811f-8ea54ca5f1aa

## Download

- **Windows 10/11 (x64):** Download `NetTrafficMonitor.exe` from the **[Releases page](https://github.com/secret1989/NetTrafficMonitor/releases/latest)**.
- **macOS 13+ (Universal — Apple Silicon M1–M4 & Intel):** Download `NetTrafficMonitor-macOS-Universal.zip` from the **[Releases page](https://github.com/secret1989/NetTrafficMonitor/releases/latest)**, unzip, move `NetTrafficMonitor.app` to Applications, and on first launch right-click → **Open** (or run `xattr -cr /Applications/NetTrafficMonitor.app`).

## Features

- **Real-Time Per-Process Traffic (ETW):** Live download/upload speeds and session totals per process with app icons, expandable search, pause/reset, and CSV export.
- **Taskbar Floating Widget:** Compact 2×2, horizontal, or vertical floating overlay showing Upload/Download speeds, CPU %, RAM %, and Today's total traffic — with transparent, auto-taskbar, glass, cyber, or custom-color skins, position lock, and click-through mode.
- **Right-Edge Slide-Out Dock (PC Manager Style):** Slim right-edge desktop handle that smoothly slides out on hover to show live speeds, CPU/RAM progress bars, Ping, Today/Month totals, and Top 3 active apps — with vertical drag repositioning and Pin mode.
- **Live Speed Graph:** 60-second dual-area gradient sparkline for download and upload speeds with peak indicator.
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
