using ERateLookup.Core;
using Xunit;
namespace ERateLookup.Tests;

public sealed class CompetitiveDashboardTests
{
    [Fact]
    public void FiltersAndExportsTheSelectedViewWithSourceAndSemantics()
    {
        var now = DateTimeOffset.UtcNow;
        var frn = new CompetitiveFrn("144027", "2026", "app", "123", "Provider", "123456", "Internal Connections", "Funded", "", "", "", "100", "60", "");
        var line = new CompetitiveLine("144027", "2026", "app", "123", "123.001", "Wireless", "AP", "Cisco", "", "CW9174I", "Each", "", "1", "100");
        var view = new CompetitiveDashboard("144027", "Clovis", [new CompetitiveYear(2026, [frn], [line], now, now, false)]);
        Assert.Single(view.Table(2, "cw9174i").Rows); Assert.Empty(view.Table(2, "Aruba").Rows); Assert.Single(view.Table(4, "123.001").Rows);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        try { view.Export(path, 4, "123.001"); var text = File.ReadAllText(path); Assert.Contains("CW9174I", text); Assert.Contains("https://opendata.usac.org/resource/hbj5-2bpj.json", text); Assert.Contains("Interpretation", text); Assert.Contains("not bid tabulations", text); }
        finally { File.Delete(path); }
    }
}
