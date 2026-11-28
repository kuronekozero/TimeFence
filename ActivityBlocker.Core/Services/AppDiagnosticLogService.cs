using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;

namespace ActivityBlocker.Core.Services;

public static class AppDiagnosticLogService
{
    private const int MaxBreadcrumbs = 40;
    private const int MaxFirstChanceEntries = 20;

    private static readonly object FileLock = new();
    private static readonly object RingLock = new();
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly Queue<string> Breadcrumbs = new(MaxBreadcrumbs);
    private static readonly Queue<string> FirstChanceEntries = new(MaxFirstChanceEntries);

    private static DateOnly? _lastPruneDate;
    private static string _lastBreadcrumb = "Initialized";
    private static string? _activeCustomDirectory;
    private static int _handlersInstalled;
    private static int _nativeCrashLogged;
    private static int _cleanExitMarked;
    private static string? _lastFirstChanceSignature;
    private static DateTime _lastFirstChanceUtc = DateTime.MinValue;

    // Keep static delegate references alive for the process lifetime so GC never collects native callbacks
    private static VectoredExceptionHandlerDelegate? _vehDelegate;
    private static UnhandledExceptionFilterDelegate? _uefDelegate;

    private delegate int VectoredExceptionHandlerDelegate(nint exceptionInfo);
    private delegate int UnhandledExceptionFilterDelegate(nint exceptionInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct ExceptionPointers
    {
        public nint ExceptionRecord;
        public nint ContextRecord;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExceptionRecordHeader
    {
        public uint ExceptionCode;
        public uint ExceptionFlags;
        public nint ExceptionRecord;
        public nint ExceptionAddress;
        public uint NumberParameters;
    }

    private sealed class SessionMarkerPayload
    {
        public int Pid { get; set; }
        public DateTime StartedUtc { get; set; }
        public bool StartInTray { get; set; }
        public string LastBreadcrumb { get; set; } = string.Empty;
        public DateTime UpdatedUtc { get; set; }
    }

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint AddVectoredExceptionHandler(uint first, VectoredExceptionHandlerDelegate handler);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint SetUnhandledExceptionFilter(UnhandledExceptionFilterDelegate handler);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetModuleHandleExW(uint dwFlags, nint lpModuleName, out nint phModule);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetModuleFileNameW(nint hModule, [Out] char[] lpFilename, int nSize);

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

    public static string GetSessionMarkerPath(int pid, string? customDirectory = null)
    {
        var dir = string.IsNullOrWhiteSpace(customDirectory) ? LogDirectory : customDirectory;
        return Path.Combine(dir, $"session-{pid}.marker");
    }

    public static void InstallCrashHandlers(string? customDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            _activeCustomDirectory = customDirectory;
        }

        if (Interlocked.CompareExchange(ref _handlersInstalled, 1, 0) != 0)
        {
            return;
        }

        try
        {
            AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
            {
                RecordFirstChanceException(e.Exception);
            };

            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                if (Volatile.Read(ref _cleanExitMarked) == 0 && Volatile.Read(ref _nativeCrashLogged) == 0)
                {
                    LogWarning(
                        "ProcessExit",
                        $"Process PID={Environment.ProcessId} exiting without MarkSessionCleanExit (LastBreadcrumb='{_lastBreadcrumb}')",
                        customDirectory: _activeCustomDirectory);
                }
            };

            if (OperatingSystem.IsWindows())
            {
                InstallWindowsNativeHandlers();
            }
        }
        catch
        {
            // Never fail startup because of diagnostics installation
        }
    }

    [SupportedOSPlatform("windows")]
    private static void InstallWindowsNativeHandlers()
    {
        _vehDelegate = OnVectoredException;
        _uefDelegate = OnUnhandledNativeFilter;
        _ = AddVectoredExceptionHandler(1, _vehDelegate);
        _ = SetUnhandledExceptionFilter(_uefDelegate);
    }

