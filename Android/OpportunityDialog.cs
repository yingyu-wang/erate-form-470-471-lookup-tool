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
