using Android.App;
using Android.Content;
using Android.Text;
using Android.Views;
using Android.Widget;
using ERateLookup.Core;

namespace ERateLookup.AndroidApp;

public sealed partial class PortfolioActivity
{
    async Task ShowDashboardAsync()
    {
        var list = listItems.FirstOrDefault(l => l.Id == ListId) ?? throw new InvalidOperationException("Select a watchlist first.");
        var year = years.Text ?? "";
        var token = operation!.Token;
        var dashboard = await Task.Run(() => OpportunityDashboard.Load(session.Store, directory, list, year, DateOnly.FromDateTime(DateTime.Today), token), token);
        if (destroyed || token.IsCancellationRequested)
            return;

        var scroll = new ScrollView(this);
        var panel = Column();
        panel.SetPadding(32, 12, 32, 24);
        scroll.AddView(panel);
        panel.AddView(Label(dashboard.Heading, 19));
        panel.AddView(Label(dashboard.Coverage, 14));
        var metrics = new Spinner(this) { ContentDescription = "Choose dashboard metric" };
        SetItems(metrics, dashboard.Metrics.Select(m => m.Label + " · " + m.Value));
        panel.AddView(metrics);
        var explanation = Label("", 14);
        panel.AddView(explanation);
        EditText Input(string hint, InputTypes type)
        {
            var input = new EditText(this) { Hint = hint, ContentDescription = hint, InputType = type };
            input.SetSingleLine(true);
            panel.AddView(input);
            return input;
        }
        var services = new Spinner(this) { ContentDescription = "Filter Form 470 services" };
        SetItems(services, OpportunityDashboard.ServiceNames);
        panel.AddView(services);
        var search = Input(OpportunityDashboard.SearchHint, InputTypes.ClassText);
        var minimum = Input(OpportunityDashboard.MinimumHint, InputTypes.ClassNumber | InputTypes.NumberFlagDecimal);
        var summary = Label("");
        var rows = Column();
        int current = 0;
        var previous = new Button(this) { Text = "Previous" };
        var next = new Button(this) { Text = "Next" };
        var clear = new Button(this) { Text = "Clear" };
        var actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var button in new[] { previous, next, clear })
        {
            button.SetAllCaps(false);
            actions.AddView(button, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        }
        panel.AddView(actions);
        panel.AddView(summary);
        panel.AddView(rows);

        void Render(int requested)
        {
            var index = Math.Max(0, metrics.SelectedItemPosition);
            explanation.Text = dashboard.Metrics[index].Explanation;
            services.Enabled = dashboard.Metrics[index].IsForm470;
            var view = dashboard.Filter(index, search.Text ?? "", minimum.Text ?? "", requested, Math.Max(services.SelectedItemPosition, 0));
            current = view.Index;
            previous.Enabled = current > 0;
            next.Enabled = current + 1 < view.Count;
            summary.Text = view.Status;
            rows.RemoveAllViews();
            foreach (var item in view.Items)
            {
                rows.AddView(Label(item.Title, 18));
                rows.AddView(Label(item.Summary));
                rows.AddView(Label(item.Detail, 14));
                var open = new Button(this) { Text = "USAC source ↗" };
                open.SetAllCaps(false);
                open.Click += (_, _) =>
                {
                    try { StartActivity(new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(item.Source))); }
                    catch (ActivityNotFoundException) { Toast.MakeText(this, "No browser available.", ToastLength.Short)?.Show(); }
                };
                rows.AddView(open);
            }
        }
        services.ItemSelected += (_, _) => Render(0);
        metrics.ItemSelected += (_, _) => Render(0);
        search.TextChanged += (_, _) => Render(0);
        minimum.TextChanged += (_, _) => Render(0);
        previous.Click += (_, _) => Render(current - 1);
        next.Click += (_, _) => Render(current + 1);
        clear.Click += (_, _) => { search.Text = ""; minimum.Text = ""; services.SetSelection(0); };
        Render(0);
        new AlertDialog.Builder(this)!.SetTitle(OpportunityDashboard.Title)!.SetView(scroll)!.SetPositiveButton("Close", (_, _) => { })!.Show();
    }
}

