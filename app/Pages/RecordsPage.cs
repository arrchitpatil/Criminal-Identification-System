using CriminalId.App.Forms;
using CriminalId.App.Models;
using CriminalId.App.Services;
using CriminalId.App.Ui;
using MySqlConnector;

namespace CriminalId.App.Pages;

public sealed class RecordsPage : PageBase
{
    private readonly InputBox _search = new InputBox { Placeholder = "Search name, case no, alias or city", Width = 340 };
    private readonly ComboBox _statusFilter = FormKit.Combo("All statuses", "Wanted", "In Custody", "Released", "Under Investigation");
    private readonly DataGridView _grid = new DataGridView();
    private readonly System.Windows.Forms.Timer _debounce = new System.Windows.Forms.Timer { Interval = 300 };

    // detail pane
    private readonly PictureBox _photo = new PictureBox { Size = new Size(130, 160), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.PanelAlt };
    private readonly Label _name = Theme.Label("Select a record", 15f, FontStyle.Bold);
    private readonly Label _sub = Theme.Label("", 10f, FontStyle.Regular, Theme.Muted);
    private readonly FlowLayoutPanel _pills = new FlowLayoutPanel { BackColor = Color.Transparent, AutoSize = true, WrapContents = false };
    private readonly Label _info = new Label { AutoSize = false, ForeColor = Theme.Muted, Font = Theme.Ui(9.5f), BackColor = Color.Transparent };
    private readonly DataGridView _crimes = new DataGridView();
    private readonly Button _edit = Theme.Button("Edit", BtnKind.Secondary, 90);
    private readonly Button _delete = Theme.Button("Delete", BtnKind.Danger, 90);
    private readonly Button _enrollPhotos = Theme.Button("Enroll photos", BtnKind.Primary, 140);
    private readonly Button _enrollCam = Theme.Button("Enroll by camera", BtnKind.Secondary, 160);
    private readonly Button _addCrime = Theme.Button("+ Offence", BtnKind.Secondary, 110);
    private readonly Button _delCrime = Theme.Button("Remove offence", BtnKind.Ghost, 150);

    private List<Criminal> _rows = new();
    private Criminal _current;
    private int _detailToken;

