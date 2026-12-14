using CriminalId.App.Models;
using CriminalId.App.Services;
using CriminalId.App.Ui;

namespace CriminalId.App.Pages;

public sealed class DashboardPage : PageBase
{
    private readonly Action<string> _navigate;
    private readonly Dictionary<string, Label> _kpi = new();
    private readonly DataGridView _recent = new DataGridView();
    private readonly DataGridView _latest = new DataGridView();
    private readonly Label _error = Theme.Label("", 10f, FontStyle.Regular, Theme.Danger);

    public DashboardPage(Action<string> navigate)
        : base("Dashboard", $"Welcome, {Session.User?.Username}. Here is the current picture.", "dashboard_bg.jpg")
    {
        _navigate = navigate;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // KPI row
        var kpis = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Color.Transparent };
        for (int i = 0; i < 5; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        kpis.Controls.Add(Kpi("total", "Records", Theme.Accent), 0, 0);
        kpis.Controls.Add(Kpi("wanted", "Wanted", Theme.Danger), 1, 0);
        kpis.Controls.Add(Kpi("custody", "In custody", Theme.Warn), 2, 0);
        kpis.Controls.Add(Kpi("faces", "People with face data", Theme.Accent2), 3, 0);
        kpis.Controls.Add(Kpi("sight", "Sightings (7 days)", ColorTranslator.FromHtml("#A78BFA")), 4, 0);
        layout.Controls.Add(kpis, 0, 0);

        // quick actions
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 8, 0, 0) };
        var a1 = Theme.Button("Identify a face", BtnKind.Primary, 170); a1.Click += (s, e) => _navigate("identify");
        var a2 = Theme.Button("Browse records", BtnKind.Secondary, 170); a2.Click += (s, e) => _navigate("records");
        var a3 = Theme.Button("View analytics", BtnKind.Secondary, 170); a3.Click += (s, e) => _navigate("analytics");
        actions.Controls.AddRange(new Control[] { a1, a2, a3, _error });
        _error.Margin = new Padding(16, 10, 0, 0);
        layout.Controls.Add(actions, 0, 1);

        // two tables
        var tables = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        tables.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tables.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Theme.StyleGrid(_recent); Theme.StyleGrid(_latest);
        _recent.Columns.Add("t", "TIME"); _recent.Columns.Add("n", "PERSON"); _recent.Columns.Add("c", "CASE"); _recent.Columns.Add("m", "MATCH");
        _latest.Columns.Add("c", "CASE"); _latest.Columns.Add("n", "NAME"); _latest.Columns.Add("ci", "CITY"); _latest.Columns.Add("s", "STATUS");
        _latest.CellFormatting += (s, e) =>
        {
            if (e.ColumnIndex == 3 && e.Value != null) e.CellStyle.ForeColor = Theme.StatusColor(e.Value.ToString());
        };
        tables.Controls.Add(TitledCard("Recent sightings", _recent), 0, 0);
        tables.Controls.Add(TitledCard("Recently added records", _latest), 1, 0);
        layout.Controls.Add(tables, 0, 2);

        Body.Controls.Add(layout);
    }

    private Card Kpi(string key, string caption, Color accent)
    {
        var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(8) };
        var value = Theme.Label("-", 28f, FontStyle.Bold, accent);
        value.Location = new Point(18, 16);
        var cap = Theme.Label(caption, 10f, FontStyle.Regular, Theme.Muted);
        cap.Location = new Point(20, 72);
        card.Controls.Add(value);
        card.Controls.Add(cap);
        _kpi[key] = value;
        return card;
    }

    protected override async void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var d = await Session.Db.DashboardAsync();
            if (IsDisposed) return;
            _kpi["total"].Text = d.Total.ToString();
            _kpi["wanted"].Text = d.Wanted.ToString();
            _kpi["custody"].Text = d.InCustody.ToString();
            _kpi["faces"].Text = d.Faces.ToString();
            _kpi["sight"].Text = d.Sightings7.ToString();
            _recent.Rows.Clear();
            foreach (var s in d.Recent) _recent.Rows.Add(s.SeenAt.ToString("dd MMM HH:mm"), s.Name, s.CaseNo, $"{s.Similarity:0}%");
            _latest.Rows.Clear();
            foreach (var c in d.Latest) _latest.Rows.Add(c.CaseNo, c.FullName, c.City, c.Status);
            _error.Text = "";
        }
        catch (Exception ex)
        {
            if (!IsDisposed) _error.Text = "Could not load data: " + ex.Message;
        }
    }
}
