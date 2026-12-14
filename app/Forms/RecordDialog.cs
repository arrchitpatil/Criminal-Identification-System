using CriminalId.App.Models;
using CriminalId.App.Ui;

namespace CriminalId.App.Forms;

public sealed class RecordDialog : Form
{
    public Criminal Result { get; private set; }

    private readonly Criminal _src;
    private readonly InputBox _case = new InputBox(), _name = new InputBox(), _alias = new InputBox(),
                              _city = new InputBox(), _state = new InputBox(), _addr = new InputBox();
    private readonly ComboBox _gender = FormKit.Combo("Male", "Female", "Other");
    private readonly ComboBox _status = FormKit.Combo("Wanted", "In Custody", "Released", "Under Investigation");
    private readonly ComboBox _risk = FormKit.Combo("Low", "Medium", "High");
    private readonly DateTimePicker _dob = new DateTimePicker { ShowCheckBox = true, Format = DateTimePickerFormat.Short, Checked = false, MaxDate = DateTime.Today, Font = Theme.Ui(10.5f) };
    private readonly NumericUpDown _height = new NumericUpDown { Minimum = 0, Maximum = 260 };
    private readonly TextBox _notes = new TextBox { Multiline = true, Height = 90, BackColor = Theme.PanelAlt, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Ui(10f) };

    public RecordDialog(Criminal existing = null)
    {
        _src = existing;
        var f = this;
        f.Text = existing == null ? "New criminal record" : "Edit record";
        f.ClientSize = new Size(580, 760);
        f.StartPosition = FormStartPosition.CenterParent;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
        f.BackColor = Theme.Bg; f.ForeColor = Theme.Text; f.Font = Theme.Ui(10f);

        FormKit.StyleNumeric(_height);
        var t = FormKit.Grid();
        FormKit.Row(t, "Case number *", _case);
        FormKit.Row(t, "Full name *", _name);
        FormKit.Row(t, "Alias", _alias);
        FormKit.Row(t, "Gender", _gender);
        FormKit.Row(t, "Date of birth", _dob);
        FormKit.Row(t, "Height (cm)", _height);
        FormKit.Row(t, "City", _city);
        FormKit.Row(t, "State", _state);
        FormKit.Row(t, "Address", _addr);
        FormKit.Row(t, "Status", _status);
        FormKit.Row(t, "Risk level", _risk);
        FormKit.Row(t, "Notes", _notes, 90);

        var bar = FormKit.Buttons(this, out var ok, out var cancel);
        Controls.Add(t);
        Controls.Add(bar);
        ok.Click += (s, e) => OnSave();

        if (existing != null)
        {
            _case.Text = existing.CaseNo; _name.Text = existing.FullName; _alias.Text = existing.Alias;
            _gender.SelectedItem = existing.Gender; _status.SelectedItem = existing.Status; _risk.SelectedItem = existing.RiskLevel;
            if (existing.Dob.HasValue) { _dob.Value = existing.Dob.Value; _dob.Checked = true; }
            _height.Value = existing.HeightCm ?? 0;
            _city.Text = existing.City; _state.Text = existing.State; _addr.Text = existing.Address; _notes.Text = existing.Notes;
        }
    }

    private static string Nz(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void OnSave()
    {
        if (string.IsNullOrWhiteSpace(_case.Text) || string.IsNullOrWhiteSpace(_name.Text))
        {
            MessageBox.Show(this, "Case number and full name are required.", "Missing information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Result = new Criminal
        {
            Id = _src?.Id ?? 0,
            CaseNo = _case.Text.Trim(), FullName = _name.Text.Trim(), Alias = Nz(_alias.Text),
            Gender = (string)_gender.SelectedItem, Dob = _dob.Checked ? _dob.Value.Date : (DateTime?)null,
            HeightCm = _height.Value > 0 ? (int)_height.Value : (int?)null,
            City = Nz(_city.Text), State = Nz(_state.Text), Address = Nz(_addr.Text),
            Status = (string)_status.SelectedItem, RiskLevel = (string)_risk.SelectedItem, Notes = Nz(_notes.Text),
            PhotoPath = _src?.PhotoPath
        };
        DialogResult = DialogResult.OK;
    }
}
