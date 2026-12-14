using System.Diagnostics;
using CriminalId.App.Forms;
using CriminalId.App.Services;
using CriminalId.App.Ui;

namespace CriminalId.App.Pages;

public sealed class AnalyticsPage : PageBase
{
    // file stem -> display title (order = list order)
    private static readonly (string Key, string Title)[] Charts =
    {
        ("crime_types", "Crime type distribution"),
        ("type_share", "Share of crime types"),
        ("top_districts", "Top districts"),
        ("regional_heatmap", "Regional heat-map"),
        ("geo_spread", "Geographic spread"),
        ("records_overview", "Criminal records overview"),
        ("record_offences", "Offences in records"),
        ("monthly_trend", "Monthly trend")
    };

    private readonly ListBox _list = new ListBox
    {
        BorderStyle = BorderStyle.None, BackColor = Theme.Panel, ForeColor = Theme.Text, Font = Theme.Ui(10.5f),
        DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 38, Dock = DockStyle.Fill
    };
    private readonly PictureBox _view = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
    private readonly ComboBox _theme = FormKit.Combo("Dark", "Light");
    private readonly Button _regen = Theme.Button("Regenerate", BtnKind.Primary, 150);
    private readonly Button _interactive = Theme.Button("Interactive window", BtnKind.Secondary, 190);
    private readonly Button _save = Theme.Button("Save image...", BtnKind.Secondary, 150);
    private readonly Button _folder = Theme.Button("Open folder", BtnKind.Ghost, 130);
    private readonly Label _status = Theme.Label("", 9.5f, FontStyle.Regular, Theme.Muted);
    private readonly List<(string Key, string Title, string Path)> _items = new();

    public AnalyticsPage() : base("Crime analytics", "Matplotlib charts: crime types, regional patterns and records overview.", "analytics_bg.jpg", 95)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 8, 0, 0) };
        _theme.Width = 110; _theme.Margin = new Padding(0, 3, 10, 0);
        _status.Margin = new Padding(10, 12, 0, 0);
        bar.Controls.AddRange(new Control[] { _theme, _regen, _interactive, _save, _folder, _status });
        foreach (Control c in new Control[] { _regen, _interactive, _save, _folder }) c.Margin = new Padding(0, 0, 8, 0);
        layout.Controls.Add(bar, 0, 0);

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var listCard = TitledCard("Charts", _list);
        var viewCard = new Card { Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(12) };
        viewCard.Controls.Add(_view);
        split.Controls.Add(listCard, 0, 0);
        split.Controls.Add(viewCard, 1, 0);
        layout.Controls.Add(split, 0, 1);
        Body.Controls.Add(layout);

        _list.DrawItem += (s, e) =>
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using var back = new SolidBrush(sel ? ColorTranslator.FromHtml("#27407A") : Theme.Panel);
            e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, _items[e.Index].Title, Theme.Ui(10.5f), new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
                                  sel ? Color.White : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
        _list.SelectedIndexChanged += (s, e) => ShowSelected();
        _regen.Click += async (s, e) => await RegenerateAsync();
        _interactive.Click += (s, e) => OpenInteractive();
        _save.Click += (s, e) => SaveImage();
        _folder.Click += (s, e) => { Directory.CreateDirectory(AppPaths.ChartsDir); Process.Start(new ProcessStartInfo("explorer.exe", PythonBridge.Q(AppPaths.ChartsDir)) { UseShellExecute = true }); };
    }

    protected override async void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ScanFolder();
        if (_items.Count == 0) await RegenerateAsync();
    }

    private string ThemeArg => _theme.SelectedIndex == 1 ? "light" : "dark";

    private void ScanFolder()
    {
        _items.Clear();
        foreach (var (key, title) in Charts)
        {
            var p = Path.Combine(AppPaths.ChartsDir, key + ".png");
            if (File.Exists(p)) _items.Add((key, title, p));
        }
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var it in _items) _list.Items.Add(it.Title);
        _list.EndUpdate();
        if (_items.Count > 0) _list.SelectedIndex = 0;
        else SetImage(null);
    }

    private void SetImage(Image img)
    {
        var old = _view.Image;
        _view.Image = img;
        old?.Dispose();
    }

    private void ShowSelected()
    {
        int i = _list.SelectedIndex;
        if (i < 0 || i >= _items.Count) return;
        SetImage(Theme.LoadImage(_items[i].Path));
    }

    private async Task RegenerateAsync()
    {
        _regen.Enabled = false;
        _status.ForeColor = Theme.Muted;
        _status.Text = "Generating charts with Matplotlib...";
        var res = await PythonBridge.RunAsync($"charts --theme {ThemeArg} --out {PythonBridge.Q(AppPaths.ChartsDir)}", 180_000);
        if (IsDisposed) return;
        _regen.Enabled = true;
        if (!res.Ok)
        {
            _status.ForeColor = Theme.Danger;
            _status.Text = "Failed";
            MessageBox.Show(FindForm(), res.Error ?? "Chart generation failed.", "Analytics", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        string src = res.Json.TryGetProperty("source", out var s) ? s.GetString() : "";
        _status.ForeColor = Theme.Accent2;
        _status.Text = src == "csv-fallback" ? "Done (database unavailable - used bundled district data)" : "Done";
        int keep = Math.Max(_list.SelectedIndex, 0);
        ScanFolder();
        if (_items.Count > 0) _list.SelectedIndex = Math.Min(keep, _items.Count - 1);
    }

    private void OpenInteractive()
    {
        try { PythonBridge.StartDetached($"charts --interactive --theme {ThemeArg}"); }
        catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Interactive charts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SaveImage()
    {
        int i = _list.SelectedIndex;
        if (i < 0 || i >= _items.Count) return;
        using var sfd = new SaveFileDialog { Filter = "PNG image|*.png", FileName = _items[i].Key + ".png" };
        if (sfd.ShowDialog(FindForm()) == DialogResult.OK) File.Copy(_items[i].Path, sfd.FileName, true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _view.Image?.Dispose();
        base.Dispose(disposing);
    }
}
