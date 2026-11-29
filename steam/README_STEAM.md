# TimeFence — Steamworks Distribution Guide

This folder contains the SteamPipe packaging configuration, pre-flight verifier, and release checklist for distributing **TimeFence** as a Windows Software application on Steam, while keeping standalone Inno Setup and Portable ZIP builds working from the same codebase.

## Architectural Guarantees Implemented in Code
1. **Standard Privileges (`asInvoker`)**: `TimeFence.WinUI/app.manifest` declares `<requestedExecutionLevel level="asInvoker" uiAccess="false" />` so launching from Steam never triggers UAC elevation prompts.
2. **Update-Safe User Data (`%LocalAppData%\TimeFence`)**: Encrypted settings (`settings.enc`, `settings.key`), active limits, groups, schedules, usage statistics (`state.json`), and diagnostic logs live inside `%LocalAppData%\TimeFence`, never inside the Steam install directory (`steamapps\common\TimeFence`). Steam depot updates and uninstall/reinstall operations never preserve bloat in the depot folder or wipe user history.
3. **Optional Safe Steamworks Bridge (`SteamworksService`)**:
   - Activates only when launched under Steam (`SteamAppId` / `SteamGameId` environment variables or `--steam` CLI flag) and skipped automatically in `--uninstall-auth` mode.
   - Dynamically loads `steam_api64.dll` if placed alongside `TimeFence.exe` (`NativeLibrary.TryLoad`), calls `SteamAPI_Init()`, pumps `SteamAPI_RunCallbacks()` on the UI thread, and shuts down cleanly via `SteamAPI_Shutdown()`. Standalone builds carry zero dependency on Valve binaries.
   - Deliberately omits `SteamAPI_RestartAppIfNecessary` so Windows auto-start (`--start-in-tray`), system tray restoration, and Watchdog restarts run reliably without restart loops.
4. **Windows Session & Steam Stop Lifecycle**:
   - `MainWindow` handles `WM_QUERYENDSESSION` and `WM_ENDSESSION` cleanly so "Run in background" never blocks Windows shutdown, restart, or sign-out and never creates false crash markers.
   - `TimeFence.Watchdog.exe` waits cleanly during Steam Stop / Job Object teardown and never relaunches when the parent process exits cleanly with exit code `0`.

## Building & Verifying Steam Staging Output on Windows
Run from the repository root in PowerShell:
```powershell
powershell -ExecutionPolicy Bypass -File steam\prepare_and_verify_steam.ps1 -Configuration Release -Version 1.0.0
```
This builds `dist\steam-staging\` with self-contained .NET 8 + Windows App SDK runtimes, `TimeFence.exe`, `TimeFence.Watchdog.exe`, `languages\`, `logo\`, and `sounds\`, strips debug symbols (`*.pdb`), logs, and `steam_appid*.txt`, and verifies every required file is present.

### Enabling Optional Steamworks SDK (`steam_api64.dll`)
1. Download the official Steamworks SDK from `partner.steamgames.com`.
2. Copy `redistributable_bin\win64\steam_api64.dll` into `steam\steam_api64.dll` (the build script copies it automatically into `dist\steam-staging\steam_api64.dll`).
3. Replace placeholder IDs in `steam\app_build_template.vdf` (`0000000`) and `steam\depot_build_win64.vdf` (`0000001`) with your real Steam AppID and DepotID.
4. Validate locally or upload via SteamPipe:
   ```powershell
   powershell -ExecutionPolicy Bypass -File steam\prepare_and_verify_steam.ps1 -Upload -SteamUser <your_build_account>
   ```

## Local Testing Before Uploading to Steam
1. Install or unpack `dist\steam-staging\` (or run `TimeFence-Setup-1.0.0-win-x64.exe`) on a clean Windows 10/11 PC (or Windows Sandbox) without Visual Studio or .NET SDK installed to confirm self-contained startup, monitoring, tray minimize/restore, password lock, and Watchdog recovery.
2. Add a temporary `steam_appid.txt` containing `480` (Spacewar) ONLY in your local test folder (never commit or stage it) alongside `steam_api64.dll` while Steam is running to verify `SteamworksService` initializes and logs `SteamAPI_Init returned True`.

## Steamworks Partner Site Checklist (`partner.steamgames.com`)
- **Application Type**: Software / Utilities
- **Launch Option**: Executable `TimeFence.exe`, Arguments optional (`--steam`), Operating System `Windows 64-bit`.
- **Installation / Redistributables**: Enable **Microsoft Visual C++ 2015–2022 Redistributable (x64)** under Installation -> Redistributables so clean Windows machines have all native VC++ CRT DLLs required by Windows App SDK.
- **Steam Overlay**: Turn **Disable Steam Overlay** ON in Steamworks App Admin -> Technical Tools (desktop utility apps should not inject the game overlay).
- **Steam DRM (`drm_wrap`)**: Keep **SteamStub DRM OFF** so Windows Startup (`--start-in-tray`) and Watchdog relaunches work even before Steam finishes launching.
- **File Exclusion**: Never upload `steam_appid.txt`, `*.pdb`, or log files (excluded automatically by `depot_build_win64.vdf` and `prepare_and_verify_steam.ps1`).
