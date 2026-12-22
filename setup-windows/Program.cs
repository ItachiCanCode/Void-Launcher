using System.Drawing.Imaging;

namespace VoidLauncherSetup;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length >= 1 && args[0] == "--selftest") return SelfTest.Run(args.Length > 1 ? args[1] : "previews");

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show("Something unexpected happened:\n\n" + e.Exception.Message + "\n\nPlease close and reopen the app. If it keeps happening, report it at " +
                Core.ReleasesUrl.Replace("/releases/latest", "/issues") + ".",
                "Void Launcher Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.Run(new MainForm());
        return 0;
    }
}

/// <summary>`VoidLauncherSetup.exe --selftest [folder]`: checks the logic and renders every screen to PNG files (used by CI).</summary>
static class SelfTest
{
    public static int Run(string outDir)
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add(what); }
        try
        {
            Check(Core.ParseTarget("192.168.1.50") is { Host: "192.168.1.50", Port: 5555 }, "ParseTarget plain");
            Check(Core.ParseTarget(" 10.0.0.2:5556 ") is { Host: "10.0.0.2", Port: 5556 }, "ParseTarget with port");
            foreach (var bad in new[] { "", "tv", "192.168.1", "192.168.1.256", "1.2.3.4:0", "1.2.3.4:70000", "1.2.3.4:", "a.b.c.d" })
                Check(Core.ParseTarget(bad) == null, "ParseTarget should reject '" + bad + "'");
            Check(Core.Candidates("192.168.1.23").Count() == 253, "Candidates count");
            Check(!Core.Candidates("192.168.1.23").Contains("192.168.1.23"), "Candidates exclude self");
            var sums = "ABC123  VoidLauncher.apk\nfff000 *VoidLauncherSetup.exe\n";
            Check(Core.ParseChecksum(sums, "VoidLauncher.apk") == "abc123", "ParseChecksum plain");
            Check(Core.ParseChecksum(sums, "VoidLauncherSetup.exe") == "fff000", "ParseChecksum binary marker");
            Check(Core.ParseChecksum(sums, "missing.apk") == null, "ParseChecksum missing");
            var tmp = Path.GetTempFileName();
            File.WriteAllText(tmp, "hello");
            Check(Core.Sha256(tmp) == "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", "Sha256");
            File.Delete(tmp);
            Check(Core.ParseResumedPackage("  mResumedActivity: ActivityRecord{abc123 u0 com.google.android.tvlauncher/.MainActivity t12}") == "com.google.android.tvlauncher", "ParseResumedPackage 1");
            Check(Core.ParseResumedPackage("junk\n  topResumedActivity=ActivityRecord{1234 u10 com.android.tv.settings/.MainSettings t5}") == "com.android.tv.settings", "ParseResumedPackage 2");
            Check(Core.ParseResumedPackage("nothing useful") == null, "ParseResumedPackage none");
            Check(Core.IsValidPackage("com.google.android.tvlauncher"), "IsValidPackage ok");
            foreach (var bad in new[] { "", "nodots", "a.b; rm -rf /", "a.b c", "a.b$(id)", "../x", "a..b" })
                Check(!Core.IsValidPackage(bad), "IsValidPackage should reject '" + bad + "'");
            Check(Core.Explain("actively refused it. (10061)").Contains("USB debugging"), "Explain refused");
            Check(Core.Explain("Checksum mismatch: damaged").Contains("not installed"), "Explain checksum");
            Check(Core.Explain("Download failed: HTTP 404").Contains("no published"), "Explain 404");

            Directory.CreateDirectory(outDir);
            int n = 1;
            foreach (var state in new[] { "ready", "choose", "installing", "installed", "installedHome", "failed" })
            {
                using var f = new MainForm(demo: true) { StartPosition = FormStartPosition.Manual, Location = new Point(30, 30) };
                f.Show();
                f.DemoState(state);
                for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(80); }
                Capture(f, Path.Combine(outDir, $"windows-{n++}-{state}.png"));
                f.Close();
            }
        }
        catch (Exception ex) { failures.Add("exception: " + ex); }
        File.WriteAllText(Path.Combine(outDir, "selftest.txt"), failures.Count == 0 ? "PASS" : string.Join("\n", failures));
        return failures.Count == 0 ? 0 : 1;
    }

    static void Capture(Form f, string path)
    {
        // Only the app's own area (no title bar, no desktop around it).
        var size = f.ClientSize;
        using var bmp = new Bitmap(size.Width, size.Height);
        try
        {
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(f.PointToScreen(Point.Empty), Point.Empty, size);
        }
        catch { f.DrawToBitmap(bmp, new Rectangle(Point.Empty, size)); }
        bmp.Save(path, ImageFormat.Png);
    }
}
