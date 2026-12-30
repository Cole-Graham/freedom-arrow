using System.Net.Sockets;
using System.Security.Authentication;

namespace BAModManager.Core;

/// <summary>
/// Lateralus 10 Dec 2026 (thread 1567745029781454889, a player's network answered for freedomarrow.app with a block page): every request
/// to freedomarrow.app that fails with a network error is sent again to the Cloudflare mirror address, which serves the same R2 bucket
/// (Worker fa-mirror, work/fa-mirror). After the first such failure the rest of this launcher session goes to the mirror directly.
/// Nothing else changes: the signed list, its serial and every file's SHA-256 are checked exactly as before, so the mirror cannot
/// change what is accepted. The Google Drive list (SignedManifest.MirrorUrl) stays as the last fallback.
/// 1.1.27 (Osama 30 Dec 2026, thread 1573418243715113213: a player got 0.2 of 515 MB and then nothing): a connection that opens and then goes
/// silent is no failure for HttpClient, so nothing switched and every retry took the same way. The downloaders now report it
/// (<see cref="Stalled"/>) and the next request takes the next route: freedomarrow.app, freedomarrow.app over IPv4 only (a broken IPv6 path
/// lets the first packets through and then stalls), the mirror address (IPv4), and round again.
/// </summary>
public sealed class MirrorHandler : DelegatingHandler
{
    public const string PrimaryHost = "freedomarrow.app";
    public const string MirrorHost = "fa-mirror.freedomarrow.workers.dev";
    /// <summary>Tests point this at a host that fails.</summary>
    internal static string Primary = PrimaryHost;
    public const int Normal = 0, IPv4 = 1, Mirror = 2, Routes = 3;
    private static int _route;
    /// <summary>The route the next freedomarrow.app request takes. A downloader reads it before it sends and hands it back to <see cref="Stalled"/>.</summary>
    public static int Route => Volatile.Read(ref _route);
    /// <summary>True while requests for freedomarrow.app go to the mirror address.</summary>
    public static bool Switched => Route == Mirror;
    internal static void Reset() => Interlocked.Exchange(ref _route, Normal);
    private static readonly string[] Names = { PrimaryHost, PrimaryHost + " over IPv4", MirrorHost };

    /// <summary>A download on this route got no data or broke off: the next request takes the next one. Eight downloads that stall together move on
    /// only once. False when the address is not ours (Google Drive), which has no other route.</summary>
    public static bool Stalled(string url, int route, long bytes, string reason)
    {
        var ours = Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Host.Equals(Primary, StringComparison.OrdinalIgnoreCase);
        var next = (route + 1) % Routes;
        var moved = ours && Interlocked.CompareExchange(ref _route, next, route) == route;
        NetDiagnostics.Append($"download stopped after {bytes / 1024} KB ({reason}): {(ours ? Names[route] : u?.Host)} {u?.AbsolutePath}" + (moved ? $"; next: {Names[next]}" : ""));
        return ours;
    }

    // A second connection pool that never uses an IPv6 address (except where the name has no other).
    private readonly HttpMessageInvoker _v4 = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(20), ConnectCallback = ConnectV4 });
    public MirrorHandler() : base(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(20) }) { }
    protected override void Dispose(bool disposing) { if (disposing) _v4.Dispose(); base.Dispose(disposing); }

    private static async ValueTask<Stream> ConnectV4(SocketsHttpConnectionContext c, CancellationToken ct)
    {
        var all = await System.Net.Dns.GetHostAddressesAsync(c.DnsEndPoint.Host, ct);
        var v4 = Array.FindAll(all, a => a.AddressFamily == AddressFamily.InterNetwork);
        var use = v4.Length > 0 ? v4 : all;
        var socket = new Socket(use[0].AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try { await socket.ConnectAsync(use, c.DnsEndPoint.Port, ct); return new NetworkStream(socket, ownsSocket: true); }
        catch { socket.Dispose(); throw; }
    }

    /// <summary>A client whose freedomarrow.app requests fall back to the mirror.</summary>
    public static HttpClient CreateClient(TimeSpan timeout) => new(new MirrorHandler()) { Timeout = timeout };

    private static bool IsPrimary(HttpRequestMessage r) =>
        r.RequestUri != null && r.RequestUri.Host.Equals(Primary, StringComparison.OrdinalIgnoreCase) && r.Content == null;

    /// <summary>A failure that a blocked or unreachable address produces (not a bad file or an HTTP error status).</summary>
    internal static bool NetworkFailure(Exception ex, CancellationToken ct)
    {
        for (var e = ex; e != null; e = e.InnerException)
            if (e is HttpRequestException { StatusCode: null } || e is AuthenticationException || e is SocketException || e is TimeoutException) return true;
        return ex is OperationCanceledException && !ct.IsCancellationRequested;
    }

    private static HttpRequestMessage ToMirror(HttpRequestMessage r)
    {
        var b = new UriBuilder(r.RequestUri!) { Host = MirrorHost, Port = -1, Scheme = "https" };
        var m = new HttpRequestMessage(r.Method, b.Uri) { Version = r.Version, VersionPolicy = r.VersionPolicy };
        foreach (var h in r.Headers) m.Headers.TryAddWithoutValidation(h.Key, h.Value);
        return m;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (!IsPrimary(request)) return await base.SendAsync(request, ct);
        var route = Route;
        if (route == Mirror)
        {
            using var m = ToMirror(request);
            return await _v4.SendAsync(m, ct);
        }
        try { return route == IPv4 ? await _v4.SendAsync(request, ct) : await base.SendAsync(request, ct); }
        catch (Exception ex) when (NetworkFailure(ex, ct))
        {
            if (Interlocked.Exchange(ref _route, Mirror) != Mirror)
                NetDiagnostics.Append($"{PrimaryHost} failed ({ex.GetType().Name}: {ex.Message}); using the mirror {MirrorHost} for this session");
            using var m = ToMirror(request);
            return await _v4.SendAsync(m, ct);
        }
    }
}

/// <summary>A download went silent on every route to our server.</summary>
public sealed class StalledException : HttpRequestException
{
    public StalledException(string message, Exception inner) : base(message, inner) { }
}
