using System.Globalization;

namespace ERateLookup.Core;

internal sealed record OpportunitySnapshot(WatchlistEntry Entry, SavedLookup? Filings, string? LastAttempt,
    Dictionary<string, string> Manufacturers, List<SavedChange> Revisions, FrnBaseline? Funding, List<SavedChange> FundingChanges);

public sealed record OpportunityItem(string Title, string Summary, string Detail, string Source,
    decimal? ConfirmedBalance, string SearchTerms, string Services = "");

public sealed record OpportunityMetric(string Label, string Value, string Explanation, IReadOnlyList<OpportunityItem> Items, bool IsForm470 = false);
public sealed record OpportunityPage(string Status, IReadOnlyList<OpportunityItem> Items, int Index, int Count);

/// <summary>Read-only, single-year projection of saved watchlist data. All clients use the same filters and date windows.</summary>
public sealed class OpportunityDashboard
{
    public const string Title = "Opportunity dashboard";
    public const string SearchHint = "District, BEN, service, manufacturer or ID";
    public const string MinimumHint = "Min confirmed C2 ($)";
    public const int PageSize = 20;
    static readonly (string Name, string[] Terms)[] ServiceGroups =
    [
        ("All services", []),
        ("Wireless / Wi-Fi", ["wireless", "wi-fi", "wifi", "access point", "wlan", "802.11"]),
        ("Switches", ["switch"]),
        ("Firewalls", ["firewall"]),
        ("Fiber / WAN", ["fiber", "fibre", "wide area network", "WAN"]),
        ("Cabling", ["cabling", "cable", "cat5e", "cat 5e", "cat6", "cat 6", "category 6", "structured wiring"]),
        ("Managed services", ["managed internal", "managed services", "MIBS"])
    ];
    public static IReadOnlyList<string> ServiceNames { get; } = ServiceGroups.Select(g => g.Name).ToArray();
    public string Heading
    {
        get;
    }
    public string Coverage
    {
        get;
    }
    public IReadOnlyList<OpportunityMetric> Metrics
    {
        get;
    }

