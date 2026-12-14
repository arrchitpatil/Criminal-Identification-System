using CriminalId.App.Models;
using CriminalId.App.Ui;

namespace CriminalId.App.Forms;

public sealed class OffenceDialog : Form
{
    public CrimeRecord Result { get; private set; }

    private readonly int _criminalId;
    private readonly ComboBox _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat, BackColor = Theme.PanelAlt, ForeColor = Theme.Text, Font = Theme.Ui(10.5f) };
    private readonly InputBox _fir = new InputBox(), _city = new InputBox(), _state = new InputBox();
    private readonly DateTimePicker _date = new DateTimePicker { ShowCheckBox = true, Format = DateTimePickerFormat.Short, MaxDate = DateTime.Today, Font = Theme.Ui(10.5f) };
    private readonly TextBox _desc = new TextBox { Multiline = true, Height = 80, BackColor = Theme.PanelAlt, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Ui(10f) };

    public OffenceDialog(int criminalId, IEnumerable<string> knownTypes)
    {
        _criminalId = criminalId;
        Text = "Add offence";
        ClientSize = new Size(540, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.Ui(10f);

        _type.Items.AddRange(knownTypes.Cast<object>().ToArray());
        var t = FormKit.Grid();
        FormKit.Row(t, "Crime type *", _type);
        FormKit.Row(t, "FIR number", _fir);
        FormKit.Row(t, "Date", _date);
        FormKit.Row(t, "City", _city);
        FormKit.Row(t, "State", _state);
        FormKit.Row(t, "Description", _desc, 80);
        var bar = FormKit.Buttons(this, out var ok, out var cancel, "Add");
        Controls.Add(t);
        Controls.Add(bar);
        ok.Click += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(_type.Text))
            {
                MessageBox.Show(this, "Choose or type a crime type.", "Missing information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Result = new CrimeRecord
            {
                CriminalId = _criminalId, CrimeType = _type.Text.Trim(), FirNo = Nz(_fir.Text), City = Nz(_city.Text),
                State = Nz(_state.Text), Description = Nz(_desc.Text), OccurredOn = _date.Checked ? _date.Value.Date : (DateTime?)null
            };
            DialogResult = DialogResult.OK;
        };
    }

    private static string Nz(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
