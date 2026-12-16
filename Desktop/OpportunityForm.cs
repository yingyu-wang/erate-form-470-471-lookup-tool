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