    static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");
    static string Money(decimal amount) => amount.ToString("C2", Us);
    static string Day(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Unknown";
    static DateOnly? ParseDay(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    static string Observed(DateTimeOffset stamp) => stamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    static string DisplayName(params string?[] names) => names.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "Unnamed applicant";

    public static OpportunityDashboard Load(PortfolioStore store, CaliforniaDirectory directory, Watchlist list,
        string years, DateOnly today, CancellationToken ct = default)
    {
        var selected = PortfolioSession.ParseYears(years);
        if (selected.Count != 1)
            throw new ArgumentException("Enter one funding year to open the opportunity dashboard.");
        ct.ThrowIfCancellationRequested();
        var year = selected[0];
        var data = store.ReadOpportunities(list.Id, year, ct);
        if (data.Count == 0)
            throw new InvalidOperationException("Save at least one BEN to this watchlist to open the dashboard.");
        var budgets = directory.GetBudgets(data.Select(d => d.Entry.Ben), year, ct);
        return new OpportunityDashboard(list.Name, year, today, data, budgets, ct);
    }

    OpportunityDashboard(string name, int year, DateOnly today, List<OpportunitySnapshot> data,
        (string Updated, Dictionary<string, BudgetRow> Rows) budgets, CancellationToken ct)
    {
        var filings = new List<(OpportunityItem Item, DateOnly? Certified, DateOnly? Contract, bool Revised)>();
        var funded = new List<OpportunityItem>();
        var balances = new List<OpportunityItem>();
        foreach (var district in data)
        {
            ct.ThrowIfCancellationRequested();
            var entry = district.Entry;
            var budget = budgets.Rows.GetValueOrDefault(entry.Ben);
            decimal? confirmed = budget is not null && string.Equals(budget.ReportedStatus, "Confirmed", StringComparison.OrdinalIgnoreCase)
                && decimal.TryParse(budget.Available, NumberStyles.Number, CultureInfo.InvariantCulture, out var balance) ? balance : null;
            var budgetText = budget is null ? "C2 unavailable" : $"C2 {budget.ReportedStatus} · {BudgetRow.Money(budget.Available)} available";
            var saved = district.Filings;
            var identity = DisplayName(entry.Name, saved?.Filings.FirstOrDefault()?.Name, budget?.Name);
            var terms = $"{entry.Ben} {entry.Name} {entry.Tags} {budget?.Name} {budget?.City} {budget?.State}";
            var coverage = saved is null ? "Form 470 not saved" : $"Form 470 count {saved.Filings.Count} · Observed {Observed(saved.ObservedAt)}";
            if (district.LastAttempt is "Failed" or "Cancelled")
                coverage += $" · Last refresh {district.LastAttempt.ToLowerInvariant()}";
            balances.Add(new($"{identity} · BEN {entry.Ben}", budgetText,
                $"{budget?.Cycle} {budget?.City} {budget?.State} · {coverage}".Trim(' ', '·'),
                UsacSources.Record("6brt-5pbv", "ben", entry.Ben), confirmed, terms));

            if (saved is not null)
            {
                var revised = district.Revisions.Where(e => IsRfpChange(e.Change))
                    .Select(e => e.Change.Application).ToHashSet(StringComparer.Ordinal);
                foreach (var f in saved.Filings)
                {
                    var certified = ParseDay(f.Certified);
                    var contract = ParseDay(PortfolioInsights.ContractDate(f));
                    var rfp = revised.Contains(Form470Revisions.EventApplication(f.Number));
                    var services = string.Join(" · ", new[] { f.Nickname, f.Services, district.Manufacturers.GetValueOrDefault(f.Number) }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                    var item = new OpportunityItem($"{DisplayName(f.Name, identity)} · BEN {entry.Ben} · 470 #{f.Number}",
                        $"Allowable contract date {Day(contract)} · Certified {Day(certified)} · {budgetText}" + (rfp ? " · RFP change" : ""),
                        $"{services}\n{coverage}".Trim(), UsacSources.Application(FilingForm.Form470, f.Number), confirmed, terms + " " + services, f.Services);
                    filings.Add((item, certified, contract, rfp));
                }
            }

            if (district.Funding is { } baseline)
            {
                var events = district.FundingChanges.Where(e => e.Change.Application.StartsWith("FRN ", StringComparison.Ordinal)
                    && (e.Change.Kind == FrnSnapshot.NewKind || (e.Change.Kind == FrnSnapshot.StatusKind
                        && !IsFunded(e.Change.Before) && IsFunded(e.Change.After))))
                    .ToLookup(e => e.Change.Application);
                foreach (var frn in baseline.Frns.Where(f => IsFunded(f.FrnStatus)))
                {
                    var change = events["FRN " + frn.FundingRequestNumber].MaxBy(e => e.Sequence);
                    if (change is null)
                        continue;
                    funded.Add(new($"{DisplayName(frn.Name, identity)} · BEN {entry.Ben} · FRN {frn.FundingRequestNumber}",
                        $"Funded · Observed change {Observed(change.ObservedAt)} · {budgetText}",
                        $"Form 471 #{frn.ApplicationNumber} · Last checked {Observed(baseline.ObservedAt)}",
                        UsacSources.FundingRequest(frn.FundingRequestNumber, frn.ApplicationNumber), confirmed, terms + " " + frn.ApplicationNumber));
                }
            }
        }

        Heading = $"{name} · FY{year} · Watched BENs {data.Count}";
        var savedCount = data.Count(d => d.Filings is not null);
        var failed = data.Count(d => d.LastAttempt is "Failed" or "Cancelled");
        Coverage = $"Local snapshots · Today {Day(today)} · Form 470 coverage {savedCount}/{data.Count} · FRN coverage {data.Count(d => d.Funding is not null)}/{data.Count}"
            + (failed > 0 ? $" · {failed} failed or canceled 470 refreshes" : "")
            + (savedCount < data.Count ? " · Refresh watchlist with Form 470 to fill gaps." : "");
        var stamp = DateTimeOffset.TryParse(budgets.Updated, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var updated)
            ? Observed(updated) : budgets.Updated;
        var known = balances.Where(b => b.ConfirmedBalance.HasValue).ToList();
        var ordered = filings.OrderBy(f => f.Contract is null ? 2 : f.Contract < today ? 1 : 0)
            .ThenBy(f => f.Contract).ThenBy(f => f.Item.Title, StringComparer.OrdinalIgnoreCase).ToList();
        Metrics =
        [
            FormCount("All Form 470s", "Saved applications, upcoming dates first. Verify current RFP terms before acting.", ordered.Select(f => f.Item)),
            FormCount("Certified · 7 days", "Certification dates from " + Day(today.AddDays(-6)) + " through today, including earlier observations.",
                filings.Where(f => f.Certified >= today.AddDays(-6) && f.Certified <= today).OrderByDescending(f => f.Certified).Select(f => f.Item)),
            FormCount("RFP changes", "Unread changes to RFP fields on saved applications. Review Form 470 revisions for details.",
                ordered.Where(f => f.Revised).Select(f => f.Item)),
            FormCount("Contract · 30 days", "Allowable contract dates from today through " + Day(today.AddDays(29)) + ". Bid deadlines may differ.",
                ordered.Where(f => f.Contract >= today && f.Contract < today.AddDays(30)).Select(f => f.Item)),
            new("Newly funded", funded.Count.ToString("N0", Us), "Unread new or changed FRNs currently marked Funded. Verify the decision letter.", funded),
            new("Confirmed C2", known.Count == 0 ? "Unknown" : Money(known.Sum(b => b.ConfirmedBalance!.Value)),
                $"Available pre-discount balance for {known.Count}/{data.Count} BENs. Confirmed only. California snapshot · {stamp}",
                balances.OrderByDescending(b => b.ConfirmedBalance).ToList())
        ];
    }

    static bool IsFunded(string status) => status.Equals("Funded", StringComparison.OrdinalIgnoreCase);
    static bool IsRfpChange(FilingChange change) => Form470Revisions.IsChange(change)
        && change.Kind.Split(" · ")[^1] is "rfp_documents" or "rfp_identifier" or "service_request_rfp_attachment";

    static OpportunityMetric FormCount(string label, string description, IEnumerable<OpportunityItem> items)
    {
        var list = items.ToList();
        return new(label, list.Count.ToString("N0", Us), description, list, IsForm470: true);
    }

    public OpportunityPage Filter(int metric, string search, string minimum, int page = 0, int service = 0)
    {
        var query = search.Trim();
        decimal? floor = null;
        if (!string.IsNullOrWhiteSpace(minimum))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(minimum.Trim(), @"^\$?(?:(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:\.[0-9]*)?|\.[0-9]+)$")
                    || !decimal.TryParse(minimum.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands | NumberStyles.AllowCurrencySymbol, CultureInfo.GetCultureInfo("en-US"), out var amount))
                return new("Enter a nonnegative minimum in US dollars, e.g. $25,000.50.", [], 0, 1);
            floor = amount;
        }
        var group = Metrics[metric].IsForm470 ? ServiceGroups[service] : ServiceGroups[0];
        var rows = Metrics[metric].Items.Where(r => (floor is null || r.ConfirmedBalance >= floor)
            && (group.Terms.Length == 0 || group.Terms.Any(term => r.Services.Contains(term, StringComparison.OrdinalIgnoreCase)))
            && (r.Title.Contains(query, StringComparison.OrdinalIgnoreCase) || r.SearchTerms.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();
        var pages = Math.Max(1, (rows.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);
        var status = rows.Count == 0 ? "No matches in saved data." : $"Results {rows.Count} · Page {page + 1} of {pages}";
        return new(status, rows.Skip(page * PageSize).Take(PageSize).ToList(), page, pages);
    }
}
