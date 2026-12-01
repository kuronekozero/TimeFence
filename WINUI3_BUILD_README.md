# TimeFence — C# (.NET 8) + WinUI 3 Desktop Solution

This workspace contains the open-source (MIT License) native **C# (.NET 8) + WinUI 3 (Windows App SDK)** desktop application **TimeFence**, together with its Windows setup wizard (`Inno Setup 6`).

## Solution Structure

- `TimeFence.sln` — Visual Studio 2022 solution linking all projects (`Core`, `WinUI`, `Watchdog`, `Core.Tests`).
- `TimeFence.Core/` — Platform-neutral domain models, app data path management (`AppDataPaths`), keyword/background matcher, weekly recurring schedule evaluator, reopen delay manager, notification tracker, `AesGcm` + Windows DPAPI encrypted settings, localization loader (`languages/*.json`), backup export/import, statistics aggregation, diagnostics logging, and bug report packager.
- `TimeFence.Core.Tests/` — xUnit test suite covering domain rules, encryption/passwords, schedule evaluation, notification thresholds, backup round-trips, statistics, diagnostics, and bug reporting.
- `TimeFence.WinUI/` — Native Windows 10/11 WinUI 3 UI layer compiling to `TimeFence.exe` (`ThemeResources.xaml`, custom controls, Dashboard/Statistics/Scheduler/Activities/Settings/About views, dialogs, warning toast, and Win32 monitoring/tray/hotkey/watchdog services).
- `TimeFence.Watchdog/` — Headless companion anti-bypass executable (`TimeFence.Watchdog.exe`) monitoring parent PID with clean-exit `EventWaitHandle` synchronization.
- `installer/` — Inno Setup 6 wizard (`TimeFence.iss`) and automated PowerShell packaging script (`build-installer.ps1`).
- `.github/workflows/build-windows-installer.yml` — Automated Windows runner CI that compiles, runs tests, builds `TimeFence-Setup-<version>-win-x64.exe`, and publishes installer artifacts.

## Requirements to Build on Windows 10/11

1. Windows 10 (1809+) or Windows 11.
2. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or Visual Studio 2022 17.10+ with **.NET desktop development** and **Windows application development** workloads).
3. [Inno Setup 6](https://jrsoftware.org/isdl.php) (`winget install JRSoftware.InnoSetup`) to produce the standard `Setup.exe` wizard (optional: portable `.zip` still generates without Inno Setup).

## Build App & Installer (Windows PowerShell)

```powershell
# Run tests, publish self-contained TimeFence + Watchdog, build Setup.exe and portable ZIP
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Or build/test manually:

```powershell
dotnet restore TimeFence.sln
dotnet test TimeFence.Core.Tests\TimeFence.Core.Tests.csproj -c Release
dotnet build TimeFence.sln -c Release -p:Platform=x64
```
