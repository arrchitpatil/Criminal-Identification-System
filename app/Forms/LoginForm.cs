using CriminalId.App.Services;
using CriminalId.App.Ui;

namespace CriminalId.App.Forms;

public sealed class LoginForm : Form
{
    private readonly BgPanel _root = new BgPanel { Dock = DockStyle.Fill, OverlayAlpha = 40 };
    private readonly Card _card = new Card { Width = 420, Height = 520, Padding = new Padding(32) };
    private readonly InputBox _user = new InputBox { Placeholder = "Username" };
    private readonly InputBox _pass = new InputBox { Placeholder = "Password", Password = true };
    private readonly Button _signIn = Theme.Button("Sign in", BtnKind.Primary, 356);
    private readonly Label _status = new Label { AutoSize = false, Height = 56, Width = 356, ForeColor = Theme.Danger, Font = Theme.Ui(9.25f), BackColor = Color.Transparent };
    private int _fails;
    private DateTime _lockedUntil = DateTime.MinValue;

    public LoginForm()
    {
        Text = "Criminal Identification System - Sign in";
        ClientSize = new Size(1100, 680);
        MinimumSize = new Size(900, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        Font = Theme.Ui(10f);
        TryLoadIcon();

        _root.BackgroundPicture = Theme.LoadImage(AppPaths.Asset("backgrounds/login_bg.jpg"));
        Controls.Add(_root);

        // left-hand branding text
        var brand = new Panel { BackColor = Color.Transparent, Location = new Point(70, 0), Size = new Size(520, 300) };
        brand.Controls.Add(Theme.Label("CRIMINAL\nIDENTIFICATION\nSYSTEM", 30f, FontStyle.Bold));
        var tag = Theme.Label("Face recognition, record management and\ncrime analytics for investigators.", 12f, FontStyle.Regular, Theme.Muted);
        tag.Location = new Point(2, 180);
        brand.Controls.Add(tag);
        _root.Controls.Add(brand);
        _root.Controls.Add(_card);

        BuildCard();
        _root.Resize += (s, e) => PlaceChildren(brand);
        Shown += (s, e) => { PlaceChildren(brand); _user.Inner.Focus(); };
        AcceptButton = _signIn;
        _signIn.Click += async (s, e) => await DoLoginAsync();
    }

    private void TryLoadIcon()
    {
        try { var ico = AppPaths.Asset("branding/app.ico"); if (File.Exists(ico)) Icon = new Icon(ico); } catch { }
    }

    private void PlaceChildren(Panel brand)
    {
        _card.Location = new Point(Math.Max(_root.Width - _card.Width - 90, 20), Math.Max((_root.Height - _card.Height) / 2, 10));
        brand.Top = Math.Max((_root.Height - brand.Height) / 2 - 30, 10);
        brand.Left = Math.Max(Math.Min(70, _card.Left - brand.Width - 20), 10);
    }

    private void BuildCard()
    {
        int x = 32, w = 356;
        var logo = new PictureBox { Location = new Point(x, 30), Size = new Size(64, 64), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
        logo.Image = Theme.LoadImage(AppPaths.Asset("branding/logo_256.png"));
        var title = Theme.Label("Welcome back", 20f, FontStyle.Bold); title.Location = new Point(x, 108);
        var sub = Theme.Label("Sign in to continue", 10.5f, FontStyle.Regular, Theme.Muted); sub.Location = new Point(x, 148);

        var lu = Theme.Label("USERNAME", 8.5f, FontStyle.Bold, Theme.Muted); lu.Location = new Point(x, 192);
        _user.Location = new Point(x, 214); _user.Width = w;
        var lp = Theme.Label("PASSWORD", 8.5f, FontStyle.Bold, Theme.Muted); lp.Location = new Point(x, 272);
        _pass.Location = new Point(x, 294); _pass.Width = w;
        _signIn.Location = new Point(x, 358); _signIn.Height = 46;
        _status.Location = new Point(x, 416);

        var foot = Theme.Label("Authorised personnel only. Activity is logged.", 8.5f, FontStyle.Regular, Theme.Muted);
        foot.Location = new Point(x, 480);

        _card.Controls.AddRange(new Control[] { logo, title, sub, lu, _user, lp, _pass, _signIn, _status, foot });
    }

    private async Task DoLoginAsync()
    {
        if (DateTime.Now < _lockedUntil)
        {
            _status.ForeColor = Theme.Warn;
            _status.Text = $"Too many attempts. Try again in {(int)(_lockedUntil - DateTime.Now).TotalSeconds + 1} s.";
            return;
        }
        string u = _user.Text.Trim(), p = _pass.Text;
        if (u.Length == 0 || p.Length == 0) { _status.ForeColor = Theme.Warn; _status.Text = "Enter your username and password."; return; }

        _signIn.Enabled = false;
        _status.ForeColor = Theme.Muted; _status.Text = "Signing in...";
        try
        {
            var info = await Session.Db.AuthenticateAsync(u, p);
            if (info == null)
            {
                _fails++;
                _pass.Text = "";
                _status.ForeColor = Theme.Danger;
                if (_fails >= 5) { _lockedUntil = DateTime.Now.AddSeconds(30); _fails = 0; _status.Text = "Too many failed attempts. Locked for 30 seconds."; }
                else _status.Text = "Invalid username or password.";
                await Session.Db.AuditAsync(u, "login_failed");
                return;
            }
            Session.SignIn(info);
            await Session.Db.AuditAsync(info.Username, "login");
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            _status.ForeColor = Theme.Danger;
            _status.Text = "Cannot reach the database.\n" + ex.Message + "\nCheck config.ini and run setup.bat.";
        }
        finally { _signIn.Enabled = true; }
    }
}
