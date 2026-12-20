using System.Diagnostics;
using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace VoidLauncherSetup;

/// <summary>No-UI logic: target parsing, network scanning, adb handling and friendly error messages.</summary>
static class Core
{
    public const string ReleasesUrl = "https://github.com/ItachiCanCode/Void-Launcher/releases/latest";
    public const string ApkUrl = ReleasesUrl + "/download/VoidLauncher.apk";
    public const string SumsUrl = ReleasesUrl + "/download/SHA256SUMS.txt";
    public const string InstallGuideUrl = "https://github.com/ItachiCanCode/Void-Launcher#install-on-your-tv";
    public const string AdbZipUrl = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";
    public const string LauncherPackage = "io.github.itachicancode.voidlauncher";
    public const string GuideUrl = "https://github.com/ItachiCanCode/Void-Launcher#make-it-your-home-button-advanced";
    public const string LauncherActivity = LauncherPackage + "/.MainActivity";

    static readonly Regex TargetRx = new(@"^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?::(\d{1,5}))?$");
    static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("VoidLauncherSetup/1.0");
        return c;
    }

    /// <summary>Parses "192.168.1.50" or "192.168.1.50:5555"; null when it is not a valid IPv4 target.</summary>
    public static (string Host, int Port)? ParseTarget(string raw)
    {
        var m = TargetRx.Match(raw.Trim());
        if (!m.Success) return null;
        var octets = Enumerable.Range(1, 4).Select(i => int.Parse(m.Groups[i].Value)).ToArray();
        if (octets.Any(o => o > 255)) return null;
        var port = m.Groups[5].Success ? int.Parse(m.Groups[5].Value) : 5555;
        if (port < 1 || port > 65535) return null;
        return (string.Join(".", octets), port);
    }

    /// <summary>IPv4 addresses of the active network adapters of this PC.</summary>
    public static List<string> LocalIpv4s() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                        && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.Address.ToString())
            .Where(ip => !ip.StartsWith("169.254."))
            .ToList();

    /// <summary>Every other address in the same /24 network as <paramref name="ip"/>.</summary>
    public static IEnumerable<string> Candidates(string ip)
    {
        var prefix = ip[..ip.LastIndexOf('.')];
        var me = int.Parse(ip[(ip.LastIndexOf('.') + 1)..]);
        return Enumerable.Range(1, 254).Where(i => i != me).Select(i => $"{prefix}.{i}");
    }

    static async Task<bool> IsOpenAsync(string host, int port, int timeoutMs, CancellationToken ct)
    {
        try
        {
            using var client = new TcpClient();
            var connect = client.ConnectAsync(host, port, ct).AsTask();
            _ = connect.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            var finished = await Task.WhenAny(connect, Task.Delay(timeoutMs, ct));
            return finished == connect && connect.IsCompletedSuccessfully && client.Connected;
        }
        catch { return false; }
    }

    /// <summary>Looks for TVs (open ADB port 5555) on the PC's local networks. Callbacks may come from worker threads.</summary>
    public static async Task ScanAsync(IReadOnlyCollection<string> localIps, Action<string> onFound, Action<int, int> onProgress, CancellationToken ct)
    {
        var mine = localIps.ToHashSet();
        var hosts = mine.SelectMany(Candidates).Distinct().Where(h => !mine.Contains(h)).ToList();
        var done = 0;
        using var gate = new SemaphoreSlim(80);
        var tasks = hosts.Select(async h =>
        {
            try
            {
                await gate.WaitAsync(ct);
                try { if (await IsOpenAsync(h, 5555, 450, ct)) onFound(h); }
                finally { gate.Release(); }
            }
            catch (OperationCanceledException) { }
            finally { onProgress(Interlocked.Increment(ref done), hosts.Count); }
        });
        await Task.WhenAll(tasks);
    }

    public static async Task DownloadAsync(string url, string path, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) throw new AdbException($"Download failed: HTTP {(int)resp.StatusCode}");
        await using var fs = File.Create(path);
        await resp.Content.CopyToAsync(fs, ct);
    }

    public static async Task<string> DownloadTextAsync(string url, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode) throw new AdbException($"Download failed: HTTP {(int)resp.StatusCode}");
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public static string Sha256(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
    }

    /// <summary>Finds <paramref name="name"/> in the text of a SHA256SUMS file ("hash  name" per line).</summary>
    public static string? ParseChecksum(string sums, string name)
    {
        foreach (var line in sums.Split('\n'))
        {
            var parts = Regex.Split(line.Trim(), @"\s+", RegexOptions.None);
            if (parts.Length >= 2 && parts[1].TrimStart('*') == name) return parts[0].ToLowerInvariant();
        }
        return null;
    }

    /// <summary>Refuses to continue unless the file matches the checksum published with the release.</summary>
    public static async Task VerifyAsync(string path, string name, CancellationToken ct)
    {
        var expected = ParseChecksum(await DownloadTextAsync(SumsUrl, ct), name)
            ?? throw new AdbException($"Couldn't verify the download: no checksum is published for {name}");
        if (!string.Equals(Sha256(path), expected, StringComparison.OrdinalIgnoreCase))
            throw new AdbException("Checksum mismatch: the download is damaged or was changed");
    }

    /// <summary>The app that owns the foreground, from `dumpsys activity activities` output.</summary>
    public static string? ParseResumedPackage(string dumpsys)
    {
        foreach (var line in dumpsys.Split('\n'))
        {
            if (!line.Contains("ResumedActivity", StringComparison.OrdinalIgnoreCase)) continue;
            var m = Regex.Match(line, @"u\d+\s+([A-Za-z0-9_.]+)/");
            if (m.Success) return m.Groups[1].Value;
        }
        return null;
    }

    static readonly Regex PackageRx = new(@"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)+$");
    public static bool IsValidPackage(string p) => PackageRx.IsMatch(p);

    static string FirstLine(string s) => s.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? s;

    /// <summary>Turns adb/network output into advice a non-technical person can act on.</summary>
    public static string Explain(string message)
    {
        var o = message.ToLowerInvariant();
        if (o.Contains("checksum mismatch"))
            return "The download didn't match its published checksum, so it was not installed. Try again; if it keeps happening, download VoidLauncher.apk from the releases page.";
        if (o.Contains("couldn't verify"))
            return "Couldn't verify the download, so it was not installed. Check your internet connection and try again.";
        if (o.Contains("install_failed"))
            return "The TV rejected the install (" + FirstLine(message) + "). If an older copy is installed, uninstall it on the TV and try again.";
        if (o.Contains("http 404"))
            return "There is no published Void Launcher release to download yet. Download VoidLauncher.apk from the releases page and choose it with \"Use a local APK file\".";
        if (o.Contains("download failed") || o.Contains("name or service not known") || o.Contains("no such host"))
            return "Couldn't download. Check that this PC is online and try again.";
        if (o.Contains("unauthorized"))
            return "The TV hasn't approved this PC yet. Look at the TV for an \"Allow USB debugging?\" window, tick \"Always allow\", choose Allow, then try again.";
        if (o.Contains("refused") || o.Contains("10061"))
            return "The TV refused the connection. On the TV open Developer options and turn on USB debugging (and Network debugging if you see it), then try again.";
        if (o.Contains("timed out") || o.Contains("10060") || o.Contains("unreachable") || o.Contains("no route") || o.Contains("did not properly respond"))
            return "Couldn't reach the TV at that address. Check the IP address and that this PC is on the same network as the TV.";
        if (o.Contains("offline"))
            return "The TV went offline. Wake it up, check its Wi-Fi, and try again.";
        return "Something went wrong: " + FirstLine(message);
    }
}

