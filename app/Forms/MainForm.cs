using CriminalId.App.Pages;
using CriminalId.App.Services;
using CriminalId.App.Ui;

namespace CriminalId.App.Forms;

public sealed class MainForm : Form
{
    public bool LoggedOut { get; private set; }

    private readonly Panel _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
    private readonly Panel _sidebar = new Panel { Dock = DockStyle.Left, Width = 236, BackColor = Theme.Sidebar };
    private readonly Dictionary<string, NavButton> _nav = new();
    private Control _page;

    public MainForm()
    {
        Text = "Criminal Identification System";
        ClientSize = new Size(1380, 840);
        MinimumSize = new Size(1150, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        Font = Theme.Ui(10f);
        try { var ico = AppPaths.Asset("branding/app.ico"); if (File.Exists(ico)) Icon = new Icon(ico); } catch { }

        Controls.Add(_content);     // Fill first, then the docked edge (WinForms docking order)
        Controls.Add(_sidebar);
        BuildSidebar();
        Navigate("dashboard");
    }

    private void BuildSidebar()
    {
        var logo = new PictureBox { Location = new Point(20, 22), Size = new Size(44, 44), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
        logo.Image = Theme.LoadImage(AppPaths.Asset("branding/logo_256.png"));
        var name = Theme.Label("Criminal ID", 13f, FontStyle.Bold); name.Location = new Point(72, 24);
        var sub = Theme.Label("Identification System", 8.5f, FontStyle.Regular, Theme.Muted); sub.Location = new Point(73, 49);
        _sidebar.Controls.AddRange(new Control[] { logo, name, sub });

        string[,] items = { { "dashboard", "Dashboard" }, { "records", "Criminal records" }, { "identify", "Identify face" }, { "analytics", "Crime analytics" } };
        int y = 104;
        for (int i = 0; i < items.GetLength(0); i++)
        {
            var key = items[i, 0];
            var b = new NavButton(items[i, 1]) { Dock = DockStyle.None, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            b.SetBounds(0, y, _sidebar.Width, 48);
            b.Click += (s, e) => Navigate(key);
            _sidebar.Controls.Add(b);
            _nav[key] = b;
            y += 52;
        }

        var user = Session.User;
        var who = Theme.Label(user?.Username ?? "", 10.5f, FontStyle.Bold);
        who.Left = 20;
        var role = Theme.Label((user?.Role ?? "").ToUpperInvariant(), 8.5f, FontStyle.Bold, Theme.Accent2);
        role.Left = 20;
        var out_ = Theme.Button("Sign out", BtnKind.Secondary, 196);
        out_.Left = 20;
        out_.Click += async (s, e) =>
        {
            await Session.Db.AuditAsync(Session.User?.Username ?? "?", "logout");
            LoggedOut = true;
            Close();
        };
        _sidebar.Controls.AddRange(new Control[] { who, role, out_ });
        void PlaceBottom()
        {
            who.Top = _sidebar.Height - 124;
            role.Top = _sidebar.Height - 98;
            out_.Top = _sidebar.Height - 70;
        }
        _sidebar.Resize += (s, e) => PlaceBottom();
        PlaceBottom();
    }

    public void Navigate(string key)
    {
        foreach (var kv in _nav) kv.Value.Active = kv.Key == key;
        var old = _page;
        Control next = key switch
        {
            "records" => new RecordsPage(),
            "identify" => new IdentifyPage(),
            "analytics" => new AnalyticsPage(),
            _ => new DashboardPage(Navigate)
        };
        next.Dock = DockStyle.Fill;
        _content.Controls.Add(next);
        _page = next;
        if (old != null) { _content.Controls.Remove(old); old.Dispose(); }
    }
}