    public RecordsPage() : base("Criminal records", "Search, create and maintain records. Enroll face photos to enable identification.", "records_bg.jpg")
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // toolbar
        var bar = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 8, 8, 4) };
        _search.Location = new Point(8, 8);
        _statusFilter.SetBounds(364, 11, 200, 36);
        var add = Theme.Button("+ New record", BtnKind.Primary, 150);
        add.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        add.Location = new Point(Math.Max(Width - 250, 600), 6);
        bar.Resize += (s, e) => add.Left = bar.Width - add.Width - 16;
        add.Enabled = Session.User?.CanEdit == true;
        add.Click += async (s, e) => await NewRecordAsync();
        bar.Controls.AddRange(new Control[] { _search, _statusFilter, add });
        layout.Controls.Add(bar, 0, 0);

        // main split
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));

        Theme.StyleGrid(_grid);
        _grid.Columns.Add("case", "CASE"); _grid.Columns.Add("name", "NAME"); _grid.Columns.Add("city", "CITY");
        _grid.Columns.Add("status", "STATUS"); _grid.Columns.Add("risk", "RISK"); _grid.Columns.Add("faces", "FACES");
        _grid.Columns["faces"].FillWeight = 40; _grid.Columns["risk"].FillWeight = 55; _grid.Columns["case"].FillWeight = 70;
        _grid.CellFormatting += (s, e) =>
        {
            if (e.Value == null) return;
            if (e.ColumnIndex == 3) e.CellStyle.ForeColor = Theme.StatusColor(e.Value.ToString());
            if (e.ColumnIndex == 4) e.CellStyle.ForeColor = Theme.RiskColor(e.Value.ToString());
        };
        _grid.SelectionChanged += async (s, e) => await ShowDetailAsync();
        split.Controls.Add(TitledCard("Records", _grid), 0, 0);
        split.Controls.Add(BuildDetail(), 1, 0);
        layout.Controls.Add(split, 0, 1);
        Body.Controls.Add(layout);

        _search.Inner.TextChanged += (s, e) => { _debounce.Stop(); _debounce.Start(); };
        _debounce.Tick += async (s, e) => { _debounce.Stop(); await LoadAsync(); };
        _statusFilter.SelectedIndexChanged += async (s, e) => await LoadAsync();
        SetDetail(null);
    }

    private Card BuildDetail()
    {
        var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(16) };

        Theme.StyleGrid(_crimes);
        _crimes.Columns.Add("date", "DATE"); _crimes.Columns.Add("type", "OFFENCE"); _crimes.Columns.Add("city", "CITY"); _crimes.Columns.Add("fir", "FIR");

        var crimesWrap = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 8, 0, 0) };
        _crimes.Dock = DockStyle.Fill;
        crimesWrap.Controls.Add(_crimes);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 104, BackColor = Color.Transparent, Padding = new Padding(0, 10, 0, 0) };
        buttons.Controls.AddRange(new Control[] { _enrollPhotos, _enrollCam, _addCrime, _delCrime, _edit, _delete });
        foreach (Control c in buttons.Controls) c.Margin = new Padding(0, 0, 8, 8);

        var head = new Panel { Dock = DockStyle.Top, Height = 292, BackColor = Color.Transparent };
        _photo.Location = new Point(0, 0);
        _name.Location = new Point(150, 0);
        _sub.Location = new Point(152, 38);
        _pills.Location = new Point(150, 74);
        _info.SetBounds(0, 172, 480, 120);
        _info.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        head.Controls.AddRange(new Control[] { _photo, _name, _sub, _pills, _info });

        card.Controls.Add(crimesWrap);   // Fill first
        card.Controls.Add(buttons);
        card.Controls.Add(head);

        bool can = Session.User?.CanEdit == true;
        _edit.Enabled = _delete.Enabled = _enrollPhotos.Enabled = _enrollCam.Enabled = _addCrime.Enabled = _delCrime.Enabled = can;
        _edit.Click += async (s, e) => await EditAsync();
        _delete.Click += async (s, e) => await DeleteAsync();
        _enrollPhotos.Click += async (s, e) => await EnrollPhotosAsync();
        _enrollCam.Click += async (s, e) => await EnrollCameraAsync();
        _addCrime.Click += async (s, e) => await AddCrimeAsync();
        _delCrime.Click += async (s, e) => await RemoveCrimeAsync();
        return card;
    }

    protected override async void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        await LoadAsync();
    }

    // ------------------------------------------------------------------ list
    private async Task LoadAsync(int? selectId = null)
    {
        try
        {
            string status = _statusFilter.SelectedIndex <= 0 ? "" : (string)_statusFilter.SelectedItem;
            var rows = await Session.Db.SearchAsync(_search.Text, status);
            if (IsDisposed) return;
            int keep = selectId ?? _current?.Id ?? 0;
            _rows = rows;
            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (var c in rows) _grid.Rows.Add(c.CaseNo, c.FullName, c.City, c.Status, c.RiskLevel, c.FaceCount);
            _grid.ResumeLayout();
            int idx = rows.FindIndex(r => r.Id == keep);
            if (rows.Count == 0) { _grid.ClearSelection(); SetDetail(null); }
            else
            {
                _grid.ClearSelection();
                _grid.Rows[idx >= 0 ? idx : 0].Selected = true;
                _grid.CurrentCell = _grid.Rows[idx >= 0 ? idx : 0].Cells[0];
                await ShowDetailAsync();
            }
        }
        catch (Exception ex) { if (!IsDisposed) Fail(this, ex); }
    }

    private Criminal Selected()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        int i = _grid.SelectedRows[0].Index;
        return i >= 0 && i < _rows.Count ? _rows[i] : null;
    }

    // ------------------------------------------------------------------ detail
    private void SetDetail(Criminal c)
    {
        _current = c;
        _pills.Controls.Clear();
        if (c == null)
        {
            _name.Text = "Select a record"; _sub.Text = ""; _info.Text = "";
            _photo.Image = Theme.LoadImage(AppPaths.Asset("branding/avatar_placeholder.png"));
            _crimes.Rows.Clear();
            return;
        }
        _name.Text = c.FullName;
        _sub.Text = $"{c.CaseNo}" + (string.IsNullOrEmpty(c.Alias) ? "" : $"   a.k.a. {c.Alias}");
        _pills.Controls.Add(new Pill(c.Status, Theme.StatusColor(c.Status)));
        _pills.Controls.Add(new Pill(c.RiskLevel + " risk", Theme.RiskColor(c.RiskLevel)));
        _pills.Controls.Add(new Pill(c.FaceCount > 0 ? $"{c.FaceCount} face photo(s)" : "no face data", c.FaceCount > 0 ? Theme.Accent2 : Theme.Muted));
        foreach (Control p in _pills.Controls) p.Margin = new Padding(0, 0, 8, 0);

        var lines = new List<string>
        {
            $"Gender: {c.Gender}     Born: {(c.Dob.HasValue ? c.Dob.Value.ToString("dd MMM yyyy") : "-")}     Height: {(c.HeightCm.HasValue ? c.HeightCm + " cm" : "-")}",
            $"Location: {string.Join(", ", new[] { c.City, c.State }.Where(x => !string.IsNullOrWhiteSpace(x)))}"
        };
        if (!string.IsNullOrWhiteSpace(c.Address)) lines.Add("Address: " + c.Address);
        if (!string.IsNullOrWhiteSpace(c.Notes)) lines.Add("Notes: " + c.Notes);
        _info.Text = string.Join("\n", lines);

        var old = _photo.Image;
        var img = Theme.LoadImage(AppPaths.Resolve(c.PhotoPath)) ?? Theme.LoadImage(AppPaths.Asset("branding/avatar_placeholder.png"));
        _photo.Image = img;
        old?.Dispose();
    }

    private async Task ShowDetailAsync()
    {
        var c = Selected();
        SetDetail(c);
        _crimes.Rows.Clear();
        if (c == null) return;
        int token = ++_detailToken;
        try
        {
            var crimes = await Session.Db.CrimesAsync(c.Id);
            if (token != _detailToken || IsDisposed) return;
            foreach (var x in crimes)
            {
                int r = _crimes.Rows.Add(x.OccurredOn?.ToString("dd MMM yyyy") ?? "-", x.CrimeType, x.City, x.FirNo);
                _crimes.Rows[r].Tag = x.Id;
            }
        }
        catch (Exception ex) { if (!IsDisposed) Fail(this, ex); }
    }

    // ------------------------------------------------------------------ actions
    private async Task NewRecordAsync()
    {
        using var dlg = new RecordDialog();
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        await SaveAsync(dlg.Result, "create_record");
    }

    private async Task EditAsync()
    {
        var c = Selected(); if (c == null) return;
        using var dlg = new RecordDialog(c);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        await SaveAsync(dlg.Result, "update_record");
    }

    private async Task SaveAsync(Criminal c, string audit)
    {
        try
        {
            int id = await Session.Db.SaveCriminalAsync(c);
            await Session.Db.AuditAsync(Session.User.Username, audit, c.CaseNo);
            await LoadAsync(id);
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            MessageBox.Show(FindForm(), $"Case number '{c.CaseNo}' already exists.", "Duplicate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) { Fail(this, ex); }
    }

    private async Task DeleteAsync()
    {
        var c = Selected(); if (c == null) return;
        var answer = MessageBox.Show(FindForm(), $"Delete {c.FullName} ({c.CaseNo}) together with all offences and face data?\nThis cannot be undone.",
                                     "Confirm delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        try
        {
            await Session.Db.DeleteCriminalAsync(c.Id);
            try
            {
                var dir = AppPaths.Resolve($"data/faces/{c.Id}");
                if (Directory.Exists(dir)) Directory.Delete(dir, true);       // remove stored biometric images too
            }
            catch { }
            await Session.Db.AuditAsync(Session.User.Username, "delete_record", c.CaseNo);
            _current = null;
            await LoadAsync();
        }
        catch (Exception ex) { Fail(this, ex); }
    }

    private async Task AddCrimeAsync()
    {
        var c = Selected(); if (c == null) return;
        try
        {
            var types = await Session.Db.CrimeTypesAsync();
            using var dlg = new OffenceDialog(c.Id, types);
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            await Session.Db.AddCrimeAsync(dlg.Result);
            await Session.Db.AuditAsync(Session.User.Username, "add_offence", c.CaseNo);
            await ShowDetailAsync();
        }
        catch (Exception ex) { Fail(this, ex); }
    }

    private async Task RemoveCrimeAsync()
    {
        if (_crimes.SelectedRows.Count == 0 || _crimes.SelectedRows[0].Tag is not int id) return;
        if (MessageBox.Show(FindForm(), "Remove the selected offence?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { await Session.Db.DeleteCrimeAsync(id); await ShowDetailAsync(); }
        catch (Exception ex) { Fail(this, ex); }
    }

    private async Task EnrollPhotosAsync()
    {
        var c = Selected(); if (c == null) return;
        using var ofd = new OpenFileDialog
        {
            Title = $"Select clear, front-facing photos of {c.FullName}", Multiselect = true,
            Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp|All files|*.*"
        };
        if (ofd.ShowDialog(FindForm()) != DialogResult.OK) return;
        string args = $"enroll --id {c.Id} " + string.Join(" ", ofd.FileNames.Select(f => "--image " + PythonBridge.Q(f)));
        await RunEnrollAsync(args, c, 180_000);
    }

    private async Task EnrollCameraAsync()
    {
        var c = Selected(); if (c == null) return;
        MessageBox.Show(FindForm(), "A camera window will open and capture 5 photos automatically while exactly one face is visible.\nPress ESC in that window to stop early.",
                        "Enroll by camera", MessageBoxButtons.OK, MessageBoxIcon.Information);
        await RunEnrollAsync($"enroll-camera --id {c.Id} --count 5", c, 300_000);
    }

    private async Task RunEnrollAsync(string args, Criminal c, int timeoutMs)
    {
        var form = FindForm();
        form.Cursor = Cursors.WaitCursor;
        var res = await PythonBridge.RunAsync(args, timeoutMs);
        form.Cursor = Cursors.Default;
        if (IsDisposed) return;
        if (!res.HasJson || (!res.Ok && !res.Json.TryGetProperty("results", out _)))
        {
            MessageBox.Show(form, res.Error ?? "Enrollment failed.", "Enrollment", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        int n = res.Json.TryGetProperty("enrolled", out var e) ? e.GetInt32() : 0;
        var problems = new List<string>();
        if (res.Json.TryGetProperty("results", out var arr))
            foreach (var r in arr.EnumerateArray())
                if (r.TryGetProperty("ok", out var ok) && !ok.GetBoolean())
                    problems.Add(Path.GetFileName(r.GetProperty("image").GetString()) + ": " + r.GetProperty("error").GetString());
        string msg = $"{n} face photo(s) enrolled for {c.FullName}.";
        if (problems.Count > 0) msg += "\n\nSkipped:\n" + string.Join("\n", problems.Take(8));
        MessageBox.Show(form, msg, "Enrollment", MessageBoxButtons.OK, n > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        await Session.Db.AuditAsync(Session.User.Username, "enroll_face", $"{c.CaseNo} x{n}");
        await LoadAsync(c.Id);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _debounce.Dispose(); _photo.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}
