using System.Globalization;

namespace ERateLookup.Core;

public sealed record CompetitiveFundingTotals(int Requests, int FundedRequests,
    decimal? PreDiscountCosts, decimal? RequestedFunding, decimal? FundedRequestProxy, decimal? Disbursed,
    int MissingFundingRequests, int MissingDisbursements);
public sealed record CompetitiveProviderSummary(int Year, string Spin, string Name, string ServiceType, CompetitiveFundingTotals Totals);
public sealed record CompetitiveEquipmentSummary(int Year, string Function, string Product, string Manufacturer, string Model,
    string FrnStatus, int LineCount, decimal? PreDiscountEligibleCost, int UnknownAmountCount);
public sealed record CompetitiveYearSummary(int Year, CompetitiveFundingTotals Totals, int LineCount, int UnmatchedLineCount);
public sealed record CompetitiveReport(IReadOnlyList<CompetitiveYearSummary> Years,
    IReadOnlyList<CompetitiveProviderSummary> Providers, IReadOnlyList<CompetitiveEquipmentSummary> Equipment,
    IReadOnlyList<CompetitiveFrn> Requests, IReadOnlyList<CompetitiveLine> Lines);

public static class CompetitiveAnalytics
{
    public const string FundingDisclaimer = "Form 471 records are applicant-reported, not bid tabulations or proof of award. Funded-request proxy is not an independently verified commitment. Missing amounts remain unknown. Equipment costs are pre-discount eligible costs; do not add them to FRN totals.";
    static bool Funded(CompetitiveFrn r) => string.Equals(r.Status?.Trim(), "Funded", StringComparison.OrdinalIgnoreCase);
    static string Value(string? value) => (value ?? "").Trim();
    static string Name(string? value) => string.IsNullOrWhiteSpace(value) ? "Unknown" : value.Trim();
    static string Key(string? value) => Value(value).ToUpperInvariant();
    static string Maker(CompetitiveLine l) => string.IsNullOrWhiteSpace(l.OtherManufacturer) || !string.Equals(l.Manufacturer, "Other", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(l.Manufacturer) ? Name(l.Manufacturer) : Name(l.OtherManufacturer);
    static decimal? Amount(string? text) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var x) && x >= 0 ? x : null;
    static (decimal? Sum, int Missing) Sum(IEnumerable<string> amounts)
    {
        decimal total = 0;
        int missing = 0;
        foreach (var value in amounts)
        {
            if (Amount(value) is decimal n)
                total += n;
            else
                missing++;
        }
        return (missing > 0 ? null : total, missing);
    }
    public static CompetitiveFundingTotals Totals(IEnumerable<CompetitiveFrn> rows)
    {
        var unique = rows.ToList();
        if (unique.Select(r => (r.Ben, r.Year, r.Application, r.Frn)).Distinct().Count() != unique.Count)
            throw new ArgumentException("Duplicate funding requests would inflate totals.", nameof(rows));
        var funded = unique.Where(Funded).ToList();
        var request = Sum(unique.Select(r => r.FundingRequest));
        var disbursed = Sum(unique.Select(r => r.Disbursement));
        return new(unique.Count, funded.Count, Sum(unique.Select(r => r.PreDiscountCost)).Sum,
            request.Sum, Sum(funded.Select(r => r.FundingRequest)).Sum, disbursed.Sum, request.Missing, disbursed.Missing);
    }

    public static CompetitiveReport Build(IEnumerable<CompetitiveYear> history)
    {
        var years = history.OrderBy(y => y.Year).ToList();
        if (years.Select(y => y.Year).Distinct().Count() != years.Count)
            throw new ArgumentException("Duplicate funding years.", nameof(history));
        if (years.SelectMany(y => y.Requests.Select(r => r.Ben).Concat(y.Lines.Select(l => l.Ben))).Distinct(StringComparer.Ordinal).Skip(1).Any())
            throw new ArgumentException("A competitive report is scoped to one BEN.", nameof(history));
        var annual = new List<CompetitiveYearSummary>();
        var providers = new List<CompetitiveProviderSummary>();
        var equipment = new List<CompetitiveEquipmentSummary>();
        foreach (var y in years)
        {
            if (y.Requests.Any(r => r.Year != y.Year.ToString(CultureInfo.InvariantCulture)) || y.Lines.Any(l => l.Year != y.Year.ToString(CultureInfo.InvariantCulture)))
                throw new ArgumentException("Record year differs from its snapshot.", nameof(history));
            var totals = Totals(y.Requests);
            var frns = y.Requests.ToDictionary(r => (r.Ben, r.Year, r.Application, r.Frn));
            if (y.Lines.Select(l => (l.Ben, l.Year, l.Application, l.Frn, l.Line)).Distinct().Count() != y.Lines.Count)
                throw new ArgumentException("Duplicate equipment lines would inflate costs.", nameof(history));
            string LineStatus(CompetitiveLine l) => frns.TryGetValue((l.Ben, l.Year, l.Application, l.Frn), out var r) ? Name(r.Status) : "Unmatched FRN";
            annual.Add(new(y.Year, totals, y.Lines.Count, y.Lines.Count(l => !frns.ContainsKey((l.Ben, l.Year, l.Application, l.Frn)))));
            foreach (var group in y.Requests.GroupBy(r => (Provider: Value(r.Spin).Length > 0 ? "SPIN:" + Value(r.Spin) : "NAME:" + Key(r.Provider), Service: Key(r.ServiceType))))
            {
                var first = group.First();
                providers.Add(new(y.Year, Value(first.Spin), Name(group.Select(r => r.Provider).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))), Name(first.ServiceType), Totals(group)));
            }
            foreach (var group in y.Lines.GroupBy(l => (Key(l.Function), Key(l.Product), Key(Maker(l)), Key(l.Model), Key(LineStatus(l)))))
            {
                var first = group.First();
                var costs = Sum(group.Select(l => l.EligibleCost));
                equipment.Add(new(y.Year, Name(first.Function), Name(first.Product), Maker(first), Name(first.Model), LineStatus(first), group.Count(), costs.Sum, costs.Missing));
            }
        }
        return new(annual, providers.OrderBy(x => x.Year).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.ServiceType, StringComparer.OrdinalIgnoreCase).ToList(),
            equipment.OrderBy(x => x.Year).ThenBy(x => x.Manufacturer, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Model, StringComparer.OrdinalIgnoreCase).ToList(), years.SelectMany(y => y.Requests).ToList(), years.SelectMany(y => y.Lines).ToList());
    }
}
