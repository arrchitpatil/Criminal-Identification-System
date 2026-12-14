using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace CriminalId.App.Ui;

public enum BtnKind { Primary, Secondary, Danger, Ghost }

public static class Theme
{
    public static readonly Color Bg = ColorTranslator.FromHtml("#0F1724");
    public static readonly Color Sidebar = ColorTranslator.FromHtml("#0B1220");
    public static readonly Color Panel = ColorTranslator.FromHtml("#162033");
    public static readonly Color PanelAlt = ColorTranslator.FromHtml("#1B2740");
    public static readonly Color Border = ColorTranslator.FromHtml("#26344D");
    public static readonly Color Text = ColorTranslator.FromHtml("#E6EDF7");
    public static readonly Color Muted = ColorTranslator.FromHtml("#8EA0BC");
    public static readonly Color Accent = ColorTranslator.FromHtml("#4C8DFF");
    public static readonly Color AccentDark = ColorTranslator.FromHtml("#2F6FE0");
    public static readonly Color Accent2 = ColorTranslator.FromHtml("#22D3A6");
    public static readonly Color Danger = ColorTranslator.FromHtml("#FF6B81");
    public static readonly Color Warn = ColorTranslator.FromHtml("#FFB547");

    public static Font Ui(float size = 10f, FontStyle style = FontStyle.Regular) => new Font("Segoe UI", size, style);

    public static Color StatusColor(string s) => s switch
    {
        "Wanted" => Danger, "In Custody" => Accent, "Released" => Accent2, _ => Warn
    };

    public static Color RiskColor(string s) => s switch { "High" => Danger, "Medium" => Warn, _ => Accent2 };

    public static Bitmap LoadImage(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            using var ms = new MemoryStream(File.ReadAllBytes(path));
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch { return null; }
    }

    public static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        int d = Math.Max(radius * 2, 1);
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Label Label(string text, float size = 10f, FontStyle style = FontStyle.Regular, Color? color = null)
    {
        return new Label
        {
            Text = text, AutoSize = true, Font = Ui(size, style), ForeColor = color ?? Text, BackColor = Color.Transparent
        };
    }

    public static void StyleButton(Button b, BtnKind kind = BtnKind.Secondary)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.Cursor = Cursors.Hand;
        b.Font = Ui(10f, FontStyle.Bold);
        b.Height = 40;
        b.UseVisualStyleBackColor = false;
        Color back, hover, fore = Color.White;
        switch (kind)
        {
            case BtnKind.Primary: back = Accent; hover = AccentDark; break;
            case BtnKind.Danger: back = ColorTranslator.FromHtml("#C23B52"); hover = Danger; break;
            case BtnKind.Ghost: back = Color.Transparent; hover = PanelAlt; fore = Muted; break;
            default: back = PanelAlt; hover = ColorTranslator.FromHtml("#26365A"); break;
        }
        b.BackColor = back;
        b.ForeColor = fore;
        b.FlatAppearance.MouseOverBackColor = hover;
        b.FlatAppearance.MouseDownBackColor = hover;
    }

    public static Button Button(string text, BtnKind kind = BtnKind.Secondary, int width = 140)
    {
        var b = new Button { Text = text, Width = width };
        StyleButton(b, kind);
        return b;
    }

    public static void StyleCombo(ComboBox c)
    {
        c.DropDownStyle = ComboBoxStyle.DropDownList;
        c.FlatStyle = FlatStyle.Flat;
        c.BackColor = PanelAlt;
        c.ForeColor = Text;
        c.Font = Ui(10f);
    }

    public static void StyleGrid(DataGridView g)
    {
        g.BorderStyle = BorderStyle.None;
        g.BackgroundColor = Panel;
        g.GridColor = Border;
        g.EnableHeadersVisualStyles = false;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 38;
        g.ColumnHeadersDefaultCellStyle.BackColor = PanelAlt;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = PanelAlt;
        g.ColumnHeadersDefaultCellStyle.Font = Ui(9f, FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        g.DefaultCellStyle.BackColor = Panel;
        g.DefaultCellStyle.ForeColor = Text;
        g.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#27407A");
        g.DefaultCellStyle.SelectionForeColor = Color.White;
        g.DefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        g.DefaultCellStyle.Font = Ui(9.75f);
        g.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#18243A");
        g.RowTemplate.Height = 36;
        g.RowHeadersVisible = false;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.ReadOnly = true;
        g.MultiSelect = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
    }
}

