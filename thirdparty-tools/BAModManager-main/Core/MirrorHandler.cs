using System.Net.Sockets;
using System.Security.Authentication;

namespace BAModManager.Core;

/// <summary>
/// Lateralus 10 Dec 2026 (thread 1567745029781454889, a player's network answered for freedomarrow.app with a block page): every request
/// to freedomarrow.app that fails with a network error is sent again to the Cloudflare mirror address, which serves the same R2 bucket
/// (Worker fa-mirror, work/fa-mirror). After the first such failure the rest of this launcher session goes to the mirror directly.
/// Nothing else changes: the signed list, its serial and every file's SHA-256 are checked exactly as before, so the mirror cannot
/// change what is accepted. The Google Drive list (SignedManifest.MirrorUrl) stays as the last fallback.
/// </summary>
public sealed class MirrorHandler : DelegatingHandler
{
    public const string PrimaryHost = "freedomarrow.app";
    public const string MirrorHost = "fa-mirror.freedomarrow.workers.dev";
    /// <summary>Tests point this at a host that fails.</summary>
    internal static string Primary = PrimaryHost;
    private static int _switched;
    /// <summary>True once freedomarrow.app failed in this session; requests then go to the mirror first.</summary>
    public static bool Switched => Volatile.Read(ref _switched) == 1;
    internal static void Reset() => Interlocked.Exchange(ref _switched, 0);

    public MirrorHandler() : base(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(20) }) { }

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
        if (Switched)
        {
            using var m = ToMirror(request);
            return await base.SendAsync(m, ct);
        }
        try { return await base.SendAsync(request, ct); }
        catch (Exception ex) when (NetworkFailure(ex, ct))
        {
            if (Interlocked.Exchange(ref _switched, 1) == 0)
                NetDiagnostics.Append($"{PrimaryHost} failed ({ex.GetType().Name}: {ex.Message}); using the mirror {MirrorHost} for this session");
            using var m = ToMirror(request);
            return await base.SendAsync(m, ct);
        }
    }
}
