using System.Globalization;

namespace ERateLookup.Core;

public enum ProviderView
{
    Applicants, Years, Services, Expiring, Requests
}

/// <summary>A filtered, indexed source; display formatting is deferred until a page or explicit export is requested.</summary>
public sealed class ProviderTableSource(string[] columns, int count, Func<int, string[]> row)
{
    public int Count => count;
    public CompetitiveTable Slice(int offset, int length) => new(columns,
        Enumerable.Range(offset, Math.Clamp(length, 0, Count - offset)).Select(row).ToList());
    public CompetitiveTable All() => Slice(0, Count);
    public IReadOnlyList<string[]> RowsWithHeader => new ExportRows(columns, count, row);

    sealed class ExportRows(string[] header, int count, Func<int, string[]> row) : IReadOnlyList<string[]>
    {
        public int Count => count + 1;
        public string[] this[int index] => index == 0 ? header : row(index - 1);
        public IEnumerator<string[]> GetEnumerator() => Enumerable.Range(0, Count).Select(i => this[i]).GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>Shared, filtered views. Keep FRN amounts at FRN granularity even when opening equipment.</summary>
public sealed class ProviderDashboard(string spin, ProviderScope scope, IReadOnlyList<ProviderYear> history)
{
    public const string Title = "Provider (SPIN) lookup";
    public static readonly string[] Views = ["By BEN", "Funding by year", "By service", "Expiring within 12 months", "FRN details"];
    public const string Disclaimer = "Applicant-reported Form 471 data. A funded request is a proxy only. Verify awards, prices and commitments separately. Blank amounts are unknown.";
    public string Spin => spin;
    public ProviderScope Scope => scope;
    public int Count => history.Sum(y => y.Requests.Count);
    public string Coverage { get; } = string.Join(" | ", history.Select(y => $"FY{y.Year} {y.FetchedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC"));
    public string ProviderName { get; } = history.SelectMany(y => y.Requests).LastOrDefault()?.Provider ?? "";
    readonly Dictionary<string, string> stamps = history.ToDictionary(y => y.Year.ToString(CultureInfo.InvariantCulture),
        y => y.FetchedAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));

    public ProviderReport Filter(DateOnly today, string? service, string? status) =>
        ProviderAnalytics.Build(history, today, service, status);

    static string Money(decimal? amount) => amount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";
    static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    public CompetitiveTable Table(ProviderReport report, ProviderView view) => Source(report, view, null).All();

    public ProviderTableSource Source(ProviderView view, DateOnly today, string? service, string? status, string? identifier)
    {
        if (view is ProviderView.Requests or ProviderView.Expiring)
        {
            var rows = ProviderAnalytics.FilterRequests(history, service, status);
            if (view == ProviderView.Expiring)
                rows = ProviderAnalytics.ExpiringRequests(rows, today);
            return RequestSource(rows, identifier);
        }
        return Source(Filter(today, service, status), view, identifier);
    }

    static ProviderTableSource Indexed<T>(string[] columns, IReadOnlyList<T> records, Func<T, string[]> format) =>
        new(columns, records.Count, index => format(records[index]));

    static bool IdentifierMatches(string? term, string? ben, string? year, string? application, string? frn, string? providerSpin)
    {
        term = term?.Trim();
        if (string.IsNullOrEmpty(term))
            return true;
        if (term.StartsWith("BEN:", StringComparison.OrdinalIgnoreCase))
            return ben == term[4..].Trim();
        return new[] { ben, year, application, frn, providerSpin }.Any(value =>
            value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
    }

    ProviderTableSource RequestSource(IReadOnlyList<CompetitiveFrn> requests, string? identifier)
    {
        var rows = string.IsNullOrWhiteSpace(identifier) ? requests : requests.Where(r =>
            IdentifierMatches(identifier, r.Ben, r.Year, r.Application, r.Frn, r.Spin)).ToList();
        return Indexed(["BEN", "Applicant", "State", "FY", "Form 471", "FRN", "Provider", "SPIN", "Service", "Status",
            "Form 470", "Award date", "Contract end", "Pre-discount costs", "Requested funding", "Funded-request proxy", "Disbursed",
            "Source", "Coverage UTC", "Interpretation"], rows, r => new[] { r.Ben, r.Applicant, r.State, r.Year, r.Application, r.Frn, r.Provider, r.Spin,
                r.ServiceType, r.Status, r.Form470, UsacTimestamps.CalendarDate(r.ContractAwardDate), UsacTimestamps.CalendarDate(r.ContractEndDate),
                r.PreDiscountCost, r.FundingRequest, string.Equals(r.Status, "Funded", StringComparison.OrdinalIgnoreCase) ? r.FundingRequest : "",
                r.Disbursement, UsacSources.FundingRequest(r.Frn, r.Application), stamps[r.Year], Disclaimer }
                .Select(cell => cell ?? "").ToArray());
    }

    ProviderTableSource Source(ProviderReport report, ProviderView view, string? identifier)
    {
        if (view is ProviderView.Requests or ProviderView.Expiring)
            return RequestSource(view == ProviderView.Expiring ? report.Expiring : report.Requests, identifier);
        var (label, groups) = view switch
        {
            ProviderView.Applicants => ("BEN", report.Applicants),
            ProviderView.Years => ("FY", report.Years),
            ProviderView.Services => ("Service", report.Services),
            _ => throw new ArgumentOutOfRangeException(nameof(view))
        };
        var filtered = string.IsNullOrWhiteSpace(identifier) ? groups : groups.Where(g => IdentifierMatches(identifier,
            view == ProviderView.Applicants ? g.Key : null, view == ProviderView.Years ? g.Key : null, null, null, spin)).ToList();
        string[] extra = view == ProviderView.Applicants ? ["Applicant"] : [];
        var source = UsacSources.Record(UsacSources.FundingRequestDataset, "epc_organization_id", spin);
        return Indexed([label, .. extra, "SPIN", "Distinct BENs", "FRNs", "Funded FRNs", "Requested funding",
            "Funded-request proxy", "Disbursed", "Missing request amounts", "Source", "Coverage UTC", "Interpretation"], filtered, item =>
        {
            var t = item.Totals;
            string[] name = view == ProviderView.Applicants ? [item.Name] : [];
            return [item.Key, .. name, spin, Number(item.DistinctBens), Number(t.Requests), Number(t.FundedRequests),
                Money(t.RequestedFunding), Money(t.FundedRequestProxy), Money(t.Disbursed), Number(t.MissingFundingRequests),
                source, view == ProviderView.Years ? stamps[item.Key] : Coverage, Disclaimer];
        });
    }

    public static void Export(string path, CompetitiveTable table, CancellationToken ct = default)
    {
        ExportRows(path, new ProviderTableSource(table.Columns, table.Rows.Count, i => table.Rows[i]).RowsWithHeader, ct);
    }

    public static void Export(string path, ProviderTableSource source, CancellationToken ct = default) =>
        ExportRows(path, source.RowsWithHeader, ct);

    static void ExportRows(string path, IReadOnlyList<string[]> rows, CancellationToken ct)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".csv":
                DataExporter.WriteCsvAtomic(path, rows, ct);
                break;
            case ".xlsx":
                DataExporter.WriteExcel(path, rows, ct, "Provider history");
                break;
            default:
                throw new ArgumentException("Choose CSV or Excel.");
        }
    }
}
