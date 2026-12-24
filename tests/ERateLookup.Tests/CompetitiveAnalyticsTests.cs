using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public class CompetitiveAnalyticsTests
{
    static CompetitiveFrn Frn(string frn, string status, string amount, string disbursed) => new("144027", "2026", "app", frn, "Development Group", "123", "Internal Connections", status, "", "", "", "100", amount, disbursed);
    static CompetitiveLine Line(string frn, string id, string amount) => new("144027", "2026", "app", frn, id, "Wireless", "Access Point", "Cisco", "", "CW9174I", "Each", "", "1", amount);
    static CompetitiveYear Year(CompetitiveFrn[] frns, CompetitiveLine[] lines) => new(2026, frns, lines, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, false);

    [Fact]
    public void DoesNotRepeatFundingForMultipleLinesAndSeparatesStatuses()
    {
        var report = CompetitiveAnalytics.Build([Year([Frn("a", "Funded", "60", "10"), Frn("b", "Pending", "50", "")], [Line("a", "a.1", "20"), Line("a", "a.2", "80"), Line("b", "b.1", "50")])]);
        var yearly = Assert.Single(report.Years);
        Assert.Equal(2, yearly.Totals.Requests);
        Assert.Equal(110m, yearly.Totals.RequestedFunding);
        Assert.Equal(60m, yearly.Totals.FundedRequestProxy);
        Assert.Null(yearly.Totals.Disbursed);
        Assert.Equal(1, yearly.Totals.MissingDisbursements);
        Assert.Equal(110m, Assert.Single(report.Providers).Totals.RequestedFunding);
        Assert.Equal(100m, Assert.Single(report.Equipment, x => x.FrnStatus == "Funded").PreDiscountEligibleCost);
        Assert.Equal(50m, Assert.Single(report.Equipment, x => x.FrnStatus == "Pending").PreDiscountEligibleCost);
    }
    [Fact]
    public void MissingAmountsAndUnmatchedLinesRemainVisible()
    {
        var report = CompetitiveAnalytics.Build([Year([Frn("a", "Funded", "", "")], [Line("missing", "missing.1", "")])]);
        var yearly = Assert.Single(report.Years);
        Assert.Equal(1, yearly.UnmatchedLineCount);
        Assert.Null(yearly.Totals.FundedRequestProxy);
        var equipment = Assert.Single(report.Equipment);
        Assert.Equal("Unmatched FRN", equipment.FrnStatus);
        Assert.Null(equipment.PreDiscountEligibleCost);
    }
    [Fact]
    public void DuplicateRequestsAndLinesAreRejected()
    {
        var frn = Frn("a", "Funded", "60", "0"); var line = Line("a", "a.1", "100");
        Assert.Throws<ArgumentException>(() => CompetitiveAnalytics.Build([Year([frn, frn], [])]));
        Assert.Throws<ArgumentException>(() => CompetitiveAnalytics.Build([Year([frn], [line, line])]));
    }
}
