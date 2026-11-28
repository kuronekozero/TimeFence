using System.Diagnostics;

namespace ActivityBlocker.Watchdog;

internal static class Program
{
    private const string CleanExitEventNamePrefix = "Local\\ActivityBlocker_CleanExit_";

    private static int Main(string[] args)
    {
        if (!TryParseArgs(args, out var parentPid, out var targetExePath))
        {
            return 1;
        }

        if (!File.Exists(targetExePath))
        {
            return 2;
        }

        using var cleanExitEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.ManualReset,
            CleanExitEventNamePrefix + parentPid);

        while (true)
        {
            if (cleanExitEvent.WaitOne(0))
            {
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

            if (parentProcess is not null)
            {
                using (parentProcess)
                {
                    while (!parentProcess.WaitForExit(500))
                    {
                        if (cleanExitEvent.WaitOne(0))
                        {
                            return 0;
                        }
                    }
                }
            }

            // Re-check clean-exit flag after process exit
            if (cleanExitEvent.WaitOne(250))
            {
                return 0;
            }

            // Parent terminated unexpectedly — restart TimeFence at standard user integrity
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
                    Thread.Sleep(2000);
                    continue;
                }

                // Exit this watchdog instance because the restarted main app spawns its own watchdog with its new PID
                restarted.Dispose();
                return 0;
            }
            catch
            {
                Thread.Sleep(2000);
            }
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
            var sibling = Path.Combine(AppContext.BaseDirectory, "ActivityBlocker.WinUI.exe");
            if (File.Exists(sibling))
            {
                targetExePath = sibling;
            }
        }

        return parentPid > 0 && !string.IsNullOrWhiteSpace(targetExePath);
    }
}
