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
