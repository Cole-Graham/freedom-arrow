using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace BAModManager.Core;

/// <summary>
/// 1.1.27 (Osama 30 Dec 2026, thread 1573418243715113213, a player whose browser opens our server while the game says "Can't reach the Freedom
/// Arrow server": "He's not technical can we build a fix for him"). freedomarrow.app has IPv6 and IPv4 addresses. A browser changes to IPv4 when
/// IPv6 gives no answer; the mod's connection (.NET, 10 s limit) waits on IPv6 until it gives up, every time. PLAY now asks the game's own address
/// over both. Only when IPv6 gives no answer and IPv4 does, the game is started with .NET's own setting for "no IPv6", for that one process.
/// Nothing on the PC is changed. The result is in launcher.log and in the install check.
/// </summary>
public static class GameConnection
{
    /// <summary>.NET 6 and later: sockets and DNS leave IPv6 out. Read once by the game's .NET when it first connects.</summary>
    public const string Setting = "DOTNET_SYSTEM_NET_DISABLEIPV6";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(6);   // the game gives up after 10
    /// <summary>Tests point this at another server.</summary>
    internal static Uri Address = new($"https://{NetDiagnostics.Host}/hubs/game");

    public static bool IPv4Only { get; private set; }
    /// <summary>The last result in one line for the install check, or null.</summary>
    public static string? Result { get; private set; }

    public static async Task CheckAsync()
    {
        try
        {
            var all = await Dns.GetHostAddressesAsync(Address.Host).WaitAsync(Limit);
            var v4 = AskAsync(all, AddressFamily.InterNetwork); var v6 = AskAsync(all, AddressFamily.InterNetworkV6);
            var (ok4, text4) = await v4; var (ok6, text6) = await v6;
            IPv4Only = ok4 && !ok6 && all.Any(a => a.AddressFamily == AddressFamily.InterNetworkV6);
            Result = $"IPv4 {text4}; IPv6 {text6}" + (IPv4Only ? "; the game is started without IPv6" : "");
        }
        catch (Exception ex) { IPv4Only = false; Result = "no address for " + Address.Host + ": " + NetDiagnostics.Describe(ex); }
        NetDiagnostics.Append("game server check: " + Result);
    }

    /// <summary>One whole request over this kind of address: a path can let the first packets through and lose the rest. Any HTTP answer counts.</summary>
    private static async Task<(bool, string)> AskAsync(IPAddress[] all, AddressFamily kind)
    {
        var use = Array.FindAll(all, a => a.AddressFamily == kind);
        if (use.Length == 0) return (false, "has no address here");
        var clock = Stopwatch.StartNew();
        try
        {
            using var stop = new CancellationTokenSource(Limit);
            using var client = new HttpClient(new SocketsHttpHandler
            {
                UseProxy = false,
                ConnectCallback = async (c, ct) =>
                {
                    var socket = new Socket(kind, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    try { await socket.ConnectAsync(use, c.DnsEndPoint.Port, ct); return new NetworkStream(socket, ownsSocket: true); }
                    catch { socket.Dispose(); throw; }
                },
            });
            using var answer = await client.GetAsync(Address, stop.Token);
            return (true, $"answers in {clock.Elapsed.TotalSeconds:0.0} s ({(int)answer.StatusCode})");
        }
        catch (OperationCanceledException) { return (false, $"no answer in {Limit.TotalSeconds:0} s"); }
        catch (Exception ex) { return (false, "failed: " + NetDiagnostics.Describe(ex)); }
    }
}
