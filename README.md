![TimeFence Logo](logo/logo_large.png)

# TimeFence — Monitor. Schedule. Control.

A native, privacy-first **Windows 10 & 11** application and website time-management suite built with **C# (.NET 8)** and **WinUI 3**.

[![License: MIT](https://img.shields.io/badge/License-MIT-2563EB.svg?style=for-the-badge)](LICENSE)
[![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge&logo=windows11&logoColor=white)](https://github.com/kuronekozero/TimeFence/releases)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![WinUI 3](https://img.shields.io/badge/UI-WinUI%203-0EA5E9?style=for-the-badge)](https://learn.microsoft.com/windows/apps/winui/winui3/)
[![Architecture](https://img.shields.io/badge/Arch-x64%20%7C%20ARM64-1E293B?style=for-the-badge)](TimeFence.sln)
[![Build Windows Installer](https://img.shields.io/github/actions/workflow/status/kuronekozero/TimeFence/build-windows-installer.yml?style=for-the-badge&label=CI%20Build)](https://github.com/kuronekozero/TimeFence/actions/workflows/build-windows-installer.yml)

[Why TimeFence](#why-timefence) • [Feature Tour](#feature-tour) • [Download](#download--installation) • [Build from Source](#building-from-source) • [Architecture](#architecture) • [Privacy](#privacy--security) • [License](#license)

---

![TimeFence Dashboard — Application Groups, Active Limits & Schedules](docs/screenshots/dashboard.png)

*TimeFence Dashboard in Dark Mode — unified application groups, per-member keyword filters, daily budgets, and live monitoring protection.*

---

## Why TimeFence?

Most screen-time tools either lock your data behind subscriptions and cloud accounts, rely on fragile browser extensions that are easy to disable, or lag behind as heavy web wrappers. **TimeFence** is engineered from the ground up as a fast, self-contained Windows desktop application that keeps everything on your device.

| Pillar | What TimeFence Delivers |
| :--- | :--- |
| **100% Local & Private** | Zero accounts, zero cloud sync, zero telemetry. All limits, schedules, and history stay in `%LOCALAPPDATA%\TimeFence` protected with Windows DPAPI and AES-GCM encryption. |
| **Extension-Free Web Control** | Uses native Windows UI Automation to inspect active browser address bars, open tabs, and window titles across Chrome, Edge, Firefox, Brave, Opera, Vivaldi, and Arc. |
| **Tamper-Resistant Watchdog** | Includes a lightweight headless companion process (`TimeFence.Watchdog.exe`), password-locked rules & uninstallation, and configurable reopen cooldown delays. |
| **Native WinUI 3 Performance** | Built with C# (.NET 8) and Windows App SDK for crisp Per-Monitor V2 DPI scaling, instant Light/Dark themes, and low-overhead background tray monitoring. |

---

## Feature Tour

### 1. Screen-Time & Website Analytics

Get clear visibility into how your day is spent across **Day**, **Week**, and **Month** views without guessing.

![TimeFence Statistics — Hourly Breakdown, Category Share & Website Analytics](docs/screenshots/statistics.png)

- **24-Hour Stacked Activity Chart** — Inspect hour-by-hour usage broken down across **Work & Dev**, **Browsers**, **Social**, **Media**, **Games**, and **Other**.
- **Top Apps & Browser Domains** — Automatically surfaces your most-used programs and captured browser websites (`youtube.com`, `github.com`, `notion.so`, etc.) with live tracking indicators.
- **One-Click Rule Creation** — Spot a distraction in the list and apply a limit straight from the **+ Set limit** button.

---

### 2. Visual Weekly Scheduler

Design distraction-free work blocks, evening gaming budgets, or late-night wind-down routines on an interactive weekly timetable.

![TimeFence Weekly Scheduler — Color-Coded Full Blocks & Timed Budgets](docs/screenshots/scheduler.png)

- **Full Block Windows** — Completely restrict selected apps or entire groups during scheduled focus hours.
- **Time Limit Windows** — Grant a capped usage allowance exclusively inside a specific time block (for example, *45 min* of browser video between `12:15 – 17:30`).
- **Recurring & One-Off Rules** — Repeat blocks across weekdays/weekends or drop single-date schedules onto any slot, with optional per-app keyword filters.

---

### 3. Anti-Bypass Protection, Alerts & Customization

Fine-tune enforcement strictness, warning behavior, and portability from a clean single-page control panel.

![TimeFence Settings — Watchdog, AFK Detection, Warnings & Portable Backups](docs/screenshots/settings.png)

- **Hardened Enforcement** — Enable **Watchdog protection**, **Password protection** (locks rule edits and uninstallation), **Blocking delay** cooldowns, and **Start with Windows** + system tray mode.
- **Smart Warnings & Idle Detection** — Trigger floating warning cards and audio alerts at custom minute thresholds (`15 min`, `5 min`, `1 min`), pause timers automatically via **AFK detection**, and configure **Daily reset** times.
- **Portable Backup & Transfer (v2)** — Export and import settings, timers, groups, keyword rules, schedules, and multi-month usage history selectively using **Replace** or **Merge** mode.

---

## Core Capabilities

### Smart Limits & App Groups
- **Flexible Timer Schedules** — Apply limits **Every day**, on **Specific days of the week**, or on **One specific day**.
- **Shared Application Groups** — Bundle related executables (e.g., all browsers or game launchers) under a single combined budget with optional per-member keyword filters.
- **Background Detection** — Optionally track apps even when they are not in the active foreground window.
- **Include Previous Usage** — Credit already-recorded screen time toward newly created timers immediately.

### Granular Keyword & Allow-Only Filtering
- **Full App vs. Keyword Only** — Terminate the entire application or close only the matching browser tab/window.
- **Exclude Keywords** — Block `youtube.com` while whitelisting `tutorial`, `lecture`, or `documentation`.
- **Reverse (Allow-Only) Mode** — Restrict an app exclusively to approved domains or window titles during focus sessions.
- **Case-Sensitive Matching** — Optional exact-case keyword matching.

### How Rule Evaluation Works Under the Hood
1. **Window & Browser Inspection** — `MonitoringCoordinatorService` polls active windows and uses `BrowserInspectorService` (UI Automation on a dedicated MTA thread) to inspect browser URLs, open tabs, and window titles natively.
2. **Rule Resolution** — `RuleEngineService` evaluates active daily/weekday/date timers, `ScheduleBlock` windows, group memberships, `ExcludeKeywords`, and `ReverseMatching` allowlists.
3. **Graceful Warnings & Enforcement** — `NotificationTrackerService` fires pre-limit countdown popups and sounds before `DelayManagerService` enforces targeted window/tab or full-process closure.
4. **Live Activity Feed** — Every warning, rule trigger, block action, and setting change is logged in the in-app **Activities** feed.

---

## Download & Installation

Grab the latest build from [**GitHub Releases**](https://github.com/kuronekozero/TimeFence/releases):

| Distribution | Filename Pattern | Best For |
| :--- | :--- | :--- |
| **Windows Installer** | `TimeFence-Setup-<version>-win-x64.exe` | Standard installation with Start Menu shortcuts, optional auto-start, and clean uninstaller. |
| **Portable Archive** | `TimeFence-<version>-win-x64-portable.zip` | Zero-install usage — extract to any folder or USB drive and launch `TimeFence.exe`. |

> [!NOTE]
> Release binaries are **self-contained** for **Windows 10 (1809 / build 17763+) & Windows 11** (`x64` / `ARM64`). You do **not** need to install the .NET Desktop Runtime separately.

---

## Building from Source

Full developer build details are documented in [WINUI3_BUILD_README.md](WINUI3_BUILD_README.md).

### Prerequisites (Windows 10 / 11)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) (17.10+) with **.NET desktop development** and **Windows application development** workloads
- *(Optional)* [Inno Setup 6](https://jrsoftware.org/isdl.php) (`winget install JRSoftware.InnoSetup`) to build `Setup.exe`

### Build & Package in One Command

```powershell
git clone https://github.com/kuronekozero/TimeFence.git
cd TimeFence

# Runs xUnit tests, publishes self-contained TimeFence + Watchdog,
# and outputs Setup.exe + portable ZIP into dist/
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

### Manual .NET CLI Build & Tests

```powershell
dotnet restore TimeFence.sln
dotnet test TimeFence.Core.Tests\TimeFence.Core.Tests.csproj -c Release
dotnet build TimeFence.sln -c Release -p:Platform=x64
```

---

## Architecture

```text
TimeFence/
├── TimeFence.sln                      # Visual Studio 2022 solution
├── TimeFence.Core/                    # Platform-neutral domain models, rule engine, crypto & backups
├── TimeFence.WinUI/                   # Native WinUI 3 UI, ViewModels, system tray & Win32 services
├── TimeFence.Watchdog/                # Headless anti-bypass companion process
├── TimeFence.Core.Tests/              # xUnit automated test suite
├── installer/                         # Inno Setup 6 wizard (TimeFence.iss) & PowerShell packager
├── languages/                         # Multi-language JSON localization packs (8 languages)
├── logo/ & sounds/                    # Application icons, brand assets & warning audio
├── docs/screenshots/                  # Application screenshots featured in README
└── .github/workflows/                 # GitHub Actions CI for automated Windows installer builds
```

| Project | Responsibilities |
| :--- | :--- |
| **`TimeFence.Core`** | `RuleEngineService`, `KeywordMatcherService`, `ScheduleEvaluatorService`, `DelayManagerService`, `NotificationTrackerService`, `ConfigBackupService`, `CryptoSettingsService`, `UsageStatisticsService`, `LocalizationService`, and `BugReportService`. |
| **`TimeFence.WinUI`** | Native WinUI 3 views (`Dashboard`, `Statistics`, `Scheduler`, `Activities`, `Settings`, `FAQ`, `About`), custom controls (`WeeklyScheduleGrid`, `TimeBudgetInput`), Win32 process/AFK hooks, UI Automation browser inspector, warning overlay window, and system tray host. |
| **`TimeFence.Watchdog`** | Standalone `TimeFence.Watchdog.exe` process synchronized via `EventWaitHandle` to enforce active protection sessions. |
| **`TimeFence.Core.Tests`** | xUnit coverage for rule evaluation, keyword/exclude matching, schedules, DPAPI/AES-GCM encryption, v2 backup round-trips, statistics aggregation, diagnostics, and bug reporting. |

---

## Supported Languages

Switch interface languages anytime in **Settings** — no restart required:

| Flag | Language | Code | Flag | Language | Code |
| :---: | :--- | :---: | :---: | :--- | :---: |
| 🇺🇸 | English | `en` | 🇩🇪 | Deutsch (German) | `ge` |
| 🇷🇺 | Русский (Russian) | `ru` | 🇵🇹 | Português (Portuguese) | `pt` |
| 🇪🇸 | Español (Spanish) | `es` | 🇯🇵 | 日本語 (Japanese) | `jp` |
| 🇫🇷 | Français (French) | `fr` | 🇨🇳 | 中文 (Chinese) | `ch` |

---

## Privacy & Security

- **Zero Telemetry** — TimeFence never phones home, collects analytics, or connects to external servers.
- **Encrypted Local Storage** — Settings and password credentials are protected with `AES-GCM` and Windows `DPAPI`, stored locally in `%LOCALAPPDATA%\TimeFence`.
- **Tamper-Resistant Design** — `TimeFence.Watchdog.exe` guards against forced process termination, and password-protected setups verify unlock credentials before uninstallation.
- **Safe Bug Reporting** — Clicking **Report a bug** in **Settings** or **About** packages recent diagnostic logs locally into a `.zip` file on your machine so you can review and attach it manually to an issue.

---

## Bug Reports & Contributing

Spotted a bug or want to propose a feature?

1. Reproduce the issue and click **Report a bug** in **Settings** or **About** to generate a local diagnostic `.zip` bundle.
2. Open an issue on [**GitHub Issues**](https://github.com/kuronekozero/TimeFence/issues) with reproduction steps and your log archive attached.

Contributions and pull requests are warmly welcome! Please run the test suite before opening a PR:

```powershell
dotnet test TimeFence.Core.Tests\TimeFence.Core.Tests.csproj
```

---

## License

TimeFence is free, open-source software distributed under the **MIT License**. See [LICENSE](LICENSE) for details.
