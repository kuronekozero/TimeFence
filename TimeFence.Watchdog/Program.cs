using System.Diagnostics;

namespace TimeFence.Watchdog;

internal static class Program
{
    private const string CleanExitEventNamePrefix = "Local\\TimeFence_CleanExit_";

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            LogWatchdog($"CRASH: {e.ExceptionObject}", isCrash: true);
        };

        if (!TryParseArgs(args, out var parentPid, out var targetExePath))
        {
            LogWatchdog("Exited with code 1: invalid arguments.");
            return 1;
        }

        if (!File.Exists(targetExePath))
        {
            LogWatchdog($"Exited with code 2: target missing at '{targetExePath}'.");
            return 2;
        }

        LogWatchdog($"Watchdog started for parent PID={parentPid}.");

        using var cleanExitEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.ManualReset,
            CleanExitEventNamePrefix + parentPid);

        while (true)
        {
            if (cleanExitEvent.WaitOne(0))
            {
                LogWatchdog("Clean exit event signaled; stopping watchdog.");
                return 0;
            }

            Process? parentProcess = null;
            try
            {
                parentProcess = Process.GetProcessById(parentPid);
            }
            catch (ArgumentException)
            {
                // Parent already exited
            }

            int? parentExitCode = null;
            if (parentProcess is not null)
            {
                using (parentProcess)
                {
                    while (!parentProcess.WaitForExit(500))
                    {
                        if (cleanExitEvent.WaitOne(0))
                        {
                            LogWatchdog("Clean exit event signaled while monitoring; stopping watchdog.");
                            return 0;
                        }
                    }

                    try
                    {
                        if (parentProcess.HasExited)
                        {
                            parentExitCode = parentProcess.ExitCode;
                        }
                    }
                    catch
                    {
                        // Ignore exit code query error
                    }
                }
            }

            // Allow brief grace window for clean-exit event or Steam Job Object teardown
            if (cleanExitEvent.WaitOne(600))
            {
                LogWatchdog("Clean exit confirmed after parent process exited.");
                return 0;
            }

            if (parentExitCode == 0)
            {
                LogWatchdog("Parent process exited cleanly with ExitCode=0; stopping watchdog without relaunch.");
                return 0;
            }

            // Parent terminated unexpectedly — restart TimeFence at standard user integrity
            var exitCodeDesc = parentExitCode.HasValue
                ? $" (ExitCode=0x{unchecked((uint)parentExitCode.Value):X8} / {parentExitCode.Value})"
                : string.Empty;
            LogWatchdog($"Parent PID={parentPid} exited unexpectedly{exitCodeDesc} without clean-exit signal; relaunching '{targetExePath}'.");
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = targetExePath,
                    Arguments = "--start-in-tray",
                    UseShellExecute = false,
                    CreateNoWindow = false,
                    WorkingDirectory = Path.GetDirectoryName(targetExePath) ?? AppContext.BaseDirectory
                };

                var restarted = Process.Start(startInfo);
                if (restarted is null)
                {
                    LogWatchdog("Process.Start returned null; retrying in 2s.");
                    Thread.Sleep(2000);
                    continue;
                }

                // Exit this watchdog instance because the restarted main app spawns its own watchdog with its new PID
                LogWatchdog($"Relaunched TimeFence successfully (new PID={restarted.Id}).");
                restarted.Dispose();
                return 0;
            }
            catch (Exception ex)
            {
                LogWatchdog($"Failed to relaunch TimeFence: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(2000);
            }
        }
    }

    private static void LogWatchdog(string message, bool isCrash = false)
    {
        try
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var baseDir = string.IsNullOrWhiteSpace(localAppData)
                ? Path.Combine(AppContext.BaseDirectory, "TimeFenceData")
                : Path.Combine(localAppData, "TimeFence");
            var dir = Path.Combine(baseDir, "logs");
            Directory.CreateDirectory(dir);

            var logPath = Path.Combine(dir, "watchdog.log");
            if (File.Exists(logPath) && new FileInfo(logPath).Length > 2 * 1024 * 1024)
            {
                var prevPath = Path.Combine(dir, "watchdog.prev.log");
                File.Move(logPath, prevPath, overwrite: true);
            }

            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [PID:{Environment.ProcessId}] {message}{Environment.NewLine}";
            using (var stream = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
            using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false)))
            {
                writer.Write(line);
            }

            if (isCrash)
            {
                var crashPath = Path.Combine(dir, "crash-latest.log");
                using var crashStream = new FileStream(crashPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                using var crashWriter = new StreamWriter(crashStream, new System.Text.UTF8Encoding(false));
                crashWriter.Write(line);
            }
        }
        catch
        {
            // Never fail watchdog loop due to logging IO
        }
    }

    private static bool TryParseArgs(string[] args, out int parentPid, out string targetExePath)
    {
        parentPid = 0;
        targetExePath = string.Empty;

        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--parent-pid", StringComparison.OrdinalIgnoreCase))
            {
                int.TryParse(args[i + 1], out parentPid);
            }
            else if (string.Equals(args[i], "--target", StringComparison.OrdinalIgnoreCase))
            {
                targetExePath = args[i + 1];
            }
        }

        if (string.IsNullOrWhiteSpace(targetExePath))
        {
            var sibling = Path.Combine(AppContext.BaseDirectory, "TimeFence.exe");
            if (File.Exists(sibling))
            {
                targetExePath = sibling;
            }
        }

        return parentPid > 0 && !string.IsNullOrWhiteSpace(targetExePath);
    }
}
