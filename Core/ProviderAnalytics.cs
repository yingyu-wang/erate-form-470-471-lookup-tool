using System.Globalization;

namespace ERateLookup.Core;

public sealed record ProviderSummary(string Key, string Name, int DistinctBens, CompetitiveFundingTotals Totals);
public sealed record ProviderReport(IReadOnlyList<ProviderSummary> Years, IReadOnlyList<ProviderSummary> Applicants,
    IReadOnlyList<ProviderSummary> Services, IReadOnlyList<CompetitiveFrn> Expiring, IReadOnlyList<CompetitiveFrn> Requests);

public static class ProviderAnalytics
{
    public static ProviderReport Build(IReadOnlyList<ProviderYear> history, DateOnly today,
        string? service = null, string? status = null)
    {
        var rows = FilterRequests(history, service, status);
        var byYear = rows.ToLookup(r => r.Year);
        var years = history.OrderBy(y => y.Year).Select(y => y.Year.ToString(CultureInfo.InvariantCulture))
            .Select(year => Summarize(year, "", byYear[year])).ToList();
        var applicants = rows.GroupBy(r => r.Ben).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => Summarize(g.Key, g.OrderByDescending(r => r.Year).Select(r => r.Applicant)
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "", g)).ToList();
        var services = rows.GroupBy(r => string.IsNullOrWhiteSpace(r.ServiceType) ? "Unknown" : r.ServiceType.Trim(),
            StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => Summarize(g.Key, "", g)).ToList();
        return new(years, applicants, services, ExpiringRequests(rows, today), rows);
    }

    internal static IReadOnlyList<CompetitiveFrn> FilterRequests(IReadOnlyList<ProviderYear> history, string? service, string? status)
    {
        if (history.Select(y => y.Year).Distinct().Count() != history.Count ||
            history.SelectMany(y => y.Requests).Select(r => r.Spin).Distinct().Skip(1).Any() ||
            history.Any(y => y.Requests.Any(r => r.Year != y.Year.ToString(CultureInfo.InvariantCulture))))
            throw new ArgumentException("Choose a single SPIN with one snapshot per funding year.");

        static bool Match(string field, string? filter) => string.IsNullOrWhiteSpace(filter)
            || (field ?? "").Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase);
        return history.SelectMany(y => y.Requests).Where(r => Match(r.ServiceType, service) && Match(r.Status, status)).ToList();
    }

    internal static IReadOnlyList<CompetitiveFrn> ExpiringRequests(IReadOnlyList<CompetitiveFrn> rows, DateOnly today)
    {
        var end = today.AddMonths(12);
        return rows.Where(r => DateOnly.TryParseExact(UsacTimestamps.CalendarDate(r.ContractEndDate),
            "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date >= today && date <= end)
            .OrderBy(r => r.ContractEndDate, StringComparer.Ordinal).ToList();
    }

    static ProviderSummary Summarize(string key, string name, IEnumerable<CompetitiveFrn> rows) =>
        new(key, name, rows.Select(r => r.Ben).Distinct().Count(), CompetitiveAnalytics.Totals(rows));
}
