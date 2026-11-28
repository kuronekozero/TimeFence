using System.Diagnostics;
using ActivityBlocker.Core.Services;

namespace ActivityBlocker.WinUI.Services;

public enum WatchdogState
{
    Inactive,
    Active,
    Warning,
    Error
}

public sealed class WatchdogClientService : IDisposable
{
    private const string CleanExitEventNamePrefix = "Local\\ActivityBlocker_CleanExit_";
    private Process? _watchdogProcess;
    private EventWaitHandle? _cleanExitEvent;

    public WatchdogState CurrentState { get; private set; } = WatchdogState.Inactive;
    public event EventHandler<WatchdogState>? StateChanged;

    public bool Start()
    {
        if (IsRunning)
        {
            SetState(WatchdogState.Active);
            return true;
        }

        try
        {
            var watchdogExe = Path.Combine(AppContext.BaseDirectory, "ActivityBlocker.Watchdog.exe");
            var mainExe = Environment.ProcessPath
                ?? Path.Combine(AppContext.BaseDirectory, "ActivityBlocker.WinUI.exe");

            if (!File.Exists(watchdogExe))
            {
                AppDiagnosticLogService.LogWarning("WatchdogClient", $"Watchdog executable not found at '{watchdogExe}'");
                SetState(WatchdogState.Warning);
                return false;
            }

            var currentPid = Environment.ProcessId;
            _cleanExitEvent?.Dispose();
            _cleanExitEvent = new EventWaitHandle(
                initialState: false,
                EventResetMode.ManualReset,
                CleanExitEventNamePrefix + currentPid);

            var startInfo = new ProcessStartInfo
            {
                FileName = watchdogExe,
                Arguments = $"--parent-pid {currentPid} --target \"{mainExe}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = AppContext.BaseDirectory
            };

            _watchdogProcess = Process.Start(startInfo);
            if (_watchdogProcess is null)
            {
                AppDiagnosticLogService.LogError("WatchdogClient", "Process.Start returned null when launching watchdog");
                SetState(WatchdogState.Error);
                return false;
            }

            _watchdogProcess.EnableRaisingEvents = true;
            _watchdogProcess.Exited += (_, _) =>
            {
                if (CurrentState == WatchdogState.Active)
                {
                    SetState(WatchdogState.Inactive);
                }
            };

            SetState(WatchdogState.Active);
            return true;
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("WatchdogClient", "Failed to start watchdog process", ex);
            SetState(WatchdogState.Error);
            return false;
        }
    }

    public bool StopCleanly()
    {
        try
        {
            _cleanExitEvent?.Set();
            if (_watchdogProcess is not null && !_watchdogProcess.HasExited)
            {
                if (!_watchdogProcess.WaitForExit(1500))
                {
                    _watchdogProcess.Kill(entireProcessTree: true);
                }
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("WatchdogClient", "Failed stopping watchdog cleanly", ex);
            SetState(WatchdogState.Warning);
            return false;
        }
        finally
        {
            _watchdogProcess?.Dispose();
            _watchdogProcess = null;
        }

        SetState(WatchdogState.Inactive);
        return true;
    }

    public bool IsRunning => _watchdogProcess is not null && !_watchdogProcess.HasExited;

    private void SetState(WatchdogState state)
    {
        CurrentState = state;
        StateChanged?.Invoke(this, state);
    }

    public void Dispose()
    {
        StopCleanly();
        _cleanExitEvent?.Dispose();
        _cleanExitEvent = null;
    }
}
