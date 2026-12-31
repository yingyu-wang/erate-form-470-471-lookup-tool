using System.Globalization;

namespace ERateLookup.Core;

public enum ProviderView
{
    Applicants, Years, Services, Expiring, Requests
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

    public CompetitiveTable Table(ProviderReport report, ProviderView view)
    {
        if (view is ProviderView.Requests or ProviderView.Expiring)
        {
            var rows = view == ProviderView.Expiring ? report.Expiring : report.Requests;
            return new(["BEN", "Applicant", "State", "FY", "Form 471", "FRN", "Provider", "SPIN", "Service", "Status",
                "Form 470", "Award date", "Contract end", "Pre-discount costs", "Requested funding", "Funded-request proxy", "Disbursed",
                "Source", "Coverage UTC", "Interpretation"],
                rows.Select(r => new[] { r.Ben, r.Applicant, r.State, r.Year, r.Application, r.Frn, r.Provider, r.Spin,
                    r.ServiceType, r.Status, r.Form470, UsacTimestamps.CalendarDate(r.ContractAwardDate), UsacTimestamps.CalendarDate(r.ContractEndDate),
                    r.PreDiscountCost, r.FundingRequest, string.Equals(r.Status, "Funded", StringComparison.OrdinalIgnoreCase) ? r.FundingRequest : "",
                    r.Disbursement, UsacSources.FundingRequest(r.Frn, r.Application), stamps[r.Year], Disclaimer }
                    .Select(cell => cell ?? "").ToArray()).ToList());
        }

        var (label, groups) = view switch
        {
            ProviderView.Applicants => ("BEN", report.Applicants),
            ProviderView.Years => ("FY", report.Years),
            ProviderView.Services => ("Service", report.Services),
            _ => throw new ArgumentOutOfRangeException(nameof(view))
        };
        string[] extra = view == ProviderView.Applicants ? ["Applicant"] : [];
        var source = UsacSources.Record(UsacSources.FundingRequestDataset, "epc_organization_id", spin);
        var table = new List<string[]>();
        foreach (var item in groups)
        {
            var t = item.Totals;
            string[] name = view == ProviderView.Applicants ? [item.Name] : [];
            table.Add([item.Key, .. name, spin, Number(item.DistinctBens), Number(t.Requests), Number(t.FundedRequests),
                Money(t.RequestedFunding), Money(t.FundedRequestProxy), Money(t.Disbursed), Number(t.MissingFundingRequests),
                source, view == ProviderView.Years ? stamps[item.Key] : Coverage, Disclaimer]);
        }
        return new([label, .. extra, "SPIN", "Distinct BENs", "FRNs", "Funded FRNs", "Requested funding",
            "Funded-request proxy", "Disbursed", "Missing request amounts", "Source", "Coverage UTC", "Interpretation"], table);
    }

    public static void Export(string path, CompetitiveTable table, CancellationToken ct = default)
    {
        var rows = new List<string[]> { table.Columns };
        rows.AddRange(table.Rows);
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