    [SupportedOSPlatform("windows")]
    private static int OnVectoredException(nint exceptionInfoPtr)
    {
        const int ExceptionContinueSearch = 0;
        if (exceptionInfoPtr == nint.Zero)
        {
            return ExceptionContinueSearch;
        }

        try
        {
            var ptrs = Marshal.PtrToStructure<ExceptionPointers>(exceptionInfoPtr);
            if (ptrs.ExceptionRecord == nint.Zero)
            {
                return ExceptionContinueSearch;
            }

            var rec = Marshal.PtrToStructure<ExceptionRecordHeader>(ptrs.ExceptionRecord);
            if (!IsFatalNativeExceptionCode(rec.ExceptionCode))
            {
                return ExceptionContinueSearch;
            }

            if (Interlocked.Exchange(ref _nativeCrashLogged, 1) == 0)
            {
                WriteNativeCrashReport("NativeVEH", rec);
            }
        }
        catch
        {
            // Must never throw inside a Vectored Exception Handler
        }

        return ExceptionContinueSearch;
    }

    [SupportedOSPlatform("windows")]
    private static int OnUnhandledNativeFilter(nint exceptionInfoPtr)
    {
        const int ExceptionContinueSearch = 0;
        if (exceptionInfoPtr == nint.Zero)
        {
            return ExceptionContinueSearch;
        }

        try
        {
            var ptrs = Marshal.PtrToStructure<ExceptionPointers>(exceptionInfoPtr);
            if (ptrs.ExceptionRecord != nint.Zero)
            {
                var rec = Marshal.PtrToStructure<ExceptionRecordHeader>(ptrs.ExceptionRecord);
                // Ignore harmless debugger / thread-naming signals
                if (rec.ExceptionCode is not (0x40010006 or 0x406D1388 or 0x80000003) &&
                    Interlocked.Exchange(ref _nativeCrashLogged, 1) == 0)
                {
                    WriteNativeCrashReport("UnhandledNativeFilter", rec);
                }
            }
        }
        catch
        {
            // Never throw inside unhandled exception filter
        }

        return ExceptionContinueSearch;
    }

    private static bool IsFatalNativeExceptionCode(uint code) => code is
        0xC0000005 or // STATUS_ACCESS_VIOLATION
        0xC00000FD or // STATUS_STACK_OVERFLOW
        0xC0000409 or // STATUS_STACK_BUFFER_OVERRUN (__fastfail)
        0xC000027B or // STATUS_STOWED_EXCEPTION (WinRT / WinUI 3 fatal stowed error)
        0xC000001D or // STATUS_ILLEGAL_INSTRUCTION
        0xC0000094 or // STATUS_INTEGER_DIVIDE_BY_ZERO
        0xC0000096 or // STATUS_PRIVILEGED_INSTRUCTION
        0xC0000374;   // STATUS_HEAP_CORRUPTION

    private static string DescribeNativeExceptionCode(uint code) => code switch
    {
        0xC0000005 => "STATUS_ACCESS_VIOLATION",
        0xC00000FD => "STATUS_STACK_OVERFLOW",
        0xC0000409 => "STATUS_STACK_BUFFER_OVERRUN",
        0xC000027B => "STATUS_STOWED_EXCEPTION (WinRT/WinUI)",
        0xC000001D => "STATUS_ILLEGAL_INSTRUCTION",
        0xC0000094 => "STATUS_INTEGER_DIVIDE_BY_ZERO",
        0xC0000096 => "STATUS_PRIVILEGED_INSTRUCTION",
        0xC0000374 => "STATUS_HEAP_CORRUPTION",
        _ => "NATIVE_EXCEPTION"
    };

    [SupportedOSPlatform("windows")]
    private static void WriteNativeCrashReport(string source, ExceptionRecordHeader rec)
    {
        var sb = new StringBuilder();
        var codeHex = $"0x{rec.ExceptionCode:X8}";
        var codeName = DescribeNativeExceptionCode(rec.ExceptionCode);
        var moduleDesc = ResolveModuleAndOffset(rec.ExceptionAddress);

        sb.Append("Native SEH crash captured: ")
          .Append(codeName)
          .Append(" (")
          .Append(codeHex)
          .Append(") at 0x")
          .Append(rec.ExceptionAddress.ToString("X"))
          .Append(" [")
          .Append(moduleDesc)
          .Append(']');

        string? managedStack = null;
        try
        {
            managedStack = Environment.StackTrace;
        }
        catch
        {
            // Stack walk might fail during stack overflow
        }

        WriteEntry(
            "CRASH",
            source,
            sb.ToString(),
            ex: null,
            isCrash: true,
            customDirectory: _activeCustomDirectory,
            extraDiagnosticBlock: string.IsNullOrWhiteSpace(managedStack)
                ? null
                : $"  ManagedStackSnapshot:{Environment.NewLine}{managedStack}");
    }

