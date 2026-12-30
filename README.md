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

- **Per-App Internet Blocking (Windows Firewall):** Right-click any process to **Block / Unblock** inbound and outbound internet access (via native `HNetCfg.FwPolicy2` COM API with active IPv4 TCP drop). Includes a **Blocked Apps** panel with an iOS-style red count badge, manual `.exe` browser for closed apps, live Firewall ON/OFF indicator, quick `wf.msc` shortcut, and one-click **Unblock All**.
- **Gaming Mode & Timed Blocks:** Temporarily freeze internet access for active non-system apps during gaming (and restore them in one click), or block any app for **15 min**, **30 min**, or **1 hour** with countdown badges and automatic unblock notifications.
- **Real-Time Per-Process Traffic (ETW):** Live download/upload speeds and session totals per process with app icons, expandable search, pause/reset, and CSV export.
- **Taskbar Floating Widget:** Compact 2×2, horizontal, or vertical overlay showing Upload/Download speeds, CPU %, RAM %, and Today's total — with transparent, auto-taskbar, glass, cyber, `Liquid Glass`, and **`DarkPill`** (for floating rounded docks like RustyFiles) skins, cascading right-click menus, position lock, and click-through mode.
- **Edge Slide-Out Dock (PC Manager Style):** Snaps to either the left or right desktop edge with 6 skins, showing live speeds, CPU/RAM bars, Disk R/W, Laptop Battery %, Ping, Today/Month totals, and Top 3 active apps — draggable with Pin mode.
- **Interactive Live Speed Graph (3 Styles):** Switch between Smooth Curve, Equalizer Bars, and Crisp Line with Y-axis scale labels, peak indicator, and hover crosshair tooltips.
- **System Metrics & Ping:** Real-time CPU %, RAM usage, and asynchronous internet latency with rolling **Jitter** and **Packet Loss** tooltips.
- **Daily, Monthly, 7-Day Chart & SRUM History:** Tracks daily/monthly usage (Wi-Fi vs LAN), a compact **Last 7 Days** bar chart, 30-day breakdown, and Windows SRUM per-app history (`powercfg /srumutil`) with CSV export.
- **Active Connections Viewer:** Double-click any running process to inspect its active TCP/UDP IP addresses and ports.
- **Data Limit Alerts & Auto-Updater:** Configurable daily/monthly GB limits, fullscreen/gaming auto-hide, disconnect/reconnect alerts, and **one-click in-app auto-updater** via GitHub Releases.
- **9 Modern Themes:** Auto (syncs with Windows Light/Dark), Midnight Slate, Clean Light, Ocean Blue, Emerald Night, Cosmic Purple, AMOLED Black, Nordic Frost, and Apple-style **Liquid Glass**.
- **Multi-Language UI:** Live switching between **English**, **فارسی (Persian)**, and **کوردی سۆرانی (Kurdish Sorani)**.
- **Windows Integration:** System Tray icon (single left-click opens main window), global hotkey (`Ctrl+Alt+N`), Task Scheduler auto-start (no UAC prompt), and one-click install to Program Files / Start Menu / Installed Apps (with automatic firewall rule cleanup on uninstall).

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