sealed class AdbException : Exception
{
    public AdbException(string message) : base(message) { }
}

/// <summary>Downloads Google's platform-tools on first use and runs adb.</summary>
sealed class Adb
{
    public string WorkDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoidLauncherSetup");
    string Exe => Path.Combine(WorkDir, "platform-tools", "adb.exe");

    public async Task EnsureAsync(Action<string> log, CancellationToken ct)
    {
        Directory.CreateDirectory(WorkDir);
        if (!File.Exists(Exe))
        {
            log("Downloading Android platform tools (adb)...");
            var zip = Path.Combine(WorkDir, "platform-tools.zip");
            await Core.DownloadAsync(Core.AdbZipUrl, zip, ct);
            ZipFile.ExtractToDirectory(zip, WorkDir, true);
            File.Delete(zip);
            if (!File.Exists(Exe)) throw new AdbException("adb.exe was not found after extracting platform-tools.");
        }
        await StartServerAsync();
    }

    /// <summary>Starts the adb server without redirecting its pipes (a redirected daemon would block output reading).</summary>
    async Task StartServerAsync()
    {
        var psi = new ProcessStartInfo("cmd.exe", $"/c \"\"{Exe}\" start-server\"") { CreateNoWindow = true, UseShellExecute = false };
        using var p = Process.Start(psi);
        if (p != null) await p.WaitForExitAsync();
    }

