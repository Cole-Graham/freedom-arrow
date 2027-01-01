// The shipped FAArrowQueue.dll with its own connect loop (Signal.Run) and our FaSite.cs / FaRoute.cs, on .NET 6. Only its settings and log are replaced.
using System.Diagnostics;using System.Reflection;using HarmonyLib;using FreedomArrow;
namespace MelonLoader{public static class MelonLogger{public static Stopwatch C=Stopwatch.StartNew();public static void Msg(string s)=>Console.WriteLine($"   [{C.Elapsed.TotalSeconds,5:0.0}] {s}");public static void Error(string s)=>Msg("ERROR "+s);}}
static class P
{
    static P(){AppDomain.CurrentDomain.UnhandledException+=(_,e)=>Console.WriteLine("   !!!! THE GAME WOULD CRASH HERE: "+e.ExceptionObject.ToString().Split('\n')[0]);TaskScheduler.UnobservedTaskException+=(_,e)=>Console.WriteLine("   (unobserved: "+e.Exception.InnerException?.Message+")");}
    static string hub=>FaSite.Root+"/hubs/game";
    static bool Url(ref string __result){__result=hub;return false;}
    static bool Key(ref string __result){__result="k";return false;}
    static bool Say(string s){MelonLoader.MelonLogger.Msg("ArrowQueue: "+s);return false;}
    // SLOW4: the IPv4 socket of our own requests opens so many milliseconds later
    static int slow4;
    static bool Slow(System.Net.IPAddress[] to,int port,CancellationToken ct,ref Task<Stream> __result){__result=Late(to,port,ct);return false;}
    static async Task<Stream> Late(System.Net.IPAddress[] to,int port,CancellationToken ct)
    {
        if(to[0].AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)await Task.Delay(slow4,ct);
        var s=new System.Net.Sockets.Socket(to[0].AddressFamily,System.Net.Sockets.SocketType.Stream,System.Net.Sockets.ProtocolType.Tcp);await s.ConnectAsync(to,port,ct);return new System.Net.Sockets.NetworkStream(s,true);
    }
    static async Task<int> Main(string[] a)
    {
        string ml=Environment.GetEnvironmentVariable("ML");AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{var f=Path.Combine(ml,new AssemblyName(e.Name).Name+".dll");return File.Exists(f)?Assembly.LoadFrom(f):null;};
        if(a[0]=="settings")   // ThirdPartyGuard.OurHub of the built DLL: only our own addresses are ours
        {
            var ours=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RUNTIME")).GetType("FreedomArrow.ThirdPartyGuard",true).GetMethod("OurHub",BindingFlags.Static|BindingFlags.NonPublic);int bad=0;
            foreach(var (v,want) in new[]{("https://freedomarrow.app/hubs/game",true),("https://fa-mirror.freedomarrow.workers.dev/hubs/stats/",true),("https://freedomarrow.app/hubs/test/hubs/game",true),("",false),(null,false),("https://a-player.example.ts.net/hubs/game",false),("https://a-player.example.ts.net/hubs/custom",false),("https://freedomarrow.app:7777/hubs/custom",false),("https://freedomarrow.app:7777/hubs/game",false),("https://freedomarrow.app/hubs/custom",false),("http://freedomarrow.app/hubs/game",false),("https://actualarrow.duckdns.org/hubs/game",false)})
                if((bool)ours.Invoke(null,new object[]{v})!=want){bad++;Console.WriteLine($"   WRONG: {v??"null"}");}
            Console.WriteLine($"   => settings: {(bad==0?"12 of 12 right":"CRASH "+bad)}");return bad;
        }
        var q=Assembly.LoadFrom(Path.GetFullPath("FAArrowQueue.dll"));var h=new Harmony("lab");var mod=q.GetType("ArrowQueue.Mod");var sig=q.GetType("ArrowQueue.Signal");HarmonyMethod M(string n)=>new(typeof(P).GetMethod(n,BindingFlags.NonPublic|BindingFlags.Static));
        h.Patch(AccessTools.PropertyGetter(mod,"ServerUrl"),M("Url"));h.Patch(AccessTools.PropertyGetter(mod,"Key"),M("Key"));foreach(var n in new[]{"Msg","Detail"})h.Patch(AccessTools.Method(mod,n),M("Say"));
        if(a.Length>3)FaSite.Roots=FaSite.Roots.Append("https://198.51.100.7").ToArray();   // the lab's third address: a bare IP number
        if(int.TryParse(Environment.GetEnvironmentVariable("SLOW4"),out slow4))h.Patch(AccessTools.Method(typeof(FaSite),"Tcp"),M("Slow"));
        if(a[0]!="before")FaRoute.Install(h);
        if(Environment.GetEnvironmentVariable("STICKY")=="1")FaSite.Use(0,true,"as after an earlier IPv4 win");
        double wait=double.Parse(a[1]),stay=double.Parse(a[2]);FaSite.Changed+=()=>MelonLoader.MelonLogger.Msg("the other parts now use "+FaSite.Root);
        MelonLoader.MelonLogger.C.Restart();AccessTools.Method(sig,"Start").Invoke(null,new object[]{"76561190000000000","Lab","c","p"});
        var on=AccessTools.Field(sig,"Connected");var t=Stopwatch.StartNew();while(!(bool)on.GetValue(null)&&t.Elapsed.TotalSeconds<wait)await Task.Delay(20);
        bool ok=(bool)on.GetValue(null);Console.WriteLine($"   => {(ok?$"CONNECTED after {t.Elapsed.TotalSeconds:0.0} s":"not connected")}{(a[0]!="before"?" at "+FaSite.Root:"")}; text for the card: {AccessTools.Field(q.GetType("ArrowQueue.Api"),"LastError")?.GetValue(null)??"none"}");
        if(stay>0)await Task.Delay(TimeSpan.FromSeconds(stay));
        if(ok&&a[0]=="ai"){using var http=FaSite.Http(TimeSpan.FromSeconds(15));int good=0;var s=Stopwatch.StartNew();for(int i=0;i<20;i++)try{if((await http.PostAsync(FaSite.Root+$"/hubs/ai/direct/g-{i}",new StringContent("{}"))).IsSuccessStatusCode)good++;}catch{if(i>2)break;}
            double sec=s.Elapsed.TotalSeconds;string up,man;try{up=((int)(await Task.Run(()=>http.Send(new HttpRequestMessage(HttpMethod.Post,FaSite.Root+"/logs/upload"){Content=new StringContent("x")}))).StatusCode).ToString();}catch{up="skipped";}
            try{man=await http.GetStringAsync(FaSite.Root+"/manifest/live.json");}catch{man="skipped";}Console.WriteLine($"   => general: {good} of 20 questions answered in {sec:0.0} s; log upload {up}; version list {man}");}
        return 0;
    }
}
