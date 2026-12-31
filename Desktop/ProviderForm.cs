using ERateLookup.Core;

namespace ERateLookup.Desktop;

public sealed partial class PortfolioForm
{
    Task ShowProviderAsync()
    {
        using var dialog = new ProviderForm(session);
        dialog.ShowDialog(this);
        return Task.CompletedTask;
    }

    Task CopyScheduledCheckAsync()
    {
        var list = lists.SelectedItem as Watchlist ?? throw new InvalidOperationException("Select a watchlist first.");
        Clipboard.SetText(ProviderDesktopLookup.ScheduledCheckCommand(list.Name, years.Text, true));
        status.Text = "Copied PowerShell command. Install the CLI on PATH and schedule one daily check; see docs/ALERTS.md.";
        return Task.CompletedTask;
    }
}

public sealed class ProviderForm : Form
{
    const int PageSize = 100;
    readonly PortfolioSession session;
    readonly TextBox query = new() { Width = 235, PlaceholderText = "SPIN or provider name" },
        years = new() { Width = 110 }, state = new() { Width = 55, Text = "CA", CharacterCasing = CharacterCasing.Upper },
        service = new() { Width = 160, PlaceholderText = "Service contains" }, fundingStatus = new() { Width = 135, PlaceholderText = "Status contains" },
        identifier = new() { Width = 135, PlaceholderText = "BEN / FRN" };
    readonly ComboBox candidates = new() { Width = 480, DropDownStyle = ComboBoxStyle.DropDownList },
        views = new() { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly CheckBox refresh = new() { Text = "Refresh USAC", AutoSize = true };
    readonly Label coverage = new() { AutoSize = true, MaximumSize = new(1080, 0) }, status = new() { AutoSize = true };
    readonly DataGridView grid = new()
    {
        ReadOnly = true,
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells
    };
    readonly List<Control> gated = [];
    readonly Button previous = new() { Text = "Previous", AutoSize = true }, next = new() { Text = "Next", AutoSize = true };
    ProviderDashboard? dashboard;
    ProviderScope? candidateScope;
    string? candidateTerm;
    ProviderTableSource? source;
    CompetitiveTable? table;
    CancellationTokenSource? operation;
    int page;

    public ProviderForm(PortfolioSession session, string? initialSpin = null, int? endingYear = null)
    {
        this.session = session;
        Text = ProviderDashboard.Title; Width = 1190; Height = 800; MinimumSize = new(850, 550); StartPosition = FormStartPosition.CenterParent;
        var scope = ProviderScope.Default(DateTimeOffset.Now);
        years.Text = endingYear is int y ? $"{Math.Max(2016, y - 4)}-{y}" : $"{scope.FirstYear}-{scope.LastYear}";
        if (initialSpin is not null) { query.Text = initialSpin; state.Text = ProviderScope.Nationwide; }
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(14), ColumnCount = 1, RowCount = 7 };
        Controls.Add(layout);
        for (int i = 0; i < 7; i++) layout.RowStyles.Add(new(i == 5 ? SizeType.Percent : SizeType.AutoSize, i == 5 ? 100 : 0));
        FlowLayoutPanel Row(params Control[] c) { var r = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill }; r.Controls.AddRange(c); return r; }
        Button Action(string caption, Func<Task> task, bool gate = true)
        {
            var b = new Button { Text = caption, AutoSize = true }; b.Click += async (_, _) => { if (gate) await Run(task); else await task(); };
            if (gate) gated.Add(b); return b;
        }
        Task Do(Action a) { a(); return Task.CompletedTask; }
        layout.Controls.Add(new Label { Text = ProviderDashboard.Title, AutoSize = true, Font = new Font(Font.FontFamily, 16, FontStyle.Bold) }, 0, 0);
        layout.Controls.Add(Row(query, new Label { Text = "FY range", AutoSize = true }, years, new Label { Text = "State (ALL = nationwide)", AutoSize = true }, state, refresh,
            Action("Search", SearchAsync), Action("Cancel", () => Do(() => operation?.Cancel()), false)), 0, 1);
        layout.Controls.Add(Row(candidates, Action("Open selected SPIN", LoadCandidateAsync)), 0, 2);
        layout.Controls.Add(coverage, 0, 3); coverage.Text = ProviderDashboard.Disclaimer;
        views.Items.AddRange(ProviderDashboard.Views); views.SelectedIndex = 0;
        layout.Controls.Add(Row(views, service, fundingStatus, identifier, Action("Apply filters", RefreshViewAsync),
            Action("FRN details for selected BEN", DrillDownAsync), Action("Open BEN history", OpenBenAsync),
            Action("Export filtered CSV / Excel", ExportAsync)), 0, 4);
        layout.Controls.Add(grid, 0, 5);
        layout.Controls.Add(Row(previous, next, status), 0, 6);
        gated.AddRange([query, years, state, refresh, candidates, views, service, fundingStatus, identifier, previous, next]);
        views.SelectedIndexChanged += async (_, _) => await Run(RefreshViewAsync);
        previous.Click += (_, _) => Render(page - 1); next.Click += (_, _) => Render(page + 1);
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var selected = SelectedRow();
            if (table is null || selected is null) return;
            if (table.Columns[e.ColumnIndex] == "Source" && Uri.TryCreate(selected[e.ColumnIndex], UriKind.Absolute, out var uri) && uri.Scheme == "https")
                await Run(() => Do(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })));
            else if (table.Columns[e.ColumnIndex] == "BEN") await Run(OpenBenAsync);
        };
        FormClosing += (_, _) => operation?.Cancel();
        if (initialSpin is not null) Shown += async (_, _) => await Run(SearchAsync);
        Render(0);
    }

    ProviderScope Scope() => ProviderScope.Parse(years.Text.Trim(), state.Text, DateTimeOffset.Now);
    async Task Run(Func<Task> action)
    {
        if (operation is not null) return;
        using var cts = new CancellationTokenSource(); operation = cts;
        foreach (var c in gated) c.Enabled = false;
        try { await action(); }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { if (!IsDisposed) status.Text = "Canceled."; }
        catch (OperationCanceledException ex) { AppLog.Error(ex, "Provider lookup timeout"); if (!IsDisposed) status.Text = "Provider lookup timed out or the service interrupted the request. Retry with a narrower scope."; }
        catch (Exception ex) when (AppExceptions.IsOperational(ex)) { AppLog.Error(ex, "Provider lookup"); if (!IsDisposed) status.Text = ex.Message; }
        finally { operation = null; if (!IsDisposed) { foreach (var c in gated) c.Enabled = true; UpdatePager(); } }
    }
    async Task SearchAsync()
    {
        var term = query.Text.Trim(); var scope = Scope(); candidateScope = null; candidateTerm = null; candidates.DataSource = null;
        dashboard = null; source = null; Render(0); coverage.Text = ProviderDashboard.Disclaimer;
        status.Text = "Searching provider history…";
        if (UsacClient.IsSpin(term)) { await LoadAsync(term, scope); return; }
        if (term.Length == 0 || term.All(char.IsAsciiDigit)) throw new ArgumentException("Enter a nine-digit SPIN or at least two characters of a provider name.");
        var result = await session.FindProvidersAsync(term, scope, refresh.Checked, operation!.Token);
        if (IsDisposed || operation!.IsCancellationRequested) return;
        candidateScope = scope; candidateTerm = term; candidates.DataSource = result.Data;
        status.Text = result.Data.Count == 0 ? "No matching provider names in this scope." : $"{result.Data.Count} distinct SPIN(s); select a provider and open it.";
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
        var loaded = await session.ProviderHistoryAsync(spin, scope, refresh.Checked, operation!.Token);
        if (IsDisposed || operation!.IsCancellationRequested) return;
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
        if (IsDisposed) return;
        source = prepared;
        Render(0);
    }
    void Render(int requested)
    {
        grid.Rows.Clear(); grid.Columns.Clear(); table = null;
        if (source is not null)
        {
            page = Math.Clamp(requested, 0, Math.Max(0, (source.Count - 1) / PageSize));
            table = source.Slice(page * PageSize, PageSize);
            foreach (var c in table.Columns) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = c, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var row in table.Rows) { var i = grid.Rows.Add(row.Cast<object>().ToArray()); grid.Rows[i].Tag = row; }
            status.Text = $"{source.Count} records · page {page + 1}/{Math.Max(1, (source.Count + PageSize - 1) / PageSize)} · blank amounts are unknown";
        }
        else { page = 0; status.Text = "Enter a provider name or SPIN."; }
        UpdatePager();
    }
    void UpdatePager() { previous.Enabled = operation is null && page > 0; next.Enabled = operation is null && source is not null && (page + 1) * PageSize < source.Count; }
    string[]? SelectedRow() => grid.CurrentRow?.Tag as string[];
    string SelectedBen() => table is not null && ProviderDesktopLookup.Cell(table, SelectedRow(), "BEN") is { } ben && ben.All(char.IsAsciiDigit) ? ben
        : throw new InvalidOperationException("Select a BEN row in By BEN, expiring contracts or FRN details.");
    async Task DrillDownAsync() { var ben = SelectedBen(); identifier.Text = "BEN:" + ben; views.SelectedIndex = (int)ProviderView.Requests; await RefreshViewAsync(); }
    async Task OpenBenAsync()
    {
        if (dashboard is null) throw new InvalidOperationException("Load provider history first.");
        var ben = SelectedBen(); var name = ProviderDesktopLookup.Cell(table!, SelectedRow(), "Applicant") ?? ben;
        status.Text = $"Loading BEN {ben} competitive history…";
        var view = await session.CompetitiveHistoryAsync(ben, name, ProviderDesktopLookup.BenHistoryEndYear(dashboard.Scope.LastYear), false, operation!.Token);
        if (!IsDisposed && !operation!.IsCancellationRequested) { using var dialog = new CompetitiveForm(view, session); dialog.ShowDialog(this); }
        if (!IsDisposed) Render(page);
    }
    async Task ExportAsync()
    {
        if (dashboard is null || source is null) throw new InvalidOperationException("Load provider history first.");
        var snapshot = source;
        using var picker = new SaveFileDialog { FileName = $"Provider-{dashboard.Spin}.xlsx", Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        var path = DataExporter.ApplySaveFilterExtension(picker.FileName, picker.FilterIndex, ".xlsx", ".csv");
        await Task.Run(() => ProviderDashboard.Export(path, snapshot, operation!.Token), operation!.Token);
        if (!IsDisposed) status.Text = $"Exported {snapshot.Count} filtered records.";
    }
}