    public async Task<(int Code, string Output)> RunAsync(string args, int timeoutMs, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(Exe, args)
        {
            RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        using var p = Process.Start(psi) ?? throw new AdbException("Could not start adb.");
        var so = p.StandardOutput.ReadToEndAsync();
        var se = p.StandardError.ReadToEndAsync();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            try { p.Kill(true); } catch { }
            return (-1, "timed out running adb " + args);
        }
        return (p.ExitCode, ((await so) + (await se)).Trim());
    }
}

public sealed record HomeResult(bool Ok, string? Stock, string Message);

/// <summary>Makes the Home button open Void Launcher by switching off the TV's own home screen app (reversible).</summary>
static class HomeTool
{
    static async Task<string?> TopAfterHomeKeyAsync(Adb adb, string addr, CancellationToken ct)
    {
        await adb.RunAsync($"-s {addr} shell input keyevent KEYCODE_HOME", 15000, ct);
        await Task.Delay(3000, ct);
        var r = await adb.RunAsync($"-s {addr} shell dumpsys activity activities", 30000, ct);
        return Core.ParseResumedPackage(r.Output);
    }

    public static async Task<HomeResult> MakeAsync(Adb adb, string addr, CancellationToken ct)
    {
        var top = await TopAfterHomeKeyAsync(adb, addr, ct);
        if (top == null) return new(false, null, "Couldn't tell which home screen your TV uses.");
        if (top == Core.LauncherPackage) return new(true, null, "Void Launcher already opens when you press Home.");
        if (!Core.IsValidPackage(top) || top == "android" || top.StartsWith("com.android.systemui"))
            return new(false, top, $"Your TV's home screen ({top}) is a system component, so it was left alone.");
        var homes = await adb.RunAsync($"-s {addr} shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME", 20000, ct);
        if (!homes.Output.Contains(top)) return new(false, top, $"{top} doesn't look like a home screen app, so it was left alone.");
        var r = await adb.RunAsync($"-s {addr} shell pm disable-user --user 0 {top}", 20000, ct);
        if (!r.Output.Contains("disabled"))
            return new(false, top, $"Your TV does not allow its home screen to be switched off ({r.Output.Trim()}).");
        if (await TopAfterHomeKeyAsync(adb, addr, ct) == Core.LauncherPackage) return new(true, top, "Done. Home now opens Void Launcher.");
        await adb.RunAsync($"-s {addr} shell pm enable {top}", 20000, ct);
        return new(false, top, "Void Launcher did not take over, so your TV's home screen was switched back on.");
    }

    public static async Task<HomeResult> RestoreAsync(Adb adb, string addr, string stock, CancellationToken ct)
    {
        if (!Core.IsValidPackage(stock)) return new(false, stock, "That is not a valid app name.");
        var r = await adb.RunAsync($"-s {addr} shell pm enable {stock}", 20000, ct);
        if (!r.Output.Contains("enabled")) return new(false, stock, $"The TV did not switch its home screen back on ({r.Output.Trim()}).");
        await adb.RunAsync($"-s {addr} shell input keyevent KEYCODE_HOME", 15000, ct);
        return new(true, stock, "Your TV's original home screen is back.");
    }
}

/// <summary>Remembers the last TV address and, if the Home button tool was used, which app it switched off.</summary>
static class Saved
{
    static string FilePath(Adb adb) => Path.Combine(adb.WorkDir, "settings.txt");

    public static Dictionary<string, string> Load(Adb adb)
    {
        var d = new Dictionary<string, string>();
        try
        {
            foreach (var line in File.ReadAllLines(FilePath(adb)))
            {
                var i = line.IndexOf('=');
                if (i > 0) d[line[..i]] = line[(i + 1)..];
            }
        }
        catch { /* first run */ }
        return d;
    }

    public static void Save(Adb adb, Dictionary<string, string> d)
    {
        try
        {
            Directory.CreateDirectory(adb.WorkDir);
            File.WriteAllLines(FilePath(adb), d.Select(kv => kv.Key + "=" + kv.Value));
        }
        catch { /* not critical */ }
    }
}
