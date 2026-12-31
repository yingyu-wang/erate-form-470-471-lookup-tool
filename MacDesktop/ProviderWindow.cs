using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ERateLookup.Core;

namespace ERateLookup.MacDesktop;

public sealed partial class PortfolioWindow
{
    Task ShowProviderAsync() => new ProviderWindow(session).ShowDialog(this);

    async Task CopyScheduledCheckAsync()
    {
        var list = lists.SelectedItem as Watchlist ?? throw new InvalidOperationException("Select a watchlist first.");
        var clipboard = Clipboard ?? throw new InvalidOperationException("Clipboard unavailable.");
        await clipboard.SetTextAsync(ProviderDesktopLookup.ScheduledCheckCommand(list.Name, years.Text ?? "", false));
        status.Text = "Copied shell command. Install the CLI on PATH and schedule one daily check; see docs/ALERTS.md.";
    }
}

public sealed class ProviderWindow : Window
{
    const int PageSize = 50;
    readonly PortfolioSession session;
    readonly TextBox query = Field("SPIN or provider name", 235), years = Field("FY range", 115),
        state = Field("CA or ALL", 70), service = Field("Service contains", 160), fundingStatus = Field("Status contains", 145), identifier = Field("BEN / FRN", 130);
    readonly ComboBox candidates = new() { Width = 470 }, views = new() { ItemsSource = ProviderDashboard.Views, SelectedIndex = 0, Width = 220 };
    readonly CheckBox refresh = new() { Content = "Refresh USAC" };
    readonly TextBlock coverage = Label(ProviderDashboard.Disclaimer), status = Label("");
    readonly StackPanel results = new() { Spacing = 5 };
    readonly ScrollViewer viewer = new();
    readonly Button previous = new() { Content = "Previous" }, next = new() { Content = "Next" };
    readonly List<Control> gated = [];
    ProviderDashboard? dashboard;
    ProviderScope? candidateScope;
    string? candidateTerm;
    ProviderTableSource? source;
    CompetitiveTable? table;
    CancellationTokenSource? operation;
    bool closed;
    int page;

    public ProviderWindow(PortfolioSession session, string? initialSpin = null, int? endingYear = null)
    {
        this.session = session;
        Title = ProviderDashboard.Title; Width = 1190; Height = 820; MinWidth = 850; MinHeight = 550; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var scope = ProviderScope.Default(DateTimeOffset.Now);
        years.Text = endingYear is int y ? $"{Math.Max(2016, y - 4)}-{y}" : $"{scope.FirstYear}-{scope.LastYear}";
        state.Text = initialSpin is null ? "CA" : ProviderScope.Nationwide; query.Text = initialSpin ?? "";
        var root = new Grid { Margin = new(16), RowDefinitions = new("Auto,Auto,Auto,Auto,Auto,*,Auto"), RowSpacing = 8 }; Content = root;
        void Add(Control c, int row) { Grid.SetRow(c, row); root.Children.Add(c); }
        Button Action(string title, Func<Task> action, bool gate = true)
        {
            var b = new Button { Content = title, Margin = new(0, 0, 6, 6) }; b.Click += async (_, _) => { if (gate) await Run(action); else await action(); };
            if (gate) gated.Add(b); return b;
        }
        Task Do(Action a) { a(); return Task.CompletedTask; }
        Add(new TextBlock { Text = ProviderDashboard.Title, FontSize = 22, FontWeight = FontWeight.SemiBold }, 0);
        Add(Row(query, Label("FY range"), years, Label("State (ALL = nationwide)"), state, refresh,
            Action("Search", SearchAsync), Action("Cancel", () => Do(() => operation?.Cancel()), false)), 1);
        Add(Row(candidates, Action("Open selected SPIN", LoadCandidateAsync)), 2);
        Add(coverage, 3);
        Add(Row(views, service, fundingStatus, identifier, Action("Apply filters", RefreshViewAsync),
            Action("Export filtered CSV", () => ExportAsync(".csv")), Action("Export filtered Excel", () => ExportAsync(".xlsx"))), 4);
        viewer.Content = results; Add(viewer, 5); Add(Row(previous, next, status), 6);
        gated.AddRange([query, years, state, refresh, candidates, views, service, fundingStatus, identifier, previous, next, results]);
        views.SelectionChanged += async (_, _) => await Run(RefreshViewAsync);
        previous.Click += (_, _) => Render(page - 1); next.Click += (_, _) => Render(page + 1);
        Closed += (_, _) => { closed = true; operation?.Cancel(); };
        if (initialSpin is not null) Opened += async (_, _) => await Run(SearchAsync);
        Render(0);
    }