public sealed partial class PortfolioActivity
{
    async Task ShowCompetitiveAsync()
    {
        if (entries.SelectedItemPosition < 0 || entries.SelectedItemPosition >= entryItems.Count) throw new InvalidOperationException("Select a saved BEN first.");
        var entry = entryItems[entries.SelectedItemPosition]; var selectedYears = PortfolioSession.ParseYears(years.Text ?? "");
        if (selectedYears.Count != 1) throw new ArgumentException("Enter one ending funding year for five-year competitive history.");
        status.Text = "Loading five funding years from USAC…"; var token = operation!.Token;
        var dashboard = await session.CompetitiveHistoryAsync(entry.Ben, entry.Name, selectedYears[0], false, token);
        if (destroyed || token.IsCancellationRequested) return;
        var scroll = new ScrollView(this); var panel = Column(); panel.SetPadding(24, 8, 24, 16); scroll.AddView(panel);
        panel.AddView(Label(dashboard.Heading, 19)); panel.AddView(Label(dashboard.Disclaimer, 13)); panel.AddView(Label(dashboard.Coverage, 12)); panel.AddView(Label(dashboard.Trend(), 14));
        var views = new Spinner(this) { ContentDescription = "Competitive history view" }; SetItems(views, CompetitiveDashboard.Views); panel.AddView(views);
        var search = new EditText(this) { Hint = "Filter by FY, provider, model, FRN…", InputType = InputTypes.ClassText }; search.SetSingleLine(true); panel.AddView(search);
        var summary = Label(""); panel.AddView(summary); var rows = Column(); var prev = new Button(this) { Text = "Previous" }; var next = new Button(this) { Text = "Next" }; var csv = new Button(this) { Text = "Export filtered CSV" }; var excel = new Button(this) { Text = "Export filtered Excel" }; panel.AddView(prev); panel.AddView(next); panel.AddView(csv); panel.AddView(excel); panel.AddView(rows);
        int page = 0; const int pageSize = 25;
        void Render() { var table = dashboard.Table(Math.Max(0, views.SelectedItemPosition), search.Text); page = Math.Clamp(page, 0, Math.Max(0, (table.Rows.Count - 1) / pageSize)); rows.RemoveAllViews(); foreach (var r in table.Rows.Skip(page * pageSize).Take(pageSize)) { var text = Label(string.Join(" · ", table.Columns.Zip(r, (c, v) => c + ": " + (string.IsNullOrEmpty(v) ? "Unknown" : v))), 14); text.SetTextIsSelectable(true); rows.AddView(text); int index = Array.IndexOf(table.Columns, "FRN"); if (views.SelectedItemPosition == 3 && index >= 0) { var detail = new Button(this) { Text = "Equipment line details" }; var frn = r[index]; detail.Click += (_, _) => { views.SetSelection(4); search.Text = frn; }; rows.AddView(detail); } index = Array.IndexOf(table.Columns, "USAC source"); if (index >= 0 && System.Uri.TryCreate(r[index], UriKind.Absolute, out var uri) && uri.Scheme == "https") { var source = new Button(this) { Text = "USAC source" }; source.Click += (_, _) => { try { StartActivity(new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(uri.AbsoluteUri))); } catch (ActivityNotFoundException) { Toast.MakeText(this, "No browser available.", ToastLength.Short)?.Show(); } }; rows.AddView(source); } } summary.Text = $"{table.Rows.Count} records · page {page + 1}/{Math.Max(1, (table.Rows.Count + pageSize - 1) / pageSize)}"; prev.Enabled = page > 0; next.Enabled = (page + 1) * pageSize < table.Rows.Count; }
        views.ItemSelected += (_, _) => { page = 0; Render(); }; search.TextChanged += (_, _) => { page = 0; Render(); }; prev.Click += (_, _) => { page--; Render(); }; next.Click += (_, _) => { page++; Render(); };
        var dialog = new AlertDialog.Builder(this)!.SetTitle(CompetitiveDashboard.Title)!.SetView(scroll)!.SetPositiveButton("Close", (_, _) => { })!.Create()!;
        async Task Export(string extension) { var selected = Math.Max(0, views.SelectedItemPosition); var filter = search.Text; dialog.Dismiss(); await Run(async () => { var path = Path.Combine(CacheDir!.AbsolutePath, "competitive-" + Guid.NewGuid().ToString("N") + "." + extension); try { await Task.Run(() => dashboard.Export(path, selected, filter, operation!.Token)); operation!.Token.ThrowIfCancellationRequested(); pendingExport = path; var intent = new Intent(Intent.ActionCreateDocument); intent.AddCategory(Intent.CategoryOpenable); intent.SetType(AndroidBehavior.ExportContentType(extension)); intent.PutExtra(Intent.ExtraTitle, "E-rate-competitive-history." + extension); StartActivityForResult(intent, ExportRequest); } catch { pendingExport = null; throw; } finally { if (pendingExport != path) File.Delete(path); } }); }
        csv.Click += async (_, _) => await Export("csv"); excel.Click += async (_, _) => await Export("xlsx"); Render(); dialog.Show();
    }
}
