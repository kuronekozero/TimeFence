# TimeFence (ActivityBlocker) — Steamworks Distribution Guide

This folder contains the SteamPipe packaging configuration and release checklist for distributing **TimeFence** as a Windows Software application on Steam, while keeping standalone Inno Setup and Portable ZIP builds working from the same codebase.

## Architectural Guarantees Implemented in Code
1. **Standard Privileges (`asInvoker`)**: `ActivityBlocker.WinUI/app.manifest` declares `<requestedExecutionLevel level="asInvoker" uiAccess="false" />` so launching from Steam never triggers UAC elevation prompts.
2. **Update-Safe User Data (`%LocalAppData%\ActivityBlocker`)**: All settings (`config.dat`), active limits, groups, schedules, and historical statistics (`app_state.json`) live inside `%LocalAppData%\ActivityBlocker`, never inside the Steam install directory (`steamapps\common\TimeFence`). Steam depot updates and uninstall/reinstall operations never wipe user history or rules.
3. **Optional Safe Steamworks Bridge (`SteamworksService`)**:
   - Only activates when launched under Steam (`SteamAppId` / `SteamGameId` environment variables or `--steam` CLI flag) and skipped automatically in `--uninstall-auth` mode.
   - Dynamically loads `steam_api64.dll` if present alongside `ActivityBlocker.WinUI.exe` (`NativeLibrary.TryLoad`) so standalone builds carry zero runtime dependency on Valve binaries.
   - Deliberately omits `SteamAPI_RestartAppIfNecessary` so Windows auto-start (`--start-in-tray`), system tray restoration, and Watchdog restarts run reliably without restart loops.
4. **Watchdog & Tray Preservation**: `ActivityBlocker.Watchdog` launches `ActivityBlocker.WinUI.exe` cleanly at standard user integrity using `UseShellExecute = false` so Steam environment context and tray/background monitoring survive restarts.
5. **Steam Core Protection**: Reverse Mode never terminates `steam.exe`, `steamwebhelper.exe`, or `steamservice.exe` so the Steam client remains stable while Reverse limits or Reverse schedules are active.

## Building Steam Staging Output on Windows
Run from the repository root in PowerShell:
```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -Configuration Release -Runtime win-x64 -Version 2.0.0 -TargetMode Steam
```
This outputs the ready-to-upload depot folder at `dist\steam-staging\` (with self-contained .NET 8 + Windows App SDK runtime, `ActivityBlocker.Watchdog.exe`, `languages\`, `logo\`, `sounds\`, and stripped of `*.pdb` and `steam_appid.txt`).

If you want to distribute with Steamworks SDK DRM/API active:
1. Download the official Steamworks SDK from partner.steamgames.com.
2. Copy `redistributable_bin/win64/steam_api64.dll` into `dist\steam-staging\`.
3. Update `steam\app_build_template.vdf` and `steam\depot_build_win64.vdf` with your real Steam AppID and DepotID.
4. Run `steamcmd +login <user> +run_app_build steam\app_build_template.vdf +quit`.

## Steamworks Partner Site Checklist
- **Application Type**: Software / Utilities
- **Launch Option**: Executable `ActivityBlocker.WinUI.exe`, Arguments optional (`--steam`), Operating System `Windows 64-bit`.
- **Installation / Redistributables**: Self-contained publish is already bundled; enable **VC++ 2015–2022 Redistributable (x64)** in Steamworks Installation settings only as an extra safety net if desired.
- **File Exclusion**: Never upload `steam_appid.txt` or `*.pdb` files (already excluded in `depot_build_win64.vdf` and stripped by `build-installer.ps1`).
