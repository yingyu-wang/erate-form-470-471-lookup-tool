using System.Globalization;

namespace ERateLookup.Core;

public sealed record CompetitiveTable(string[] Columns, IReadOnlyList<string[]> Rows);

/// <summary>Platform-neutral tables for the dashboard, search and exports.</summary>
public sealed class CompetitiveDashboard
{
    public const string Title = "Competitive intelligence";
    public static readonly string[] Views = ["Funding by year", "Providers", "Equipment", "FRN details", "Equipment line details"];
    public string Heading
    {
        get;
    }
    public string Coverage
    {
        get;
    }
    public CompetitiveReport Report
    {
        get;
    }
    public string Disclaimer => CompetitiveAnalytics.FundingDisclaimer;
    readonly string ben;

    public CompetitiveDashboard(string ben, string name, IReadOnlyList<CompetitiveYear> history)
    {
        this.ben = ben;
        Report = CompetitiveAnalytics.Build(history);
        Heading = $"{name} · BEN {ben} · FY{history.Min(y => y.Year)}–{history.Max(y => y.Year)}";
        Coverage = string.Join(" | ", history.OrderBy(y => y.Year).Select(y => $"FY{y.Year}: FRNs {y.RequestsFetchedAt:yyyy-MM-dd HH:mm} UTC; lines {y.LinesFetchedAt:yyyy-MM-dd HH:mm} UTC"));
    }
    static string Num(decimal? n) => n?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";
    static string Count(int n) => n.ToString(CultureInfo.InvariantCulture);
    static string[] FundingCells(CompetitiveFundingTotals t) => [Count(t.Requests), Count(t.FundedRequests), Num(t.PreDiscountCosts), Num(t.RequestedFunding), Num(t.FundedRequestProxy), Num(t.Disbursed), Count(t.MissingFundingRequests), Count(t.MissingDisbursements)];
    static readonly string[] FundingColumns = ["FRNs", "Funded FRNs", "FRN pre-discount costs", "Requested funding", "Funded-request proxy (not verified commitment)", "Disbursed", "Missing request amounts", "Missing disbursement amounts"];

    public CompetitiveTable Table(int view, string? filter = null)
    {
        string[] columns;
        IEnumerable<string[]> rows;
        switch (view)
        {
            case 0:
                columns = ["BEN", "FY", .. FundingColumns, "Line items", "Unmatched lines"];
                rows = Report.Years.Select(y => (string[])[ben, Count(y.Year), .. FundingCells(y.Totals), Count(y.LineCount), Count(y.UnmatchedLineCount)]);
                break;
            case 1:
                columns = ["BEN", "FY", "SPIN", "Provider", "Service", .. FundingColumns];
                rows = Report.Providers.Select(p => (string[])[ben, Count(p.Year), p.Spin, p.Name, p.ServiceType, .. FundingCells(p.Totals)]);
                break;
            case 2:
                columns = ["BEN", "FY", "Function", "Product", "Manufacturer", "Model", "FRN status", "Line count", "Pre-discount eligible line costs", "Missing cost amounts"];
                rows = Report.Equipment.Select(e => new[] { ben, Count(e.Year), e.Function, e.Product, e.Manufacturer, e.Model, e.FrnStatus, Count(e.LineCount), Num(e.PreDiscountEligibleCost), Count(e.UnknownAmountCount) });
                break;
            case 3:
                columns = ["BEN", "FY", "Form 471", "FRN", "Provider", "SPIN", "Service", "Status", "Establishing Form 470", "Contract award date", "Contract expiration date", "FRN pre-discount costs", "Requested funding", "Disbursed", "USAC source"];
                rows = Report.Requests.Select(r => new[] { r.Ben, r.Year, r.Application, r.Frn, r.Provider, r.Spin, r.ServiceType, r.Status, r.Form470, r.ContractAwardDate, r.ContractEndDate, r.PreDiscountCost, r.FundingRequest, r.Disbursement, UsacSources.FundingRequest(r.Frn, r.Application) });
                break;
            case 4:
                columns = ["BEN", "FY", "Form 471", "FRN", "Line", "Function", "Product", "Manufacturer", "Other manufacturer", "Model", "Unit", "Monthly qty", "One-time qty", "Pre-discount eligible cost", "USAC source"];
                rows = Report.Lines.Select(l => new[] { l.Ben, l.Year, l.Application, l.Frn, l.Line, l.Function, l.Product, l.Manufacturer, l.OtherManufacturer, l.Model, l.Unit, l.MonthlyQuantity, l.OneTimeQuantity, l.EligibleCost, UsacSources.Record(UsacSources.FundingRequestLineItemDataset, "form_471_line_item_number", l.Line) });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(view));
        }
        var text = filter?.Trim() ?? "";
        return new(columns, rows.Where(row => text.Length == 0 || row.Any(c => (c ?? "").Contains(text, StringComparison.OrdinalIgnoreCase))).Select(row => row.Select(c => c ?? "").ToArray()).ToList());
    }
    public string Trend()
    {
        var max = Report.Years.Max(y => y.Totals.RequestedFunding ?? 0m);
        return string.Join(Environment.NewLine, Report.Years.Select(y =>
        {
            if (y.Totals.RequestedFunding is not decimal amount)
                return $"FY{y.Year} · unknown";
            var length = max > 0 ? (int)Math.Round(20 * amount / max) : 0;
            return $"FY{y.Year} · {new string('■', length)} {amount.ToString("C0", CultureInfo.GetCultureInfo("en-US"))}";
        }));
    }
    public void Export(string path, int view, string? filter, CancellationToken ct = default)
    {
        var table = Table(view, filter);
        // Provenance and semantics are part of each row, not an easily lost sidecar.
        var result = new List<string[]> { (string[])[.. table.Columns, "Source coverage (UTC)", "Interpretation"] };
        result.AddRange(table.Rows.Select(r => (string[])[.. r, Coverage, Disclaimer]));
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".csv":
                DataExporter.WriteCsv(path, result, ct);
                break;
            case ".xlsx":
                DataExporter.WriteExcel(path, result, ct, "Competitive intelligence");
                break;
            default:
                throw new ArgumentException("Choose CSV or Excel.", nameof(path));
        }
    }
}
