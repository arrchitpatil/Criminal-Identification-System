using System.Diagnostics;
using System.Text.Json;
using CriminalId.App.Forms;
using CriminalId.App.Services;
using CriminalId.App.Ui;

namespace CriminalId.App.Pages;

public sealed class IdentifyPage : PageBase
{
    private readonly PictureBox _preview = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(120, 8, 14, 26) };
    private readonly Button _open = Theme.Button("Open image...", BtnKind.Secondary, 150);
    private readonly Button _run = Theme.Button("Identify", BtnKind.Primary, 130);
    private readonly CheckBox _log = new CheckBox { Text = "Log matches", ForeColor = Theme.Muted, AutoSize = true, Checked = true, BackColor = Color.Transparent, Font = Theme.Ui(10f) };
    private readonly Label _banner = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 54, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Ui(15f, FontStyle.Bold), Padding = new Padding(14, 0, 0, 0) };
    private readonly Label _details = new Label { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.Text, Font = Theme.Ui(10.5f), BackColor = Color.Transparent, Padding = new Padding(0, 10, 0, 0) };

    private readonly InputBox _source = new InputBox { Text = "0", Width = 160 };
    private readonly Button _start = Theme.Button("Start live", BtnKind.Primary, 130);
    private readonly Button _stop = Theme.Button("Stop", BtnKind.Danger, 100);
    private readonly Label _liveState = Theme.Label("Camera idle", 9.5f, FontStyle.Regular, Theme.Muted);
    private readonly DataGridView _events = new DataGridView();

    private string _imagePath;
    private Process _live;

    public IdentifyPage() : base("Identify face", "Match a photo or a live camera feed against enrolled faces (dlib + OpenCV).", "identify_bg.jpg")
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        // ---- left: image
        var left = new Card { Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(16) };
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, BackColor = Color.Transparent };
        _log.Margin = new Padding(10, 12, 0, 0);
        tools.Controls.AddRange(new Control[] { _open, _run, _log });
        _preview.Dock = DockStyle.Fill;
        left.Controls.Add(_preview);
        left.Controls.Add(tools);
        split.Controls.Add(left, 0, 0);

        // ---- right: result + live
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 58));

        var result = new Card { Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(16) };
        result.Controls.Add(_details);
        result.Controls.Add(_banner);
        right.Controls.Add(result, 0, 0);

        var live = new Card { Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(16) };
        Theme.StyleGrid(_events);
        _events.Columns.Add("t", "TIME"); _events.Columns.Add("n", "PERSON"); _events.Columns.Add("c", "CASE");
        _events.Columns.Add("s", "STATUS"); _events.Columns.Add("m", "MATCH");
        _events.CellFormatting += (s, e) =>
        {
            if (e.ColumnIndex == 3 && e.Value != null) e.CellStyle.ForeColor = Theme.StatusColor(e.Value.ToString());
        };
        var lt = Theme.Label("Live camera", 11.5f, FontStyle.Bold); lt.AutoSize = false; lt.Dock = DockStyle.Top; lt.Height = 32;
        var lbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, BackColor = Color.Transparent };
        var srcLabel = Theme.Label("Source", 9.5f, FontStyle.Regular, Theme.Muted); srcLabel.Margin = new Padding(0, 12, 8, 0);
        _source.Margin = new Padding(0, 4, 10, 0);
        _start.Margin = new Padding(0, 4, 8, 0); _stop.Margin = new Padding(0, 4, 8, 0);
        _liveState.Margin = new Padding(6, 14, 0, 0);
        lbar.Controls.AddRange(new Control[] { srcLabel, _source, _start, _stop, _liveState });
        _events.Dock = DockStyle.Fill;
        live.Controls.Add(_events);
        live.Controls.Add(lbar);
        live.Controls.Add(lt);
        right.Controls.Add(live, 0, 1);
        split.Controls.Add(right, 1, 0);
        Body.Controls.Add(split);

        _stop.Enabled = false;
        _run.Enabled = false;
        ShowBanner("Choose an image to begin", Theme.Muted);
        _details.Text = "Tip: use a clear, front-facing photo. Faces smaller than ~60 px are ignored.\nThe database must contain enrolled face photos (Criminal records -> Enroll photos).";

        _open.Click += (s, e) => OpenImage();
        _run.Click += async (s, e) => await IdentifyAsync();
        _start.Click += (s, e) => StartLive();
        _stop.Click += (s, e) => StopLive();
    }

    private void ShowBanner(string text, Color color)
    {
        _banner.Text = text;
        _banner.ForeColor = color;
        _banner.BackColor = Color.FromArgb(38, color);
    }

    private void SetPreview(Image img)
    {
        var old = _preview.Image;
        _preview.Image = img;
        old?.Dispose();
    }

    private void OpenImage()
    {
        using var ofd = new OpenFileDialog { Title = "Select a photo", Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp|All files|*.*" };
        if (ofd.ShowDialog(FindForm()) != DialogResult.OK) return;
        _imagePath = ofd.FileName;
        SetPreview(Theme.LoadImage(_imagePath));
        _run.Enabled = _preview.Image != null;
        ShowBanner("Ready - press Identify", Theme.Accent);
        _details.Text = Path.GetFileName(_imagePath);
    }

    private async Task IdentifyAsync()
    {
        if (_imagePath == null) return;
        _run.Enabled = false;
        ShowBanner("Analysing...", Theme.Muted);
        string tmp = Path.Combine(Path.GetTempPath(), "cis_" + Guid.NewGuid().ToString("N") + ".jpg");
        string args = $"identify --image {PythonBridge.Q(_imagePath)} --annotate {PythonBridge.Q(tmp)}" + (_log.Checked ? " --log" : "");
        var res = await PythonBridge.RunAsync(args, 120_000);
        if (IsDisposed) return;
        _run.Enabled = true;
        if (!res.Ok)
        {
            ShowBanner("Could not analyse image", Theme.Danger);
            _details.Text = res.Error ?? "Unknown error.";
            return;
        }
        if (File.Exists(tmp))
        {
            SetPreview(Theme.LoadImage(tmp));
            try { File.Delete(tmp); } catch { }
        }

        int found = res.Json.GetProperty("faces_found").GetInt32();
        if (found == 0) { ShowBanner("No face detected", Theme.Warn); _details.Text = "Try a sharper, front-facing photo."; return; }

        var lines = new List<string>();
        int matches = 0;
        int n = 1;
        foreach (var f in res.Json.GetProperty("results").EnumerateArray())
        {
            double sim = f.GetProperty("similarity").GetDouble();
            if (f.GetProperty("match").ValueKind == JsonValueKind.Object)
            {
                matches++;
                var m = f.GetProperty("match");
                lines.Add($"Face {n}:  {m.GetProperty("name").GetString()}   ({sim:0}% similarity)\n" +
                          $"          Case {m.GetProperty("case_no").GetString()}  |  {m.GetProperty("status").GetString()}  |  {m.GetProperty("risk").GetString()} risk  |  {m.GetProperty("city").GetString()}");
            }
            else lines.Add($"Face {n}:  no match in database   (closest {sim:0}%)");
            n++;
        }
        _details.Text = string.Join("\n\n", lines);
        if (matches > 0) ShowBanner(matches == 1 ? "MATCH FOUND" : $"{matches} MATCHES FOUND", Theme.Danger);
        else ShowBanner("No match in database", Theme.Accent2);
    }

    // ------------------------------------------------------------------ live
    private void StartLive()
    {
        if (_live != null && !_live.HasExited) return;
        string src = string.IsNullOrWhiteSpace(_source.Text) ? "0" : _source.Text.Trim();
        _events.Rows.Clear();
        _liveState.Text = "Starting...";
        try
        {
            _live = PythonBridge.StartStreaming("live --source " + PythonBridge.Q(src),
                ev => BeginInvokeSafe(() => OnLiveEvent(ev)),
                err => BeginInvokeSafe(() => { _liveState.ForeColor = Theme.Danger; _liveState.Text = "Stopped with error"; ShowBanner("Live camera error", Theme.Danger); _details.Text = err; }),
                () => BeginInvokeSafe(LiveStopped));
            _start.Enabled = false; _stop.Enabled = true; _source.Enabled = false;
        }
        catch (Exception ex)
        {
            _liveState.Text = "Camera idle";
            MessageBox.Show(FindForm(), ex.Message.Contains("cannot find") || ex is System.ComponentModel.Win32Exception
                ? "Python was not found. Run setup.bat first (or set CIS_PYTHON)." : ex.Message, "Live camera", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void StopLive()
    {
        try { if (_live != null && !_live.HasExited) _live.Kill(true); } catch { }
    }

    private void LiveStopped()
    {
        _start.Enabled = true; _stop.Enabled = false; _source.Enabled = true;
        if (_liveState.ForeColor != Theme.Danger) { _liveState.ForeColor = Theme.Muted; _liveState.Text = "Camera idle"; }
    }

    private void OnLiveEvent(JsonElement ev)
    {
        string kind = ev.TryGetProperty("event", out var k) ? k.GetString() : "";
        if (kind == "started")
        {
            _liveState.ForeColor = Theme.Accent2;
            _liveState.Text = $"Live - {ev.GetProperty("enrolled_faces").GetInt32()} enrolled face(s). Close the video window or press Stop.";
        }
        else if (kind == "match")
        {
            string name = ev.GetProperty("name").GetString();
            string status = ev.GetProperty("status").GetString();
            _events.Rows.Insert(0, DateTime.Now.ToString("HH:mm:ss"), name, ev.GetProperty("case_no").GetString(), status,
                                $"{ev.GetProperty("similarity").GetDouble():0}%");
            _events.ClearSelection();
            ShowBanner($"LIVE MATCH: {name}", Theme.Danger);
            _details.Text = $"{name}\nStatus: {status}   Risk: {ev.GetProperty("risk").GetString()}\nSimilarity {ev.GetProperty("similarity").GetDouble():0}% at {DateTime.Now:HH:mm:ss}";
            System.Media.SystemSounds.Exclamation.Play();
        }
    }

    private void BeginInvokeSafe(Action a)
    {
        try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopLive();
            _preview.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
