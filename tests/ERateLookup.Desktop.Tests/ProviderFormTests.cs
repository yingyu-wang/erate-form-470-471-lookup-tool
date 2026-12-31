using System.Reflection;
using ERateLookup.Core;
using ERateLookup.Desktop;
using Xunit;

namespace ERateLookup.Desktop.Tests;

public sealed class ProviderFormTests
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private)!.GetValue(target)!;

    static void RunAction(ProviderForm form, string name)
    {
        var action = new Func<Task>(() => (Task)typeof(ProviderForm).GetMethod(name, Private)!.Invoke(form, null)!);
        var task = (Task)typeof(ProviderForm).GetMethod("Run", Private)!.Invoke(form, [action])!;
        var expires = DateTime.UtcNow.AddSeconds(10);
        while (!task.IsCompleted && DateTime.UtcNow < expires)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        Assert.True(task.IsCompleted);
        task.GetAwaiter().GetResult();
    }

    [Fact]
    public void ProviderViewRendersAndDrillsIntoBenWithoutNewQuery()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var dir = Directory.CreateTempSubdirectory();
            try
            {
                using var http = new HttpClient();
                using var client = new UsacClient(http, dir.FullName);
                var row = new CompetitiveFrn("144027", "2026", "47101", "901", "Provider", "143004812", "WAN", "Funded",
                    "", "", "", "", "1000", "")
                { Applicant = "School", State = "CA" };
                var other = row with { Ben = "144028", Frn = "902", Applicant = "Other school" };
                var dashboard = new ProviderDashboard("143004812", new(2026, 2026), [new(2026, [row, other], DateTimeOffset.UtcNow, false)]);
                using var form = new ProviderForm(new(client, new PortfolioStore(dir.FullName)));
                form.Show();
                typeof(ProviderForm).GetField("dashboard", Private)!.SetValue(form, dashboard);
                RunAction(form, "RefreshViewAsync");
                var grid = Field<DataGridView>(form, "grid");
                Assert.Equal(2, grid.Rows.Count);
                Assert.Equal("144027", grid.Rows[0].Cells[0].Value);
                grid.CurrentCell = grid.Rows[0].Cells[0];
                RunAction(form, "DrillDownAsync");
                Assert.Equal((int)ProviderView.Requests, Field<ComboBox>(form, "views").SelectedIndex);
                Assert.Equal("BEN:144027", Field<TextBox>(form, "identifier").Text);
                Assert.Single(grid.Rows.Cast<DataGridViewRow>());
                Assert.Equal("144027", grid.Rows[0].Cells[0].Value);
                Assert.Equal("901", grid.Rows[0].Cells[5].Value);
                Field<TextBox>(form, "fundingStatus").Text = "Denied";
                RunAction(form, "RefreshViewAsync");
                Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
                form.Close();
            }
            catch (Exception ex) { failure = ex; }
            finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); dir.Delete(true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(failure);
    }
}
