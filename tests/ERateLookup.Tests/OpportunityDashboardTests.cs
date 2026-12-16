using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public sealed class OpportunityDashboardTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory().FullName;
    readonly HttpClient http = new();
    readonly CaliforniaDirectory directory;
    readonly PortfolioStore store;
    readonly Watchlist list;
    readonly LookupKey key = new("001", 2027, FilingForm.Form470);
    static readonly DateOnly Today = new(2026, 12, 31);
    static readonly DateTimeOffset Now = new(2026, 12, 31, 13, 0, 0, TimeSpan.Zero);

    public OpportunityDashboardTests()
    {
        store = new PortfolioStore(folder);
        directory = new CaliforniaDirectory(http, folder);
        list = store.CreateList("West");
        store.SaveEntry(list.Id, new(key.Ben, "Hill district", "West coast"));
    }

    OpportunityDashboard Load() => OpportunityDashboard.Load(store, directory, list, "2027", Today);

    static Filing Form(string number, string certified = "2026-12-31", string contract = "2027-01-01") =>
        new(number, "001", "Hillside", "Upgrade", certified, "Wireless", "", "Certified", contract);

    void Save(params Filing[] forms) => store.SaveLive(key, store.BeginObservation(), new([.. forms], Now, false));

    [Fact]
    public void DateRangesIncludeTodayAndCrossYearsWithoutTreatingUnknownAsUpcoming()
    {
        Save(Form("1", "2026-12-25", "2027-01-29T00:00:00.000"), Form("2", "2026-12-24", "2027-01-30"),
            Form("3", "2027-01-01", "2026-12-30"), Form("4", "", "Unknown"), Form("5", contract: "2026-12-31"));
        var dashboard = Load();
        Assert.Equal(5, dashboard.Metrics[0].Items.Count);
        Assert.Equal(new[] { "5", "1" }, dashboard.Metrics[1].Items.Select(item => item.Title.Split('#').Last()));
        Assert.Equal(new[] { "5", "1" }, dashboard.Metrics[3].Items.Select(item => item.Title.Split('#').Last()));
        Assert.Equal(UsacSources.Application(FilingForm.Form470, "5"), dashboard.Metrics[0].Items[0].Source);
        Assert.Empty(dashboard.Metrics[2].Items);
    }

    [Fact]
    public void BalancesCountEachBenOnceAndPreserveForecastUnknownAndZero()
    {
        Save(Form("11"), Form("12"));
        foreach (var ben in new[] { "002", "003", "004", "005", "006" })
            store.SaveEntry(list.Id, new(ben, "", ""));
        BudgetRow Budget(string ben, string? amount, string version = "Confirmed") =>
            new() { Ben = ben, Name = "Schools", State = "CA", Cycle = "FY2026-2030", Available = amount, Version = version };
        directory.Replace([], [Budget("001", "124.50"), Budget("002", "10000", "Forecast"), Budget("003", "0"),
            Budget("004", null), Budget("005", "50", "Preliminary"), Budget("999", "500")], Now);
        var dashboard = Load();
        Assert.Equal("$124.50", dashboard.Metrics[5].Value);
        Assert.Contains("2/6", dashboard.Metrics[5].Explanation);
        Assert.Equal(6, dashboard.Metrics[5].Items.Count);
        Assert.Contains("Forecast", Assert.Single(dashboard.Filter(5, "002", "").Items).Summary);
        Assert.Equal(2, dashboard.Filter(5, "", "0").Items.Count);
        Assert.Single(dashboard.Filter(5, "", "124.50").Items);
        Assert.Equal(2, dashboard.Filter(0, "WEST coast", "124.50").Items.Count);
        Assert.Empty(dashboard.Filter(0, "Wireless", "125").Items);
        Assert.Contains("nonnegative", dashboard.Filter(0, "", "-5").Status);
    }

    [Fact]
    public void RfpFieldsCountOnceAndManufacturerUsesCurrentVersion()
    {
        Save(Form("10"), Form("11"));
        void Revisions(string flag, string maker)
        {
            UsacRow Row(string number, string manufacturer, string version = "Current") =>
                new()
                {
                    Number = number,
                    Ben = key.Ben,
                    Version = version,
                    ServiceRequestId = "1",
                    Manufacturer = manufacturer,
                    RfpIdentifier = number == "10" ? flag : "false",
                    RfpAttachmentCount = number == "10" && flag == "true" ? "1" : "0"
                };
            store.SaveForm470Revisions(key, store.BeginObservation(),
                new([Row("10", maker), Row("10", "Old vendor", "Original"), Row("11", maker)], Now, false));
        }
        Revisions("false", "One");
        Assert.Empty(Load().Metrics[2].Items);
        Revisions("true", "Two");
        var dashboard = Load();
        Assert.Contains("#10", Assert.Single(dashboard.Metrics[2].Items).Title);
        Assert.Empty(dashboard.Filter(0, "Old vendor", "").Items);
        Assert.Equal(2, dashboard.Filter(0, "two", "").Items.Count);
        Assert.Single(Load().Metrics[2].Items);
        store.Acknowledge(key, long.MaxValue);
        Assert.Empty(Load().Metrics[2].Items);
    }

    [Fact]
    public void NewlyFundedRequiresUnreadChangeAndCurrentFundedStatus()
    {
        void SaveFrns(params string[] statuses) => store.SaveFrns(key, store.BeginObservation(),
            new(statuses.Select((s, i) => new UsacRow { Number = "100", Ben = key.Ben, FundingRequestNumber = $"9{i}", Status = s }).ToList(), Now, false));
        SaveFrns("Funded", "Pending");
        Assert.Empty(Load().Metrics[4].Items);
        SaveFrns("Funded", "Funded", "Funded");
        Assert.Equal(2, Load().Metrics[4].Items.Count);
        SaveFrns("Funded", "Denied", "Funded");
        Assert.Equal(UsacSources.FundingRequest("92", "100"), Assert.Single(Load().Metrics[4].Items).Source);
        store.AcknowledgeFrns(key, long.MaxValue);
        Assert.Empty(Load().Metrics[4].Items);
    }

    [Fact]
    public void OnlySelectedWatchlistAndYearAppearAndFailedRefreshKeepsSavedData()
    {
        var other = store.CreateList("Other");
        store.SaveEntry(other.Id, new("009", "Other district", ""));
        store.SaveLive(key with { Ben = "009" }, store.BeginObservation(), new([Form("9") with { Ben = "009" }], Now, false));
        store.SaveLive(key with { Year = 2026 }, store.BeginObservation(), new([Form("1")], Now, false));
        var empty = Load();
        Assert.Equal("Unknown", empty.Metrics[5].Value);
        Assert.Empty(empty.Metrics[0].Items);
        Assert.Contains("coverage 0/1", empty.Coverage);
        Save(Form("42"));
        var earlier = store.BeginObservation();
        store.RecordOutcome(key, store.BeginObservation(), "Failed");
        store.RecordOutcome(key, earlier, "Success");
        var dashboard = Load();
        Assert.Contains("failed", dashboard.Coverage);
        Assert.Contains("#42", Assert.Single(dashboard.Metrics[0].Items).Title);
        Assert.Throws<ArgumentException>(() => OpportunityDashboard.Load(store, directory, list, "2026,2027", Today));
        Assert.Throws<OperationCanceledException>(() => OpportunityDashboard.Load(store, directory, list, "2027", Today, new CancellationToken(true)));
    }

    [Fact]
    public void OnlyCertifiedRowsEnterMetricsAndTheSavedBaselineStaysIntact()
    {
        Save(Form("1") with { Status = "Canceled" }, Form("2") with { Status = "certified" });
        var dashboard = Load();
        foreach (var index in new[] { 0, 1, 3 })
            Assert.Contains("#2", Assert.Single(dashboard.Metrics[index].Items).Title);
        Assert.Equal(2, store.Read(key)!.Filings.Count);
    }

    [Fact]
    public void ServiceShortcutsMatchOnlyServiceTextAndLeaveBudgetRowsAvailable()
    {
        Save(Form("1") with { Services = "Wi-Fi access points" }, Form("2") with { Services = "Switches", Nickname = "Wireless" });
        var dashboard = Load();
        var wireless = OpportunityDashboard.ServiceNames.ToList().IndexOf("Wireless / Wi-Fi");
        Assert.Contains("#1", Assert.Single(dashboard.Filter(0, "", "", service: wireless).Items).Title);
        Assert.Empty(dashboard.Filter(0, "Switches", "", service: wireless).Items);
        Assert.Single(dashboard.Filter(5, "", "", service: wireless).Items);
    }

    [Fact]
    public void SearchAcrossPagesKeepsWholeWatchlistTotals()
    {
        Save(Enumerable.Range(0, 21).Select(i => Form($"88{i:D2}")).ToArray());
        var dashboard = Load();
        Assert.Equal(20, dashboard.Filter(0, "wireLESS", "").Items.Count);
        Assert.Single(dashboard.Filter(0, "", "", 1).Items);
        var result = dashboard.Filter(0, "8820", "", 1);
        Assert.Equal(0, result.Index);
        Assert.Contains("8820", Assert.Single(result.Items).Title);
        Assert.Equal("21", dashboard.Metrics[0].Value);
    }

    public void Dispose()
    {
        http.Dispose();
        Directory.Delete(folder, true);
    }
}
