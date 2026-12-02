namespace VoidLauncherSetup;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show("Something unexpected happened:\n\n" + e.Exception.Message + "\n\nPlease close and reopen the app. If it keeps happening, report it at " + Core.ReleasesUrl.Replace("/releases/latest", "/issues") + ".",
                "Void Launcher Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.Run(new MainForm());
    }
}
