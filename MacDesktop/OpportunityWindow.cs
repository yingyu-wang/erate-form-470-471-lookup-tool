using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ERateLookup.Core;

namespace ERateLookup.MacDesktop;

public sealed partial class PortfolioWindow
{
    async Task ShowDashboardAsync()
    {
        var list = lists.SelectedItem as Watchlist ?? throw new InvalidOperationException("Select a watchlist first.");
        var year = years.Text ?? "";
        var token = operation!.Token;
        var dashboard = await Task.Run(() => OpportunityDashboard.Load(session.Store, directory, list, year, DateOnly.FromDateTime(DateTime.Today), token), token);
        if (!closed && !token.IsCancellationRequested)
            await new OpportunityWindow(dashboard).ShowDialog(this);
    }
}

public sealed class OpportunityWindow : Window
{
    readonly OpportunityDashboard dashboard;
    readonly ComboBox services = new() { ItemsSource = OpportunityDashboard.ServiceNames, SelectedIndex = 0, Width = 180 };
    readonly TextBox search = new() { PlaceholderText = OpportunityDashboard.SearchHint, Width = 310 };
    readonly TextBox minimum = new() { PlaceholderText = OpportunityDashboard.MinimumHint, Width = 185 };
    readonly TextBlock explanation = Label(""), status = Label("");
    readonly StackPanel results = new() { Spacing = 8 };
    readonly ScrollViewer viewer = new();
    readonly List<Button> cards = [];
    readonly Button previous = new() { Content = "Previous" }, next = new() { Content = "Next" };
    readonly IBrush accent = Brush.Parse("#08675F");
    readonly IBrush ink = Brush.Parse("#13364A");
    int selected, page;

    public OpportunityWindow(OpportunityDashboard dashboard)
    {
        this.dashboard = dashboard;
        Title = OpportunityDashboard.Title;
        FontFamily = new FontFamily(OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial");
        Width = 1120;
        Height = 760;
        MinWidth = 860;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Background = Brush.Parse("#F1F6F7");
        Foreground = ink;
        var root = new Grid { Margin = new(24), RowDefinitions = new("Auto,Auto,Auto,Auto,Auto,*,Auto"), RowSpacing = 12 };
        Content = root;
        void Add(Control control, int row)
        {
            Grid.SetRow(control, row);
            root.Children.Add(control);
        }

        Add(Label(dashboard.Heading, 24, true), 0);
        Add(Label(dashboard.Coverage), 1);
        var metrics = new Grid { ColumnDefinitions = new("*,*,*,*,*,1.45*"), ColumnSpacing = 8 };
        foreach (var metric in dashboard.Metrics)
        {
            var index = cards.Count;
            var stack = new StackPanel { Spacing = 5 };
            stack.Children.Add(Label(metric.Value, index == dashboard.Metrics.Count - 1 ? 19 : 23, true));
            stack.Children.Add(Label(metric.Label, 13));
            var card = new Button
            {
                Content = stack,
                Padding = new(12),
                CornerRadius = new(8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            Avalonia.Automation.AutomationProperties.SetName(card, metric.Label + " " + metric.Value);
            card.Click += (_, _) => { selected = index; Render(0); };
            Grid.SetColumn(card, index);
            metrics.Children.Add(card);
            cards.Add(card);
        }
        Add(metrics, 2);
        Add(explanation, 3);
        var fields = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        Avalonia.Automation.AutomationProperties.SetName(services, "Filter Form 470 services");
        fields.Children.Add(services);
        fields.Children.Add(search);
        fields.Children.Add(minimum);
        var clear = new Button { Content = "Clear filters" };
        clear.Click += (_, _) => { search.Text = ""; minimum.Text = ""; services.SelectedIndex = 0; };
        fields.Children.Add(clear);
        ToolTip.SetTip(fields, "Filters apply to detail rows. Cards show the whole watchlist.");
        Add(fields, 4);
        viewer.Content = results;
        Add(viewer, 5);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        footer.Children.Add(previous);
        footer.Children.Add(next);
        footer.Children.Add(status);
        Add(footer, 6);
        previous.Click += (_, _) => Render(page - 1);
        next.Click += (_, _) => Render(page + 1);
        services.SelectionChanged += (_, _) => Render(0);
        search.TextChanged += (_, _) => Render(0);
        minimum.TextChanged += (_, _) => Render(0);
        Render(0);
    }

    static TextBlock Label(string text, double size = 14, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        VerticalAlignment = VerticalAlignment.Center
    };

    void Render(int requestedPage)
    {
        for (var i = 0; i < cards.Count; i++)
        {
            cards[i].Background = i == selected ? accent : Brushes.White;
            cards[i].Foreground = i == selected ? Brushes.White : ink;
        }
        explanation.Text = dashboard.Metrics[selected].Explanation;
        services.IsEnabled = dashboard.Metrics[selected].IsForm470;
        var view = dashboard.Filter(selected, search.Text ?? "", minimum.Text ?? "", requestedPage, Math.Max(services.SelectedIndex, 0));
        page = view.Index;
        previous.IsEnabled = page > 0;
        next.IsEnabled = page + 1 < view.Count;
        status.Text = view.Status;
        viewer.Offset = Vector.Zero;
        results.Children.Clear();
        if (view.Items.Count == 0)
            results.Children.Add(Label(view.Status, 16, true));
        foreach (var item in view.Items)
        {
            var row = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 14 };
            var content = new StackPanel { Spacing = 4 };
            content.Children.Add(Label(item.Title, 16, true));
            var summary = Label(item.Summary, 14, true);
            summary.Foreground = accent;
            content.Children.Add(summary);
            content.Children.Add(Label(item.Detail, 13));
            row.Children.Add(content);
            var source = new Button { Content = "USAC source ↗", VerticalAlignment = VerticalAlignment.Center };
            source.Click += (_, _) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Source) { UseShellExecute = true }); }
                catch (Exception ex) when (AppExceptions.IsOperational(ex)) { status.Text = ex.Message; }
            };
            Grid.SetColumn(source, 1);
            row.Children.Add(source);
            results.Children.Add(new Border { Child = row, Background = Brushes.White, Padding = new(16, 12), CornerRadius = new(8) });
        }
    }
}
