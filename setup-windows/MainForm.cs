using System.Diagnostics;
using System.Text.RegularExpressions;

namespace VoidLauncherSetup;

/// <summary>Guided setup: 1 Welcome, 2 Prepare the TV, 3 Find the TV, 4 Install with a live checklist.</summary>
sealed class MainForm : Form
{
    static readonly string[] StageNames = { "Download Void Launcher", "Connect to your TV", "Install on your TV", "Try to make it the home screen" };

    readonly Adb adb = new();
    readonly SideBar side = new();
    readonly Panel host = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
    readonly Panel footer = new() { Dock = DockStyle.Bottom, Height = Theme.S(80), BackColor = Theme.Bg };
    readonly PillButton back = new() { Text = "Back", Primary = false, Width = Theme.S(120) };
    readonly PillButton next = new() { Text = "Next", Width = Theme.S(200) };
    readonly List<string> found = new();
    readonly CancellationTokenSource cts = new();

    VStack? current;
    int page, lastHostWidth;
    string tvIp = "";
    string? localApk;
    bool scanning, installing, installed;

    // Step 3
    Para? scanStatus, ipHint;
    VStack? deviceBox;
    TextBox? ipBox;

    // Step 4
    readonly List<StageRow> stages = new();
    PillButton? installBtn;
    VStack? resultBox;
    TextBox? logBox;
    Meter? meter;
    Para? apkNote;

    public MainForm()
    {
        Text = "Void Launcher Setup";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Theme.S(980), Theme.S(680));
        MinimumSize = new Size(Theme.S(820), Theme.S(560));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { /* keep default window icon */ }

        var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        right.Controls.Add(host);
        right.Controls.Add(footer);
        Controls.Add(right);
        Controls.Add(side);

        footer.Controls.Add(back);
        footer.Controls.Add(next);
        footer.Resize += (_, _) => PlaceButtons();
        host.ClientSizeChanged += (_, _) => { if (host.ClientSize.Width != lastHostWidth) Reflow(); };

        back.Click += (_, _) => { if (!installing && page > 0) Show(page - 1); };
        next.Click += (_, _) =>
        {
            if (page < 3) Show(page + 1); else Close();
        };
        FormClosing += (_, _) => cts.Cancel();

