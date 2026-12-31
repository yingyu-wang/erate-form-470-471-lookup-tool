using ERateLookup.Core;

namespace ERateLookup.Desktop;

public sealed partial class PortfolioForm
{
    async Task ShowDashboardAsync()
    {
        var list = lists.SelectedItem as Watchlist ?? throw new InvalidOperationException("Select a watchlist first.");
        var year = years.Text;
        var token = operation!.Token;
        var dashboard = await Task.Run(() => OpportunityDashboard.Load(session.Store, directory, list, year, DateOnly.FromDateTime(DateTime.Today), token), token);
        if (IsDisposed || token.IsCancellationRequested)
            return;
        using var dialog = new OpportunityForm(dashboard);
        dialog.ShowDialog(this);
    }
}

public sealed class OpportunityForm : Form
{
    static readonly Color Accent = Color.FromArgb(8, 103, 95);
    static readonly Color Ink = Color.FromArgb(19, 54, 74);
    readonly OpportunityDashboard dashboard;
    readonly List<Button> cards = [];
    readonly Label explanation = Caption(), status = Caption();
    readonly ComboBox services = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Filter Form 470 services" };
    readonly TextBox search = new() { PlaceholderText = OpportunityDashboard.SearchHint, Width = 320, AccessibleName = OpportunityDashboard.SearchHint };
    readonly TextBox minimum = new() { PlaceholderText = OpportunityDashboard.MinimumHint, Width = 180, AccessibleName = OpportunityDashboard.MinimumHint };
    readonly Button previous = new() { Text = "Previous", AutoSize = true }, next = new() { Text = "Next", AutoSize = true };
    readonly DataGridView results = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        MultiSelect = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None,
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        EnableHeadersVisualStyles = false
    };
    int selected, page;

    public OpportunityForm(OpportunityDashboard dashboard)
    {
        this.dashboard = dashboard;
        Text = OpportunityDashboard.Title;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new(1120, 720);
        MinimumSize = new(860, 540);
        BackColor = Color.FromArgb(241, 246, 247);
        ForeColor = Ink;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(18), ColumnCount = 1, RowCount = 7 };
        root.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (var i = 0; i < 7; i++)
            root.RowStyles.Add(i == 5 ? new(SizeType.Percent, 100) : new(SizeType.AutoSize));
        Controls.Add(root);
        var title = Caption(dashboard.Heading);
        title.Font = new Font(Font.FontFamily, 16, FontStyle.Bold);
        root.Controls.Add(title, 0, 0);
        root.Controls.Add(Caption(dashboard.Coverage), 0, 1);
        var metrics = new TableLayoutPanel { ColumnCount = dashboard.Metrics.Count, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true };
        foreach (var metric in dashboard.Metrics)
        {
            var index = cards.Count;
            metrics.ColumnStyles.Add(new(SizeType.Percent, index == dashboard.Metrics.Count - 1 ? 22 : 15.6f));
            var card = new Button
            {
                Text = metric.Value + Environment.NewLine + metric.Label,
                Dock = DockStyle.Fill,
                AccessibleName = metric.Label + " " + metric.Value,
                FlatStyle = FlatStyle.Flat,
                Font = new Font(Font.FontFamily, 10, FontStyle.Bold),
                Height = 80,
                UseVisualStyleBackColor = false
            };
            card.FlatAppearance.BorderSize = 0;
            card.Click += (_, _) => { selected = index; Render(0); };
            metrics.Controls.Add(card, index, 0);
            cards.Add(card);
        }
        root.Controls.Add(metrics, 0, 2);
        root.Controls.Add(explanation, 0, 3);
        var clear = new Button { Text = "Clear filters", AutoSize = true };
        clear.Click += (_, _) => { search.Clear(); minimum.Clear(); services.SelectedIndex = 0; };
        var fields = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        services.Items.AddRange(OpportunityDashboard.ServiceNames.ToArray());
        services.SelectedIndex = 0;
        fields.Controls.AddRange([services, search, minimum, clear]);
        root.Controls.Add(fields, 0, 4);
        results.DefaultCellStyle = new()
        {
            ForeColor = Ink,
            SelectionBackColor = Color.FromArgb(209, 243, 237),
            SelectionForeColor = Ink,
            Padding = new(8),
            WrapMode = DataGridViewTriState.True
        };
        results.ColumnHeadersDefaultCellStyle = new() { BackColor = Ink, ForeColor = Color.White, Padding = new(8) };
        foreach (var header in new[] { "Applicant & identifier", "Overview", "Details" })
            results.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });
        results.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Source", Text = "USAC ↗", UseColumnTextForButtonValue = true, Width = 100 });
        results.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 3 || results.Rows[e.RowIndex].Tag is not OpportunityItem item)
                return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Source) { UseShellExecute = true }); }
            catch (Exception ex) when (AppExceptions.IsOperational(ex)) { status.Text = ex.Message; }
        };
        root.Controls.Add(results, 0, 5);
        var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        footer.Controls.AddRange([previous, next, status]);
        root.Controls.Add(footer, 0, 6);
        previous.Click += (_, _) => Render(page - 1);
        next.Click += (_, _) => Render(page + 1);
        services.SelectedIndexChanged += (_, _) => Render(0);
        search.TextChanged += (_, _) => Render(0);
        minimum.TextChanged += (_, _) => Render(0);
        Render(0);
    }

    static Label Caption(string text = "") => new() { AutoSize = true, Text = text, UseMnemonic = false, Margin = new(4, 8, 4, 8) };

    void Render(int requestedPage)
    {
        for (var i = 0; i < cards.Count; i++)
        {
            cards[i].BackColor = i == selected ? Accent : Color.White;
            cards[i].ForeColor = i == selected ? Color.White : Ink;
        }
        explanation.Text = dashboard.Metrics[selected].Explanation;
        services.Enabled = dashboard.Metrics[selected].IsForm470;
        var view = dashboard.Filter(selected, search.Text, minimum.Text, requestedPage, services.SelectedIndex);
        page = view.Index;
        previous.Enabled = page > 0;
        next.Enabled = page + 1 < view.Count;
        status.Text = view.Status;
        results.Rows.Clear();
        foreach (var item in view.Items)
        {
            var index = results.Rows.Add(item.Title, item.Summary, item.Detail);
            results.Rows[index].Tag = item;
        }
    }
}

