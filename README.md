<div align="center">

<img src="logo/logo_large.png" alt="TimeFence Logo" width="108" height="108" />

# TimeFence

**Monitor. Schedule. Control.**

A fast, privacy-first **Windows 10 & 11** application and website time-management utility built natively with **C# (.NET 8)** and **WinUI 3**.

[![License: MIT](https://img.shields.io/badge/License-MIT-2563EB.svg?style=for-the-badge)](LICENSE)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=for-the-badge&logo=windows11&logoColor=white)](https://github.com/kuronekozero/TimeFence)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![WinUI 3](https://img.shields.io/badge/UI-WinUI%203-0EA5E9?style=for-the-badge)](https://learn.microsoft.com/windows/apps/winui/winui3/)
[![Architecture](https://img.shields.io/badge/Arch-x64%20%7C%20ARM64-334155?style=for-the-badge)](TimeFence.sln)
[![Build Windows Installer](https://img.shields.io/github/actions/workflow/status/kuronekozero/TimeFence/build-windows-installer.yml?style=for-the-badge&label=CI%20Build)](https://github.com/kuronekozero/TimeFence/actions/workflows/build-windows-installer.yml)

[Features](#features) • [Screenshots](#screenshots) • [Installation](#download--installation) • [Build from Source](#building-from-source) • [Architecture](#project-architecture) • [Privacy](#privacy--local-storage) • [License](#license)

</div>

---

## Overview

**TimeFence** helps you stay focused and take control of your screen time without cloud accounts, subscriptions, or background telemetry. Create daily or weekly app budgets, schedule distraction-free focus blocks, filter specific browser tabs and window titles by keyword, and review detailed usage breakdowns — all stored locally on your machine.

---

## Features

### Smart Limits & App Groups
- **Flexible Timer Modes** — Enforce limits **Every Day**, on selected **Days of the Week**, or on a **Specific Date**.
- **Shared App Groups** — Bundle multiple executables (e.g., all browsers or game launchers) under a single shared daily budget, with optional per-member keyword overrides.
- **Background & Foreground Tracking** — Track active foreground focus or monitor selected apps running in the background.
- **AFK Idle Detection & Daily Reset** — Automatically pauses usage timers when you step away from your keyboard and resets daily counters on your chosen schedule.

### Weekly Visual Scheduler
- **Calendar Time Blocks** — Plan one-off or recurring weekly rules directly on a visual timetable.
- **Two Enforcement Modes**:
  - **Full Block** — Completely restricts selected apps or groups during the scheduled window.
  - **Time Limit** — Grants a capped usage budget within that specific schedule window.
- **Per-App Keyword Overrides** — Apply targeted keyword filters inside individual schedule blocks.

### Keyword & Browser Website Filtering
- **Native Browser Inspection** — Inspects active browser address bars and open tabs natively via Windows UI Automation (no browser extensions required).
- **Granular Matching Options**:
  - **Full App vs. Keyword Only** — Close the entire application or close only the matching window/tab.
  - **Exclude Keywords** — Whitelist exceptions (e.g., block video sites while allowing specific educational channels or docs).
  - **Reverse (Allow-Only) Mode** — Block everything inside an app except windows/URLs matching your allowlist.
  - **Case-Sensitive Matching** — Optional exact-case filtering.

### Anti-Bypass & Security
- **Companion Watchdog (`TimeFence.Watchdog.exe`)** — Headless companion process that prevents forced termination bypasses when protection is enabled.
- **Password Lock** — Protect settings, timer edits, rule changes, and uninstallation behind a password stored with Windows DPAPI + AES-GCM encryption.
- **Configurable Reopen Delay** — Adds an intentional cooldown delay before protected apps or blocked windows can be reopened.
- **System Tray & Auto-Start** — Runs quietly in the Windows system tray and optionally launches with Windows.

### Analytics, Warnings & Portability
- **Statistics & Activity Logs** — View **Day**, **Week**, and **Month** breakdowns across categorized apps (`Work`, `Browser`, `Games`, `Social`, `Media`, `Other`), plus a live feed of rule triggers and monitoring events.
- **Warning Widget & Audio Alerts** — Shows customizable pre-limit countdown popups and plays notification sounds at your chosen minute thresholds.
- **Light & Dark Themes** — Native WinUI 3 styling with instant Light/Dark mode switching.
- **Portable Backups (v2)** — Export and import settings, timers, groups, keyword rules, schedules, and daily history selectively using **Replace** or **Merge** mode.

---

## Screenshots

> Add your screenshots to `docs/screenshots/` (for example `dashboard.png`, `statistics.png`, `scheduler.png`, `dark-mode.png`) and replace the placeholder blocks below with standard Markdown images (`![Dashboard](docs/screenshots/dashboard.png)`).

<table>
  <tr>
    <td align="center" width="50%">
      <strong>Dashboard & Active Limits</strong><br /><br />
      <em>Drop screenshot at <code>docs/screenshots/dashboard.png</code></em>
      <!-- <img src="docs/screenshots/dashboard.png" alt="TimeFence Dashboard" width="100%" /> -->
    </td>
    <td align="center" width="50%">
      <strong>Usage Statistics</strong><br /><br />
      <em>Drop screenshot at <code>docs/screenshots/statistics.png</code></em>
      <!-- <img src="docs/screenshots/statistics.png" alt="TimeFence Statistics" width="100%" /> -->
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <strong>Weekly Scheduler</strong><br /><br />
      <em>Drop screenshot at <code>docs/screenshots/scheduler.png</code></em>
      <!-- <img src="docs/screenshots/scheduler.png" alt="TimeFence Weekly Scheduler" width="100%" /> -->
    </td>
    <td align="center" width="50%">
      <strong>Settings & Dark Mode</strong><br /><br />
      <em>Drop screenshot at <code>docs/screenshots/settings-dark.png</code></em>
      <!-- <img src="docs/screenshots/settings-dark.png" alt="TimeFence Dark Mode Settings" width="100%" /> -->
    </td>
  </tr>
</table>

---

## Download & Installation

Pre-built binaries are published on the [GitHub Releases](https://github.com/kuronekozero/TimeFence/releases) page:

| Package | Description |
| :--- | :--- |
| **`TimeFence-Setup-<version>-win-x64.exe`** | Standard Windows installer wizard (Inno Setup 6). Includes Start Menu shortcuts and optional auto-start setup. |
| **`TimeFence-<version>-win-x64-portable.zip`** | Self-contained portable archive — extract anywhere and run `TimeFence.exe` with no installation required. |

### System Requirements
- **OS:** Windows 10 (version 1809 / build 17763 or later) or Windows 11
- **Architecture:** `x64` or `ARM64`
- **Runtime:** Self-contained (no separate .NET Desktop Runtime install required for release builds)

---

## Building from Source

For full build notes, see [WINUI3_BUILD_README.md](WINUI3_BUILD_README.md).

### Prerequisites (Windows 10 / 11)
1. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
2. [Visual Studio 2022](https://visualstudio.microsoft.com/) (17.10+) with:
   - **.NET desktop development** workload
   - **Windows application development** workload
3. *(Optional)* [Inno Setup 6](https://jrsoftware.org/isdl.php) (`winget install JRSoftware.InnoSetup`) if you want to generate `Setup.exe`.

### Quick Build & Package (PowerShell)

```powershell
git clone https://github.com/kuronekozero/TimeFence.git
cd TimeFence

# Run unit tests, publish self-contained TimeFence + Watchdog,
# and generate both the Setup.exe installer and portable ZIP in dist/
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

### Manual CLI Commands

```powershell
dotnet restore TimeFence.sln
dotnet test TimeFence.Core.Tests\TimeFence.Core.Tests.csproj -c Release
dotnet build TimeFence.sln -c Release -p:Platform=x64
```

---

## Project Architecture

```text
TimeFence/
├── TimeFence.sln                      # Visual Studio 2022 solution
├── TimeFence.Core/                    # Domain models, rule engine, scheduler, crypto, backups & localization
├── TimeFence.WinUI/                   # Native WinUI 3 desktop UI, system tray & Win32 monitoring services
├── TimeFence.Watchdog/                # Headless anti-bypass companion watchdog process
├── TimeFence.Core.Tests/              # xUnit automated test suite
├── installer/                         # Inno Setup 6 script (TimeFence.iss) & PowerShell build pipeline
├── languages/                         # Localization JSON files (8 languages)
├── logo/                              # Application icons & brand assets
├── sounds/                            # Notification audio alerts
└── .github/workflows/                 # CI/CD workflow for automated Windows installer builds
```

| Project | Role |
| :--- | :--- |
| **`TimeFence.Core`** | Platform-neutral business logic: `RuleEngineService`, `KeywordMatcherService`, `ScheduleEvaluatorService`, `DelayManagerService`, `NotificationTrackerService`, `ConfigBackupService`, `CryptoSettingsService`, `UsageStatisticsService`, `LocalizationService`, and `BugReportService`. |
| **`TimeFence.WinUI`** | Native Windows App SDK (WinUI 3) frontend, MVVM ViewModels, Win32 foreground/process monitoring, UI Automation browser inspector, global AFK input hook, tray icon integration, and custom warning overlays. |
| **`TimeFence.Watchdog`** | Lightweight standalone watchdog (`TimeFence.Watchdog.exe`) synchronized via `EventWaitHandle` to protect active enforcement sessions. |
| **`TimeFence.Core.Tests`** | xUnit unit tests covering rule evaluation, keyword matching, schedules, encryption, backups, statistics, diagnostics, and bug reporting. |

---

## Supported Languages

TimeFence includes built-in localization out of the box (selectable in **Settings**):

| Code | Language | Code | Language |
| :---: | :--- | :---: | :--- |
| `en` | English | `ge` | Deutsch (German) |
| `ru` | Русский (Russian) | `pt` | Português (Portuguese) |
| `es` | Español (Spanish) | `jp` | 日本語 (Japanese) |
| `fr` | Français (French) | `ch` | 中文 (Chinese) |

---

## Privacy & Local Storage

TimeFence runs **100% locally** on your PC:
- **Zero telemetry**, zero analytics, and zero cloud uploads.
- All configuration, encrypted password data (`DPAPI` + `AES-GCM`), schedules, usage history, and diagnostic logs stay on your device under `%LOCALAPPDATA%\TimeFence` and survive application updates.

---

## Bug Reports & Contributing

Found a bug or have a feature idea?

1. Use the built-in **Report a bug** button inside **Settings** or **About** to bundle diagnostic logs cleanly into a `.zip` archive (no personal cloud upload happens automatically).
2. Open an issue on [GitHub Issues](https://github.com/kuronekozero/TimeFence/issues) with steps to reproduce and your diagnostic bundle attached.

Pull requests are always welcome! Before submitting a PR, please run the test suite (`dotnet test TimeFence.Core.Tests\TimeFence.Core.Tests.csproj`) to ensure all core rules and services pass.

---

## License

TimeFence is free, open-source software distributed under the **MIT License**. See [LICENSE](LICENSE) for the full license text.