    static TextBox Field(string hint, double width) => new() { PlaceholderText = hint, Width = width, Margin = new(0, 0, 6, 6) };
    static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new(0, 4, 6, 6) };
    static WrapPanel Row(params Control[] controls) { var row = new WrapPanel(); foreach (var c in controls) row.Children.Add(c); return row; }
    ProviderScope Scope() => ProviderScope.Parse((years.Text ?? "").Trim(), state.Text ?? "", DateTimeOffset.Now);
    async Task Run(Func<Task> action)
    {
        if (operation is not null) return;
        using var cts = new CancellationTokenSource(); operation = cts;
        foreach (var c in gated) c.IsEnabled = false;
        try { await action(); }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { if (!closed) status.Text = "Canceled."; }
        catch (OperationCanceledException ex) { AppLog.Error(ex, "Provider lookup timeout"); if (!closed) status.Text = "Provider lookup timed out or the service interrupted the request. Retry with a narrower scope."; }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Provider lookup"); if (!closed) status.Text = ex.Message; }
        finally { operation = null; if (!closed) { foreach (var c in gated) c.IsEnabled = true; UpdatePager(); } }
    }
    async Task SearchAsync()
    {
        var term = (query.Text ?? "").Trim(); var scope = Scope(); candidates.ItemsSource = null; candidateScope = null; candidateTerm = null;
        dashboard = null; source = null; Render(0); coverage.Text = ProviderDashboard.Disclaimer;
        status.Text = "Searching provider history…";
        if (UsacClient.IsSpin(term)) { await LoadAsync(term, scope); return; }
        if (term.Length == 0 || term.All(char.IsAsciiDigit)) throw new ArgumentException("Enter a nine-digit SPIN or at least two characters of a provider name.");
        var result = await session.FindProvidersAsync(term, scope, refresh.IsChecked == true, operation!.Token);
        if (closed || operation!.IsCancellationRequested) return;
        candidateScope = scope; candidateTerm = term; candidates.ItemsSource = result.Data; candidates.SelectedIndex = result.Data.Count == 0 ? -1 : 0;
        status.Text = result.Data.Count == 0 ? "No matching provider names in this scope." : $"{result.Data.Count} distinct SPIN(s); choose a provider and open it.";
    }
    async Task LoadCandidateAsync()
    {
        if (candidates.SelectedItem is not ProviderCandidate candidate || candidateScope is null || !ProviderDesktopLookup.CandidateMatches(candidateTerm, query.Text, candidateScope, Scope()))
            throw new InvalidOperationException("Search names again after changing the name or scope, then choose a SPIN.");
        await LoadAsync(candidate.Spin, candidateScope);
    }
    async Task LoadAsync(string spin, ProviderScope scope)
    {
        dashboard = null; source = null; Render(0); status.Text = "Loading complete FRN history…";
        var loaded = await session.ProviderHistoryAsync(spin, scope, refresh.IsChecked == true, operation!.Token);
        if (closed || operation!.IsCancellationRequested) return;
        dashboard = loaded; coverage.Text = $"{loaded.ProviderName} · SPIN {loaded.Spin} · {loaded.Scope.State} · {loaded.Count} FRNs\n{loaded.Coverage}\n{ProviderDashboard.Disclaimer}";
        await RefreshViewAsync();
    }
    async Task RefreshViewAsync()
    {
        if (dashboard is null) { source = null; Render(0); return; }
        var loaded = dashboard;
        var view = (ProviderView)Math.Max(0, views.SelectedIndex);
        var serviceFilter = service.Text; var statusFilter = fundingStatus.Text; var idFilter = identifier.Text;
        var token = operation?.Token ?? CancellationToken.None;
        source = null;
        Render(0);
        status.Text = "Preparing filtered history…";
        var prepared = await Task.Run(() => ProviderDesktopLookup.Source(loaded, view, serviceFilter, statusFilter, idFilter), token);
        token.ThrowIfCancellationRequested();
        if (closed) return;
        source = prepared;
        Render(0);
    }
    void Render(int requested)
    {
        results.Children.Clear(); table = null;
        if (source is not null)
        {
            page = Math.Clamp(requested, 0, Math.Max(0, (source.Count - 1) / PageSize));
            table = source.Slice(page * PageSize, PageSize);
            viewer.Offset = Vector.Zero;
            foreach (var row in table.Rows)
            {
                var panel = new StackPanel { Spacing = 4 };
                panel.Children.Add(Label(string.Join("  ·  ", table.Columns.Zip(row, (column, value) => column + ": " + (string.IsNullOrEmpty(value) ? "Unknown" : value)))));
                var links = new WrapPanel();
                if (ProviderDesktopLookup.Cell(table, row, "BEN") is { } ben && ben.All(char.IsAsciiDigit))
                {
                    var name = ProviderDesktopLookup.Cell(table, row, "Applicant") ?? ben;
                    var openBen = new Button { Content = "Open BEN history" };
                    openBen.Click += async (_, _) => await Run(() => OpenBenAsync(ben, name)); links.Children.Add(openBen);
                    if (views.SelectedIndex != (int)ProviderView.Requests)
                    {
                        var details = new Button { Content = "FRN details for BEN" };
                        details.Click += async (_, _) => await Run(async () => { identifier.Text = "BEN:" + ben; views.SelectedIndex = (int)ProviderView.Requests; await RefreshViewAsync(); }); links.Children.Add(details);
                    }
                }
                if (Uri.TryCreate(ProviderDesktopLookup.Cell(table, row, "Source"), UriKind.Absolute, out var uri) && uri.Scheme == "https")
                {
                    var source = new Button { Content = "USAC source" };
                    source.Click += async (_, _) => await Run(() => { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); return Task.CompletedTask; });
                    links.Children.Add(source);
                }
                panel.Children.Add(links);
                results.Children.Add(new Border { Child = panel, Padding = new(8), BorderThickness = new(0, 0, 0, 1), BorderBrush = Brushes.Gray });
            }
            status.Text = $"{source.Count} records · page {page + 1}/{Math.Max(1, (source.Count + PageSize - 1) / PageSize)} · blank amounts are unknown";
        }
        else { page = 0; status.Text = "Enter a provider name or SPIN."; }
        UpdatePager();
    }
    void UpdatePager() { previous.IsEnabled = operation is null && page > 0; next.IsEnabled = operation is null && source is not null && (page + 1) * PageSize < source.Count; }
    async Task OpenBenAsync(string ben, string name)
    {
        if (dashboard is null) return;
        status.Text = $"Loading BEN {ben} competitive history…";
        var view = await session.CompetitiveHistoryAsync(ben, name, ProviderDesktopLookup.BenHistoryEndYear(dashboard.Scope.LastYear), false, operation!.Token);
        if (!closed && !operation!.IsCancellationRequested) await new CompetitiveWindow(view, session).ShowDialog(this);
        if (!closed) Render(page);
    }
    async Task ExportAsync(string extension)
    {
        if (dashboard is null || source is null) throw new InvalidOperationException("Load provider history first.");
        var snapshot = source;
        using var file = await StorageProvider.SaveFilePickerAsync(new()
        {
            Title = "Export provider history",
            SuggestedFileName = $"Provider-{dashboard.Spin}{extension}",
            DefaultExtension = extension.TrimStart('.'),
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(extension == ".csv" ? "CSV" : "Excel") { Patterns = ["*" + extension] }]
        });
        if (file is null) return;
        var path = ProviderDesktopLookup.ValidateExportPath(file.TryGetLocalPath() ?? throw new IOException("Choose a local file."), extension);
        await Task.Run(() => ProviderDashboard.Export(path, snapshot, operation!.Token), operation!.Token);
        if (!closed) status.Text = $"Exported {snapshot.Count} filtered records.";
    }
}
