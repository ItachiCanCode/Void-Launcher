using System.Diagnostics;
using System.Text.RegularExpressions;

namespace VoidLauncherSetup;

/// <summary>Three calm screens: 1 Get your TV ready, 2 Choose your TV, 3 Install (then an optional Home button tool).</summary>
sealed class MainForm : Form
{
    static readonly string[] StageNames = { "Download and check Void Launcher", "Connect to your TV", "Install", "Finish" };

    readonly Adb adb = new();
    readonly bool demo;
    readonly Panel top = new() { Dock = DockStyle.Top, Height = Theme.S(64), BackColor = Theme.Bg };
    readonly Panel host = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
    readonly Panel footer = new() { Dock = DockStyle.Bottom, Height = Theme.S(124), BackColor = Theme.Bg };
    readonly PillButton primary = new() { Text = "Next", Height = Theme.S(52) };
    readonly Para secondary = new("Back", 10.5f, Theme.Muted) { Center = true, Cursor = Cursors.Hand };
    readonly List<string> found = new();
    readonly Dictionary<string, string> saved;
    readonly CancellationTokenSource cts = new();

    VStack? current;
    int page, lastHostWidth;
    string tvIp = "";
    string? localApk;
    bool scanning, scanned, installing, installed, failed;

    // screen 2
    Para? scanStatus, ipHint;
    VStack? deviceBox, manualBox;
    TextBox? ipBox;

    // screen 3
    readonly List<StageRow> stages = new();
    VStack? resultBox;
    TextBox? logBox;

    public MainForm(bool demo = false)
    {
        this.demo = demo;
        Text = "Void Launcher Setup";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Theme.S(820), Theme.S(780));
        MinimumSize = new Size(Theme.S(560), Theme.S(600));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { /* keep default window icon */ }

        saved = demo ? new() : Saved.Load(adb);
        if (saved.TryGetValue("ip", out var ip)) tvIp = ip;

        top.Paint += (_, e) =>
        {
            TextRenderer.DrawText(e.Graphics, "VOID LAUNCHER", Theme.F(9.5f, FontStyle.Bold), new Point(Theme.S(32), Theme.S(26)), Theme.Muted);
            var counter = $"{page + 1} / 3";
            var size = TextRenderer.MeasureText(counter, Theme.F(9.5f));
            TextRenderer.DrawText(e.Graphics, counter, Theme.F(9.5f), new Point(top.Width - size.Width - Theme.S(32), Theme.S(26)), Theme.Muted);
        };
        top.Resize += (_, _) => top.Invalidate();

        footer.Controls.Add(primary);
        footer.Controls.Add(secondary);
        footer.Resize += (_, _) => PlaceFooter();
        Controls.Add(host);
        Controls.Add(footer);
        Controls.Add(top);
        host.ClientSizeChanged += (_, _) => { if (host.ClientSize.Width != lastHostWidth) { Reflow(); PlaceFooter(); } };

        primary.Click += async (_, _) => await OnPrimaryAsync();
        secondary.Click += (_, _) => { if (!installing && page > 0) Show(page - 1); };
        FormClosing += (_, _) => cts.Cancel();

