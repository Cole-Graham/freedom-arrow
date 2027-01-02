using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using MelonLoader;
namespace FreedomArrow;
// The addresses of our server (Osama 30 Dec 2026 to 1 Jan 2027, thread 1573418243715113213: "can we build a fix for him", "We need 3 addresses for back up").
// Security filters of internet providers (Xfinity, Spectrum) answer for freedomarrow.app in our place: the website opens, the game gets no lobbies. The game
// finds its way by itself (FaRoute.cs): every start tries the main address first, the next one follows at once when it fails, and the one that answers is kept
// until the game closes. Statistics, the general, uploads and the version notice use the same one. All addresses end at the same server and are fixed here.
// The launcher's FREEDOM_ARROW_MIRROR=1 (1.1.27) only means: start at the second.
static class FaSite
{
    const string Main="https://freedomarrow.app",Mirror="https://fa-mirror.freedomarrow.workers.dev";
    const string Third="";   // empty until Osama has chosen one (1 Jan 2027, V960). It must pass /hubs, /logs/upload, /replays/upload and /manifest/live.json. Never the name of the machine behind the server: players get this file.
    public static string[] Roots=new[]{Main,Mirror,Third}.Where(r=>r.Length>0).ToArray();   // written by the lab only (tools/server-route-tests)
    static volatile int at=Environment.GetEnvironmentVariable("FREEDOM_ARROW_MIRROR")=="1"?1:0;
    static volatile bool v4;
    public static int At=>at;
    public static bool IPv4First=>v4;
    public static string Root=>Roots[at];
    public static event Action Changed;
    public static void Log()=>MelonLogger.Msg($"FREEDOM_ARROW_SITE: starts at {Root}{(at>0?" (the launcher could not reach freedomarrow.app)":"")}");
    public static void Use(int i,bool overV4,string left)
    {
        if(i==at&&overV4==v4)return;
        bool moved=i!=at;at=i;v4=overV4;
        MelonLogger.Msg($"FREEDOM_ARROW_SITE: {Root}{(overV4?" over IPv4":"")}{(left.Length>0?", "+left:"")}");
        if(moved||overV4)try{Changed?.Invoke();}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_SITE_FAILED: the new address did not reach every part. "+e.Message);}
    }
    // For our own requests: the order of the PC itself and one kind after the other, as .NET does it, with one difference: IPv4 first once it won the lobby
    // connection (a dead IPv6 line swallows packets: 30 Dec 2026). The other kind comes only when the first gets no socket. No race here, whatever the wait: an open
    // socket says nothing about the certificate behind it, and a quick wrong line beat a slow right one (TARS #919, #922). FaRoute may race, it compares lines that
    // have passed the certificate and the server's answer.
    public static HttpClient Http(TimeSpan timeout)=>new(new SocketsHttpHandler{ConnectCallback=Dial}){Timeout=timeout};
    static async ValueTask<Stream> Dial(SocketsHttpConnectionContext c,CancellationToken ct)
    {
        var all=await Dns.GetHostAddressesAsync(c.DnsEndPoint.Host,ct).ConfigureAwait(false);
        var kinds=all.GroupBy(a=>a.AddressFamily).OrderBy(g=>v4&&g.Key!=AddressFamily.InterNetwork).Select(g=>g.ToArray()).ToArray();
        if(kinds.Length==0)throw new SocketException((int)SocketError.HostNotFound);
        SocketException failed=null;
        foreach(var k in kinds)try{return await Tcp(k,c.DnsEndPoint.Port,ct).ConfigureAwait(false);}catch(SocketException e) when(!ct.IsCancellationRequested){failed??=e;}
        throw failed;
    }
    static async Task<Stream> Tcp(IPAddress[] to,int port,CancellationToken ct)
    {
        var s=new Socket(to[0].AddressFamily,SocketType.Stream,ProtocolType.Tcp){NoDelay=true};
        try{await s.ConnectAsync(to,port,ct).ConfigureAwait(false);return new NetworkStream(s,true);}catch{s.Dispose();throw;}
    }
    // Starts the ways one after the other (the next after `gap`, or at once when the one before failed); the first that works wins, the others are stopped.
    internal static async Task<T> First<T>(Func<CancellationToken,Task<T>>[] ways,TimeSpan gap,Action<T> drop,CancellationToken ct)
    {
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var open=new List<Task<T>>();int next=0;Exception first=null;Task<T> won=null;
        try
        {
            while(true)
            {
                if(next<ways.Length)open.Add(ways[next++](stop.Token));
                if(open.Count==0)throw first;
                var any=Task.WhenAny(open);
                if(next<ways.Length&&await Task.WhenAny(any,Task.Delay(gap,ct)).ConfigureAwait(false)!=any){ct.ThrowIfCancellationRequested();continue;}
                var done=await any.ConfigureAwait(false);open.Remove(done);
                if(done.IsCompletedSuccessfully){won=done;return done.Result;}
                var failed=done.Exception?.InnerException??new OperationCanceledException();first??=failed;
            }
        }
        finally
        {
            stop.Cancel();
            foreach(var t in open)_=t.ContinueWith(x=>{if(x.IsCompletedSuccessfully)drop(x.Result);else _=x.Exception;},TaskScheduler.Default);
        }
    }
}
