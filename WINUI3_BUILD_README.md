# ActivityBlocker — C# (.NET 8) + WinUI 3 Desktop Solution

This workspace includes the native **C# (.NET 8) + WinUI 3 (Windows App SDK)** rewrite and complete visual redesign of **ActivityBlocker**, modeled directly after `activityblocker_windows_redesign.svg`, along with a **standard Windows Setup Installer** (`Inno Setup 6`).

## Solution Structure

- `ActivityBlocker.sln` — Visual Studio 2022 solution linking all projects (`Core`, `WinUI`, `Watchdog`, `Core.Tests`).
- `ActivityBlocker.Core/` — Platform-neutral domain models, keyword/background matcher, weekly recurring schedule evaluator, reopen delay manager, notification tracker, `AesGcm` + Windows DPAPI encrypted settings, localization loader (`languages/*.json`), and legacy Python JSON migration (`usage_data.json`, `schedules.json`, `keyword_configs.json`, `background_configs.json`).
- `ActivityBlocker.Core.Tests/` — xUnit test suite covering domain rules, encryption/passwords, schedule evaluation, notification thresholds, and daily reset state persistence.
- `ActivityBlocker.WinUI/` — Native Windows 10/11 WinUI 3 UI layer (`ThemeResources.xaml`), custom controls (`TimeBudgetInput`, `WeeklyScheduleGrid`), all 5 primary views (`DashboardPage`, `SchedulerPage`, `ActivitiesPage`, `SettingsPage`, `AboutPage`), custom dialogs (`KeywordRulesDialog`, `ScheduleEditorDialog`, `UnlockPromptDialog`, `UnsavedChangesDialog`), DPI-scaled borderless warning toast (`TimeLimitWarningWindow`), and Win32 services (`ProcessMonitorService`, `GlobalInputHookService`, `TrayIconService` via `H.NotifyIcon.WinUI`, `StartupRegistryService`, `WatchdogClientService`, `MonitoringCoordinatorService`).
- `ActivityBlocker.Watchdog/` — Headless companion anti-bypass executable (`ActivityBlocker.Watchdog.exe`) monitoring parent PID with clean-exit named `EventWaitHandle` synchronization.
- `installer/` — Inno Setup 6 wizard (`ActivityBlocker.iss`) and automated PowerShell packaging script (`build-installer.ps1`).
- `.github/workflows/build-windows-installer.yml` — Automated Windows runner CI that compiles, runs tests, builds `ActivityBlocker-Setup-2.0.0-win-x64.exe`, and publishes downloadable artifacts.

## Requirements to Build on Windows 10/11

1. Windows 10 (1809+) or Windows 11.
2. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or Visual Studio 2022 17.10+ with **.NET desktop development** and **Windows application development** workloads).
3. [Inno Setup 6](https://jrsoftware.org/isdl.php) (`winget install JRSoftware.InnoSetup`) to produce the standard `Setup.exe` wizard (optional: portable `.zip` is still generated without Inno Setup).

## Build App & Windows Installer (Windows PowerShell)

```powershell
# Run tests, publish self-contained WinUI + Watchdog, and create dist\ActivityBlocker-Setup-2.0.0-win-x64.exe
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Or build/run manually:

```powershell
dotnet restore ActivityBlocker.sln
dotnet test ActivityBlocker.Core.Tests\ActivityBlocker.Core.Tests.csproj -c Release
dotnet build ActivityBlocker.sln -c Release -p:Platform=x64
```