/// <summary>Semi-transparent rounded "glass" panel that lets the page background image show through.</summary>
public class Card : Panel
{
    public int Radius { get; set; } = 16;
    public Color Fill { get; set; } = Color.FromArgb(222, 22, 32, 51);
    public Color Outline { get; set; } = Color.FromArgb(80, 120, 150, 200);

    public Card()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Padding = new Padding(18);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var fill = new SolidBrush(Fill);
        using var pen = new Pen(Outline, 1f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>Text box with padding, flat fill and an accent border while focused.</summary>
public class InputBox : Panel
{
    public TextBox Inner { get; }
    private bool _focused;

    public override string Text { get => Inner.Text; set => Inner.Text = value; }
    public string Placeholder { get => Inner.PlaceholderText; set => Inner.PlaceholderText = value; }
    public bool Password { get => Inner.UseSystemPasswordChar; set => Inner.UseSystemPasswordChar = value; }

    public InputBox()
    {
        Height = 42;
        BackColor = Theme.PanelAlt;
        Padding = new Padding(12, 11, 12, 4);
        Inner = new TextBox
        {
            BorderStyle = BorderStyle.None, BackColor = Theme.PanelAlt, ForeColor = Theme.Text,
            Font = Theme.Ui(10.5f), Dock = DockStyle.Fill
        };
        Inner.GotFocus += (s, e) => { _focused = true; Invalidate(); };
        Inner.LostFocus += (s, e) => { _focused = false; Invalidate(); };
        Controls.Add(Inner);
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(_focused ? Theme.Accent : Theme.Border, _focused ? 2f : 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>Panel that paints a cover-fit background image with a dark overlay (cached for fast repaints).</summary>
public class BgPanel : Panel
{
    private Image _src;
    private Bitmap _cache;
    public int OverlayAlpha { get; set; } = 120;

    public Image BackgroundPicture
    {
        get => _src;
        set { _src = value; Rebuild(); Invalidate(); }
    }

    public BgPanel()
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    private void Rebuild()
    {
        _cache?.Dispose();
        _cache = null;
        if (_src == null || Width < 2 || Height < 2) return;
        var bmp = new Bitmap(Width, Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Max((float)Width / _src.Width, (float)Height / _src.Height);
            float w = _src.Width * scale, h = _src.Height * scale;
            g.DrawImage(_src, (Width - w) / 2f, (Height - h) / 2f, w, h);
            using var ov = new SolidBrush(Color.FromArgb(OverlayAlpha, Theme.Bg));
            g.FillRectangle(ov, 0, 0, Width, Height);
        }
        _cache = bmp;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Rebuild();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_cache != null) e.Graphics.DrawImageUnscaled(_cache, 0, 0);
        else e.Graphics.Clear(Theme.Bg);
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _cache?.Dispose(); _src?.Dispose(); }
        base.Dispose(disposing);
    }
}

public class NavButton : Button
{
    private bool _active;
    public bool Active { get => _active; set { _active = value; BackColor = value ? Theme.PanelAlt : Theme.Sidebar; Invalidate(); } }

    public NavButton(string text)
    {
        Text = "   " + text;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#131E33");
        FlatAppearance.MouseDownBackColor = Theme.PanelAlt;
        BackColor = Theme.Sidebar;
        ForeColor = Theme.Text;
        Font = Theme.Ui(10.5f);
        TextAlign = ContentAlignment.MiddleLeft;
        Padding = new Padding(14, 0, 0, 0);
        Height = 48;
        Dock = DockStyle.Top;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        base.OnPaint(pevent);
        if (_active)
        {
            using var b = new SolidBrush(Theme.Accent);
            pevent.Graphics.FillRectangle(b, 0, 8, 4, Height - 16);
        }
    }
}

/// <summary>Small coloured pill used for status / risk.</summary>
public class Pill : Label
{
    public Pill(string text, Color color)
    {
        AutoSize = false;
        Text = text;
        ForeColor = color;
        BackColor = Color.FromArgb(40, color);
        Font = Theme.Ui(9f, FontStyle.Bold);
        TextAlign = ContentAlignment.MiddleCenter;
        Height = 26;
        Width = Math.Max(70, text.Length * 9 + 24);
    }
}