        PlaceFooter();
        Show(0);
    }

    int ColumnWidth(int available) => Math.Max(Theme.S(300), Math.Min(Theme.S(560), available - Theme.S(48)));

    void PlaceFooter()
    {
        // Use the same width as the content column above (it shrinks when a scrollbar appears) so they line up.
        int avail = host.ClientSize.Width > 0 ? host.ClientSize.Width : footer.Width;
        int w = ColumnWidth(avail), x = (avail - w) / 2;
        primary.SetBounds(x, Theme.S(12), w, Theme.S(52));
        secondary.SetBounds(x, primary.Bottom + Theme.S(14), w, Theme.S(26));
    }

    // -------------------------------------------------------------- layout helpers
    static VStack Stack() => new() { Gap = Theme.S(16) };
    static Para Title(string s) => new(s, 22f, Color.White, true);
    static Para Sub(string s) => new(s, 11f, Theme.Muted);

    void Reflow()
    {
        if (current == null) return;
        lastHostWidth = host.ClientSize.Width;
        int w = ColumnWidth(host.ClientSize.Width);
        int h = current.HeightFor(w);
        current.SetBounds((host.ClientSize.Width - w) / 2, Theme.S(8), w, h);
        current.Reflow();
        host.AutoScrollMinSize = new Size(0, h + Theme.S(32));
    }

    void Show(int i)
    {
        page = i;
        host.SuspendLayout();
        if (current != null) { host.Controls.Remove(current); current.Dispose(); }
        current = i switch { 0 => PageReady(), 1 => PageChoose(), _ => PageInstall() };
        host.Controls.Add(current);
        host.AutoScrollPosition = new Point(0, 0);
        host.ResumeLayout();
        Reflow();
        top.Invalidate();
        UpdateNav();
        if (!demo)
        {
            if (i == 1 && !scanned && !scanning) _ = ScanAsync();
            if (i == 2) _ = InstallAsync();
        }
    }

    void UpdateNav()
    {
        primary.Text = page switch
        {
            0 => "Next",
            1 => "Install on this TV",
            _ => installing ? "Installing..." : installed ? "Done" : failed ? "Try again" : "Install"
        };
        primary.Enabled = page switch { 1 => Core.ParseTarget(tvIp) != null, 2 => !installing, _ => true };
        secondary.Visible = page > 0;
        secondary.Enabled = !installing;
        secondary.ForeColor = installing ? Theme.Dim : Theme.Muted;
        PlaceFooter();
    }

    async Task OnPrimaryAsync()
    {
        if (page == 0) Show(1);
        else if (page == 1) { if (Core.ParseTarget(tvIp) != null) { Remember(); Show(2); } }
        else if (installed) Close();
        else if (!installing) await InstallAsync();
    }

    void Remember()
    {
        saved["ip"] = tvIp;
        if (!demo) Saved.Save(adb, saved);
    }

    static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* no browser available */ }
    }

    // -------------------------------------------------------------- 1: get ready
    VStack PageReady()
    {
        var p = Stack();
        p.Add(Title("Get your TV ready"));
        p.Add(Sub("Turn on debugging once. It takes a minute."));
        var steps = p.Add(new VStack { Gap = Theme.S(12) });
        steps.Add(new StepRow(1, "On your TV open Settings, then Device Preferences, then About."));
        steps.Add(new StepRow(2, "Select \"Android TV OS build\" (or \"Build\") and press OK 7 times, until it says you are a developer."));
        steps.Add(new StepRow(3, "Go back and open Developer options."));
        steps.Add(new StepRow(4, "Turn on USB debugging. If you also see Network debugging, turn that on too."));
        p.Add(Sub("Keep this PC on the same network as your TV."));
        p.Add(new Para("Open the full guide").AsLink(() => OpenUrl(Core.InstallGuideUrl)));
        return p;
    }

    // -------------------------------------------------------------- 2: choose
    VStack PageChoose()
    {
        var p = Stack();
        p.Add(Title("Choose your TV"));
        scanStatus = p.Add(Sub(scanning ? "Looking for TVs on your network..." : found.Count == 0 ? "No TV found yet." : "Select your TV."));
        deviceBox = p.Add(new VStack { Gap = Theme.S(10) });
        p.Add(new Para("Scan again").AsLink(() => _ = ScanAsync()));
        p.Add(new Para("Enter the address yourself").AsLink(() =>
        {
            if (manualBox == null) return;
            manualBox.Visible = !manualBox.Visible;
            Reflow();
        }));

        manualBox = p.Add(new VStack { Gap = Theme.S(10), Visible = tvIp.Length > 0 && !found.Contains(tvIp) });
        manualBox.Add(Sub("On the TV: Settings, Network & Internet, then your network. The IP address is shown there."));
        ipBox = manualBox.Add(new TextBox
        {
            Font = Theme.F(12f), BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Bg, ForeColor = Color.White, Text = tvIp
        });
        ipBox.TextChanged += (_, _) => { tvIp = ipBox.Text.Trim(); RefreshHint(); RefreshDevices(); UpdateNav(); };
        ipHint = manualBox.Add(new Para(" ", 10f, Theme.Muted));

        p.Add(new Para("Install from a file on this PC instead").AsLink(ChooseApk));
        if (saved.ContainsKey("stock"))
        {
            p.Add(new Rule());
            p.Add(new Para("Restore this TV's original home screen").AsLink(() => _ = RunHomeToolAsync(restore: true)));
        }
        RefreshDevices();
        RefreshHint();
        return p;
    }

    void RefreshHint()
    {
        if (ipHint == null) return;
        if (tvIp.Length == 0) { ipHint.Text = " "; ipHint.ForeColor = Theme.Muted; }
        else if (Core.ParseTarget(tvIp) != null) { ipHint.Text = "Looks good"; ipHint.ForeColor = Theme.Ok; }
        else { ipHint.Text = "That doesn't look like an IP address (for example 192.168.1.50)"; ipHint.ForeColor = Theme.Bad; }
    }

    void RefreshDevices()
    {
        if (deviceBox == null) return;
        foreach (var c in deviceBox.Controls.Cast<Control>().ToList()) { deviceBox.Controls.Remove(c); c.Dispose(); }
        foreach (var ip in found)
        {
            var row = new PillButton { Text = ip, Primary = false, Selected = ip == tvIp, Height = Theme.S(48) };
            var captured = ip;
            row.Click += (_, _) => { tvIp = captured; if (ipBox != null) ipBox.Text = captured; RefreshDevices(); UpdateNav(); };
            deviceBox.Add(row);
        }
        Reflow();
    }

    async Task ScanAsync()
    {
        if (scanning) return;
        var ips = Core.LocalIpv4s();
        scanned = true;
        if (ips.Count == 0)
        {
            if (scanStatus != null) scanStatus.Text = "Couldn't see your network. Connect to Wi-Fi or a cable, or enter the TV's address yourself.";
            Reflow();
            return;
        }
        scanning = true;
        found.Clear();
        RefreshDevices();
        if (scanStatus != null) scanStatus.Text = "Looking for TVs on your network...";
        var onFound = new Progress<string>(ip =>
        {
            if (found.Contains(ip)) return;
            found.Add(ip);
            if (found.Count == 1 && Core.ParseTarget(tvIp) == null) { tvIp = ip; if (ipBox != null) ipBox.Text = ip; }
            RefreshDevices();
            UpdateNav();
        });
        try { await Core.ScanAsync(ips, ip => ((IProgress<string>)onFound).Report(ip), (_, _) => { }, cts.Token); }
        catch (OperationCanceledException) { return; }
        scanning = false;
        if (page == 1 && scanStatus != null)
        {
            scanStatus.Text = found.Count == 0
                ? "No TV found. Is debugging on (previous screen)? Scan again, or enter the address yourself."
                : "Select your TV.";
            Reflow();
        }
    }

    void ChooseApk()
    {
        using var dlg = new OpenFileDialog { Filter = "Android app (*.apk)|*.apk", Title = "Choose VoidLauncher.apk" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        localApk = dlg.FileName;
        MessageBox.Show(this, "This file will be installed instead of the download:\n\n" + localApk + "\n\n(It is not checked against the published checksum.)",
            "Void Launcher Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // -------------------------------------------------------------- 3: install
    VStack PageInstall()
    {
        var p = Stack();
        p.Add(Title("Installing"));
        p.Add(Sub($"On {tvIp}. If your TV asks \"Allow USB debugging?\", tick Always allow and choose Allow."));
        stages.Clear();
        var list = p.Add(new VStack { Gap = Theme.S(4) });
        foreach (var name in StageNames) stages.Add(list.Add(new StageRow(name)));
        resultBox = p.Add(new VStack { Gap = Theme.S(14) });
        var toggle = p.Add(new Para("Show details", 10f, Theme.Muted));
        logBox = p.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Visible = false, Height = Theme.S(170),
            Font = new Font("Consolas", 9f), BackColor = Color.FromArgb(18, 22, 42), ForeColor = Theme.Muted, BorderStyle = BorderStyle.None
        });
        toggle.AsLink(() =>
        {
            logBox!.Visible = !logBox.Visible;
            toggle.Text = logBox.Visible ? "Hide details" : "Show details";
            Reflow();
        });
        toggle.ForeColor = Theme.Muted;
        return p;
    }

    void Log(string msg)
    {
        if (logBox == null || string.IsNullOrWhiteSpace(msg)) return;
        logBox.AppendText(msg.Trim() + Environment.NewLine);
    }

    void SetStage(int i, StageState s) { if (i >= 0 && i < stages.Count) stages[i].State = s; }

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
        if (target == null || installing) return;
        var addr = $"{target.Value.Host}:{target.Value.Port}";
        installing = true; installed = false; failed = false;
        UpdateNav();
        ClearResult();
        logBox?.Clear();
        foreach (var s in stages) s.State = StageState.Pending;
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
                Log($"Downloaded {new FileInfo(apk).Length / 1024} KB; checking it against the published checksum");
                await Core.VerifyAsync(apk, "VoidLauncher.apk", cts.Token);
                Log("Checksum OK");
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
            var topNow = await adb.RunAsync($"-s {addr} shell dumpsys activity activities", 30000, cts.Token);
            // Android often answers "Success" to set-home-activity and still keeps its own home screen: check what is really on screen.
            bool homeSet = Core.ParseResumedPackage(topNow.Output) == Core.LauncherPackage;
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

    void ClearResult()
    {
        if (resultBox == null) return;
        foreach (var c in resultBox.Controls.Cast<Control>().ToList()) { resultBox.Controls.Remove(c); c.Dispose(); }
    }

    void ShowResult(bool ok, bool homeSet, string error)
    {
        installing = false; installed = ok; failed = !ok;
        ClearResult();
        if (resultBox != null)
        {
            resultBox.Add(new Rule());
            if (!ok)
            {
                resultBox.Add(new Para("That didn't work", 14f, Theme.Bad, true));
                resultBox.Add(Sub(error));
            }
            else if (homeSet)
            {
                resultBox.Add(new Para("All set", 14f, Theme.Ok, true));
                resultBox.Add(Sub("Void Launcher is your home screen. Press Home on your remote to use it."));
            }
            else
            {
                resultBox.Add(new Para("Installed", 14f, Theme.Ok, true));
                resultBox.Add(Sub("Open Void Launcher from your TV's apps list. Most TVs keep their own home screen on the Home button."));
                var btn = resultBox.Add(new PillButton { Text = "Make it my Home button", Primary = false });
                btn.Click += async (_, _) => await RunHomeToolAsync(restore: false);
                resultBox.Add(new Para("Optional, and you can undo it any time.", 10f, Theme.Dim));
            }
            if (ok && saved.ContainsKey("stock"))
                resultBox.Add(new Para("Restore this TV's original home screen").AsLink(() => _ = RunHomeToolAsync(restore: true)));
        }
        UpdateNav();
        Reflow();
    }

    // -------------------------------------------------------------- Home button tool
    async Task RunHomeToolAsync(bool restore)
    {
        var ip = restore && saved.TryGetValue("stock_ip", out var sip) ? sip : tvIp;
        var target = Core.ParseTarget(ip);
        if (target == null) { MessageBox.Show(this, "Enter your TV's address first.", "Void Launcher Setup"); return; }
        var question = restore
            ? "Your TV's own home screen app will be switched back on. Void Launcher stays installed."
            : "Your TV's own home screen app will be switched off, so the Home button opens Void Launcher.\n\n" +
              "You can switch it back on from this app (\"Restore this TV's original home screen\"). Some TVs don't allow this; if so, nothing is changed.";
        if (MessageBox.Show(this, question, restore ? "Restore the original home screen?" : "Make it your Home button?",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

        var addr = $"{target.Value.Host}:{target.Value.Port}";
        try
        {
            await adb.EnsureAsync(Log, cts.Token);
            await adb.RunAsync("connect " + addr, 30000, cts.Token);
            await WaitForAuthorizationAsync(addr);
            var r = restore
                ? await HomeTool.RestoreAsync(adb, addr, saved.GetValueOrDefault("stock", ""), cts.Token)
                : await HomeTool.MakeAsync(adb, addr, cts.Token);
            if (r.Ok && !restore && r.Stock != null) { saved["stock"] = r.Stock; saved["stock_ip"] = tvIp; Saved.Save(adb, saved); }
            if (r.Ok && restore) { saved.Remove("stock"); saved.Remove("stock_ip"); Saved.Save(adb, saved); }
            MessageBox.Show(this, r.Message, "Void Launcher Setup", MessageBoxButtons.OK, r.Ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (page == 2 && installed) ShowResult(true, false, "");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            MessageBox.Show(this, Core.Explain(ex.Message), "Void Launcher Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // -------------------------------------------------------------- previews and self-test
    /// <summary>Puts the window into a fixed example state (no network, no TV) so it can be rendered for the docs and tests.</summary>
    public void DemoState(string name)
    {
        switch (name)
        {
            case "ready": Show(0); break;
            case "choose":
                found.Clear(); found.Add("192.168.1.50"); found.Add("192.168.1.77");
                tvIp = "192.168.1.50"; scanned = true;
                Show(1);
                break;
            case "installing":
                tvIp = "192.168.1.50"; Show(2);
                installing = true; UpdateNav();
                SetStage(0, StageState.Done); SetStage(1, StageState.Done); SetStage(2, StageState.Active);
                break;
            case "installed":
                tvIp = "192.168.1.50"; Show(2);
                foreach (var s in stages) s.State = StageState.Done;
                ShowResult(true, false, "");
                break;
            case "installedHome":
                tvIp = "192.168.1.50"; Show(2);
                foreach (var s in stages) s.State = StageState.Done;
                ShowResult(true, true, "");
                break;
            case "failed":
                tvIp = "192.168.1.50"; Show(2);
                SetStage(0, StageState.Done); SetStage(1, StageState.Failed);
                ShowResult(false, false, Core.Explain("actively refused it. (10061)"));
                break;
        }
    }
}
