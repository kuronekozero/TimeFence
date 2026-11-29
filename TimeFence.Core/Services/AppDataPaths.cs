namespace TimeFence.Core.Services;

public static class AppDataPaths
{
    public const string PrimaryFolderName = "TimeFence";
    public const string PortableFallbackFolderName = "TimeFenceData";
    private const string LegacyFolderName = "ActivityBlocker";
    private const string LegacyPortableFallbackFolderName = "ActivityBlockerData";
    private const string LegacyMigrationMarkerFileName = ".migrated_to_timefence";
    private static readonly string[] LegacyDataFiles = { "state.json", "settings.enc", "settings.key" };

    private static int _migrationAttempted;

    public static string DefaultDataDirectory { get; } = ResolveDataDirectory(PrimaryFolderName, PortableFallbackFolderName);
    public static string LogsDirectory => Path.Combine(DefaultDataDirectory, "logs");
    public static string BugReportsDirectory => Path.Combine(DefaultDataDirectory, "bug_reports");

    public static string ResolveDataDirectory(string primaryName, string fallbackName)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return string.IsNullOrWhiteSpace(localAppData)
            ? Path.Combine(AppContext.BaseDirectory, fallbackName)
            : Path.Combine(localAppData, primaryName);
    }

    /// <summary>
    /// Automatically copies state and encrypted settings from prior builds into %LocalAppData%\TimeFence once
    /// if the new folder does not yet contain those files and legacy data has not already been migrated.
    /// </summary>
    public static void MigrateLegacyDataIfNeeded(string? targetDataDirectory = null, string? legacySourceDirectory = null)
    {
        var usingDefaultPaths = string.IsNullOrWhiteSpace(targetDataDirectory) && string.IsNullOrWhiteSpace(legacySourceDirectory);
        if (usingDefaultPaths && Interlocked.Exchange(ref _migrationAttempted, 1) != 0)
        {
            return;
        }

        try
        {
            var destDir = string.IsNullOrWhiteSpace(targetDataDirectory)
                ? DefaultDataDirectory
                : targetDataDirectory;

            var srcDir = string.IsNullOrWhiteSpace(legacySourceDirectory)
                ? ResolveDataDirectory(LegacyFolderName, LegacyPortableFallbackFolderName)
                : legacySourceDirectory;

            var normDest = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var normSrc = Path.GetFullPath(srcDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(normDest, normSrc, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(srcDir))
            {
                return;
            }

            var markerPath = Path.Combine(srcDir, LegacyMigrationMarkerFileName);
            if (File.Exists(markerPath))
            {
                return;
            }

            var hasAnyLegacyFile = LegacyDataFiles.Any(fileName => File.Exists(Path.Combine(srcDir, fileName)));
            if (!hasAnyLegacyFile)
            {
                return;
            }

            Directory.CreateDirectory(destDir);

            foreach (var fileName in LegacyDataFiles)
            {
                var srcFile = Path.Combine(srcDir, fileName);
                var destFile = Path.Combine(destDir, fileName);
                if (File.Exists(srcFile) && !File.Exists(destFile))
                {
                    File.Copy(srcFile, destFile, overwrite: false);
                }
            }

            File.WriteAllText(markerPath, DateTimeOffset.UtcNow.ToString("O"));
        }
        catch
        {
            // Never fail startup because of best-effort legacy data migration
        }
    }
}
