using System.Runtime.InteropServices;

namespace ActivityBlocker.WinUI.Services;

/// <summary>
/// Optional lightweight Steamworks SDK bridge for Steam Software distribution.
/// Uses dynamic native loading of <c>steam_api64.dll</c> only when launched under Steam
/// so standalone Inno Setup / Portable builds run identically with zero Steam dependency.
/// </summary>
public sealed class SteamworksService : IDisposable
{
    private nint _steamLibHandle;
    private SteamApiInitDelegate? _steamInit;
    private SteamApiShutdownDelegate? _steamShutdown;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool SteamApiInitDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SteamApiShutdownDelegate();

    public bool IsSteamEnvironmentDetected { get; private set; }
    public bool IsSteamInitialized { get; private set; }

    public void InitializeIfLaunchedFromSteam(string[]? commandLineArgs = null)
    {
        var hasSteamEnv = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SteamAppId")) ||
                          !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SteamGameId"));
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
                return;
            }

            if (NativeLibrary.TryGetExport(_steamLibHandle, "SteamAPI_Init", out var initPtr))
            {
                _steamInit = Marshal.GetDelegateForFunctionPointer<SteamApiInitDelegate>(initPtr);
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
            }
        }
        catch
        {
            IsSteamInitialized = false;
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
    }

    public void Dispose() => Shutdown();
}
