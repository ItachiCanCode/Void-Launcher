using System.Diagnostics;
using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace VoidLauncherSetup;

/// <summary>No-UI logic: target parsing, network scanning, adb handling and friendly error messages.</summary>
static class Core
{
    public const string ReleasesUrl = "https://github.com/ItachiCanCode/Void-Launcher/releases/latest";
    public const string ApkUrl = ReleasesUrl + "/download/VoidLauncher.apk";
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

    static string FirstLine(string s) => s.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? s;

    /// <summary>Turns adb/network output into advice a non-technical person can act on.</summary>
    public static string Explain(string message)
    {
        var o = message.ToLowerInvariant();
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
