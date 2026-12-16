using ERateLookup.Core;
using ERateLookup.Desktop;
using Xunit;

namespace ERateLookup.Desktop.Tests;

public sealed class OpportunityFormTests
{
    [Fact]
    public void DashboardSwitchesMetricsAndClearsFilters()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var dir = Directory.CreateTempSubdirectory();
            try
            {
                using var http = new HttpClient();
                var directory = new CaliforniaDirectory(http, dir.FullName);
                var store = new PortfolioStore(dir.FullName);
                var list = store.CreateList("West");
                store.SaveEntry(list.Id, new("123", "Example", ""));
                var key = new LookupKey("123", 2027, FilingForm.Form470);
                var filing = new Filing("27001", "123", "Example", "", "2026-12-15", "Wireless", "");
                store.SaveLive(key, store.BeginObservation(), new([filing], DateTimeOffset.UtcNow, false));
                using var form = new OpportunityForm(OpportunityDashboard.Load(store, directory, list, "2027", new(2026, 12, 15)));
                form.Show();
                var root = Assert.IsType<TableLayoutPanel>(form.Controls[0]);
                var grid = Assert.Single(root.Controls.OfType<DataGridView>());
                Assert.Equal(1, grid.Rows.Count);
                var metrics = Assert.Single(root.Controls.OfType<TableLayoutPanel>());
                var contract = metrics.Controls.OfType<Button>().Single(b => b.Text.Contains("Contract"));
                contract.PerformClick();
                Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
                metrics.Controls.OfType<Button>().Single(b => b.Text.Contains("Certified")).PerformClick();
                Assert.Equal(1, grid.Rows.Count);
                var fields = root.Controls.OfType<FlowLayoutPanel>().Single(p => p.Controls.OfType<TextBox>().Any());
                var services = Assert.Single(fields.Controls.OfType<ComboBox>());
                services.SelectedItem = "Switches";
                Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
                services.SelectedItem = "Wireless / Wi-Fi";
                Assert.Equal(1, grid.Rows.Count);
                fields.Controls.OfType<TextBox>().First().Text = "Fiber";
                Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
                fields.Controls.OfType<Button>().Single().PerformClick();
                Assert.Equal(1, grid.Rows.Count);
                Assert.Equal(0, services.SelectedIndex);
                Assert.Contains("27001", grid.Rows[0].Cells[0].Value?.ToString());
            }
            catch (Exception ex) { failure = ex; }
            finally { dir.Delete(true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(failure);
    }
}