public sealed partial class PortfolioForm
{
    async Task ShowCompetitiveAsync()
    {
        var entry = entries.SelectedItem as WatchlistEntry ?? throw new InvalidOperationException("Select a saved BEN first.");
        var selectedYears = PortfolioSession.ParseYears(years.Text);
        if (selectedYears.Count != 1) throw new ArgumentException("Enter one ending funding year for five-year competitive history.");
        status.Text = "Loading five funding years from USAC…";
        var token = operation!.Token;
        var view = await session.CompetitiveHistoryAsync(entry.Ben, entry.Name, selectedYears[0], false, token);
        if (!IsDisposed && !token.IsCancellationRequested) { using var dialog = new CompetitiveForm(view, session); dialog.ShowDialog(this); }
    }
}

public sealed class CompetitiveForm : Form
{
    public CompetitiveForm(CompetitiveDashboard dashboard, PortfolioSession? session = null)
    {
        Text = CompetitiveDashboard.Title; Width = 1190; Height = 820; StartPosition = FormStartPosition.CenterParent;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new(12) };
        for (int i = 0; i < 6; i++) root.RowStyles.Add(new(i == 4 ? SizeType.Percent : SizeType.AutoSize, i == 4 ? 100 : 0));
        Controls.Add(root);
        root.Controls.Add(new Label { Text = dashboard.Heading, AutoSize = true, Font = new Font(Font.FontFamily, 15, FontStyle.Bold) }, 0, 0);
        root.Controls.Add(new Label { Text = dashboard.Disclaimer + "\n" + dashboard.Coverage, AutoSize = true, MaximumSize = new(1050, 0) }, 0, 1);
        var trend = new TextBox { ReadOnly = true, Multiline = true, Height = 112, Dock = DockStyle.Top, Text = dashboard.Trend(), ScrollBars = ScrollBars.Vertical }; root.Controls.Add(trend, 0, 2);
        var views = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 }; views.Items.AddRange(CompetitiveDashboard.Views); views.SelectedIndex = 0;
        var search = new TextBox { PlaceholderText = "Filter by FY, provider, model, FRN…", Width = 300 }; var export = new Button { Text = "Export filtered CSV / Excel", AutoSize = true }; var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true }; controls.Controls.AddRange([views, search, export]); var provider = new Button { Text = "Open selected SPIN (nationwide)", AutoSize = true, Enabled = session is not null }; controls.Controls.Add(provider); root.Controls.Add(controls, 0, 3);
        var grid = new DataGridView { ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, Dock = DockStyle.Fill, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect }; root.Controls.Add(grid, 0, 4);
        var status = new Label { AutoSize = true }; root.Controls.Add(status, 0, 5);
        void Render() { var table = dashboard.Table(views.SelectedIndex, search.Text); grid.Columns.Clear(); foreach (var c in table.Columns) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = c, SortMode = DataGridViewColumnSortMode.NotSortable }); foreach (var row in table.Rows) grid.Rows.Add(row.Cast<object>().ToArray()); status.Text = $"{table.Rows.Count} records · blank values are unknown"; }
        views.SelectedIndexChanged += (_, _) => Render(); search.TextChanged += (_, _) => Render();
        export.Click += (_, _) => { using var picker = new SaveFileDialog { FileName = "E-rate-competitive-history.xlsx", Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv" }; if (picker.ShowDialog(this) != DialogResult.OK) return; try { dashboard.Export(picker.FileName, views.SelectedIndex, search.Text); status.Text = "Exported filtered records."; } catch (Exception ex) when (AppExceptions.IsOperational(ex)) { status.Text = ex.Message; } };
        void OpenProvider(string? spin, int? year = null)
        {
            if (session is null || !UsacClient.IsSpin(spin)) { status.Text = "Select a row with a valid SPIN."; return; }
            using var dialog = new ProviderForm(session, spin, year);
            dialog.ShowDialog(this);
        }
        provider.Click += (_, _) =>
        {
            var col = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.HeaderText == "SPIN");
            var fy = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.HeaderText == "FY");
            int? year = fy is not null && grid.CurrentRow is not null && int.TryParse(grid.CurrentRow.Cells[fy.Index].Value?.ToString(), out var n) ? n : null;
            OpenProvider(col is null || grid.CurrentRow is null ? null : grid.CurrentRow.Cells[col.Index].Value?.ToString(), year);
        };
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex < 0 || e.ColumnIndex < 0) return; var value = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString(); if (grid.Columns[e.ColumnIndex].HeaderText == "SPIN") provider.PerformClick(); else if (grid.Columns[e.ColumnIndex].HeaderText == "FRN" && !string.IsNullOrWhiteSpace(value)) { views.SelectedIndex = 4; search.Text = value; } else if (grid.Columns[e.ColumnIndex].HeaderText == "USAC source" && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https") try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch (Exception ex) when (AppExceptions.IsOperational(ex)) { status.Text = ex.Message; } };
        Render();
    }
}
