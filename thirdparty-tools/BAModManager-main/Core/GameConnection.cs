using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;

namespace BAModManager.Core;

/// <summary>
/// 1.1.27 (Osama 30 Dec 2026, thread 1573418243715113213, a player whose browser opens our server while the game says "Can't reach the Freedom
/// Arrow server": "He's not technical can we build a fix for him"). freedomarrow.app has IPv6 and IPv4 addresses. A browser changes to IPv4 when
/// IPv6 gives no answer; the mod's connection (.NET, 10 s limit) waits on IPv6 until it gives up, every time. PLAY now asks the game's own address
/// over both. Only when IPv6 gives no answer and IPv4 does, the game is started with .NET's own setting for "no IPv6", for that one process.
/// Nothing on the PC is changed. The result is in launcher.log and in the install check.
/// 31 Dec 2026: that player's provider (Comcast) answers for freedomarrow.app in our place, over IPv4 and IPv6. When our address fails both ways and the
/// second one (MirrorHandler.MirrorHost, passes the same paths to the same server) works, the game is told to use that one: Freedom Arrow 1.0.1 and later
/// read <see cref="MirrorSetting"/> (FaSite.cs), older versions ignore it.
/// </summary>
public static class GameConnection
{
    /// <summary>.NET 6 and later: sockets and DNS leave IPv6 out. Read once by the game's .NET when it first connects.</summary>
    public const string Setting = "DOTNET_SYSTEM_NET_DISABLEIPV6";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(6);   // the game gives up after 10
    /// <summary>Tests point this at another server.</summary>
    internal static Uri Mirror = new($"https://{MirrorHandler.MirrorHost}/hubs/game");
    public const string MirrorSetting = "FREEDOM_ARROW_MIRROR";
    public static bool UseMirror { get; private set; }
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
            Result = $"IPv4 {text4}; IPv6 {text6}; the way the game connects: {await SocketAsync(Address, IPv4Only ? all : null)}" + (IPv4Only ? "; the game is started without IPv6" : "");
            UseMirror = false;
            if (!ok4 && !ok6)
            {
                var second = await SocketAsync(Mirror, null);
                UseMirror = second.StartsWith(Works, StringComparison.Ordinal);
                Result += $"; second address: {second}" + (UseMirror ? "; the game is told to use it (Freedom Arrow 1.0.1 or later)" : "");
            }
        }
        catch (Exception ex) { IPv4Only = UseMirror = false; Result = "no address for " + Address.Host + ": " + NetDiagnostics.Describe(ex); }
        NetDiagnostics.Append("game server check: " + Result);
    }

    /// <summary>The game's own kind of connection (a web socket and the first line of the protocol). Security software can break this one while web
    /// pages open. It works here and not in the game: something blocks BrokenArrow.exe itself.</summary>
    private const string Works = "works in ";
    private static async Task<string> SocketAsync(Uri address, IPAddress[]? onlyV4)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));   // as the game
            using var socket = new ClientWebSocket();
            var uri = new UriBuilder(address) { Scheme = address.Scheme == "http" ? "ws" : "wss" }.Uri;
            if (onlyV4 != null)
            {
                using var v4 = new HttpMessageInvoker(Handler(Array.FindAll(onlyV4, a => a.AddressFamily == AddressFamily.InterNetwork)));
                await socket.ConnectAsync(uri, v4, stop.Token);
                return await HelloAsync(socket, clock, stop.Token);
            }
            await socket.ConnectAsync(uri, stop.Token);
            return await HelloAsync(socket, clock, stop.Token);
        }
        catch (OperationCanceledException) { return "no answer in 10 s"; }
        catch (Exception ex) { return "failed: " + NetDiagnostics.Describe(ex); }
    }

    private static async Task<string> HelloAsync(ClientWebSocket socket, Stopwatch clock, CancellationToken ct)
    {
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, ct);
        var answer = new byte[256]; var got = await socket.ReceiveAsync(answer, ct);
        socket.Abort();
        return Encoding.UTF8.GetString(answer, 0, got.Count).StartsWith("{}", StringComparison.Ordinal) ? $"{Works}{clock.Elapsed.TotalSeconds:0.0} s" : "another answer than ours";
    }

    private static SocketsHttpHandler Handler(IPAddress[] use) => new()
    {
        UseProxy = false,
        ConnectCallback = async (c, ct) =>
        {
            var socket = new Socket(use[0].AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try { await socket.ConnectAsync(use, c.DnsEndPoint.Port, ct); return new NetworkStream(socket, ownsSocket: true); }
            catch { socket.Dispose(); throw; }
        },
    };

    /// <summary>One whole request over this kind of address: a path can let the first packets through and lose the rest. Any HTTP answer counts.</summary>
    private static async Task<(bool, string)> AskAsync(IPAddress[] all, AddressFamily kind)
    {
        var use = Array.FindAll(all, a => a.AddressFamily == kind);
        if (use.Length == 0) return (false, "has no address here");
        var clock = Stopwatch.StartNew();
        try
        {
            using var stop = new CancellationTokenSource(Limit);
            using var client = new HttpClient(Handler(use));
            using var answer = await client.GetAsync(Address, stop.Token);
            return (true, $"answers in {clock.Elapsed.TotalSeconds:0.0} s ({(int)answer.StatusCode})");
        }
        catch (OperationCanceledException) { return (false, $"no answer in {Limit.TotalSeconds:0} s"); }
        catch (Exception ex) { return (false, "failed: " + NetDiagnostics.Describe(ex)); }
    }
}
