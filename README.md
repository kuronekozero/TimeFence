<div align="center">

<img src="logo/logo_large.png" alt="TimeFence Logo" width="112" height="112" />

# TimeFence

### **Monitor. Schedule. Control.**

A native, privacy-first **Windows 10 & 11** application and website time-management suite built with **C# (.NET 8)** and **WinUI 3**.

[![License: MIT](https://img.shields.io/badge/License-MIT-2563EB.svg?style=for-the-badge)](LICENSE)
[![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge&logo=windows11&logoColor=white)](https://github.com/kuronekozero/TimeFence/releases)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![WinUI 3](https://img.shields.io/badge/UI-WinUI%203-0EA5E9?style=for-the-badge)](https://learn.microsoft.com/windows/apps/winui/winui3/)
[![Architecture](https://img.shields.io/badge/Arch-x64%20%7C%20ARM64-1E293B?style=for-the-badge)](TimeFence.sln)
[![Build Windows Installer](https://img.shields.io/github/actions/workflow/status/kuronekozero/TimeFence/build-windows-installer.yml?style=for-the-badge&label=CI%20Build)](https://github.com/kuronekozero/TimeFence/actions/workflows/build-windows-installer.yml)

<p>
  <a href="#why-timefence">Why TimeFence</a> •
  <a href="#feature-tour">Feature Tour</a> •
  <a href="#download--installation">Download</a> •
  <a href="#building-from-source">Build from Source</a> •
  <a href="#architecture">Architecture</a> •
  <a href="#privacy--security">Privacy</a> •
  <a href="#license">License</a>
</p>

<br />

<img src="screenshots/dashboard.png" alt="TimeFence Dashboard — Application Groups, Active Limits & Schedules" width="100%" />

<sub><i>TimeFence Dashboard in Dark Mode — unified app groups, per-member keyword filters, daily budgets, and live monitoring protection.</i></sub>

</div>

---

## Why TimeFence?

Most screen-time tools either lock your data behind subscriptions and cloud accounts, rely on fragile browser extensions that are easy to disable, or lag behind as heavy Electron wrappers. **TimeFence** is engineered from the ground up as a fast, self-contained Windows desktop application that keeps everything on your device.

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🔒 100% Local &amp; Private</h3>
      No accounts, no cloud sync, no background telemetry. Your usage history, limits, and schedules stay in <code>%LOCALAPPDATA%\TimeFence</code> protected by Windows DPAPI and AES-GCM encryption.
    </td>
    <td width="50%" valign="top">
      <h3>🌐 Extension-Free Web Control</h3>
      Uses native Windows UI Automation to inspect active browser address bars, open tab titles, and window titles directly — works across Chrome, Edge, Firefox, Brave, Opera, Vivaldi, and Arc.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🛡️ Tamper-Resistant Watchdog</h3>
      Includes a lightweight headless companion process (<code>TimeFence.Watchdog.exe</code>), password-locked configuration &amp; uninstall checks, and intentional reopen cooldown delays.
    </td>
    <td width="50%" valign="top">
      <h3>⚡ Native WinUI 3 Performance</h3>
      Built with C# (.NET 8) and the Windows App SDK for crisp Per-Monitor V2 DPI scaling, instant Light/Dark themes, and low-overhead background tray monitoring.
    </td>
  </tr>
</table>

---

## Feature Tour

### 1. Screen-Time & Website Analytics

Get clear visibility into how your day is spent across **Day**, **Week**, and **Month** views without guessing.

<div align="center">
  <img src="screenshots/statistics.png" alt="TimeFence Statistics — Hourly Breakdown, Category Share & Website Analytics" width="100%" />
</div>

- **24-Hour Stacked Activity Chart** — Inspect hour-by-hour usage broken down across **Work & Dev**, **Browsers**, **Social**, **Media**, **Games**, and **Other**.
- **Top Apps & Browser Domains** — Automatically surfaces your most-used programs and captured browser websites (`youtube.com`, `github.com`, `notion.so`, etc.) with live tracking indicators.
- **One-Click Rule Creation** — Spot a distraction in the list and apply a limit straight from the **+ Set limit** action button.

---

### 2. Visual Weekly Scheduler

Design distraction-free work blocks, evening gaming budgets, or late-night wind-down routines on an interactive weekly timetable.

<div align="center">
  <img src="screenshots/scheduler.png" alt="TimeFence Weekly Scheduler — Color-Coded Full Blocks & Timed Budgets" width="100%" />
</div>

- **Dual Rule Modes**:
  - **Full Block** — Completely blocks selected apps or entire groups during the scheduled window.
  - **Time Limit** — Grants a capped usage allowance exclusively inside that time block (e.g., *45 min* of browser video between `12:15 – 17:30`).
- **Recurring & One-Off Blocks** — Repeat rules across weekdays/weekends or drop single-date blocks onto any slot, with optional per-app keyword filters.

---

### 3. Anti-Bypass Protection, Alerts & Customization

Fine-tune enforcement strictness, warning behavior, and portability from a clean single-page control panel.

<div align="center">
  <img src="screenshots/settings.png" alt="TimeFence Settings — Watchdog, AFK Detection, Warnings & Portable Backups" width="100%" />
</div>

- **Hardened Enforcement** — Enable **Watchdog protection**, **Password protection** (locks rule changes and uninstallation), **Blocking delay** cooldowns, and **Start with Windows** + system tray mode.
- **Smart Warnings & Idle Detection** — Trigger floating warning cards and audio alerts at custom minute thresholds (`15 min`, `5 min`, `1 min`), pause timers automatically via **AFK detection**, and configure **Daily reset** times.
- **Portable Backup & Transfer (v2)** — Export and import settings, timers, groups, keyword rules, schedules, and multi-month usage history selectively using **Replace** or **Merge** mode.

---

## Core Capabilities at a Glance

<table>
  <tr>
    <td width="50%" valign="top">
      <strong>🎯 Smart Limits &amp; App Groups</strong>
      <ul>
        <li>Set limits for <strong>Every day</strong>, <strong>Specific days of the week</strong>, or a <strong>One specific day</strong>.</li>
        <li>Bundle related apps into shared <strong>Application Groups</strong> (e.g. all browsers or game launchers) with combined budgets.</li>
        <li>Optional <strong>Background detection</strong> to count apps running outside foreground focus.</li>
        <li><strong>Include previous usage</strong> option to credit already-recorded screen time when creating a new limit.</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <strong>🔍 Granular Keyword &amp; Allow-Only Rules</strong>
      <ul>
        <li><strong>Full App vs. Keyword Only</strong> — Terminate the entire app or close only the offending browser tab/window.</li>
        <li><strong>Exclude Keywords</strong> — Block <code>youtube.com</code> while whitelisting <code>tutorial</code> or <code>documentation</code>.</li>
        <li><strong>Reverse (Allow-Only) Mode</strong> — Restrict an app to only approved keywords/domains during focus sessions.</li>
        <li><strong>Per-Member Overrides</strong> — Assign distinct keyword filters to individual apps inside a shared group.</li>
      </ul>
    </td>
  </tr>
</table>

<details>
<summary><strong>Deep Dive: How Keyword, Browser &amp; Schedule Rules Work Together</strong></summary>

1. **Active Window &amp; Browser Inspection** — `MonitoringCoordinatorService` polls active windows and uses `BrowserInspectorService` (UI Automation on a dedicated MTA thread) to read live browser URLs, open tab titles, and window titles with zero browser extension overhead.
2. **Rule Evaluation** — `RuleEngineService` evaluates active daily/weekday/date timers, `ScheduleBlock` windows (Full Block or Time Limit), group memberships, `ExcludeKeywords`, and `ReverseMatching` allowlists.
3. **Graceful Warnings &amp; Enforcement** — `NotificationTrackerService` triggers pre-limit countdown popups and sounds before `DelayManagerService` and enforcement close either targeted windows/tabs or the full process.
4. **Live Activity Feed** — Every warning, rule trigger, block event, and configuration change is recorded in the in-app **Activities** feed for full transparency.

</details>

<details>
<summary><strong>Deep Dive: Local Data Storage &amp; Security Architecture</strong></summary>

- **Encrypted Settings** — User settings and password credentials are protected with `AES-GCM` and Windows `DPAPI` (`CryptoSettingsService`).
- **Tamper Resistance** — When enabled, `TimeFence.Watchdog.exe` monitors the main `TimeFence.exe` PID via a synchronized `EventWaitHandle` to guard against forced task termination.
- **Protected Uninstallation** — If password protection is active, the Inno Setup uninstaller invokes TimeFence's unlock verification dialog before allowing removal.
- **Persistent User Data** — All state and daily snapshots live under `%LOCALAPPDATA%\TimeFence` so your history survives application updates.

</details>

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
├── screenshots/                       # Application screenshots featured in README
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

| | Language | Code | | Language | Code |
| :---: | :--- | :---: | :---: | :--- | :---: |
| 🇺🇸 | English | `en` | 🇩🇪 | Deutsch (German) | `ge` |
| 🇷🇺 | Русский (Russian) | `ru` | 🇵🇹 | Português (Portuguese) | `pt` |
| 🇪🇸 | Español (Spanish) | `es` | 🇯🇵 | 日本語 (Japanese) | `jp` |
| 🇫🇷 | Français (French) | `fr` | 🇨🇳 | 中文 (Chinese) | `ch` |

---

## Privacy & Security

- **Zero Telemetry** — TimeFence never phones home, collects analytics, or connects to external servers.
- **Local-First Persistence** — All logs, usage snapshots, and encrypted settings reside strictly in `%LOCALAPPDATA%\TimeFence`.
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
