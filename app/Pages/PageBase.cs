using CriminalId.App.Services;
using CriminalId.App.Ui;

namespace CriminalId.App.Pages;

/// <summary>Page with a background image, a title header and a transparent body area.</summary>
public abstract class PageBase : BgPanel
{
    protected readonly Panel Body = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(28, 0, 28, 24) };
    protected readonly Panel Header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Color.Transparent };

    protected PageBase(string title, string subtitle, string backgroundFile, int overlay = 105)
    {
        OverlayAlpha = overlay;
        BackgroundPicture = Theme.LoadImage(AppPaths.Asset("backgrounds/" + backgroundFile));
        var t = Theme.Label(title, 22f, FontStyle.Bold); t.Location = new Point(28, 20);
        var s = Theme.Label(subtitle, 10.5f, FontStyle.Regular, Theme.Muted); s.Location = new Point(30, 60);
        Header.Controls.Add(t);
        Header.Controls.Add(s);
        Controls.Add(Body);       // Fill first
        Controls.Add(Header);
    }

    protected static Card TitledCard(string title, Control content)
    {
        var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(16, 12, 16, 16) };
        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        var l = Theme.Label(title, 11.5f, FontStyle.Bold);
        l.AutoSize = false; l.Dock = DockStyle.Top; l.Height = 34;
        card.Controls.Add(l);
        return card;
    }

    protected static void Fail(Control owner, Exception ex)
    {
        MessageBox.Show(owner.FindForm(), ex.Message, "Operation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
