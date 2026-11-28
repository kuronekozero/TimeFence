using System.Text;

namespace ActivityBlocker.Core.Services;

public static class AppDiagnosticLogService
{
    private static readonly object FileLock = new();
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static DateOnly? _lastPruneDate;

    public static string LogDirectory { get; } = ResolveDefaultLogDirectory();

    private static string ResolveDefaultLogDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var baseDir = string.IsNullOrWhiteSpace(localAppData)
            ? Path.Combine(AppContext.BaseDirectory, "ActivityBlockerData")
            : Path.Combine(localAppData, "ActivityBlocker");
        return Path.Combine(baseDir, "logs");
    }

    public static string EnsureLogDirectoryExists(string? customDirectory = null)
    {
        var dir = string.IsNullOrWhiteSpace(customDirectory) ? LogDirectory : customDirectory;
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetDailyLogPath(string? customDirectory = null, DateTime? localNow = null)
    {
        var dir = string.IsNullOrWhiteSpace(customDirectory) ? LogDirectory : customDirectory;
        var stamp = (localNow ?? DateTime.Now).ToString("yyyy-MM-dd");
        return Path.Combine(dir, $"timefence-{stamp}.log");
    }

    public static string GetLatestCrashPath(string? customDirectory = null)
    {
        var dir = string.IsNullOrWhiteSpace(customDirectory) ? LogDirectory : customDirectory;
        return Path.Combine(dir, "crash-latest.log");
    }

    public static void LogInfo(string source, string message, string? customDirectory = null) =>
        WriteEntry("INFO", source, message, ex: null, isCrash: false, customDirectory);

    public static void LogWarning(string source, string message, Exception? ex = null, string? customDirectory = null) =>
        WriteEntry("WARN", source, message, ex, isCrash: false, customDirectory);

    public static void LogError(string source, string message, Exception? ex = null, string? customDirectory = null) =>
        WriteEntry("ERROR", source, message, ex, isCrash: false, customDirectory);

    public static void LogCrash(string source, Exception? ex, string? contextMessage = null, string? customDirectory = null) =>
        WriteEntry("CRASH", source, contextMessage ?? "Unhandled exception", ex, isCrash: true, customDirectory);

    public static void LogCrashObject(string source, object? exceptionObject, bool isTerminating, string? customDirectory = null)
    {
        if (exceptionObject is Exception ex)
        {
            LogCrash(source, ex, $"IsTerminating={isTerminating}", customDirectory);
            return;
        }

        var detail = exceptionObject?.ToString() ?? "<null exception object>";
        WriteEntry("CRASH", source, $"IsTerminating={isTerminating} | {detail}", ex: null, isCrash: true, customDirectory);
    }

    public static void PruneOldLogs(int keepDays = 14, string? customDirectory = null)
    {
        try
        {
            var dir = string.IsNullOrWhiteSpace(customDirectory) ? LogDirectory : customDirectory;
            if (!Directory.Exists(dir)) return;

            var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, keepDays));
            foreach (var file in Directory.EnumerateFiles(dir, "timefence-*.log"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoff)
                    {
                        File.Delete(file);
                    }
                }
                catch
                {
                    // Ignore locked or inaccessible old logs
                }
            }
        }
        catch
        {
            // Never let diagnostics throw
        }
    }

    private static void WriteEntry(
        string level,
        string source,
        string message,
        Exception? ex,
        bool isCrash,
        string? customDirectory)
    {
        try
        {
            var dir = string.IsNullOrWhiteSpace(customDirectory) ? LogDirectory : customDirectory;
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var sb = new StringBuilder();
            sb.Append('[')
              .Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
              .Append("] [")
              .Append(level)
              .Append("] [T")
              .Append(Environment.CurrentManagedThreadId)
              .Append("] [")
              .Append(source)
              .Append("] ")
              .AppendLine(message);

            if (isCrash)
            {
                sb.AppendLine($"  Process: PID={Environment.ProcessId} | OS={Environment.OSVersion} | 64Bit={Environment.Is64BitProcess} | AppDir={AppContext.BaseDirectory}");
            }

            if (ex is not null)
            {
                sb.AppendLine(FormatExceptionHierarchy(ex));
            }

            var payload = sb.ToString();
            lock (FileLock)
            {
                Directory.CreateDirectory(dir);
                if (string.IsNullOrWhiteSpace(customDirectory) && _lastPruneDate != today)
                {
                    _lastPruneDate = today;
                    PruneOldLogs(14, dir);
                }

                var dailyPath = GetDailyLogPath(dir, now);
                AppendSharedUtf8(dailyPath, payload);

                if (isCrash)
                {
                    WriteSharedUtf8(GetLatestCrashPath(dir), payload);
                }
            }
        }
        catch
        {
            // Logging must never crash the application
        }
    }

    private static void AppendSharedUtf8(string filePath, string content)
    {
        using var stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        using var writer = new StreamWriter(stream, Utf8NoBom);
        writer.Write(content);
    }

    private static void WriteSharedUtf8(string filePath, string content)
    {
        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        using var writer = new StreamWriter(stream, Utf8NoBom);
        writer.Write(content);
    }

    private static string FormatExceptionHierarchy(Exception root)
    {
        var sb = new StringBuilder();
        FormatSingleException(sb, root, "  Exception: ", 0);
        return sb.ToString();
    }

    private static void FormatSingleException(StringBuilder sb, Exception current, string label, int depth)
    {
        if (depth >= 12) return;

        sb.Append(label)
          .Append(current.GetType().FullName)
          .Append(" (HResult=0x")
          .Append(current.HResult.ToString("X8"))
          .Append("): ")
          .AppendLine(current.Message);

        if (!string.IsNullOrWhiteSpace(current.StackTrace))
        {
            sb.AppendLine(current.StackTrace);
        }

        if (current is AggregateException agg && agg.InnerExceptions.Count > 0)
        {
            for (var i = 0; i < agg.InnerExceptions.Count && i < 8; i++)
            {
                FormatSingleException(sb, agg.InnerExceptions[i], $"  AggregateInner[{depth}.{i}]: ", depth + 1);
            }
            return;
        }

        if (current.InnerException is not null)
        {
            FormatSingleException(sb, current.InnerException, $"  Inner[{depth + 1}]: ", depth + 1);
        }
    }
}
