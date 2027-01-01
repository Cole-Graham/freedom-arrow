using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;
// The game's connection to our lobby server goes through the addresses of FaSite (Osama 1 Jan 2027, order V958: "put up a bug fix in the next patch").
// ArrowQueue opens its web socket in HubLink.Connect and waits 2, 5, 10, 30, 60 s after each failure. Connect is replaced: one try is now a whole round
// through the addresses, so the waits come only after all of them failed. An address counts as good only when the server has taken the player's hello over it
// (HubLink.Invoke, watched); a line that breaks before that makes the next round start at the next address. Hooked: these two, nothing of the game itself.
// ArrowQueue closes the connection on purpose after every 6,000 bytes: that is no failure, and the next round starts at the address in use.
// Not done by a transpiler: Harmony drops the last jump in the catch block of an async method, and the first failed try then ended the whole game (lab, 1 Jan).
static class FaRoute
{
    const int Limit=10000;   // as ArrowQueue, for each address
    static Type tLink,tError;static FieldInfo fSocket,fUri,fHeard,fDone,fWhy;static MethodInfo mRead,mSend,mPing;
    // The try that runs now: its link, its address, and why the ones before were left. ArrowQueue has one connect loop, so there is one.
    sealed class Try{public object link;public int at;public bool v4;}
    static volatile Try now;static volatile int start=-1;static readonly List<string> left=new();static string said="";static int rounds;
    public static void Install(HarmonyLib.Harmony h)
    {
        tLink=AccessTools.TypeByName("ArrowQueue.HubLink");tError=AccessTools.TypeByName("ArrowQueue.HubError");
        FieldInfo F(string n,Type t)=>AccessTools.Field(tLink,n) is {} f&&f.FieldType==t?f:throw new MissingFieldException("ArrowQueue.HubLink",n);
        MethodInfo M(string n,Type r,params Type[] p)=>AccessTools.Method(tLink,n,p) is {} m&&m.ReturnType==r?m:throw new MissingMethodException("ArrowQueue.HubLink",n);
        fSocket=F("_ws",typeof(ClientWebSocket));fUri=F("_uri",typeof(Uri));fHeard=F("_heard",typeof(long));fDone=F("Done",typeof(Task));fWhy=F("Why",typeof(string));
        mRead=M("Read",typeof(Task),typeof(TaskCompletionSource<string>));mSend=M("Send",typeof(Task),typeof(string));mPing=M("Ping",typeof(Task));
        if(tError==null)throw new TypeLoadException("ArrowQueue.HubError");
        var connect=M("Connect",typeof(Task));var invoke=M("Invoke",typeof(Task<JsonElement>),typeof(string),typeof(object[]));
        h.Patch(invoke,postfix:new HarmonyMethod(typeof(FaRoute),nameof(Hello)));
        h.Patch(connect,prefix:new HarmonyMethod(typeof(FaRoute),nameof(Ours)));
        MelonLogger.Msg($"FREEDOM_ARROW_SITE: {FaSite.Roots.Length} addresses for the lobby server (ArrowQueue.HubLink.Connect, Invoke)");
    }
    static bool Ours(object __instance,ref Task __result)
    {
        var uri=(Uri)fUri.GetValue(__instance);
        if(!FaSite.Roots.Any(r=>new Uri(r).Host==uri.Host)){now=null;return true;}   // another server in ArrowQueue's settings: as it was
        __result=Connect(__instance,uri);return false;
    }
    // ArrowQueue's own steps, with a round through the addresses in place of its one ConnectAsync.
    static async Task Connect(object link,Uri uri)
    {
        await Round(link,uri).ConfigureAwait(false);
        try
        {
            fHeard.SetValue(link,DateTime.UtcNow.Ticks);
            var first=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            fDone.SetValue(link,Task.Run(()=>(Task)mRead.Invoke(link,new object[]{first})));
            await ((Task)mSend.Invoke(link,new object[]{"{\"protocol\":\"json\",\"version\":1}"})).ConfigureAwait(false);
            string line;try{line=await first.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);}catch(TimeoutException){throw Error("no handshake");}
            using(var j=JsonDocument.Parse(line))if(j.RootElement.TryGetProperty("error",out var e))throw Error(e.GetString());
            _=Task.Run(()=>(Task)mPing.Invoke(link,null));
        }
        catch(Exception e){Broke(link,e);throw;}
    }
    static void Hello(object __instance,string target,ref Task<JsonElement> __result)
    {
        if(now?.link==__instance&&target!=null&&target.StartsWith("Hello",StringComparison.Ordinal))__result=Watch(__instance,__result);
    }
    static async Task<JsonElement> Watch(object link,Task<JsonElement> hello)
    {
        try
        {
            var answer=await hello.ConfigureAwait(false);var t=now;
            if(t?.link==link)
            {
                string why;lock(left){why=string.Join("; left ",left);left.Clear();}
                now=null;start=-1;FaSite.Use(t.at,t.v4,why.Length>0?"left "+why:t.v4?"IPv6 gave no answer in 3 s":"");
            }
            return answer;
        }
        // The server's own no (another PC has this account, an older server without HelloKeyed) comes as a HubError with the server's words, over a line that stands:
        // no reason to leave the address. A broken line comes as another exception, or as a HubError with the link's own reason or "no answer".
        catch(Exception e) when(e.GetType()!=tError||e.Message=="no answer"||e.Message==(fWhy.GetValue(link) as string??"closed")){Broke(link,e);throw;}
    }
    // The socket stood, but the line broke before the server had taken the player's hello: the next round starts at the next address.
    static void Broke(object link,Exception e)
    {
        var t=now;if(t?.link!=link)return;
        now=null;start=(t.at+1)%FaSite.Roots.Length;string why=$"{FaSite.Roots[t.at]} because it answered, then failed: {Why(e)}";lock(left){left.Remove(why);left.Add(why);}
        if(rounds++<20)MelonLogger.Msg($"FREEDOM_ARROW_SITE: {FaSite.Roots[t.at]} answered, then failed ({Why(e)}); next {FaSite.Roots[start]}");
    }
    static Exception Error(string text)=>(Exception)Activator.CreateInstance(tError,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{text},null);
    static async Task Round(object link,Uri uri)
    {
        int first=start>=0?start:FaSite.At;start=-1;now=null;bool v4First=FaSite.IPv4First;var failed=new List<string>();Exception last=null;
        for(int n=0;n<FaSite.Roots.Length;n++)
        {
            int i=(first+n)%FaSite.Roots.Length;var to=new Uri("wss"+FaSite.Roots[i][5..]+uri.PathAndQuery);
            try
            {
                var (socket,v4)=await OneAddress(to,v4First).ConfigureAwait(false);
                (fSocket.GetValue(link) as ClientWebSocket)?.Dispose();fUri.SetValue(link,to);fSocket.SetValue(link,socket);said="";
                lock(left){foreach(var f in failed){left.Remove(f);left.Add(f);}}
                now=new Try{link=link,at=i,v4=v4};return;
            }
            catch(Exception e){last=e;failed.Add($"{FaSite.Roots[i]} because {Why(e)}");v4First|=e is OnlyIPv4;}   // IPv4 answered, if only with a no, and the name stayed silent: no second wait for it in this round
        }
        string all=string.Join("; ",failed);if(all!=said&&rounds++<20){said=all;MelonLogger.Msg("FREEDOM_ARROW_SITE: no address answers: "+all);}
        throw last;
    }
    // By name, as always; after 3 s without an answer the same over IPv4 beside it (a dead IPv6 line swallows packets: 30 Dec 2026). Once IPv4 won, it goes first.
    // Neither ends the other: each runs until one is through or the time is up (TARS #916: a broken IPv4 line must not take away a slow IPv6 that works).
    static async Task<(ClientWebSocket,bool)> OneAddress(Uri to,bool v4First)
    {
        using var stop=new CancellationTokenSource(Limit);Exception byName=null,byV4=null;
        Func<CancellationToken,Task<(ClientWebSocket,bool)>> name=async ct=>{try{return await Socket(to,null,ct).ConfigureAwait(false);}catch(Exception e) when(!ct.IsCancellationRequested){byName=e;throw;}},
            four=async ct=>{try{return await OverV4(to,ct).ConfigureAwait(false);}catch(Exception e) when(e is not NotSupportedException&&!ct.IsCancellationRequested){byV4=e;throw;}};
        try{return await FaSite.First(v4First?new[]{four,name}:new[]{name,four},TimeSpan.FromSeconds(3),x=>x.Item1.Dispose(),stop.Token).ConfigureAwait(false);}
        catch when(byName!=null){throw byName;}   // the real one, not that there was no second way
        catch{throw byV4==null?new TimeoutException($"no answer in {Limit/1000} s"):new OnlyIPv4($"no answer in {Limit/1000} s; over IPv4: {Why(byV4)}");}
    }
    sealed class OnlyIPv4:TimeoutException{public OnlyIPv4(string s):base(s){}}
    static async Task<(ClientWebSocket,bool)> OverV4(Uri to,CancellationToken ct)
    {
        if(HttpClient.DefaultProxy.GetProxy(to)!=null)throw new NotSupportedException("a proxy is set");   // the proxy picks the way
        var all=await Dns.GetHostAddressesAsync(to.Host,ct).ConfigureAwait(false);var v4=all.FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork);
        if(v4==null||!all.Any(a=>a.AddressFamily==AddressFamily.InterNetworkV6))throw new NotSupportedException("the address has only one kind");
        return await Socket(new UriBuilder(to){Host=v4.ToString()}.Uri,to.Host,ct).ConfigureAwait(false);
    }
    // host: the name for the certificate check and the server when `to` is a number (.NET takes both from the Host header).
    static async Task<(ClientWebSocket,bool)> Socket(Uri to,string host,CancellationToken ct)
    {
        var s=new ClientWebSocket();
        try
        {
            s.Options.KeepAliveInterval=TimeSpan.FromSeconds(20);s.Options.SetRequestHeader("User-Agent","ArrowQueue/0.10.31");   // as HubLink's own
            if(host!=null)s.Options.SetRequestHeader("Host",host);
            await s.ConnectAsync(to,ct).ConfigureAwait(false);return (s,host!=null);
        }
        catch{s.Dispose();throw;}
    }
    static string Why(Exception e){var t=new List<string>();for(var x=e;x!=null;x=x.InnerException)if(!t.Contains(x.Message))t.Add(x.Message);return string.Join(" -> ",t);}
}
