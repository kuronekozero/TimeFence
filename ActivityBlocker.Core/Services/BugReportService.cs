using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace ActivityBlocker.Core.Services;

public sealed record BugReportLogInventory(
    int FileCount,
    long TotalBytes,
    bool HasCrashReport,
    string LogDirectory);

public sealed record BugReportRequest(
    string Description,
    bool IncludeLogs,
    string AppVersion,
    string Edition,
    string LanguageCode);

public sealed record BugReportBundleResult(
    string ZipFilePath,
    string ZipFileName,
    int IncludedLogFiles,
    long TotalLogBytes,
    string EmailSubject,
    string EmailBody,
    string MailtoUri,
    string GmailComposeUri);

public sealed class BugReportService
{
    public const string SupportEmail = "prometheus.tim123@gmail.com";
    private const int MaxUrlBodyLength = 1200;

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static string DefaultReportsDirectory { get; } = ResolveDefaultReportsDirectory();

    private static string ResolveDefaultReportsDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var baseDir = string.IsNullOrWhiteSpace(localAppData)
            ? Path.Combine(AppContext.BaseDirectory, "ActivityBlockerData")
            : Path.Combine(localAppData, "ActivityBlocker");
        return Path.Combine(baseDir, "bug_reports");
    }

    public BugReportLogInventory InspectLogs(string? customLogDirectory = null)
    {
        var logDir = string.IsNullOrWhiteSpace(customLogDirectory)
            ? AppDiagnosticLogService.LogDirectory
            : customLogDirectory;

        if (!Directory.Exists(logDir))
        {
            return new BugReportLogInventory(0, 0, false, logDir);
        }

        var files = EnumerateDiagnosticFiles(logDir);
        long totalBytes = 0;
        var hasCrash = false;

        foreach (var file in files)
        {
            totalBytes += file.Length;
            if (string.Equals(file.Name, "crash-latest.log", StringComparison.OrdinalIgnoreCase))
            {
                hasCrash = true;
            }
        }

        return new BugReportLogInventory(files.Count, totalBytes, hasCrash, logDir);
    }

    public BugReportBundleResult CreateBugReportBundle(
        BugReportRequest request,
        string? customLogDirectory = null,
        string? customOutputDirectory = null)
    {
        var logDir = string.IsNullOrWhiteSpace(customLogDirectory)
            ? AppDiagnosticLogService.LogDirectory
            : customLogDirectory;
        var outDir = string.IsNullOrWhiteSpace(customOutputDirectory)
            ? DefaultReportsDirectory
            : customOutputDirectory;

        Directory.CreateDirectory(outDir);
        PruneOldBundles(outDir, keepDays: 30);

        var nowLocal = DateTime.Now;
        var zipFileName = $"TimeFence_BugReport_{nowLocal:yyyyMMdd_HHmmss}.zip";
        var zipPath = Path.Combine(outDir, zipFileName);
        if (File.Exists(zipPath))
        {
            zipFileName = $"TimeFence_BugReport_{nowLocal:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..4]}.zip";
            zipPath = Path.Combine(outDir, zipFileName);
        }

        var description = string.IsNullOrWhiteSpace(request.Description)
            ? "(No description provided)"
            : request.Description.Trim();

        var packedFiles = new List<(string Name, long Bytes, string? Note)>();
        long totalLogBytes = 0;

        using (var zipStream = new FileStream(zipPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: false, Utf8NoBom))
        {
            if (request.IncludeLogs && Directory.Exists(logDir))
            {
                foreach (var fi in EnumerateDiagnosticFiles(logDir))
                {
                    try
                    {
                        var entry = archive.CreateEntry($"logs/{fi.Name}", CompressionLevel.Optimal);
                        using var src = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        using var dst = entry.Open();
                        src.CopyTo(dst);
                        packedFiles.Add((fi.Name, fi.Length, null));
                        totalLogBytes += fi.Length;
                    }
                    catch (Exception ex)
                    {
                        packedFiles.Add((fi.Name, fi.Length, $"Skipped: {ex.Message}"));
                    }
                }
            }

            var summaryText = BuildSummaryDocument(request, description, nowLocal, packedFiles, logDir);
            var summaryEntry = archive.CreateEntry("report_summary.txt", CompressionLevel.Optimal);
            using var summaryStream = summaryEntry.Open();
            using var writer = new StreamWriter(summaryStream, Utf8NoBom);
            writer.Write(summaryText);
        }

        var versionLabel = string.IsNullOrWhiteSpace(request.AppVersion) ? "1.0.0" : request.AppVersion.Trim();
        var editionLabel = string.IsNullOrWhiteSpace(request.Edition) ? "Windows" : request.Edition.Trim();

        var subject = $"[TimeFence Bug Report] v{versionLabel} ({editionLabel})";
        var fullEmailBody = BuildEmailBody(description, versionLabel, editionLabel, zipFileName, packedFiles.Count(p => p.Note is null), request.IncludeLogs, truncateDescription: false);
        var urlEmailBody = BuildEmailBody(description, versionLabel, editionLabel, zipFileName, packedFiles.Count(p => p.Note is null), request.IncludeLogs, truncateDescription: true);

        var mailtoUri =
            $"mailto:{SupportEmail}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(urlEmailBody)}";
        var gmailUri =
            $"https://mail.google.com/mail/?view=cm&fs=1&to={Uri.EscapeDataString(SupportEmail)}&su={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(urlEmailBody)}";

        var successfullyIncluded = packedFiles.Count(p => p.Note is null);
        AppDiagnosticLogService.LogInfo(
            "BugReport",
            $"Created bug report bundle '{zipFileName}' (includeLogs={request.IncludeLogs}, logFiles={successfullyIncluded}, bytes={totalLogBytes})");

        return new BugReportBundleResult(
            zipPath,
            zipFileName,
            successfullyIncluded,
            totalLogBytes,
            subject,
            fullEmailBody,
            mailtoUri,
            gmailUri);
    }

    public static string FormatByteSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }
        if (bytes < 1024 * 1024)
        {
            return $"{bytes / 1024.0:0.#} KB";
        }
        return $"{bytes / (1024.0 * 1024.0):0.##} MB";
    }

    private static List<FileInfo> EnumerateDiagnosticFiles(string logDir)
    {
        try
        {
            var dirInfo = new DirectoryInfo(logDir);
            if (!dirInfo.Exists)
            {
                return new List<FileInfo>();
            }

            return dirInfo
                .EnumerateFiles("*", SearchOption.TopDirectoryOnly)
                .Where(f =>
                    f.Extension.Equals(".log", StringComparison.OrdinalIgnoreCase) ||
                    f.Extension.Equals(".marker", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => string.Equals(f.Name, "crash-latest.log", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(f => f.LastWriteTimeUtc)
                .ToList();
        }
        catch
        {
            return new List<FileInfo>();
        }
    }

    private static void PruneOldBundles(string outDir, int keepDays)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, keepDays));
            foreach (var path in Directory.EnumerateFiles(outDir, "TimeFence_BugReport_*.zip"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(path) < cutoff)
                    {
                        File.Delete(path);
                    }
                }
                catch
                {
                    // Ignore locked or inaccessible bundles
                }
            }
        }
        catch
        {
            // Never throw during pruning
        }
    }

    private static string BuildSummaryDocument(
        BugReportRequest request,
        string description,
        DateTime nowLocal,
        List<(string Name, long Bytes, string? Note)> packedFiles,
        string logDir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== TIMEFENCE BUG REPORT ===");
        sb.AppendLine($"Created (Local): {nowLocal:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine($"Created (UTC):   {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
        sb.AppendLine($"App Version:     {request.AppVersion}");
        sb.AppendLine($"Edition:         {request.Edition}");
        sb.AppendLine($"UI Language:     {request.LanguageCode}");
        sb.AppendLine($"OS:              {RuntimeInformation.OSDescription} ({Environment.OSVersion})");
        sb.AppendLine($"Architecture:    OS={RuntimeInformation.OSArchitecture}, Process={RuntimeInformation.ProcessArchitecture}");
        sb.AppendLine($".NET Runtime:    {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Logs Directory:  {logDir}");
        sb.AppendLine($"Include Logs:    {request.IncludeLogs}");
        sb.AppendLine();
        sb.AppendLine("--- USER DESCRIPTION ---");
        sb.AppendLine(description);
        sb.AppendLine();

        sb.AppendLine("--- INCLUDED LOG FILES ---");
        if (!request.IncludeLogs)
        {
            sb.AppendLine("(User opted out of attaching log files)");
        }
        else if (packedFiles.Count == 0)
        {
            sb.AppendLine("(No .log or .marker files present in logs folder)");
        }
        else
        {
            foreach (var (name, bytes, note) in packedFiles)
            {
                var status = string.IsNullOrWhiteSpace(note) ? FormatByteSize(bytes) : note;
                sb.AppendLine($"- {name} ({status})");
            }
        }

        sb.AppendLine();
        var breadcrumbs = AppDiagnosticLogService.GetRecentBreadcrumbsSnapshot();
        sb.AppendLine($"--- LIVE BREADCRUMBS ({breadcrumbs.Count}) ---");
        if (breadcrumbs.Count == 0)
        {
            sb.AppendLine("(none)");
        }
        else
        {
            foreach (var b in breadcrumbs)
            {
                sb.AppendLine(b);
            }
        }

        sb.AppendLine();
        var firstChance = AppDiagnosticLogService.GetRecentFirstChanceSnapshot();
        sb.AppendLine($"--- LIVE FIRST-CHANCE EXCEPTIONS ({firstChance.Count}) ---");
        if (firstChance.Count == 0)
        {
            sb.AppendLine("(none)");
        }
        else
        {
            foreach (var fc in firstChance)
            {
                sb.AppendLine(fc);
            }
        }

        return sb.ToString();
    }

    private static string BuildEmailBody(
        string description,
        string version,
        string edition,
        string zipFileName,
        int includedLogCount,
        bool includeLogs,
        bool truncateDescription)
    {
        var desc = description;
        if (truncateDescription && desc.Length > MaxUrlBodyLength)
        {
            desc = desc[..MaxUrlBodyLength] + "...\n(Full description is inside report_summary.txt in the attached .zip)";
        }

        var logsNote = includeLogs
            ? $"{includedLogCount} diagnostic/crash file(s) packaged"
            : "Logs omitted by user";

        var sb = new StringBuilder();
        sb.AppendLine("Hi Timofei,");
        sb.AppendLine();
        sb.AppendLine("What happened:");
        sb.AppendLine(desc);
        sb.AppendLine();
        sb.AppendLine("--- System Info ---");
        sb.AppendLine($"TimeFence: v{version} ({edition})");
        sb.AppendLine($"OS: {RuntimeInformation.OSDescription}");
        sb.AppendLine($"Diagnostics: {logsNote}");
        sb.AppendLine();
        sb.AppendLine($"[Please attach this generated bundle to your email: {zipFileName}]");
        return sb.ToString();
    }
}
