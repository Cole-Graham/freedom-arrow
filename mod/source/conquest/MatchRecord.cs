using System.IO.Compression;
using System.Text.Json;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow.Conquest;
// What a replay cannot know from the recording (Lateralus 2 Dec 2026, 0.9.10-dev.5 replay of fight 10018375):
// - deploySeconds: how long the deployment pause really lasted. Everyone ready ended it 105 s early in the match, but the replay plays the map
//   script's pause node, which runs the full 3:00, so the units stood still while the recorded match went on.
// - alpha / bravo: FA's final conquest score (the server's statistics carry 0 : 0 after a surrender).
// Saved per fight in UserData/FreedomArrow/match-records/<fight>.json and, once ArrowReplay has written the replay
// (Downloads/Replays/fight_<fight>.replay.zip, at least 15 s old), as the entry freedom-arrow/match.json inside it, so a shared replay carries it.
// Read back by fight id: the replay's own entry first, then the local file.
// fa (Osama 3 Dec 2026 04:3x, "Great queue it up", after "How are replays handled as soon as we move to another version?"): the FA package
// version that recorded the match. Playing a replay recorded on another FA version logs FREEDOM_ARROW_REPLAY_VERSION and shows a warning
// for the whole replay (Lateralus 12 Dec 2026: "change the warning to stay up for the whole replay"; the check runs when Play is pressed,
// it used to run ~25 s in and show for 15 s); the replay still plays. Records from before this change carry no version and show no warning.
public static class MatchRecord
{
    // ready: deployment ready events for the replay (Lateralus 2 Dec 2026 19:5x, "is the replays reflecting the ready status of players, and the
    // ready countdown being initiated?" / "yes queue it"): t = seconds since the deployment started, n/need = ready count, c = 1 countdown
    // started, -1 countdown cancelled, 0 count changed.
    public sealed class ReadyEvent{public double t{get;set;}public int n{get;set;}public int need{get;set;}public int c{get;set;}}
    // destruction: each destruction-window tick's award in tenths (t = scheduled combat seconds), so a replay replays the live score exactly
    // (Lateralus 11 Dec 2026, "make sure all of this will work in replays"). alpha/bravo are the totals (conquest + destruction).
    public sealed class DestructionEvent{public double t{get;set;}public int a{get;set;}public int b{get;set;}}
    public sealed class Record{public string fa{get;set;}public long fight{get;set;}public double deploySeconds{get;set;}public int? alpha{get;set;}public int? bravo{get;set;}public List<ReadyEvent> ready{get;set;}public List<DestructionEvent> destruction{get;set;}}
    const string Entry="freedom-arrow/match.json";
    static string Dir=>Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"FreedomArrow","match-records");
    static string ReplayZip(long fight)=>Path.Combine(Application.persistentDataPath,"Downloads","Replays",$"fight_{fight}.replay.zip");
    static long pendingFight;static float pendingUntil=-1,nextTry;
    internal static string LastPlayedPath="";
    public static void Played(string path)
    {
        LastPlayedPath=path??"";cache.Clear();warnText=null;
        var m=System.Text.RegularExpressions.Regex.Match(Path.GetFileName(LastPlayedPath),@"fight_(\d+)");
        if(m.Success&&long.TryParse(m.Groups[1].Value,out long fight))
            try{ForReplay(fight);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MATCH_RECORD replay start: "+e.Message);}
    }
    static long LiveFight()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
        var room=gm?._networkRoomService;if(room==null||room.IsReplay)return 0;
        return room.State?.FightId??0;
    }
    static Record LoadLocal(long fight)
    {
        try{var f=Path.Combine(Dir,fight+".json");return File.Exists(f)?JsonSerializer.Deserialize<Record>(File.ReadAllText(f)):null;}catch{return null;}
    }
    static void Save(Record r)
    {
        r.fa??=FreedomArrow.Runtime.DiagnosticPackageVersion;
        try{Directory.CreateDirectory(Dir);File.WriteAllText(Path.Combine(Dir,r.fight+".json"),JsonSerializer.Serialize(r));}
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MATCH_RECORD not saved: "+e.Message);}
    }
    static Record Current(long fight)=>LoadLocal(fight)??new Record{fight=fight};
    public static void Deployment(double seconds)
    {
        long f=LiveFight();if(f==0)return;
        var r=Current(f);r.deploySeconds=Math.Round(seconds,2);Save(r);
        MelonLogger.Msg($"FREEDOM_ARROW_MATCH_RECORD fight {f}: deployment {r.deploySeconds:0.0} s");
    }
    public static void Ready(double t,int n,int need,int c)
    {
        long f=LiveFight();if(f==0)return;
        var r=Current(f);r.ready??=new();r.ready.Add(new ReadyEvent{t=Math.Round(t,2),n=n,need=need,c=c});Save(r);
        MelonLogger.Msg($"FREEDOM_ARROW_MATCH_RECORD fight {f}: ready {n}/{need} at {t:0.0} s{(c>0?", countdown started":c<0?", countdown cancelled":"")}");
    }
    public static void Destruction(double t,int a,int b)
    {
        long f=LiveFight();if(f==0)return;
        var r=Current(f);r.destruction??=new();r.destruction.RemoveAll(e=>Math.Abs(e.t-t)<0.5);r.destruction.Add(new DestructionEvent{t=Math.Round(t,2),a=a,b=b});Save(r);
    }
    public static void Final(int alpha,int bravo)
    {
        long f=LiveFight();if(f==0)return;
        var r=Current(f);r.alpha=alpha;r.bravo=bravo;Save(r);
        pendingFight=f;pendingUntil=Time.unscaledTime+300;nextTry=Time.unscaledTime+15;   // ArrowReplay saves the replay at the match end
        MelonLogger.Msg($"FREEDOM_ARROW_MATCH_RECORD fight {f}: final {alpha}:{bravo}{(r.deploySeconds>0?$", deployment {r.deploySeconds:0.0} s":"")}");
    }
    // every frame: put the record into the replay once ArrowReplay has finished writing it
    public static void Tick()
    {
        if(pendingUntil<0||Time.unscaledTime<nextTry)return;
        nextTry=Time.unscaledTime+5;
        if(Time.unscaledTime>pendingUntil){pendingUntil=-1;MelonLogger.Msg($"FREEDOM_ARROW_MATCH_RECORD fight {pendingFight}: no replay file within 5 min (recording off?); local record only");return;}
        long f=pendingFight;string zip=ReplayZip(f);
        try{var fi=new FileInfo(zip);if(!fi.Exists||(DateTime.Now-fi.LastWriteTime).TotalSeconds<15)return;}catch{return;}
        pendingUntil=-1;var r=LoadLocal(f);if(r==null)return;
        System.Threading.Tasks.Task.Run(()=>
        {
            try
            {
                using var z=ZipFile.Open(zip,ZipArchiveMode.Update);
                z.GetEntry(Entry)?.Delete();
                using(var w=new StreamWriter(z.CreateEntry(Entry).Open()))w.Write(JsonSerializer.Serialize(r));
                MelonLogger.Msg($"FREEDOM_ARROW_MATCH_RECORD fight {f}: written into {Path.GetFileName(zip)}");
            }
            catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_MATCH_RECORD fight {f}: not written into the replay ({e.Message}); local record only");}
        });
    }
    static readonly Dictionary<long,Record> cache=new();
    static string warnText;static GUIStyle warnStyle;static int replayFrame=-1;static bool inReplay;
    public static void OnGUI()
    {
        if(warnText==null)return;
        if(replayFrame!=Time.frameCount)   // shown only while a replay plays (a fight result opened in the menu also reads the record)
        {
            replayFrame=Time.frameCount;
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
            inReplay=gm?._networkRoomService?.IsReplay==true;
        }
        if(!inReplay)return;
        warnStyle??=new GUIStyle(GUI.skin.box){fontSize=18,wordWrap=true,alignment=TextAnchor.MiddleCenter};
        var w=Mathf.Min(760f,Screen.width-40f);
        GUI.Box(new Rect((Screen.width-w)/2,90,w,64),warnText,warnStyle);
    }
    public static Record ForReplay(long fight)
    {
        if(fight==0)return null;
        if(cache.TryGetValue(fight,out var c))return c;
        Record r=null;
        foreach(var zip in new[]{LastPlayedPath,ReplayZip(fight)})
        {
            if(r!=null||string.IsNullOrEmpty(zip)||!zip.Contains(fight.ToString())||!File.Exists(zip))continue;
            try{using var z=ZipFile.OpenRead(zip);var e=z.GetEntry(Entry);if(e!=null){using var sr=new StreamReader(e.Open());r=JsonSerializer.Deserialize<Record>(sr.ReadToEnd());}}catch{}
        }
        r??=LoadLocal(fight);
        cache[fight]=r;
        var mine=FreedomArrow.Runtime.DiagnosticPackageVersion;
        if(r?.fa!=null&&r.fa!=mine)
        {
            warnText=$"This replay was recorded on Freedom Arrow {r.fa}. You have {mine}: units or results may not match the original match.";
            MelonLogger.Warning($"FREEDOM_ARROW_REPLAY_VERSION fight {fight}: recorded on {r.fa}, playing on {mine}");
        }
        MelonLogger.Msg(r==null?$"FREEDOM_ARROW_MATCH_RECORD replay of fight {fight}: no FA record (deployment 3:00, server score)"
            :$"FREEDOM_ARROW_MATCH_RECORD replay of fight {fight}: deployment {r.deploySeconds:0.0} s, final {r.alpha}:{r.bravo}");
        return r;
    }
}
