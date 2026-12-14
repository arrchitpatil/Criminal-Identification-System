using CriminalId.App.Forms;
using CriminalId.App.Services;

namespace CriminalId.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        Application.ThreadException += (s, e) => ShowFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowFatal(e.ExceptionObject as Exception);

        while (true)
        {
            using (var login = new LoginForm())
            {
                if (login.ShowDialog() != DialogResult.OK) break;
            }
            var main = new MainForm();
            Application.Run(main);
            if (!main.LoggedOut) break;          // window closed -> exit; "Sign out" -> back to login
            Session.Clear();
        }
    }

    private static void ShowFatal(Exception ex)
    {
        MessageBox.Show("Unexpected error:\n\n" + (ex?.Message ?? "unknown"), "Criminal Identification System",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
