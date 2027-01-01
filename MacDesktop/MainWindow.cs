using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using ERateLookup.Core;
using Ellipse = Avalonia.Controls.Shapes.Ellipse;
namespace ERateLookup.MacDesktop;

public sealed class MainWindow : Window
{
    private readonly TextBox customer = new() { PlaceholderText = "BEN or California customer name", MinWidth = 280 };
    private readonly ComboBox year = new() { Width = 95 };
    private readonly ComboBox form = new() { Width = 115 };
    private readonly ComboBox theme = new() { Width = 135 };
    private readonly Button search = Button("Search"), refresh = Button("Refresh live"), choose = Button("Check selected customer");
    private readonly Button open = Button("Open selected PDF"), revisions = Button("Form 470 revisions"), export = Button("Export selected (CSV / Excel / JSON)");
    private readonly Button saveBen = Button("Add BEN to watchlist");
    private readonly Button saveMatches = Button("Add selected BENs to watchlist");
    private readonly TextBlock matchSelection = Text("");
    private readonly Button all = Button("Select all"), none = Button("Unselect all"), sync = Button("Refresh CA directory / budgets"), windowInfo = Button("Form 471 window info");
    private readonly TextBlock status = Text("Enter a BEN or customer name. Funding year defaults to 2027.");
    private readonly TextBlock budget = Text("Loading California data…"), windowNotice = Text(""), selection = Text("0 selected"), detail = Text("");
    private readonly TextBlock eyebrow = Text("ERATE WORKSPACE  ·  PUBLIC USAC DATA");
    private readonly TextBlock heading = Text("E-rate filing lookup");
    private readonly TextBlock subtitle = Text("Find published Form 470 and Form 471 applications by BEN or California district.");
    private readonly TextBlock customerLabel = Text("BEN or customer name"), resultLabel = Text("MATCHING FILINGS"), themeLabel = Text("Theme");
    private readonly ListBox matches = new() { Height = 120, SelectionMode = SelectionMode.Multiple };
    private readonly StackPanel matchPanel = new() { Spacing = 8, IsVisible = false };
    private readonly DataGrid grid = new() { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Extended, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, MinHeight = 180 };
    private readonly Border headerCard = new() { CornerRadius = new CornerRadius(18), Padding = new Thickness(22), Margin = new Thickness(0, 0, 0, 14) };
    private readonly Border searchCard = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 8) };
    private readonly Border budgetCard = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 10) };
    private readonly Border resultsCard = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(12) };
    private readonly Grid root = new() { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,*,Auto,Auto,Auto,Auto"), Margin = new Thickness(28) };
    private readonly List<Button> buttons = [];
    private readonly Button portfolio = Button("Saved BENs / Watchlists");
    private readonly List<TextBlock> themeLabels = [];
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer typing = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly UsacClient client;
    private readonly CaliforniaDirectory directory;
    private readonly FilingWindow windows;
    private readonly LookupViewModel screen;
    private readonly string portfolioDirectory;
    private string selectedName = "";
    private readonly string themePath;
    private Bitmap? backdrop;
    private List<Filing> results = [];
    private string selectedBen = "";
    private int selectedYear = 2027;
    private FilingForm selectedForm = FilingForm.Form470;
    private bool busy, syncing, complete, force;
    private bool? hasCycle470;
    private DateTimeOffset fetched;
    private bool ready;
    private readonly DataGridTextColumn numberColumn = new() { Header = "Form 470", Binding = new Binding("Number"), Width = new DataGridLength(120) };
    private readonly DataGridTextColumn servicesColumn = new() { Header = "Requested services", Binding = new Binding("Services"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) };

    public MainWindow(bool refreshOnOpen = true)
    {
        Title = "E-rate · Form 470 / 471 Lookup"; Width = 1320; Height = 900; MinWidth = 480; MinHeight = 360;
        FontFamily = new FontFamily(OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial"); FontSize = 14;
        var cache = OperatingSystem.IsMacOS() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "ERateLookup", "cache") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ERateLookup", "cache");
        portfolioDirectory = Path.GetDirectoryName(cache)!;
        client = new(http, cache); directory = new(http, cache); directory.LoadSeedIfEmpty(); windows = new(http, cache); screen = new(client, directory, windows, LookupSurface.Avalonia);
        themePath = Path.Combine(Path.GetDirectoryName(cache)!, "theme.txt");
        using (var asset = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("mint-glass-background.png")) if (asset is not null) backdrop = new Bitmap(asset);
        year.ItemsSource = Enumerable.Range(2016, 12).Reverse().ToList(); year.SelectedItem = 2027;
        form.ItemsSource = new[] { "Form 470", "Form 471" }; form.SelectedIndex = 0;
        theme.ItemsSource = new[] { "Mint Glass", "Midnight", "Classic" };
        eyebrow.FontSize = 11; eyebrow.FontWeight = FontWeight.Bold; eyebrow.Tag = "accent";
        heading.FontSize = 30; heading.FontWeight = FontWeight.Bold;
        subtitle.Tag = customerLabel.Tag = resultLabel.Tag = themeLabel.Tag = "muted";
        resultLabel.FontSize = 11; resultLabel.FontWeight = FontWeight.Bold;
        themeLabels.AddRange([eyebrow, heading, subtitle, customerLabel, resultLabel, themeLabel]);
        var saved = "Midnight"; try { if (File.Exists(themePath)) saved = File.ReadAllText(themePath).Trim(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        theme.SelectedItem = new[] { "Mint Glass", "Midnight", "Classic" }.Contains(saved) ? saved : "Midnight";
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24 };
        var intro = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        intro.Children.Add(eyebrow); intro.Children.Add(heading); intro.Children.Add(subtitle);
        header.Children.Add(intro);
        var orbit = OrbitGraphic(); Grid.SetColumn(orbit, 1); header.Children.Add(orbit);
        headerCard.Child = header; Add(headerCard, 0);
        var input = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto"), ColumnSpacing = 12 };
        var field = new StackPanel { Spacing = 5 }; field.Children.Add(customerLabel); field.Children.Add(customer); input.Children.Add(field);
        AddInput(input, year, "Funding year", 1); AddInput(input, form, "Form", 2);
        Grid.SetColumn(search, 3); search.VerticalAlignment = VerticalAlignment.Bottom; input.Children.Add(search);
        Grid.SetColumn(refresh, 4); refresh.VerticalAlignment = VerticalAlignment.Bottom; input.Children.Add(refresh);
        searchCard.Child = input; Add(searchCard, 1);
        status.FontWeight = FontWeight.Bold; status.Margin = new Thickness(0, 0, 0, 10); status.Tag = "accent"; themeLabels.Add(status); Add(status, 2);
        budgetCard.Child = budget; Add(budgetCard, 3);
        matchPanel.Children.Add(Text($"Select districts to save · {(OperatingSystem.IsMacOS() ? "Command (⌘)" : "Ctrl")}/Shift for multiple")); matchPanel.Children.Add(matches);
        var matchActions = new WrapPanel(); matchActions.Children.Add(choose); matchActions.Children.Add(saveMatches); matchActions.Children.Add(matchSelection); matchPanel.Children.Add(matchActions); Add(matchPanel, 4);
        grid.Columns.Add(numberColumn);
        grid.Columns.Add(new DataGridTextColumn { Header = "Certified date", Binding = new Binding("Certified"), Width = new DataGridLength(125) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Status", Binding = new Binding("Status"), Width = new DataGridLength(145) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Customer", Binding = new Binding("Name"), Width = new DataGridLength(270) });
        grid.Columns.Add(servicesColumn);
        var resultContent = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 8 };
        var resultHeading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(4, 0, 4, 2) };
        Grid.SetColumn(selection, 1); selection.Margin = new Thickness(8, 0); resultHeading.Children.Add(resultLabel); resultHeading.Children.Add(selection);
        Grid.SetRow(resultHeading, 0); resultContent.Children.Add(resultHeading);
        Grid.SetRow(grid, 1); resultContent.Children.Add(grid); resultsCard.Child = resultContent; Add(resultsCard, 5);
        Add(detail, 6);
        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 8) };
        actions.Children.Add(portfolio);
        portfolio.Click += async (_, _) => { try { await new PortfolioWindow(client, Path.GetDirectoryName(cache)!, directory, windows).ShowDialog(this); } catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Portfolio"); await MessageAsync(ex.Message); } };
        actions.Children.Add(saveBen);
        saveBen.Click += async (_, _) => await AddBenToWatchlistAsync();
        foreach (var b in new[] { open, revisions, all, none, export, sync, windowInfo }) { buttons.Add(b); actions.Children.Add(b); }
        actions.Children.Add(themeLabel); actions.Children.Add(theme); Add(actions, 7);
        Add(Text($"Filing cache: 2 hours. Refresh live bypasses it. Names search the local California directory.\nHold {(OperatingSystem.IsMacOS() ? "Command (⌘)" : "Ctrl")} to select individual rows; Shift selects a range. USAC data may lag EPC submissions."), 8); Add(windowNotice, 9);
        Content = new ScrollViewer { Content = root, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        buttons.AddRange(new[] { search, refresh, choose }); ApplyTheme(); ready = true;
        search.Click += async (_, _) => await SearchAsync(false); refresh.Click += async (_, _) => await SearchAsync(true); choose.Click += async (_, _) => await ChooseAsync();
        matches.DoubleTapped += async (_, _) => await ChooseAsync();
        matches.SelectionChanged += (_, _) => UpdateMatchSelection(); saveMatches.Click += async (_, _) => await AddMatchesToWatchlistAsync();
        customer.TextChanged += (_, _) => { typing.Stop(); if (!busy) { Reset("Customer changed. Search again."); typing.Start(); } }; typing.Tick += (_, _) => { typing.Stop(); Suggest(); };
        customer.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; await SearchAsync(false); } };
        year.SelectionChanged += async (_, _) => { if (!ready || busy) return; Reset("Funding year changed. Search again."); await WindowNoticeAsync(true); };
        form.SelectionChanged += async (_, _) => { if (!ready || busy) return; selectedForm = form.SelectedIndex == 1 ? FilingForm.Form471 : FilingForm.Form470; numberColumn.Header = $"Form {(int)selectedForm}"; servicesColumn.Header = selectedForm == FilingForm.Form471 ? "Service category" : "Requested services"; Reset("Form type changed. Search again."); await WindowNoticeAsync(true); };
        grid.SelectionChanged += (_, _) => UpdateSelection(); all.Click += (_, _) => { grid.SelectedItems.Clear(); foreach (var row in results) grid.SelectedItems.Add(row); }; none.Click += (_, _) => grid.SelectedItems.Clear();
        open.Click += async (_, _) => await OpenAsync(); revisions.Click += async (_, _) => await ShowRevisionsAsync(); grid.DoubleTapped += async (_, _) => await OpenAsync(); export.Click += async (_, _) => await ExportAsync(); sync.Click += async (_, _) => await SyncAsync(true); windowInfo.Click += async (_, _) => await WindowNoticeAsync(true);
        theme.SelectionChanged += (_, _) => { if (!ready) return; ApplyTheme(); try { File.WriteAllText(themePath, theme.SelectedItem as string ?? "Mint Glass"); } catch (IOException) { } catch (UnauthorizedAccessException) { } };
        Opened += async (_, _) => { FitToWorkingArea(); budget.Text = "California directory / C2 snapshot: " + directory.LastUpdated; if (refreshOnOpen && directory.NeedsRefresh) await SyncAsync(false); };
        Closed += (_, _) => { typing.Stop(); lifetime.Cancel(); client.Dispose(); http.Dispose(); backdrop?.Dispose(); }; UpdateSelection();
    }
    private static Button Button(string text) => new() { Content = text, Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 8, 6) };
    private static TextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
    private void Add(Control control, int row) { Grid.SetRow(control, row); root.Children.Add(control); }
    private void FitToWorkingArea()
    {
        var screen = Screens.ScreenFromVisual(this) ?? Screens.Primary;
        if (screen is null)
            return;
        var maxWidth = Math.Max(320, screen.WorkingArea.Width / RenderScaling - 24);
        var maxHeight = Math.Max(320, screen.WorkingArea.Height / RenderScaling - 48);
        MinWidth = Math.Min(1024, maxWidth);
        MinHeight = Math.Min(700, maxHeight);
        Width = Math.Min(Width, maxWidth);
        Height = Math.Min(Height, maxHeight);
    }
    private void AddInput(Grid grid, Control control, string label, int column)
    { var p = new StackPanel { Spacing = 5, Margin = new Thickness(10, 0, 0, 0) }; var caption = Text(label); caption.Tag = "muted"; caption.FontSize = 11; caption.FontWeight = FontWeight.Bold; themeLabels.Add(caption); p.Children.Add(caption); p.Children.Add(control); Grid.SetColumn(p, column); grid.Children.Add(p); }
    private static Grid OrbitGraphic()
    {
        var graphic = new Grid { Width = 148, Height = 112, IsHitTestVisible = false };
        graphic.Children.Add(new Ellipse { Width = 106, Height = 106, Stroke = Brush.Parse("#3AD9EA"), StrokeThickness = 1.2, Opacity = 0.24, Fill = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        graphic.Children.Add(new Ellipse { Width = 82, Height = 82, Stroke = Brush.Parse("#3AD9EA"), StrokeThickness = 1.4, Opacity = 0.42, Fill = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        graphic.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Brush.Parse("#C7F36A"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 19, 0, 0) });
        var mark = new StackPanel { Spacing = 0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        mark.Children.Add(new TextBlock { Text = "E-rate", FontSize = 17, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center });
        mark.Children.Add(new TextBlock { Text = "FORM 470  ·  471", FontSize = 7, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center });
        graphic.Children.Add(mark);
        return graphic;
    }
    private void ApplyTheme()
    {
        var name = theme.SelectedItem as string ?? "Midnight"; var dark = name == "Midnight";
        var foreground = Brush.Parse(dark ? "#EDF5FA" : "#173E35");
        var muted = Brush.Parse(dark ? "#A4B7CA" : "#5B7069");
        var accent = Brush.Parse(dark ? "#3AD9EA" : "#1E6852");
        var surface = Brush.Parse(dark ? "#13233A" : "#FFFFFF");
        var fieldSurface = Brush.Parse(dark ? "#18273B" : "#FFFFFF");
        var border = Brush.Parse(dark ? "#2A3F5E" : "#C0DCD0");
        RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Foreground = foreground;
        Background = name == "Mint Glass" && backdrop is not null ? new ImageBrush(backdrop) { Stretch = Stretch.UniformToFill } : Brush.Parse(dark ? "#0B1220" : "#F5F6F7");
        headerCard.Background = searchCard.Background = resultsCard.Background = surface;
        budgetCard.Background = Brush.Parse(dark ? "#10243B" : name == "Classic" ? "#FFFFFF" : "#DDF4FCF8");
        foreach (var card in new[] { headerCard, searchCard, budgetCard, resultsCard })
        {
            card.BorderBrush = border;
            card.BorderThickness = new Thickness(1);
        }
        foreach (var label in themeLabels)
            label.Foreground = label.Tag as string == "accent" ? accent : label.Tag as string == "muted" ? muted : foreground;
        budget.Foreground = foreground; selection.Foreground = muted; detail.Foreground = muted; matchSelection.Foreground = muted;
        windowNotice.Foreground = accent;
        customer.Background = fieldSurface; customer.Foreground = foreground; customer.BorderBrush = border;
        year.Background = form.Background = theme.Background = matches.Background = fieldSurface;
        year.Foreground = form.Foreground = theme.Foreground = matches.Foreground = foreground;
        var buttons = new[] { portfolio, search, refresh, choose, saveBen, saveMatches, open, revisions, all, none, export, sync, windowInfo };
        foreach (var button in buttons)
        {
            button.Background = fieldSurface;
            button.Foreground = foreground;
            button.BorderBrush = border;
        }
        search.Background = accent; search.Foreground = Brush.Parse(dark ? "#0B1220" : "#FFFFFF");
        saveBen.Background = open.Background = Brush.Parse(dark ? "#C7F36A" : "#E7F5D0");
        saveBen.Foreground = open.Foreground = Brush.Parse(dark ? "#0B1220" : "#173E35");
        grid.Background = fieldSurface; grid.Foreground = foreground; grid.BorderBrush = border;
        budget.FontWeight = FontWeight.Bold; budget.FontSize = 15;
    }
    private void Reset(string message)
    { complete = false; results = []; grid.ItemsSource = null; selectedBen = ""; selectedName = ""; hasCycle470 = null; matches.ItemsSource = null; matchPanel.IsVisible = false; status.Text = message; budget.Text = "Choose a customer to view its C2 budget."; UpdateSelection(); UpdateMatchSelection(); }
    private void UpdateSelection()
    {
        selection.Text = $"{grid.SelectedItems.Count} of {results.Count} selected";
        detail.Text = RevisionDetail(grid.SelectedItem as Filing);
        all.IsEnabled = none.IsEnabled = !busy && complete && results.Count > 0;
        export.IsEnabled = !busy && complete; open.IsEnabled = revisions.IsEnabled = !busy && grid.SelectedItems.Count > 0;
        saveBen.IsEnabled = !busy && selectedBen.Length > 0;
    }
    private void SetBusy(bool value)
    { busy = value; customer.IsEnabled = year.IsEnabled = form.IsEnabled = search.IsEnabled = refresh.IsEnabled = matches.IsEnabled = !value; grid.IsEnabled = !value; UpdateSelection(); UpdateMatchSelection(); }
    private void UpdateMatchSelection()
    { var count = matches.SelectedItems?.Count ?? 0; matchSelection.Text = $"{count} selected"; saveMatches.IsEnabled = !busy && matchPanel.IsVisible && count > 0; choose.IsEnabled = !busy && matchPanel.IsVisible && count == 1; }
    private async Task ExecuteAsync(Func<Task> action)
    {
        if (busy) return; SetBusy(true);
        try { await action(); }
        catch (OperationCanceledException) { if (!lifetime.IsCancellationRequested) status.Text = "Lookup timed out. No filing determination was made."; }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Filing lookup"); if (!lifetime.IsCancellationRequested) status.Text = "Lookup failed — no filing determination was made. " + ex.Message; }
        finally { if (!lifetime.IsCancellationRequested) SetBusy(false); }
    }
    private void Suggest()
    {
        if (busy) return; force = false;
        var found = screen.Suggest(customer.Text);
        if (found.Status is null) { matchPanel.IsVisible = false; return; }
        matches.ItemsSource = found.Matches.ToList(); matchPanel.IsVisible = found.Visible; UpdateMatchSelection(); status.Text = found.Status;
    }
    private async Task SearchAsync(bool refresh)
    {
        if (busy) return;
        var problem = screen.ValidateCustomerQuery(customer.Text, "");
        if (problem is not null) { await MessageAsync(problem); return; }
        var text = customer.Text?.Trim() ?? "";
        force = refresh; selectedYear = (int)year.SelectedItem!; typing.Stop(); Reset("Searching…");
        await ExecuteAsync(async () =>
        {
            if (LookupViewModel.IsBen(text)) { await LookupAsync(text); return; }
            var found = screen.SearchByName(text); matches.ItemsSource = found.Matches.ToList(); matchPanel.IsVisible = found.Visible; status.Text = found.Status;
        });
    }
    private async Task ChooseAsync()
    { if (busy || matches.SelectedItems?.Count != 1 || matches.SelectedItem is not Entity entity) return; selectedYear = (int)year.SelectedItem!; matchPanel.IsVisible = false; await ExecuteAsync(() => LookupAsync(entity.Ben, entity.Name)); }
    private async Task LookupAsync(string ben, string name = "")
    {
        complete = false; results = []; grid.ItemsSource = null; selectedBen = ben; selectedName = name; hasCycle470 = null; ShowBudget(); status.Text = $"Checking Form {(int)selectedForm}, BEN {ben}, FY{selectedYear}…";
        var outcome = await screen.LookupAsync(ben, selectedYear, selectedForm, force, name, lifetime.Token);
        results = outcome.Filings.ToList(); fetched = outcome.FetchedAt; complete = outcome.Complete; hasCycle470 = outcome.HasNewCycleForm470; grid.ItemsSource = results; foreach (var row in results) grid.SelectedItems.Add(row);
        var revisionNote = "";
        if (selectedForm == FilingForm.Form470)
            revisionNote = await ObserveForm470Async();
        ShowBudget(); UpdateSelection(); status.Text = outcome.Status + revisionNote;
    }
    private async Task<string> ObserveForm470Async()
    {
        try
        {
            await Form470Revisions.ObserveLookupAsync(client, new PortfolioStore(portfolioDirectory), selectedBen, selectedYear, force, lifetime.Token);
            return "";
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex) && !lifetime.IsCancellationRequested)
        {
            AppLog.Error(ex, "Form 470 revision history");
            return " " + Form470Revisions.RefreshFailedNote;
        }
    }
    private string RevisionDetail(Filing? filing)
    {
        if (filing is null)
            return "";
        if (selectedForm != FilingForm.Form470)
            return filing.Nickname;
        try
        {
            var store = new PortfolioStore(portfolioDirectory);
            return Form470Revisions.SelectionSummary(filing.Number, store.ReadForm470Revisions(filing.Number), filing.Nickname);
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex))
        {
            AppLog.Error(ex, "Form 470 revision history");
            return filing.Nickname;
        }
    }
    private async Task ShowRevisionsAsync()
    {
        if (grid.SelectedItem is not Filing filing || selectedForm != FilingForm.Form470)
        {
            await MessageAsync("Select a Form 470 application to see locally observed revisions.");
            return;
        }
        try
        {
            var store = new PortfolioStore(portfolioDirectory);
            await MessageAsync(Form470Revisions.ViewText(filing.Number, store.ReadForm470Revisions(filing.Number), filing.Nickname));
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex))
        {
            AppLog.Error(ex, "Form 470 revision history");
            await MessageAsync(ex.Message);
        }
    }
    private void ShowBudget()
    {
        budget.Text = screen.BudgetText(selectedBen, selectedYear, hasCycle470);
    }
    private async Task SyncAsync(bool manual)
    {
        if (syncing) return; syncing = true; sync.IsEnabled = false;
        try { await directory.RefreshAsync(lifetime.Token); if (selectedBen.Length > 0) ShowBudget(); else budget.Text = "California directory / C2 data refreshed: " + directory.LastUpdated; if (manual && !busy) status.Text = "California data refreshed successfully."; }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (OperationCanceledException ex) { AppLog.Error(ex, "Directory refresh"); budget.Text = "Directory refresh failed; existing data retained. Updated: " + directory.LastUpdated + "\n" + ex.Message; }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Directory refresh"); if (!lifetime.IsCancellationRequested) budget.Text = "Directory refresh failed; existing data retained. Updated: " + directory.LastUpdated + "\n" + ex.Message; }
        finally { syncing = false; sync.IsEnabled = true; }
    }
    private async Task WindowNoticeAsync(bool popup)
    {
        if (selectedForm != FilingForm.Form471) { windowNotice.Text = ""; return; }
        var requested = (int)year.SelectedItem!;
        var notice = await screen.WindowBannerAsync(requested, selectedForm, lifetime.Token);
        if (selectedForm != FilingForm.Form471 || (int)year.SelectedItem! != requested || lifetime.IsCancellationRequested || notice.Text.Length == 0) return;
        windowNotice.Text = notice.Text;
        if (popup && notice.PromptToOpen && notice.SourceUrl is not null && await MessageAsync(windowNotice.Text, "Open USAC page"))
            try { OpenUrl(notice.SourceUrl); }
            catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Open filing window page"); await MessageAsync("Could not open the page: " + ex.Message); }
    }
    private async Task OpenAsync()
    {
        if (grid.SelectedItem is not Filing filing) return;
        if (!Uri.TryCreate(filing.Pdf, UriKind.Absolute, out var uri) || uri.Scheme != "https") { await MessageAsync("USAC did not provide a usable PDF link."); return; }
        try { OpenUrl(uri.AbsoluteUri); }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Open filing PDF"); await MessageAsync("Could not open the PDF: " + ex.Message); }
    }
    private static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    private async Task AddBenToWatchlistAsync()
    {
        if (selectedBen.Length == 0) { await MessageAsync("Identify a BEN first — search by name or enter a BEN, then run a lookup."); return; }
        try
        {
            var suggested = LookupViewModel.SuggestedWatchlistName(selectedName, directory.GetBudget(selectedBen, selectedYear)?.Name);
            await SaveToWatchlistAsync([new(selectedBen, suggested, "")], false);
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Add BEN to watchlist"); await MessageAsync(ex.Message); }
    }
    private async Task AddMatchesToWatchlistAsync()
    {
        if (busy || !matchPanel.IsVisible) return;
        var entries = matches.SelectedItems?.OfType<Entity>().DistinctBy(e => e.Ben).Select(e => new WatchlistEntry(e.Ben, e.Name, "")).ToList() ?? [];
        if (entries.Count == 0) return;
        typing.Stop(); await SaveToWatchlistAsync(entries, true);
    }
    private async Task SaveToWatchlistAsync(IReadOnlyList<WatchlistEntry> entries, bool skipExisting)
    {
        try
        {
            var portfolioStore = new PortfolioStore(portfolioDirectory);
            var watchlists = portfolioStore.Lists();
            if (watchlists.Count == 0) { await MessageAsync("Create a watchlist in Saved BENs / Watchlists first."); return; }
            var dialog = new Window { Title = entries.Count == 1 ? $"Add BEN {entries[0].Ben} to watchlist" : $"Add {entries.Count} BENs to watchlist", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var panel = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
            var picker = new ComboBox { ItemsSource = watchlists, SelectedIndex = watchlists.Count > 0 ? 0 : -1 };
            var nameBox = new TextBox { Text = entries[0].Name, PlaceholderText = "Display name (optional)" };
            var tagsBox = new TextBox { PlaceholderText = "Tags (optional)" };
            var error = Text(""); error.Foreground = Brushes.DarkRed;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var save = Button("Save"); var cancel = Button("Cancel"); var added = 0;
            save.Click += (_, _) =>
            {
                try
                {
                    if (picker.SelectedItem is not Watchlist list) throw new InvalidOperationException("No watchlist available.");
                    var pending = entries.Select(e => e with { Name = entries.Count == 1 ? nameBox.Text ?? "" : e.Name, Tags = tagsBox.Text ?? "" }).ToList();
                    if (skipExisting) added = portfolioStore.ImportEntries(list.Id, pending);
                    else { portfolioStore.SaveEntry(list.Id, pending[0]); added = 1; }
                    dialog.Close(true);
                }
                catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Save watchlist entry"); error.Text = ex.Message; }
            };
            cancel.Click += (_, _) => dialog.Close(false);
            buttons.Children.Add(save); buttons.Children.Add(cancel);
            panel.Children.Add(Text("Watchlist")); panel.Children.Add(picker);
            if (entries.Count == 1) { panel.Children.Add(Text("Display name")); panel.Children.Add(nameBox); }
            else { panel.Children.Add(Text("Selected districts · existing BENs will be kept")); panel.Children.Add(new ListBox { ItemsSource = entries, Height = Math.Min(180, entries.Count * 32) }); }
            panel.Children.Add(Text("Tags")); panel.Children.Add(tagsBox);
            panel.Children.Add(error); panel.Children.Add(buttons);
            dialog.Content = panel;
            if (await dialog.ShowDialog<bool>(this))
                status.Text = $"{added} BEN(s) added; {entries.Count - added} already saved. Open Saved BENs / Watchlists to refresh them.";
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Save watchlist entries"); await MessageAsync(ex.Message); }
    }
    private async Task<bool> MessageAsync(string message, string? action = null)
    {
        var dialog = new Window { Title = "E-rate Lookup", Width = 620, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 14 }; panel.Children.Add(Text(message)); var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var close = Button("OK"); close.Click += (_, _) => dialog.Close(false); buttons.Children.Add(close);
        if (action is not null) { var go = Button(action); go.Click += (_, _) => dialog.Close(true); buttons.Children.Add(go); }
        panel.Children.Add(buttons); dialog.Content = panel; return await dialog.ShowDialog<bool>(this);
    }
    private async Task ExportAsync()
    {
        if (!complete) return;
        var selected = grid.SelectedItems.Cast<Filing>().Select(r => r.Number).ToHashSet(); var items = results.Where(r => selected.Contains(r.Number)).ToList();
        if (results.Count > 0 && items.Count == 0) { await MessageAsync($"Select at least one filing. Use {(OperatingSystem.IsMacOS() ? "Command" : "Ctrl")}-click or Select all."); return; }
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Export selected filings", SuggestedFileName = $"Form{(int)selectedForm}_{selectedBen}_FY{selectedYear}.xlsx", DefaultExtension = "xlsx", ShowOverwritePrompt = true, FileTypeChoices = new[] { new FilePickerFileType("Excel workbook") { Patterns = new[] { "*.xlsx" }, MimeTypes = new[] { AndroidBehavior.ExcelContentType } }, new FilePickerFileType("CSV file") { Patterns = new[] { "*.csv" }, MimeTypes = new[] { AndroidBehavior.CsvContentType } }, new FilePickerFileType("JSON") { Patterns = new[] { "*.json" }, MimeTypes = new[] { AndroidBehavior.JsonContentType } } } });
        if (file is null) return;
        try
        {
            if (!file.Path.IsFile) throw new IOException("Choose a local file destination.");
            var path = file.Path.LocalPath;
            var prepared = screen.CreateExport(selectedYear, selectedForm, selectedBen, customer.Text ?? "", fetched, results, items.Select(r => r.Number).ToHashSet(), hasCycle470);
            prepared.Write(path);
            status.Text = $"Exported {items.Count} selected filing(s) to {path}";
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Export filings"); await MessageAsync("Export failed: " + ex.Message); }
        finally { file.Dispose(); }
    }
}
