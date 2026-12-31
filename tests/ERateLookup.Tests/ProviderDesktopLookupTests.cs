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
}
