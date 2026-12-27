using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MelonLoader;
using MelonLoader.Utils;
namespace FreedomArrow;

// 0.9.0-dev.36 game log upload (Osama 16 Nov 2026 20:5x PST and 17 Nov 11:3x PST, thread 1571014792016171120: "the mod automatically should be sending logs
// to our website ... by default it should be on ... If they want to opt out, they'd need to go into the Mod Game settings", "we do want names so we can log
// for cheaters", "whenever someone plays the game, we see the logs uploaded", "It's also an anti cheat purpose").
// The MelonLoader log goes to https://freedomarrow.app/logs/upload with the player's Steam name and ID, the mod version and the SHA-256 of every DLL in
// Mods and Plugins. One file per game session on the site, replaced by each newer copy: after every match, every minute in battle and every 5 minutes in
// the menus while the log grows, and at quit (Osama 20 Nov 2026 21:20 PST, thread 1567745029781454889: "yeah 1 minute is better" after a host crash lost
// its last 1 min 45 s).
// MelonLoader stopped keeping old logs on Osama's PC after 9 Nov and the shutdown bundle only appears on a clean quit, so a crash or Alt-F4 still leaves
// the last 5-minute copy. No opt-out (Osama 17 Nov 2026 12:1x PST: "We will just put a warning on the announcement then no opt out. By downloading and
// playing they agree"). Also the SHA-256 of GameAssembly.dll and global-metadata.dat, so a patched game binary shows up next to the mod DLL list.
static class LogUpload
{
    const string Url="https://freedomarrow.app/logs/upload";
    // Not a secret: it ships in this DLL. It only keeps random web traffic off the upload address (Worker secret LOGKEY).
    const string Key="ISX9XIxTlI3LO85gxWK0ePRar6eeQ8eI";
    static readonly string[] MenuScenes={"Hangar_Scene","Void","EntryPoint"};
    static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(60)};
    static string session="",day="",version="",started="",player="",steamId="",lastMap="",scene="";
    static bool identityTried;static long lastLength=-1;static int busy;static DateTime nextPeriodic=DateTime.MaxValue;
    static string[] mods=Array.Empty<string>();
    public static string Session=>session;
    public static string SteamId=>steamId;public static string Player=>player;public static string Version=>version;

    public static void Start(string packageVersion)
    {
        version=packageVersion;var now=DateTime.UtcNow;
        session=$"{now:yyyyMMdd-HHmmss}-{RandomNumberGenerator.GetInt32(0x1000000):x6}";day=$"{now:yyyy-MM-dd}";started=$"{now:yyyy-MM-dd HH:mm}";
        MelonLogger.Msg($"FREEDOM_ARROW_LOG_UPLOAD on, session {session}");
        CrashReport.Start(session,day,started,version);
    }

    public static void SceneLoaded(string name)
    {
        string before=scene;scene=name;
        if(Array.IndexOf(MenuScenes,name)<0){if(before.Length==0||Array.IndexOf(MenuScenes,before)>=0)try{ReplayUpload.BattleStarted();}catch{}
            lastMap=name;if(identityTried){var soon=DateTime.UtcNow.AddMinutes(1);if(soon<nextPeriodic)nextPeriodic=soon;}return;}
        if(name!="Hangar_Scene")return;
        if(!identityTried){identityTried=true;ReadIdentity();nextPeriodic=DateTime.UtcNow.AddMinutes(1);}
        if(before.Length>0&&Array.IndexOf(MenuScenes,before)<0)
        {
            Send("match end");
            try{ReplayUpload.MenusAfterBattle(MatchLog.FightId,UnityEngine.Application.persistentDataPath??"");}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_REPLAY_UPLOAD off for this match: "+e.Message);}
        }
    }

    public static void Tick()
    {
        if(DateTime.UtcNow<nextPeriodic)return;
        bool battle=scene.Length>0&&Array.IndexOf(MenuScenes,scene)<0;
        nextPeriodic=DateTime.UtcNow.AddMinutes(battle?1:5);Send(battle?"every 1 min":"every 5 min");
    }

    public static void Quit()
    {
        CrashReport.Quit();
        if(!identityTried)return;
        try{Upload("quit",true);}catch{}
    }

    static void Send(string kind)
    {
        if(session.Length==0||Interlocked.CompareExchange(ref busy,1,0)!=0)return;
        Task.Run(()=>{try{Upload(kind,false);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD failed: "+e.Message);}finally{busy=0;}});
    }

    // Main thread (Steam's API objects are IL2CPP). Reflection, so the build needs no Steamworks reference.
    static void ReadIdentity()
    {
        try
        {
            var asm=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="Il2Cppcom.rlabrecque.steamworks.net");
            var id=asm?.GetType("Il2CppSteamworks.SteamUser")?.GetMethod("GetSteamID")?.Invoke(null,null);
            var raw=id?.GetType().GetField("m_SteamID")?.GetValue(id)??id?.GetType().GetProperty("m_SteamID")?.GetValue(id);
            steamId=raw?.ToString()??"";
            player=asm?.GetType("Il2CppSteamworks.SteamFriends")?.GetMethod("GetPersonaName")?.Invoke(null,null)?.ToString()??"";
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD Steam name/ID not read: "+e.Message);}
        if(steamId.Length==0||!steamId.All(char.IsDigit))steamId="unknown";
        MelonLogger.Msg($"FREEDOM_ARROW_LOG_UPLOAD player {player} ({steamId})");
        string persistent="";try{persistent=UnityEngine.Application.persistentDataPath??"";}catch{}
        CrashReport.Identity(player,steamId,CrashReport.NewestGameLog(),persistent);
        Task.Run(()=>{try{mods=HashMods();}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD mod list: "+e.Message);}});
    }

    static string[] HashMods()
    {
        var list=new List<string>();string root=MelonEnvironment.GameRootDirectory;using var sha=SHA256.Create();
        foreach(string dir in new[]{"Mods","Plugins","UserLibs"})
        {
            string d=Path.Combine(root,dir);if(!Directory.Exists(d))continue;
            foreach(string f in Directory.GetFiles(d,"*.dll").OrderBy(f=>f,StringComparer.OrdinalIgnoreCase))
            {
                using var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                list.Add($"{dir}/{Path.GetFileName(f)} {Convert.ToHexString(sha.ComputeHash(s)).ToLowerInvariant()} {new FileInfo(f).Length}");
            }
        }
        foreach(string f in new[]{Path.Combine(root,"GameAssembly.dll")}.Concat(Directory.GetDirectories(root,"*_Data").Select(d=>Path.Combine(d,"il2cpp_data","Metadata","global-metadata.dat"))))
        {
            if(!File.Exists(f))continue;
            using var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            list.Add($"game/{Path.GetFileName(f)} {Convert.ToHexString(sha.ComputeHash(s)).ToLowerInvariant()} {new FileInfo(f).Length}");
        }
        return list.ToArray();
    }

    // Up to 50 lines containing `text` from this session's game log (the newest Gamelog__*.log); none when it cannot be read.
    static List<string> GameLogLines(string text)
    {
        var found=new List<string>();
        try
        {
            var dir=new DirectoryInfo(Path.Combine(MelonEnvironment.GameRootDirectory,"GameLogs"));
            var f=dir.Exists?dir.GetFiles("Gamelog__*.log").OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault():null;
            if(f==null)return found;
            using var s=new StreamReader(new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete));
            for(string l;(l=s.ReadLine())!=null&&found.Count<50;)if(l.Contains(text))found.Add(l);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD game log not read: "+e.Message);}
        return found;
    }

    // "Wine/Proton <version>" when ntdll exports wine_get_version (Proton players: Osama, End), else the Windows version.
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Ansi)] static extern IntPtr GetModuleHandleA(string name);
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    static string osName;
    static string Os()
    {
        if(osName!=null)return osName;
        try
        {
            var f=GetProcAddress(GetModuleHandleA("ntdll.dll"),"wine_get_version");
            if(f!=IntPtr.Zero){var get=System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<WineVersion>(f);osName="Wine/Proton "+System.Runtime.InteropServices.Marshal.PtrToStringAnsi(get());}
            else osName="Windows "+Environment.OSVersion.Version;
        }
        catch{osName="Windows";}
        return osName;
    }
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.Cdecl)] delegate IntPtr WineVersion();

    static void Post(byte[] body,string sid,string ses,string d,string pl,string ver,string kind,string st,string map,long match,int timeout)
    {
        var req=new HttpRequestMessage(HttpMethod.Post,Url){Content=new ByteArrayContent(body)};
        void H(string n,string v)=>req.Headers.TryAddWithoutValidation("X-FA-"+n,Uri.EscapeDataString(v??""));
        req.Headers.TryAddWithoutValidation("X-FA-Key",Key);
        H("SteamId",sid);H("Session",ses);H("Day",d);H("Player",pl);H("Version",ver);H("Kind",kind);H("Started",st);H("Map",map);
        H("Match",match==0?"":match.ToString());H("Mods",string.Join(",",mods.Select(m=>m.Split(' ')[0].Split('/')[1])));
        H("Os",Os());   // Osama 29 Nov 2026 13:09 ("we also record linux users right?"): Windows or Wine/Proton, so the log list can be filtered by it
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
        var res=http.Send(req,cts.Token);
        if(!res.IsSuccessStatusCode)throw new HttpRequestException($"HTTP {(int)res.StatusCode}");
    }

    // CrashReport: the previous session's full log, sent under that session's name so it replaces the cut-off copy (kind "crash report").
    public static void SendCrash(string ses,string d,string st,string ver,string pl,string sid,string map,long match,byte[] report)
    {
        var header=new{session=ses,started=st,version=ver,player=pl,steamId=sid,kind="crash report",lastMap=map,match,reportedBy=session,uploadedUtc=DateTime.UtcNow.ToString("u"),mods};
        using var body=new MemoryStream();
        using(var gz=new GZipStream(body,CompressionLevel.Optimal,true))
        {
            gz.Write(Encoding.UTF8.GetBytes("# Freedom Arrow game log upload\n"+JsonSerializer.Serialize(header,new JsonSerializerOptions{WriteIndented=true})+"\n"));
            gz.Write(report);
        }
        if(body.Length>15*1024*1024)throw new IOException($"crash report {body.Length/1048576} MB, over the 16 MB upload limit");
        Post(body.ToArray(),sid,ses,d,pl,ver,"crash report",st,map,match,120);
    }

    static int botMinutes;
    static void Section(Stream gz,string name,string file)
    {
        if(string.IsNullOrEmpty(file)||!File.Exists(file))return;
        gz.Write(Encoding.UTF8.GetBytes($"\n---- {name} ----\n"));
        using var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);s.CopyTo(gz);
    }

    static void Upload(string kind,bool quit)
    {
        if(session.Length==0)return;
        string log=Path.Combine(MelonEnvironment.GameRootDirectory,"MelonLoader","Latest.log");
        if(!File.Exists(log))return;
        long length=new FileInfo(log).Length;if(!quit)CrashReport.KeepLog();
        long snapLength=MatchLog.File.Length>0&&File.Exists(MatchLog.File)?new FileInfo(MatchLog.File).Length:0;
        if(kind.StartsWith("every ")&&length+snapLength==lastLength)return;
        var header=new{session,started,version,player,steamId,kind,lastMap,match=MatchLog.FightId,uploadedUtc=DateTime.UtcNow.ToString("u"),mods};
        using var body=new MemoryStream();
        using(var gz=new GZipStream(body,CompressionLevel.Optimal,true))
        {
            var head=Encoding.UTF8.GetBytes("# Freedom Arrow game log upload\n"+JsonSerializer.Serialize(header,new JsonSerializerOptions{WriteIndented=true})+"\n---- MelonLoader/Latest.log ----\n");
            gz.Write(head);
            using var src=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            src.CopyTo(gz);
            // Unit snapshots of this session (MatchLog), when there was a battle.
            MatchLog.Flush();
            if(MatchLog.File.Length>0&&File.Exists(MatchLog.File))
            {
                gz.Write(Encoding.UTF8.GetBytes("\n---- match snapshots (MatchLog) ----\n"));
                using var snap=new FileStream(MatchLog.File,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                snap.CopyTo(gz);
            }
            // Bots' orders and every shot and hit, from the host of a Player vs. AI match (Lateralus 22 Dec 2026: live and offline bot data the same).
            // About 25 KB a minute of battle, compressed; in battle only with every fifth upload, because each upload sends the whole session again.
            if(Commander.TrackFile.Length>0&&File.Exists(Commander.TrackFile)&&(kind!="every 1 min"||++botMinutes%5==0))
            {
                Section(gz,"bot orders (ai-track)",Commander.TrackFile);
                if(body.Length<10*1024*1024)Section(gz,"shots and hits (shots)",FreedomArrow.Conquest.Prototype.ShotPath);
            }
            // Spawn failures from the game's own log (Osama 19 Nov 2026: keep an eye on QN-506 / Type 86): "CombatSystem initialization for
            // unit=... failed" is written only to GameLogs/Gamelog__*.log, not to MelonLoader's log.
            var fails=GameLogLines("CombatSystem initialization for unit=");
            if(fails.Count>0)gz.Write(Encoding.UTF8.GetBytes("\n---- game log spawn failures (GameLogs) ----\n"+string.Join("\n",fails)+"\n"));
            // The game's own errors and exceptions (Osama 29 Nov 2026: "we need to introduce stronger logging"), grouped (CrashReport.GameErrors).
            try{string g=CrashReport.NewestGameLog();if(g.Length>0){string t;using(var r=new StreamReader(new FileStream(g,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)))t=r.ReadToEnd();
                gz.Write(Encoding.UTF8.GetBytes("\n---- game log errors (GameLogs) ----\n"+CrashReport.GameErrors(t)));}}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD game errors not read: "+e.Message);}
        }
        CrashReport.Map(lastMap,MatchLog.FightId);
        Post(body.ToArray(),steamId,session,day,player,version,kind,started,lastMap,MatchLog.FightId,quit?5:60);
        lastLength=length+snapLength;
        if(!quit)MelonLogger.Msg($"FREEDOM_ARROW_LOG_UPLOAD sent ({kind}, {body.Length/1024} KB)");
    }
}