    [SupportedOSPlatform("windows")]
    private static string ResolveModuleAndOffset(nint address)
    {
        if (address == nint.Zero)
        {
            return "address=0x0";
        }

        const uint Flags = 0x00000002 | 0x00000004; // UNCHANGED_REFCOUNT | FROM_ADDRESS
        if (!GetModuleHandleExW(Flags, address, out var hMod) || hMod == nint.Zero)
        {
            return "module=unknown";
        }

        var buffer = new char[512];
        var len = GetModuleFileNameW(hMod, buffer, buffer.Length);
        var fullPath = len > 0 ? new string(buffer, 0, (int)len) : "unknown";
        var fileName = Path.GetFileName(fullPath);
        var offset = unchecked((long)address - (long)hMod);
        return $"{fileName}+0x{offset:X} ({fullPath})";
    }

    public static void BeginSession(
        bool startInTray,
        string? customDirectory = null,
        bool queryWindowsEventLog = true)
    {
        try
        {
            var dir = EnsureLogDirectoryExists(customDirectory);
            _cleanExitMarked = 0;

            RecoverStaleSessionMarkers(dir, queryWindowsEventLog && OperatingSystem.IsWindows() && string.IsNullOrWhiteSpace(customDirectory));

            var payload = new SessionMarkerPayload
            {
                Pid = Environment.ProcessId,
                StartedUtc = DateTime.UtcNow,
                StartInTray = startInTray,
                LastBreadcrumb = $"Startup (startInTray={startInTray})",
                UpdatedUtc = DateTime.UtcNow
            };

            lock (RingLock)
            {
                _lastBreadcrumb = payload.LastBreadcrumb;
            }

            WriteMarkerFile(GetSessionMarkerPath(payload.Pid, dir), payload);
            RecordBreadcrumb("App", $"Session started (PID={payload.Pid}, startInTray={startInTray})", customDirectory, persistMarker: false);
        }
        catch
        {
            // Diagnostics must never prevent startup
        }
    }

    public static void MarkSessionCleanExit(string? customDirectory = null)
    {
        Interlocked.Exchange(ref _cleanExitMarked, 1);
        try
        {
            var markerPath = GetSessionMarkerPath(Environment.ProcessId, customDirectory);
            if (File.Exists(markerPath))
            {
                File.Delete(markerPath);
            }
        }
        catch
        {
            // Ignore cleanup failure
        }
    }

    public static void RecordBreadcrumb(
        string source,
        string action,
        string? customDirectory = null,
        bool persistMarker = false)
    {
        try
        {
            var entry = $"[{DateTime.Now:HH:mm:ss.fff}] [T{Environment.CurrentManagedThreadId}] [{source}] {action}";
            lock (RingLock)
            {
                if (Breadcrumbs.Count >= MaxBreadcrumbs)
                {
                    Breadcrumbs.Dequeue();
                }
                Breadcrumbs.Enqueue(entry);
                _lastBreadcrumb = entry;
            }

            if (persistMarker && Volatile.Read(ref _cleanExitMarked) == 0)
            {
                var markerPath = GetSessionMarkerPath(Environment.ProcessId, customDirectory);
                var payload = new SessionMarkerPayload
                {
                    Pid = Environment.ProcessId,
                    StartedUtc = DateTime.UtcNow,
                    StartInTray = false,
                    LastBreadcrumb = entry,
                    UpdatedUtc = DateTime.UtcNow
                };
                if (File.Exists(markerPath))
                {
                    try
                    {
                        var existing = JsonSerializer.Deserialize<SessionMarkerPayload>(ReadSharedUtf8(markerPath));
                        if (existing is not null && existing.Pid == payload.Pid)
                        {
                            payload.StartedUtc = existing.StartedUtc;
                            payload.StartInTray = existing.StartInTray;
                        }
                    }
                    catch
                    {
                        // Ignore malformed marker read
                    }
                }
                WriteMarkerFile(markerPath, payload);
            }
        }
        catch
        {
            // Ignore breadcrumb errors
        }
    }

