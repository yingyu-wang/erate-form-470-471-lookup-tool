namespace ERateLookup.Core;

/// <summary>Use the desktop user's portfolio and caches for scheduled checks.</summary>
public static class PortfolioPaths
{
    public static string DataDirectory => OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "ERateLookup")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            OperatingSystem.IsWindows() ? "ERate470LookupDotNet" : "ERateLookup");

    public static string Cache(string directory) => Path.Combine(directory, "cache");
}
