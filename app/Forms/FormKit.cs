using CriminalId.App.Ui;

namespace CriminalId.App.Forms;

/// <summary>Shared helpers for the dark modal dialogs.</summary>
public static class FormKit
{
    public static Form Dialog(string title, int width, int height)
    {
        var f = new Form
        {
            Text = title, ClientSize = new Size(width, height), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            BackColor = Theme.Bg, ForeColor = Theme.Text, Font = Theme.Ui(10f)
        };
        return f;
    }

    public static TableLayoutPanel Grid()
    {
        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(24, 20, 24, 8), BackColor = Theme.Bg
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return t;
    }

    public static void Row(TableLayoutPanel t, string label, Control c, int height = 0)
    {
        var l = new Label { Text = label, AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = Theme.Ui(9.5f), TextAlign = ContentAlignment.MiddleLeft, Height = 44 };
        c.Dock = DockStyle.Fill;
        c.Margin = new Padding(0, 4, 0, 4);
        if (height > 0) c.Height = height;
        l.Margin = new Padding(0, 4, 0, 4);
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(l);
        t.Controls.Add(c);
    }

    public static ComboBox Combo(params string[] items)
    {
        var c = new ComboBox { Height = 36 };
        Theme.StyleCombo(c);
        c.Items.AddRange(items);
        if (items.Length > 0) c.SelectedIndex = 0;
        return c;
    }

    public static Panel Buttons(Form owner, out Button ok, out Button cancel, string okText = "Save")
    {
        var p = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = Theme.Sidebar, Padding = new Padding(24, 14, 24, 14) };
        ok = Theme.Button(okText, BtnKind.Primary, 130); cancel = Theme.Button("Cancel", BtnKind.Secondary, 110);
        ok.Dock = DockStyle.Right; cancel.Dock = DockStyle.Right;
        p.Controls.Add(ok);
        p.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 10 });
        p.Controls.Add(cancel);
        owner.AcceptButton = null;
        cancel.DialogResult = DialogResult.Cancel;
        owner.CancelButton = cancel;
        return p;
    }

    public static void StyleNumeric(NumericUpDown n)
    {
        n.BackColor = Theme.PanelAlt; n.ForeColor = Theme.Text; n.BorderStyle = BorderStyle.FixedSingle; n.Font = Theme.Ui(10.5f);
    }
}