    public static void RecordFirstChanceException(Exception? ex)
    {
        if (ex is null or OperationCanceledException)
        {
            return;
        }

        try
        {
            var topFrame = ExtractTopStackFrame(ex.StackTrace);
            var sig = $"{ex.GetType().FullName}|0x{ex.HResult:X8}|{ex.Message}";
            var nowUtc = DateTime.UtcNow;

            lock (RingLock)
            {
                if (string.Equals(_lastFirstChanceSignature, sig, StringComparison.Ordinal) &&
                    (nowUtc - _lastFirstChanceUtc).TotalSeconds < 2.0)
                {
                    return;
                }

                _lastFirstChanceSignature = sig;
                _lastFirstChanceUtc = nowUtc;

                var line = $"[{DateTime.Now:HH:mm:ss.fff}] [T{Environment.CurrentManagedThreadId}] {ex.GetType().Name} (0x{ex.HResult:X8}): {ex.Message}" +
                           (string.IsNullOrWhiteSpace(topFrame) ? string.Empty : $" @ {topFrame}");

                if (FirstChanceEntries.Count >= MaxFirstChanceEntries)
                {
                    FirstChanceEntries.Dequeue();
                }
                FirstChanceEntries.Enqueue(line);
            }
        }
        catch
        {
            // Ignore first-chance capture failure
        }
    }

    public static IReadOnlyList<string> GetRecentBreadcrumbsSnapshot()
    {
        lock (RingLock)
        {
            return Breadcrumbs.ToArray();
        }
    }

