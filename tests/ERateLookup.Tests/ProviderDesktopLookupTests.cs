using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public class ProviderDesktopLookupTests
{
    [Fact]
    public void ScheduledCommandQuotesNamesAndDoesNotSilentlyChooseYear()
    {
        Assert.Equal("ERateLookup.Cli.exe --watch --list 'Ying''s Schools' --fy 2027 --format text",
            ProviderDesktopLookup.ScheduledCheckCommand("Ying's Schools", "2027", true));
        Assert.Equal("ERateLookup.Cli --watch --list 'Ying'\"'\"'s Schools' --fy 2027 --format text",
            ProviderDesktopLookup.ScheduledCheckCommand("Ying's Schools", "2027", false));
        Assert.Equal("ERateLookup.Cli --watch --list='--Schools' --fy 2027 --format text", ProviderDesktopLookup.ScheduledCheckCommand("--Schools", "2027", false));
        Assert.Throws<ArgumentException>(() => ProviderDesktopLookup.ScheduledCheckCommand("Schools", "2026,2027", false));
        Assert.Throws<ArgumentException>(() => ProviderDesktopLookup.ScheduledCheckCommand("Bad\nName", "2027", true));
    }

    [Fact]
    public void LinkCellsUseColumnsRatherThanDisplayPositions()
    {
        var table = new CompetitiveTable(["Applicant", "BEN", "SPIN"], [["School", "1234", "143004812"]]);
        Assert.Equal("1234", ProviderDesktopLookup.Cell(table, table.Rows[0], "BEN"));
        Assert.Equal("143004812", ProviderDesktopLookup.Cell(table, table.Rows[0], "SPIN"));
        Assert.Null(ProviderDesktopLookup.Cell(table, table.Rows[0], "FRN"));
        Assert.Null(ProviderDesktopLookup.Cell(table, null, "BEN"));
    }

    [Fact]
    public void BenDrilldownDoesNotMatchNamesOrOtherIdentifiers()
    {
        var row = new CompetitiveFrn("123", "2026", "A", "1", "Provider", "143004812", "WAN", "Funded", "", "", "", "", "0", "")
        {
            Applicant = "School",
            State = "CA"
        };
        var other = row with { Ben = "456", Frn = "123", Applicant = "School 123" };
        var dashboard = new ProviderDashboard("143004812", new(2026, 2026), [new(2026, [row, other], DateTimeOffset.UtcNow, false)]);
        var exact = ProviderDesktopLookup.Table(dashboard, ProviderView.Requests, null, null, "BEN:123");
        Assert.Equal("123", Assert.Single(exact.Rows)[0]);
        Assert.Empty(ProviderDesktopLookup.Table(dashboard, ProviderView.Requests, null, null, "School").Rows);
        Assert.Equal(2020, ProviderDesktopLookup.BenHistoryEndYear(2016));
        Assert.Equal(2027, ProviderDesktopLookup.BenHistoryEndYear(2027));
    }

    [Fact]
    public void LargeSourceFormatsOnlyTheRequestedPageAndStreamsExportRows()
    {
        var formatted = 0;
        var source = new ProviderTableSource(["FRN"], 500_000, i =>
        {
            formatted++;
            return [i.ToString(System.Globalization.CultureInfo.InvariantCulture)];
        });
        Assert.Equal(500_000, source.Count);
        Assert.Equal(0, formatted);
        var page = source.Slice(150, 50);
        Assert.Equal(50, page.Rows.Count);
        Assert.Equal("150", page.Rows[0][0]);
        Assert.Equal("199", page.Rows[^1][0]);
        Assert.Equal(50, formatted);
        Assert.Equal(500_001, source.RowsWithHeader.Count);
        Assert.Equal("FRN", source.RowsWithHeader[0][0]);
        Assert.Equal(50, formatted);
        Assert.Equal("499999", source.RowsWithHeader[^1][0]);
        Assert.Equal(51, formatted);
    }

    [Fact]
    public void FiltersBeforePagingAndKeepsFullExportSource()
    {
        var row = new CompetitiveFrn("123", "2026", "A", "1", "Provider", "143004812", "WAN", "Funded", "", "", "", "", "0", "")
        {
            Applicant = "School",
            State = "CA"
        };
        var rows = Enumerable.Range(0, 200).Select(i => row with { Ben = i % 2 == 0 ? "123" : "456", Frn = i.ToString() }).ToList();
        var dashboard = new ProviderDashboard("143004812", new(2026, 2026), [new(2026, rows, DateTimeOffset.UtcNow, false)]);
        var source = ProviderDesktopLookup.Source(dashboard, ProviderView.Requests, "WAN", "Funded", "BEN:123");
        Assert.Equal(100, source.Count);
        var page = source.Slice(50, 10);
        Assert.Equal(10, page.Rows.Count);
        Assert.All(page.Rows, r => Assert.Equal("123", r[0]));
        Assert.Equal("100", page.Rows[0][5]);
        Assert.Equal(101, source.RowsWithHeader.Count);
        Assert.Equal("198", source.RowsWithHeader[^1][5]);
    }

    [Fact]
    public void EditedNameOrScopeDoesNotMatchCandidateSearch()
    {
        var scope = new ProviderScope(2026, 2026, "CA");
        Assert.True(ProviderDesktopLookup.CandidateMatches("Example", " Example ", scope, scope));
        Assert.False(ProviderDesktopLookup.CandidateMatches("Example", "Different", scope, scope));
        Assert.False(ProviderDesktopLookup.CandidateMatches("Example", "Example", scope, scope with { State = "ALL" }));
        Assert.False(ProviderDesktopLookup.CandidateMatches(null, "Example", scope, scope));
    }

    [Fact]
    public void ExplicitExportFormatRejectsMismatchedSavePath()
    {
        Assert.Equal("provider.csv", ProviderDesktopLookup.ValidateExportPath("provider.csv", ".csv"));
        Assert.Throws<ArgumentException>(() => ProviderDesktopLookup.ValidateExportPath("provider.xlsx", ".csv"));
        Assert.Throws<ArgumentException>(() => ProviderDesktopLookup.ValidateExportPath("provider.csv", ".xlsx"));
    }

    [Fact]
    public void ExportCancellationPreservesExistingFiles()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var table = new CompetitiveTable(["BEN"], [["123"]]);
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            foreach (var extension in new[] { "csv", "xlsx" })
            {
                var path = Path.Combine(dir.FullName, "existing." + extension);
                File.WriteAllText(path, "previous");
                Assert.Throws<OperationCanceledException>(() => ProviderDashboard.Export(path, table, cts.Token));
                Assert.Equal("previous", File.ReadAllText(path));
            }
        }
        finally { dir.Delete(true); }
    }
}