        PlaceButtons();
        Show(0);
    }

    void PlaceButtons()
    {
        next.Top = back.Top = Theme.S(16);
        next.Left = footer.Width - next.Width - Theme.S(36);
        back.Left = next.Left - back.Width - Theme.S(12);
    }

    // -------------------------------------------------------------- layout helpers
    static VStack Stack() => new() { Gap = Theme.S(14) };
    static Para Title(string s) => new(s, 22f, Color.White, true);
    static Para Heading(string s) => new(s, 12.5f, Color.White, true);
    static Para Body(string s) => new(s);
    static Para Bullet(string s) => new("\u2022  " + s);

    void Reflow()
    {
        if (current == null) return;
        lastHostWidth = host.ClientSize.Width;
        int w = Math.Max(Theme.S(320), host.ClientSize.Width - Theme.S(80));
        int h = current.HeightFor(w);
        current.SetBounds(Theme.S(40), Theme.S(28), w, h);
        current.Reflow();
        host.AutoScrollMinSize = new Size(0, h + Theme.S(56));
    }

    void Show(int i)
    {
        page = i;
        host.SuspendLayout();
        if (current != null) { host.Controls.Remove(current); current.Dispose(); }
        current = i switch { 0 => PageWelcome(), 1 => PagePrepare(), 2 => PageFind(), _ => PageInstall() };
        host.Controls.Add(current);
        host.AutoScrollPosition = new Point(0, 0);
        host.ResumeLayout();
        Reflow();
        side.Step = i;
        side.Invalidate();
        UpdateNav();
    }

    void UpdateNav()
    {
        back.Visible = page > 0;
        back.Enabled = !installing;
        next.Text = new[] { "Get started", "I've done this", "Continue", "Finish" }[page];
        next.Enabled = page switch { 2 => Core.ParseTarget(tvIp) != null, 3 => installed, _ => true };
        PlaceButtons();
    }

    static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* no browser available */ }
    }

    // -------------------------------------------------------------- step 1
    VStack PageWelcome()
    {
        var p = Stack();
        p.Add(Title("Put Void Launcher on your TV"));
        p.Add(Body("This guide installs Void Launcher on your Android TV or Google TV in about 3 minutes. No cables needed."));
        var need = p.Add(new Card());
        need.Add(Heading("What you'll need"));
        need.Add(Bullet("Your TV and its remote"));
        need.Add(Bullet("This PC, on the same network (Wi-Fi or cable) as the TV"));
        need.Add(Bullet("About 3 minutes"));
        var steps = p.Add(new Card());
        steps.Add(Heading("What happens next"));
        steps.Add(new StepRow(1, "You switch on debugging on the TV (we show you how)."));
        steps.Add(new StepRow(2, "We find your TV on your network."));
        steps.Add(new StepRow(3, "We install Void Launcher on your TV and try to make it your home screen."));
        var note = p.Add(new Card());
        note.Add(Heading("Good to know"));
        note.Add(Body("Windows may say \"unknown publisher\" when this app starts, because it is not code-signed. Choose More info, then Run anyway. The app downloads Google's official adb tool and the Void Launcher release from GitHub."));
        return p;
    }

    // -------------------------------------------------------------- step 2
    VStack PagePrepare()
    {
        var p = Stack();
        p.Add(Title("Turn on debugging on your TV"));
        p.Add(Body("Do this once, using your TV remote. Menu names differ a little between TV brands."));
        var steps = p.Add(new Card());
        steps.Add(new StepRow(1, "Open Settings on your TV."));
        steps.Add(new StepRow(2, "Go to Device Preferences, then About (on some TVs: System, then About)."));
        steps.Add(new StepRow(3, "Select \"Android TV OS build\" (or \"Build\") and press OK 7 times, until it says \"You are now a developer\"."));
        steps.Add(new StepRow(4, "Press Back, then open Developer options."));
        steps.Add(new StepRow(5, "Turn on USB debugging. If you also see \"Network debugging\" or \"ADB debugging over network\", turn that on too."));
        var know = p.Add(new Card());
        know.Add(Heading("Good to know"));
        know.Add(Body("Only a pairing-code mode called \"Wireless debugging\" is not supported. If your TV only has that, install from a USB stick instead."));
        know.Add(new Para("Open the download page").AsLink(() => OpenUrl(Core.ReleasesUrl)));
        return p;
    }

    // -------------------------------------------------------------- step 3
    VStack PageFind()
    {
        var p = Stack();
        p.Add(Title("Find your TV"));
        p.Add(Body("Your PC and TV must be on the same network."));

        var auto = p.Add(new Card());
        auto.Add(Heading("Automatic"));
        var scanBtn = auto.Add(new PillButton { Text = "Scan my network for TVs" });
        scanBtn.Click += async (_, _) => await ScanAsync(scanBtn);
        scanStatus = auto.Add(new Para(found.Count == 0 ? "Make sure the TV is on, then scan." : "Select your TV below."));
        deviceBox = auto.Add(new VStack { Gap = Theme.S(8) });

        var manual = p.Add(new Card());
        manual.Add(Heading("Or type the TV's IP address"));
        manual.Add(Body("On the TV: Settings, Network & Internet, then your network. The IP address is shown there."));
        ipBox = manual.Add(new TextBox
        {
            Font = Theme.F(12f), BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Bg, ForeColor = Color.White, Text = tvIp
        });
        ipBox.TextChanged += (_, _) => { tvIp = ipBox.Text.Trim(); RefreshHint(); UpdateNav(); };
        ipHint = manual.Add(new Para("", 10f, Theme.Muted));

        RefreshDevices();
        RefreshHint();
        return p;
    }

    void RefreshHint()
    {
        if (ipHint == null) return;
        if (tvIp.Length == 0) { ipHint.Text = " "; ipHint.ForeColor = Theme.Muted; }
        else if (Core.ParseTarget(tvIp) != null) { ipHint.Text = "Looks good"; ipHint.ForeColor = Theme.Ok; }
        else { ipHint.Text = "That doesn't look like an IP address. It should look like 192.168.1.50"; ipHint.ForeColor = Theme.Bad; }
    }

    void RefreshDevices()
    {
        if (deviceBox == null) return;
        foreach (var c in deviceBox.Controls.Cast<Control>().ToList()) { deviceBox.Controls.Remove(c); c.Dispose(); }
        foreach (var ip in found)
        {
            var row = new PillButton { Text = "TV   " + ip, Primary = false, Selected = ip == tvIp, Height = Theme.S(44) };
            var captured = ip;
            row.Click += (_, _) => { tvIp = captured; if (ipBox != null) ipBox.Text = captured; RefreshDevices(); UpdateNav(); };
            deviceBox.Add(row);
        }
        Reflow();
    }

    async Task ScanAsync(PillButton button)
    {
        if (scanning) return;
        var ips = Core.LocalIpv4s();
        if (ips.Count == 0)
        {
            if (scanStatus != null) scanStatus.Text = "Couldn't detect your network. Connect to Wi-Fi or a cable, or type the TV's IP address below.";
            Reflow();
            return;
        }
        scanning = true;
        button.Enabled = false;
        found.Clear();
        RefreshDevices();
        if (scanStatus != null) scanStatus.Text = "Scanning your network...";
        var onFound = new Progress<string>(ip => { if (!found.Contains(ip)) { found.Add(ip); RefreshDevices(); } });
        var onProgress = new Progress<(int Done, int Total)>(t =>
        {
            if (scanning && page == 2 && scanStatus != null && (t.Done % 20 == 0 || t.Done == t.Total))
                scanStatus.Text = $"Scanning your network... {t.Done} of {t.Total}";
        });
        try
        {
            await Core.ScanAsync(ips, ip => ((IProgress<string>)onFound).Report(ip),
                (d, t) => ((IProgress<(int, int)>)onProgress).Report((d, t)), cts.Token);
        }
        catch (OperationCanceledException) { return; }
        scanning = false;
        button.Enabled = true;
        if (page == 2 && scanStatus != null)
        {
            scanStatus.Text = found.Count == 0
                ? "No TV found. Check that debugging is on (previous step), then scan again, or type the IP address."
                : $"Found {found.Count}. Select your TV.";
            Reflow();
        }
    }

    // -------------------------------------------------------------- step 4
    VStack PageInstall()
    {
        var p = Stack();
        p.Add(Title("Install on " + tvIp));
        var tip = p.Add(new Card());
        tip.Add(Heading("Watch your TV"));
        tip.Add(Body("When you click Install, a window appears on the TV: \"Allow USB debugging?\". Tick \"Always allow\" and choose Allow."));

        var list = p.Add(new Card());
        stages.Clear();
        foreach (var name in StageNames) stages.Add(list.Add(new StageRow(name)));
        meter = list.Add(new Meter());

        installBtn = p.Add(new PillButton { Text = installed ? "Install again" : "Install now" });
        installBtn.Click += async (_, _) => await InstallAsync();
        apkNote = p.Add(new Para(localApk == null ? "Use a local APK file instead..." : "Using local file: " + Path.GetFileName(localApk) + "  (click to change)", 10f, Theme.Lilac));
        apkNote.AsLink(ChooseApk);

        resultBox = p.Add(new VStack { Visible = false });
        var toggle = p.Add(new Para("Show details", 10f, Theme.Lilac));
        logBox = p.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Visible = false, Height = Theme.S(170),
            Font = new Font("Consolas", 9f), BackColor = Theme.Card, ForeColor = Theme.Muted, BorderStyle = BorderStyle.None
        });
        toggle.AsLink(() =>
        {
            logBox.Visible = !logBox.Visible;
            toggle.Text = logBox.Visible ? "Hide details" : "Show details";
            Reflow();
        });
        return p;
    }

    void ChooseApk()
    {
        using var dlg = new OpenFileDialog { Filter = "Android app (*.apk)|*.apk", Title = "Choose VoidLauncher.apk" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        localApk = dlg.FileName;
        if (apkNote != null) apkNote.Text = "Using local file: " + Path.GetFileName(localApk) + "  (click to change)";
        Reflow();
    }

    void Log(string msg)
    {
        if (logBox == null || string.IsNullOrWhiteSpace(msg)) return;
        logBox.AppendText(msg.Trim() + Environment.NewLine);
    }

    void SetStage(int i, StageState s)
    {
        if (i < stages.Count) stages[i].State = s;
        if (meter != null) meter.Value = stages.Count(x => x.State == StageState.Done) / (float)StageNames.Length;
    }

    async Task WaitForAuthorizationAsync(string addr)
    {
        string last = "";
        for (int i = 0; i < 45; i++)
        {
            var (_, o) = await adb.RunAsync("devices", 15000, cts.Token);
            var line = o.Split('\n').FirstOrDefault(l => l.StartsWith(addr));
            last = line == null ? "" : Regex.Split(line.Trim(), @"\s+").Last();
            if (last == "device") return;
            await Task.Delay(1000, cts.Token);
        }
        throw new AdbException(last == "unauthorized"
            ? "unauthorized: the TV never approved this PC."
            : "timed out waiting for the TV to become ready (state: " + (last.Length == 0 ? "not listed" : last) + ").");
    }

    async Task InstallAsync()
    {
        var target = Core.ParseTarget(tvIp);
        if (target == null || installBtn == null) return;
        var addr = $"{target.Value.Host}:{target.Value.Port}";
        installing = true;
        installed = false;
        UpdateNav();
        installBtn.Enabled = false;
        if (resultBox != null) { foreach (var c in resultBox.Controls.Cast<Control>().ToList()) { resultBox.Controls.Remove(c); c.Dispose(); } resultBox.Visible = false; }
        logBox?.Clear();
        foreach (var s in stages) s.State = StageState.Pending;
        SetStage(99, StageState.Pending);
        Reflow();

        int stage = 0;
        try
        {
            SetStage(0, StageState.Active);
            await adb.EnsureAsync(Log, cts.Token);
            string apk;
            if (localApk != null) { apk = localApk; Log("Using " + apk); }
            else
            {
                apk = Path.Combine(adb.WorkDir, "VoidLauncher.apk");
                Log("Downloading " + Core.ApkUrl);
                await Core.DownloadAsync(Core.ApkUrl, apk, cts.Token);
                Log($"Downloaded {new FileInfo(apk).Length / 1024} KB");
            }
            SetStage(0, StageState.Done);

            stage = 1; SetStage(1, StageState.Active);
            await adb.RunAsync("disconnect " + addr, 15000, cts.Token);
            var (_, connectOut) = await adb.RunAsync("connect " + addr, 30000, cts.Token);
            Log(connectOut);
            var lower = connectOut.ToLowerInvariant();
            if (!lower.Contains("connected to") || lower.Contains("cannot") || lower.Contains("failed")) throw new AdbException(connectOut);
            await WaitForAuthorizationAsync(addr);
            SetStage(1, StageState.Done);

            stage = 2; SetStage(2, StageState.Active);
            var inst = await adb.RunAsync($"-s {addr} install -r \"{apk}\"", 180000, cts.Token);
            Log(inst.Output);
            if (!inst.Output.Contains("Success")) throw new AdbException(inst.Output);
            SetStage(2, StageState.Done);

            stage = 3; SetStage(3, StageState.Active);
            var home = await adb.RunAsync($"-s {addr} shell cmd package set-home-activity {Core.LauncherActivity}", 20000, cts.Token);
            Log(home.Output);
            await adb.RunAsync($"-s {addr} shell am start -a android.intent.action.MAIN -c android.intent.category.HOME", 20000, cts.Token);
            await Task.Delay(2500, cts.Token);
            var top = await adb.RunAsync($"-s {addr} shell dumpsys activity activities", 30000, cts.Token);
            // Android often answers "Success" to set-home-activity and still keeps its own home screen, so check what is really on screen.
            bool homeSet = top.Output.Split('\n').Any(l => l.Contains("ResumedActivity", StringComparison.OrdinalIgnoreCase) && l.Contains(Core.LauncherPackage));
            Log(homeSet ? "Void Launcher is the home screen." : "The TV kept its own home screen.");
            SetStage(3, StageState.Done);
            ShowResult(true, homeSet, "");
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            SetStage(stage, StageState.Failed);
            Log("Error: " + ex.Message);
            ShowResult(false, false, Core.Explain(ex.Message));
        }
    }

    void ShowResult(bool ok, bool homeSet, string error)
    {
        installing = false;
        installed = ok;
        if (installBtn != null) { installBtn.Enabled = true; installBtn.Text = ok ? "Install again" : "Try again"; }
        if (resultBox != null)
        {
            var card = resultBox.Add(new Card());
            if (ok && homeSet)
            {
                card.Add(new Para("All set!", 16f, Theme.Ok, true));
                card.Add(Body("Void Launcher is now your home screen."));
                card.Add(new StepRow(1, "Press the Home button on the TV remote any time to come back to it."));
                card.Add(new StepRow(2, "Highlight an app and long-press OK (or press Menu) to pin it to Favorites."));
            }
            else if (ok)
            {
                card.Add(new Para("Installed!", 16f, Theme.Ok, true));
                card.Add(Body("Most Android TVs keep their own home screen when you press Home, so Void Launcher is not the Home button yet. You can still use it right now:"));
                card.Add(new StepRow(1, "On the TV, open your apps list (the Apps row or All apps)."));
                card.Add(new StepRow(2, "Select Void Launcher."));
                card.Add(new StepRow(3, "Highlight an app and long-press OK (or press Menu) to pin it to Favorites."));
                card.Add(Body("Want the Home button to open Void Launcher too? On many TVs that works with one reversible command."));
                card.Add(new Para("Open the Home button guide").AsLink(() => OpenUrl(Core.GuideUrl)));
            }
            else
            {
                card.Add(new Para("That didn't work", 14f, Theme.Bad, true));
                card.Add(Body(error));
                card.Add(Body("Click Try again when you're ready. Open Show details below if you need to report a problem."));
            }
            resultBox.Visible = true;
        }
        UpdateNav();
        Reflow();
    }
}