    public static IReadOnlyList<string> GetRecentFirstChanceSnapshot()
    {
        lock (RingLock)
        {
            return FirstChanceEntries.ToArray();
        }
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

    private static void RecoverStaleSessionMarkers(string dir, bool queryWindowsEventLog)
    {
        foreach (var markerPath in Directory.EnumerateFiles(dir, "session-*.marker"))
        {
            try
            {
                var fileName = Path.GetFileNameWithoutExtension(markerPath);
                if (!fileName.StartsWith("session-", StringComparison.OrdinalIgnoreCase) ||
                    !int.TryParse(fileName.AsSpan("session-".Length), out var oldPid))
                {
                    File.Delete(markerPath);
                    continue;
                }

                if (oldPid == Environment.ProcessId || IsProcessAlive(oldPid))
                {
                    continue;
                }

                SessionMarkerPayload? oldSession = null;
                try
                {
                    oldSession = JsonSerializer.Deserialize<SessionMarkerPayload>(ReadSharedUtf8(markerPath));
                }
                catch
                {
                    // Ignore parse error; we still record the unclean shutdown
                }

                var sb = new StringBuilder();
                sb.Append($"Detected unclean termination of previous session PID={oldPid}.");
                if (oldSession is not null)
                {
                    sb.Append($" StartedUtc={oldSession.StartedUtc:yyyy-MM-dd HH:mm:ss.fff}Z")
                      .Append($" | LastUpdatedUtc={oldSession.UpdatedUtc:yyyy-MM-dd HH:mm:ss.fff}Z")
                      .Append($" | StartInTray={oldSession.StartInTray}")
                      .Append($" | LastBreadcrumb='{oldSession.LastBreadcrumb}'");
                }

                string? werDetail = null;
                if (queryWindowsEventLog)
                {
                    werDetail = TryQueryRecentWindowsCrashEvents();
                }

                var crashPath = GetLatestCrashPath(dir);
                var existingCrashHasOldPid = false;
                if (File.Exists(crashPath))
                {
                    try
                    {
                        var existingCrashText = ReadSharedUtf8(crashPath);
                        existingCrashHasOldPid = existingCrashText.Contains($"PID={oldPid}", StringComparison.Ordinal);
                    }
                    catch
                    {
                        // Ignore read failure
                    }
                }

                // Always record recovery line in daily log; overwrite crash-latest.log only if it did not already capture oldPid
                WriteEntry(
                    existingCrashHasOldPid ? "WARN" : "CRASH",
                    "CrashRecovery",
                    sb.ToString(),
                    ex: null,
                    isCrash: !existingCrashHasOldPid,
                    customDirectory: dir,
                    extraDiagnosticBlock: string.IsNullOrWhiteSpace(werDetail)
                        ? null
                        : $"  WindowsApplicationEventLog:{Environment.NewLine}{werDetail}",
                    includeLiveRingsOnCrash: false);

                File.Delete(markerPath);
            }
            catch
            {
                // Ignore individual stale marker cleanup errors
            }
        }
    }

    private static bool IsProcessAlive(int pid)
    {
        if (pid <= 0) return false;
        try
        {
            using var proc = Process.GetProcessById(pid);
            return !proc.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static string? TryQueryRecentWindowsCrashEvents()
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "wevtutil.exe",
                Arguments = "qe Application /q:\"*[System[(Level=1 or Level=2) and (EventID=1000 or EventID=1001 or EventID=1026) and TimeCreated[timediff(@SystemTime) <= 900000]]]\" /rd:true /f:Text /c:12",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = Process.Start(startInfo);
            if (proc is null) return null;

            var output = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(1500))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return null;
            }

            if (string.IsNullOrWhiteSpace(output)) return null;

            var chunks = output.Split(new[] { "\r\nEvent[", "\nEvent[" }, StringSplitOptions.RemoveEmptyEntries);
            var matched = new List<string>();
            foreach (var rawChunk in chunks)
            {
                var chunk = rawChunk.StartsWith("Event[", StringComparison.Ordinal) ? rawChunk : "Event[" + rawChunk;
                if (chunk.Contains("ActivityBlocker", StringComparison.OrdinalIgnoreCase) ||
                    chunk.Contains("TimeFence", StringComparison.OrdinalIgnoreCase))
                {
                    matched.Add(chunk.Trim());
                    if (matched.Count >= 3) break;
                }
            }

            return matched.Count > 0 ? string.Join($"{Environment.NewLine}---{Environment.NewLine}", matched) : null;
        }
        catch
        {
            return null;
        }
    }

    private static void WriteEntry(
        string level,
        string source,
        string message,
        Exception? ex,
        bool isCrash,
        string? customDirectory,
        string? extraDiagnosticBlock = null,
        bool includeLiveRingsOnCrash = true)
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

            if (isCrash && includeLiveRingsOnCrash)
            {
                var breadcrumbs = GetRecentBreadcrumbsSnapshot();
                if (breadcrumbs.Count > 0)
                {
                    sb.AppendLine($"  RecentBreadcrumbs ({breadcrumbs.Count}):");
                    foreach (var crumb in breadcrumbs)
                    {
                        sb.Append("    ").AppendLine(crumb);
                    }
                }

                var firstChance = GetRecentFirstChanceSnapshot();
                if (firstChance.Count > 0)
                {
                    sb.AppendLine($"  RecentFirstChanceExceptions ({firstChance.Count}):");
                    foreach (var fc in firstChance)
                    {
                        sb.Append("    ").AppendLine(fc);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(extraDiagnosticBlock))
            {
                sb.AppendLine(extraDiagnosticBlock);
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

    private static void WriteMarkerFile(string path, SessionMarkerPayload payload)
    {
        var json = JsonSerializer.Serialize(payload);
        lock (FileLock)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            WriteSharedUtf8(path, json);
        }
    }

    private static string ReadSharedUtf8(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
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

    private static string? ExtractTopStackFrame(string? stackTrace)
    {
        if (string.IsNullOrWhiteSpace(stackTrace)) return null;
        using var reader = new StringReader(stackTrace);
        var line = reader.ReadLine();
        return string.IsNullOrWhiteSpace(line) ? null : line.Trim();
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
