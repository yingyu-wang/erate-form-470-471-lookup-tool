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

    public static CompetitiveTable Table(ProviderDashboard dashboard, ProviderView view, string? service, string? status, string? identifier)
    {
        var table = dashboard.Table(dashboard.Filter(DateOnly.FromDateTime(DateTime.Today), service, status), view);
        var term = identifier?.Trim();
        if (string.IsNullOrEmpty(term))
            return table;
        // Filter actual identifiers, not the source URL, coverage timestamp, or interpretation text.
        if (term.StartsWith("BEN:", StringComparison.OrdinalIgnoreCase))
        {
            var ben = term[4..].Trim();
            return table with
            {
                Rows = table.Rows.Where(r => Cell(table, r, "BEN") == ben).ToList()
            };
        }
        string[] fields = ["BEN", "FY", "Form 471", "FRN", "SPIN"];
        return table with
        {
            Rows = table.Rows.Where(r => fields.Any(f =>
            Cell(table, r, f)?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)).ToList()
        };
    }
}
