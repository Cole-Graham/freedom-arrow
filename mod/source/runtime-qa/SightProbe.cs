using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Systems;
using Il2CppBrokenArrow.Client.Ecs.Physics;
using Il2CppDefaultEcs;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// What the next blind match must tell (Virgil for Osama, 29 Dec 2026, V379: "asks with a wrong range", "asks right and gets a wrong answer" or "does not ask"), and one repair. Parts of SightWatch.cs.
// Read from the game code (build 27569374): RaycastBatchService.CompletePending answers all waiting units in one loop. An error in one answer ends the loop and empties the list, so no unit behind it ever gets an
// answer, and FogOfWarUnit.IsUnitScanTick is false for as long as a unit waits: it is blind until it dies. The same after an error in the background filter (FogOfWarFilter.Run), which nobody reports.
// The game's errors go to Player.log only, which we do not get. So: Release() frees such units, GameErrors() brings the game's errors into our log.
static unsafe class SightProbe
{
    // ---- ranges: what reaches each of our two prefixes on CreateFilterTaskForTarget and what leaves it, per observer, while a side is under suspicion ----
    static readonly ConcurrentDictionary<ulong,(int n,float heliIn,float heliOut,float capIn,float capOut)> ranges=new();
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);
    public static void Forget()=>ranges.Clear();
    public static void Range(FogOfWarUnit observer,bool cap,float before,float after)
    {
        if(!SightWatch.Armed)return;
        try
        {
            ranges.AddOrUpdate(Key(observer.UnitEntity),_=>cap?(1,-1,-1,before,after):(0,before,after,-1,-1),
                (_,o)=>cap?(o.n+1,o.heliIn,o.heliOut,Math.Max(o.capIn,before),Math.Max(o.capOut,after)):(o.n,Math.Max(o.heliIn,before),Math.Max(o.heliOut,after),o.capIn,o.capOut));
        }
        catch{}
    }
    public static string Asked(Entity e)=>ranges.TryGetValue(Key(e),out var r)?$"asked {r.n} times, longest range {r.heliIn:0}->{r.heliOut:0} (helicopter sight) {r.capIn:0}->{r.capOut:0} (cap)":"did not ask";

    // ---- answers: FogOfWarComponent.PotentialSee, Dictionary<Entity,FilterTask>, read from memory. Entry: hash 0, next 4, key 8, FilterTask 16 (0x50 bytes) ----
    public static string Answers(Il2CppSystem.Object dictionary)
    {
        try
        {
            if(dictionary==null)return"no answers";var d=dictionary.Pointer;var entries=*(IntPtr*)(d+0x18);int count=*(int*)(d+0x20);if(entries==IntPtr.Zero||count<=0)return"no answers";
            long length=*(long*)(entries+0x18);if(length<=0||length>100000||count>length)return"answers not readable";
            int n=0,seen=0,late=0;string near="";float best=float.MaxValue;
            for(int i=0;i<count;i++)
            {
                byte* p=(byte*)entries+0x20+i*96L;if(*(int*)p<0)continue;byte* t=p+16;n++;
                bool visible=t[0x44]!=0;if(visible)seen++;if(t[0x30]==0)late++;
                var a=*(Vector3*)(t+0x10);var b=*(Vector3*)(t+0x1C);float dist=(a-b).magnitude;
                if(dist<best){best=dist;near=$"nearest at {dist:0}: {(visible?"seen":"NOT seen")}, range {*(float*)(t+0x2C):0.#}, covered {*(float*)(t+0x40):0.#}, sight ends after {(*(Vector3*)(t+0x34)-a).magnitude:0}, forest {*(int*)(t+0x48)}, smoke {*(int*)(t+0x4C)}";}
            }
            return n==0?"no answers":$"{n} answers, {seen} seen, {late} not worked out; {near}";
        }
        catch(Exception e){return"answers not readable: "+e.GetBaseException().Message;}
    }

    // ---- repair: units that wait for an answer that will not come. Every 2 s, all sides, on the PC that runs the bots ----
    // Six seconds later a second line says whether their next question was answered: none answered = the service itself is stuck, not the units (Virgil, V381)
    static int freedAll,freedLines;static readonly List<(float at,string side,List<FogOfWarUnit> units)> freed=new();
    public static void Release(IEnumerable<(FogOfWarWorker w,string side)> workers,float now)
    {
        for(int i=freed.Count-1;i>=0;i--)
        {
            var (at,side,units)=freed[i];if(Time.time-at<6f)continue;freed.RemoveAt(i);int answered=0,none=0,silent=0,dead=0;
            foreach(var u in units){if(!u.IsAlive)dead++;else if(u._lastScan<=at)silent++;else if(u._awaitingRaycastResult&&Time.time-u._lastScan>2f)none++;else answered++;}
            if(freedLines<=20||none>0&&freedLines%10==0)MelonLogger.Msg($"FREEDOM_ARROW_SIGHT_RELEASE {side}: of {units.Count} units freed {Time.time-at:0} s ago {answered} got an answer since, {none} asked and got none, {silent} did not ask, {dead} are dead | {Service()}");
        }
        foreach(var (w,side) in workers)
        {
            if(w?._teamUnits==null)continue;var units=new List<FogOfWarUnit>();string who="";
            foreach(var u in w._teamUnits)
            {
                if(u==null||!u._awaitingRaycastResult||!u.IsAlive||Time.time-u._lastScan<=Math.Max(5f,3f*u._scanPeriod))continue;
                u._awaitingRaycastResult=false;units.Add(u);if(units.Count<=3)who+=(who==""?"":", ")+Name(u.UnitEntity);
            }
            if(units.Count==0)continue;freedAll+=units.Count;if(freed.Count<20)freed.Add((Time.time,side,units));
            if(++freedLines<=20||freedLines%50==0)MelonLogger.Warning($"FREEDOM_ARROW_SIGHT_RELEASE {side}: {units.Count} of {w._teamUnits.Count} units had waited over 5 s for the game's line-of-sight answer and were blind; they scan again ({who}). {freedAll} so far in this session, match {Conquest.Prototype.MatchesSeen}, game time {Time.time:0} s");
        }
    }
    static string Name(Entity e){try{return e.IsAlive?NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e)?.UnitData?.Name?.Trim()??"?":"dead unit";}catch{return"?";}}

    // ---- the loop itself: RaycastBatchService.CompletePending (Virgil, V381: "no single answer may end the loop") ----
    // The service has ONE list for both teams. Its loop calls the answers one after the other; an error leaves the loop, the game's own clean-up empties the list and the flag, and EcsLoader.Update stops for that frame.
    // The answers take a Span, which a hook cannot pass on safely, so the hook sits on CompletePending: before it the list is noted (owner and callback of each request), after an error every unit whose answer was still to
    // come asks again at once, the one that failed waits 5 s (Release), and the error ends here, so that the frame goes on. Runs once a frame, for all units; without an error it changes nothing.
    static ulong[] owners=new ulong[256];static IntPtr[] targets=new IntPtr[256];static int noted,batches,broken,brokenLines;static bool wasFlying,loopOff;static float lastBatch=-1;static IntPtr lastService;
    public static void Install(HarmonyLib.Harmony h)
    {
        GameErrors();
        try
        {
            h.Patch(HarmonyLib.AccessTools.Method(typeof(RaycastBatchService),nameof(RaycastBatchService.CompletePending)),prefix:new HarmonyLib.HarmonyMethod(typeof(SightProbe),nameof(Before)),finalizer:new HarmonyLib.HarmonyMethod(typeof(SightProbe),nameof(After)));
            MelonLogger.Msg("FREEDOM_ARROW_SIGHT_LOOP installed on RaycastBatchService.CompletePending (once a frame, all units): an error in one unit's line-of-sight answer no longer takes the answers of the others");
        }
        catch(Exception e){loopOff=true;MelonLogger.Error("FREEDOM_ARROW_SIGHT_LOOP_FAILED: not installed. "+e.Message);}
    }
    public static void Before(RaycastBatchService __instance)
    {
        noted=0;wasFlying=false;if(loopOff)return;
        try
        {
            if(!__instance._hasScheduledBatch)return;wasFlying=true;var a=__instance._scheduledRequestsBuffer;int n=__instance._scheduledRequestsCount;if(a==null||n<=0)return;
            byte* p=(byte*)a.Pointer;if(n>*(long*)(p+0x18))return;if(owners.Length<n){owners=new ulong[n*2];targets=new IntPtr[n*2];}
            for(int i=0;i<n;i++){byte* q=p+0x20+i*24L;owners[i]=*(ulong*)q;var c=*(IntPtr*)(q+16);targets[i]=c==IntPtr.Zero?IntPtr.Zero:*(IntPtr*)(c+0x20);}      // RaycastBatchData: owner 0, start 8, count 12, callback 16; delegate: its object at 0x20
            noted=n;
        }
        catch(Exception e){loopOff=true;MelonLogger.Error("FREEDOM_ARROW_SIGHT_LOOP_FAILED: off for this session, the game's loop runs as before. "+e);}
    }
    public static Exception After(Exception __exception,RaycastBatchService __instance)
    {
        if(loopOff)return __exception;
        try
        {
            if(wasFlying&&!__instance._hasScheduledBatch){batches++;lastBatch=Time.time;}
            if(__exception==null)return null;broken++;
            var units=new Dictionary<ulong,FogOfWarUnit>();foreach(var (w,_) in SightWatch.Workers(_=>"",out string _))if(w._teamUnits!=null)foreach(var u in w._teamUnits)if(u!=null)units[Key(u.UnitEntity)]=u;
            // answered = OnRayCastResult ran to its end and set _filterTaskCreatingTick. The first unit without it is the one that failed, or a ground check that was called just before it
            int first=-1,again=0,ground=0;string failed="";
            for(int i=0;i<noted;i++)
            {
                if(!units.TryGetValue(owners[i],out var u))continue;
                if(targets[i]!=u.Pointer){if(first<0)ground++;continue;}
                if(!u._awaitingRaycastResult||u._filterTaskCreatingTick){if(first<0)ground=0;continue;}
                if(first<0){first=i;failed=Name(u.UnitEntity);continue;}
                u._awaitingRaycastResult=false;again++;
            }
            if(++brokenLines<=20||brokenLines%100==0)MelonLogger.Warning($"FREEDOM_ARROW_SIGHT_LOOP error {broken} in this session: answer {first+1} of {noted} failed ({(failed==""?"no unit":failed)}{(ground>0?$", or one of {ground} ground checks before it":"")}); {again} units behind it ask again at once, before they would have been blind | match {Conquest.Prototype.MatchesSeen}, game time {Time.time:0} s | {(__exception.Message??"").Split('\n')[0]} | {string.Join(" < ",(__exception.StackTrace??"").Split('\n').Select(x=>x.Trim()).Where(x=>x!="").Take(4))}");
            return null;
        }
        catch(Exception e){loopOff=true;MelonLogger.Error("FREEDOM_ARROW_SIGHT_LOOP_FAILED: off for this session, the game's loop runs as before. "+e);return __exception;}
    }
    static RaycastBatchService Current(){try{return FogOfWarSystem.Instance?._raycastBatchService;}catch{return null;}}
    public static string Service()
    {
        try
        {
            var s=Current();if(s==null)return"line-of-sight service: none";
            return$"line-of-sight service: {s._requestsCount} questions waiting, {s._scheduledRequestsCount} in work (in flight: {(s._hasScheduledBatch?"yes":"no")}), last answers {(lastBatch<0?"never":(Time.time-lastBatch).ToString("0.0")+" s ago")}, {batches} rounds, {broken} with an error";
        }
        catch(Exception e){return"line-of-sight service not readable: "+e.GetBaseException().Message;}
    }
    // a new battle: is it the service of the battle before? Then it starts empty; units that wait for one of the dropped answers are freed by Release
    public static string NewBattle()
    {
        try
        {
            freed.Clear();var s=Current();if(s==null)return Service();bool same=s.Pointer==lastService;string t=Service();lastService=s.Pointer;
            if(!same)return t+", a new one for this battle";
            s.CompleteScheduledJobs();s._hasScheduledBatch=false;s._scheduledRequestsCount=s._scheduledCastsCount=s._requestsCount=s._castsCount=0;return t+", THE SAME as in the battle before: emptied";
        }
        catch(Exception e){return"line-of-sight service not readable: "+e.GetBaseException().Message;}
    }

    // ---- the game's own errors: the first of each kind, then a count ----
    static readonly Dictionary<string,int> errors=new();static Application.LogCallback callback;static bool inCallback;
    static void GameErrors()
    {
        try
        {
            callback=DelegateSupport.ConvertDelegate<Application.LogCallback>(new Action<string,string,LogType>(OnLog));Application.add_logMessageReceived(callback);
            MelonLogger.Msg("FREEDOM_ARROW_GAME_ERRORS installed: the game's own exceptions come into this log, the first of each kind and then at 10, 100, 1000");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_GAME_ERRORS_FAILED: the game's exceptions stay in Player.log. "+e.Message);}
    }
    static void OnLog(string text,string stack,LogType type)
    {
        if(type!=LogType.Exception||inCallback)return;inCallback=true;
        try
        {
            var lines=(stack??"").Split('\n').Select(x=>x.Trim()).Where(x=>x!="").Take(6).ToArray();string key=text+"|"+string.Join("|",lines.Take(3));
            if(!errors.ContainsKey(key)&&errors.Count>=200)return;int n=errors[key]=errors.GetValueOrDefault(key)+1;
            if(n==1||n is 10 or 100 or 1000 or 10000)MelonLogger.Warning($"FREEDOM_ARROW_GAME_ERROR x{n}: {text} | {string.Join(" < ",lines)}");
        }
        catch{}
        finally{inCallback=false;}
    }
    public static string ErrorCount()=>errors.Count==0?"no game errors so far":$"{errors.Values.Sum()} game errors of {errors.Count} kinds, most often: {errors.MaxBy(x=>x.Value).Key.Split('|')[0]}";

    // ---- is the game's sight code in memory still the code of the file? Differences: our own hooks, or something else that changed it. Read only ----
    [DllImport("ntdll.dll")] static extern IntPtr RtlLookupFunctionEntry(IntPtr pc,out IntPtr image,IntPtr history);
    static HashSet<string> before;static string codeFail;
    static readonly Type[] sightCode={typeof(FogOfWarUnit),typeof(FogOfWarWorker),typeof(FogOfWarFilter),typeof(FogOfWarHelper),typeof(FogOfWarSystem),typeof(SmokeHelper),typeof(RaycastBatchService),
        typeof(Il2CppBrokenArrow.Client.Ecs.Controllers.TeamsRelationship),typeof(Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.BuffComponent)};
    public static string Code()
    {
        if(codeFail!=null)return codeFail;
        try
        {
            var now=new HashSet<string>();int read=0;
            using var file=new BinaryReader(new FileStream(Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory,"GameAssembly.dll"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete));
            var s=file.BaseStream;s.Position=0x3C;int pe=file.ReadInt32();s.Position=pe+6;int sections=file.ReadUInt16();s.Position=pe+20;int optional=file.ReadUInt16();var map=new List<(long va,long size,long raw)>();
            for(int i=0;i<sections;i++){s.Position=pe+24+optional+i*40+8;long size=file.ReadUInt32(),va=file.ReadUInt32(),rawSize=file.ReadUInt32(),raw=file.ReadUInt32();map.Add((va,Math.Min(size,rawSize),raw));}
            foreach(var t in sightCode)foreach(var f in t.GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).Where(f=>f.Name.StartsWith("NativeMethodInfoPtr_",StringComparison.Ordinal)))
            {
                var info=(IntPtr)f.GetValue(null);if(info==IntPtr.Zero)continue;var code=*(IntPtr*)info;if(code==IntPtr.Zero)continue;
                var entry=RtlLookupFunctionEntry(code,out var image,IntPtr.Zero);if(image==IntPtr.Zero||entry==IntPtr.Zero)continue;long rva=(long)code-(long)image,end=((uint*)entry)[1];int len=(int)Math.Min(end-rva,4096);if(len<=0)continue;
                var sec=map.FirstOrDefault(m=>rva>=m.va&&rva+len<=m.va+m.size);if(sec.size==0)continue;s.Position=sec.raw+rva-sec.va;var disk=file.ReadBytes(len);read++;
                for(int i=0;i<disk.Length;i++)if(((byte*)code)[i]!=disk[i]){now.Add($"{t.Name}.{f.Name.Substring(20).Split('_')[0]}+{i:x}");break;}
            }
            string first=before==null?"":now.SetEquals(before)?", as at the first look":$", CHANGED since the first look: {string.Join(", ",now.Except(before).Concat(before.Except(now).Select(x=>"no longer "+x)))}";before??=now;
            return $"sight code: {read} functions read, {now.Count} differ from the file ({string.Join(", ",now.OrderBy(x=>x))}){first}";
        }
        catch(Exception e){return codeFail="sight code not readable: "+e.GetBaseException().Message;}
    }
}
