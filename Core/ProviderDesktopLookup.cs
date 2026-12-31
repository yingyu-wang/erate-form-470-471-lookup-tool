using System.Globalization;

namespace ERateLookup.Core;

/// <summary>Shared desktop navigation and command construction. Copying a command never schedules work.</summary>
public static class ProviderDesktopLookup
{
    public static string ScheduledCheckCommand(string list, string years, bool powershell)
    {
        var fy = PortfolioSession.ParseYears(years);
        if (fy.Count != 1)
            throw new ArgumentException("Choose one funding year for a scheduled check. Schedule separate checks for other years.");
        if (string.IsNullOrWhiteSpace(list) || list.Any(char.IsControl))
            throw new ArgumentException("Select a watchlist with a usable name.");
        var quoted = "'" + (powershell ? list.Replace("'", "''") : list.Replace("'", "'\"'\"'")) + "'";
        return (powershell ? "ERateLookup.Cli.exe" : "ERateLookup.Cli") + " --watch --list" + (list.StartsWith("--", StringComparison.Ordinal) ? "=" : " ") + quoted
            + " --fy " + fy[0].ToString(CultureInfo.InvariantCulture) + " --format text";
    }

    public static int BenHistoryEndYear(int providerEndYear) => Math.Max(2020, providerEndYear);

    public static string? Cell(CompetitiveTable table, string[]? row, string column)
    {
        int index = Array.IndexOf(table.Columns, column);
        return row is not null && index >= 0 && index < row.Length && !string.IsNullOrWhiteSpace(row[index])
            ? row[index] : null;
    }

    public static ProviderTableSource Source(ProviderDashboard dashboard, ProviderView view, string? service, string? status, string? identifier) =>
        dashboard.Source(view, DateOnly.FromDateTime(DateTime.Today), service, status, identifier);

    public static CompetitiveTable Table(ProviderDashboard dashboard, ProviderView view, string? service, string? status, string? identifier) =>
        Source(dashboard, view, service, status, identifier).All();

    public static bool CandidateMatches(string? searched, string? current, ProviderScope? searchedScope, ProviderScope currentScope) =>
        searchedScope == currentScope && !string.IsNullOrWhiteSpace(searched) &&
        string.Equals(searched.Trim(), current?.Trim(), StringComparison.OrdinalIgnoreCase);

    // The save picker receives a single explicit format; reject a mismatched filename rather
    // than silently writing a different file or overwriting a path not approved by the user.
    public static string ValidateExportPath(string path, string extension)
    {
        if (!string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Choose a filename ending in {extension}.");
        return path;
    }
}
