namespace TimeFence.Core.Services;

public static class AppDataPaths
{
    public const string PrimaryFolderName = "TimeFence";
    public const string PortableFallbackFolderName = "TimeFenceData";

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
}
