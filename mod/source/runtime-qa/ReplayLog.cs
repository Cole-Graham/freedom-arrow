using System.Reflection;
using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;

// 2 Dec 2026 (Osama, thread 1573418243715113213: ArrowReplay 0.7.4 by Aurka, "Provide logging and add it to the next dev build").
// ArrowReplay (Mods/ArrowReplay.dll, dev builds only) records scenario-lobby matches. Its Pause.cs takes over TimeSpeedSystem.SetPause when the call
// comes from a scenario Pause node and TimeSpeedSystem._replayService is set; it then sets GameSessionContext.IsPaused instead of the game's pause.
// Its author says _replayService is null in a live match. ArrowReplay logs its own recording, saving and playback in the MelonLoader log
// ("Loaded", "Recording:", "Recording ended:", "Saved", "Record check:"); this adds its version, file hash and settings at start
// (FREEDOM_ARROW_REPLAY_MOD) and the file each replay is played from (FREEDOM_ARROW_REPLAY_PLAY). FA's deployment pause is such a node, so this logs every scenario pause, in matches
// and replays, with the facts that decide it. Logs only, changes nothing.
// FREEDOM_ARROW_REPLAY_PAUSE lines (at most 60 a session, 10 of them not from a scenario node, also in the diagnostic log):
//   on/off, from (scenario node or other), replayService (null/set), room (live/replay), session paused after the call.
//   "LIVE PAUSE TAKEN" = a scenario node in a live match while _replayService is set: ArrowReplay handled the deployment pause, not the game.
static class ReplayLog
{
    const int Max=60;
    static int lines,others;static bool inNode;
    public static string ArrowReplay="not loaded";

    public static void Install(HarmonyLib.Harmony h)
    {
        var melon=MelonBase.RegisteredMelons.FirstOrDefault(m=>m.Info.Name=="FreedomArrowReplay")??MelonBase.RegisteredMelons.FirstOrDefault(m=>m.Info.Name=="ArrowReplay");   // FreedomArrowReplay from 0.9.10-dev.7
        ArrowReplay=melon==null?"not loaded":melon.Info.Name+" "+melon.Info.Version;
        if(melon!=null)
        {
            string file=melon.MelonAssembly?.Location??"",hash="?";
            try{hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(file))).ToLowerInvariant()[..12];}catch{}
            string pref(string k){try{return Convert.ToString(MelonPreferences.GetCategory(melon.Info.Name)?.GetEntry(k)?.BoxedValue)??"?";}catch{return "?";}}
            MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_MOD {ArrowReplay}, {System.IO.Path.GetFileName(file)} sha256 {hash}, Record {pref("Record")}, KeepLast {pref("KeepLast")}, "
                +$"OwnUnits {pref("OwnUnits")}, Seek {pref("Seek")}, SeekStepSec {pref("SeekStepSec")}, MaxSpeed {pref("MaxSpeed")}");
        }
        var node=AccessTools.TypeByName("Il2CppBrokenArrow.ScriptEngine.Nodes.Gameplay.NodePause")??throw new TypeLoadException("NodePause");
        var speed=AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.Configs.TimeSpeed.Systems.TimeSpeedSystem")??throw new TypeLoadException("TimeSpeedSystem");
        var act=node.GetMethod("OnActivated",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null)??throw new MissingMethodException("NodePause.OnActivated");
        var set=speed.GetMethod("SetPause",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly,null,new[]{typeof(bool)},null)??throw new MissingMethodException("TimeSpeedSystem.SetPause");
        h.Patch(act,prefix:new HarmonyMethod(typeof(ReplayLog),nameof(BeforeNode)),postfix:new HarmonyMethod(typeof(ReplayLog),nameof(AfterNode)));
        h.Patch(set,postfix:new HarmonyMethod(typeof(ReplayLog),nameof(AfterSetPause)));
        var play=AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService),"Play")??throw new MissingMethodException("ReplayService.Play");
        h.Patch(play,prefix:new HarmonyMethod(typeof(ReplayLog),nameof(BeforePlay)));   // runs even when ArrowReplay's prefix skips the game's own SetPause
        MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_LOG installed: {ArrowReplay}; logs every scenario pause (FREEDOM_ARROW_REPLAY_PAUSE)");
    }

    // FREEDOM_ARROW_REPLAY_PLAY: the file a replay is started from, its size, and whether ArrowReplay's own-units entry (aa/own.bin) and the
    // replay_model.json the 1.3.0 player needs are in it. A record made without ArrowReplay has neither.
    static void BeforePlay(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayInfo __0)
    {
        try
        {
            string path=__0?.Path??"";var fi=new System.IO.FileInfo(path);
            FreedomArrow.Conquest.MatchRecord.Played(path);
            string inside="";
            if(fi.Exists){using var z=System.IO.Compression.ZipFile.OpenRead(path);inside=$", {z.Entries.Count} entries, aa/own.bin {(z.GetEntry("aa/own.bin")!=null?"yes":"no")}, replay_model.json {(z.GetEntry("replay_model.json")!=null?"yes":"no")}";}
            MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_PLAY {fi.Name}, {(fi.Exists?$"{fi.Length/1048576.0:0.0} MB, saved {fi.LastWriteTime:yyyy-MM-dd HH:mm}":"FILE MISSING")}{inside}, {ArrowReplay}");
            DiagnosticLog.Write("replay_play",new{file=fi.Name,exists=fi.Exists,bytes=fi.Exists?fi.Length:0,inside,arrowReplay=ArrowReplay});
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_REPLAY_PLAY failed: "+e.Message);}
    }

    static void BeforeNode(){inNode=true;}
    static void AfterNode(){inNode=false;}

    static object Get(object o,string name)
    {
        if(o==null)return null;
        var t=o.GetType();
        return t.GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(o)
            ??t.GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(o);
    }

    static void AfterSetPause(object __instance,bool __0)
    {
        bool node=inNode;
        if(lines>=Max||!node&&others>=10)return;   // other SetPause calls (menus, speed buttons): the first 10 only
        if(!node)others++;
        try
        {
            object svc=Get(__instance,"_replayService");
            object room=Get(svc,"_roomService");
            bool? replay=Get(room,"IsReplay") as bool?;
            bool? paused=Get(Get(__instance,"_gameSessionContext"),"IsPaused") as bool?;
            string where=replay==true?"replay":room==null?"unknown":"live";
            bool taken=node&&svc!=null&&replay!=true&&ArrowReplay!="not loaded";
            lines++;
            MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_PAUSE {(__0?"on":"off")} from {(node?"scenario node":"other")}, replayService {(svc==null?"null":"set")}, room {where}, "
                +$"session paused {(paused==null?"?":paused.Value?"yes":"no")}, {ArrowReplay}{(taken?" | LIVE PAUSE TAKEN: ArrowReplay handled a live scenario pause":"")}");
            DiagnosticLog.Write("replay_pause",new{on=__0,scenarioNode=node,replayService=svc!=null,room=where,sessionPaused=paused,arrowReplay=ArrowReplay,livePauseTaken=taken});
        }
        catch(Exception e){lines=Max;MelonLogger.Warning("FREEDOM_ARROW_REPLAY_PAUSE failed, logging off: "+e.Message);}
    }
}
