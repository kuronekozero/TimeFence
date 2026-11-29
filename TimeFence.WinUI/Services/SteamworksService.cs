using System.Runtime.InteropServices;
using TimeFence.Core.Services;

namespace TimeFence.WinUI.Services;

/// <summary>
/// Optional lightweight Steamworks SDK bridge for Steam Software distribution.
/// Uses dynamic native loading of <c>steam_api64.dll</c> only when launched under Steam
/// so standalone Inno Setup / Portable builds run identically with zero Steam dependency.
/// </summary>
public sealed class SteamworksService : IDisposable
{
    private nint _steamLibHandle;
    private SteamApiInitDelegate? _steamInit;
    private SteamApiRunCallbacksDelegate? _steamRunCallbacks;
    private SteamApiShutdownDelegate? _steamShutdown;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool SteamApiInitDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SteamApiRunCallbacksDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SteamApiShutdownDelegate();

    public bool IsSteamEnvironmentDetected { get; private set; }
    public bool IsSteamInitialized { get; private set; }

    public void InitializeIfLaunchedFromSteam(string[]? commandLineArgs = null)
    {
        var steamAppId = Environment.GetEnvironmentVariable("SteamAppId");
        var steamGameId = Environment.GetEnvironmentVariable("SteamGameId");
        var hasSteamEnv = !string.IsNullOrWhiteSpace(steamAppId) ||
                          !string.IsNullOrWhiteSpace(steamGameId);
        var hasSteamArg = commandLineArgs?.Any(a =>
            string.Equals(a, "--steam", StringComparison.OrdinalIgnoreCase)) == true;

        IsSteamEnvironmentDetected = hasSteamEnv || hasSteamArg;
        if (!IsSteamEnvironmentDetected)
        {
            return;
        }

        try
        {
            var sdkPath = Path.Combine(AppContext.BaseDirectory, "steam_api64.dll");
            var loaded = File.Exists(sdkPath)
                ? NativeLibrary.TryLoad(sdkPath, out _steamLibHandle)
                : NativeLibrary.TryLoad("steam_api64.dll", out _steamLibHandle);

            if (!loaded || _steamLibHandle == nint.Zero)
            {
                AppDiagnosticLogService.LogInfo(
                    "Steam",
                    $"Steam launch detected (AppId={steamAppId ?? "none"}), steam_api64.dll not bundled; continuing without Steamworks runtime callbacks.");
                return;
            }

            if (NativeLibrary.TryGetExport(_steamLibHandle, "SteamAPI_Init", out var initPtr))
            {
                _steamInit = Marshal.GetDelegateForFunctionPointer<SteamApiInitDelegate>(initPtr);
            }
            if (NativeLibrary.TryGetExport(_steamLibHandle, "SteamAPI_RunCallbacks", out var callbacksPtr))
            {
                _steamRunCallbacks = Marshal.GetDelegateForFunctionPointer<SteamApiRunCallbacksDelegate>(callbacksPtr);
            }
            if (NativeLibrary.TryGetExport(_steamLibHandle, "SteamAPI_Shutdown", out var shutdownPtr))
            {
                _steamShutdown = Marshal.GetDelegateForFunctionPointer<SteamApiShutdownDelegate>(shutdownPtr);
            }

            // Never call SteamAPI_RestartAppIfNecessary so background tray startup (--start-in-tray)
            // and Watchdog relaunches remain deterministic and do not loop.
            if (_steamInit is not null)
            {
                IsSteamInitialized = _steamInit();
                AppDiagnosticLogService.LogInfo(
                    "Steam",
                    $"SteamAPI_Init returned {IsSteamInitialized} (AppId={steamAppId ?? "none"})");
            }
        }
        catch (Exception ex)
        {
            IsSteamInitialized = false;
            AppDiagnosticLogService.LogWarning("Steam", "Steamworks initialization threw an exception; continuing normally.", ex);
        }
    }

    public void RunCallbacks()
    {
        if (!IsSteamInitialized || _steamRunCallbacks is null)
        {
            return;
        }

        try
        {
            _steamRunCallbacks();
        }
        catch
        {
            // Never interrupt app UI/monitoring if Steam client closes or restarts mid-session
        }
    }

    public void Shutdown()
    {
        if (IsSteamInitialized)
        {
            try
            {
                _steamShutdown?.Invoke();
            }
            catch
            {
                // Ignore Steamworks shutdown errors during teardown
            }
            IsSteamInitialized = false;
        }

        if (_steamLibHandle != nint.Zero)
        {
            try
            {
                NativeLibrary.Free(_steamLibHandle);
            }
            catch
            {
                // Ignore handle cleanup failure
            }
            _steamLibHandle = nint.Zero;
        }

        _steamInit = null;
        _steamRunCallbacks = null;
        _steamShutdown = null;
    }

    public void Dispose() => Shutdown();
}
