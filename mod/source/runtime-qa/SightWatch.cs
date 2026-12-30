using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Sight watch: a log line, and a repair that acts only on a side that is blind already (Repair, below; Virgil for Osama, 29 Dec 2026, V367 and V376). Fight 10360512 on 1.0.0: the bots' side
// lost all sight 328 s into the battle and stayed blind through the next two matches of that game session (10360634, 10360736), without an error in the
// log and without a restart. The state sticks across matches, so the line also says how long the session runs and how many matches it has seen.
// When: a side has taken hits or losses for 60 s and has not seen one enemy since the first of them. At most one line a minute for each side, and
// one when it sees again. Works where the Commander runs (Commander.Picture, on the host of a vs AI match). No hook of its own: hits come from the
// shot log, sight from Picture, vision checks from the prefix SpottingCap already has (counted only while a side is under suspicion).
static class SightWatch
{
    const float After=60f,Suspect=30f,Quiet=20f;const int MinHits=5,Units=5;
    sealed class Side{public float First=-1,Last,Seen=-1,Next;public int Hits,Lost,LostBefore=-1,Lines;public bool Blind,Back;public float RepairAt=-1,CheckAt=-1;public string Done="";public bool Native;}
    static readonly Dictionary<string,Side> sides=new();
    static readonly ConcurrentQueue<Entity> hits=new();
    static readonly ConcurrentDictionary<ulong,(int n,float range)> checks=new();
    static volatile bool armed;public static bool Armed=>armed&&!off;static bool off;static float armedAt;static IntPtr world;
    public static void Install()=>MelonLogger.Msg($"FREEDOM_ARROW_SIGHT_WATCH installed: one line a minute when a side takes hits for {After:0} s and sees no enemy; no hook of its own; repair {(On?"on":"off")} (sight_repair)");
    static void Fail(Exception e){off=true;armed=false;checks.Clear();native=null;MelonLogger.Error("FREEDOM_ARROW_SIGHT_WATCH_FAILED: off for this session, nothing else changes. "+e);}
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);
    // Prototype.LogHit: every hit this PC calculates
    public static void Hit(Entity target){if(!off&&hits.Count<4000)hits.Enqueue(target);}
    // SpottingCap.CapBefore: one vision check of an observer against a target
    public static void Check(FogOfWarUnit observer,float range)
    {
        if(!armed||off)return;
        try{checks.AddOrUpdate(Key(observer.UnitEntity),static(_,r)=>(1,r),static(_,o,r)=>(o.n+1,o.range+r),range);}catch(Exception e){Fail(e);}
    }
    // Commander.Picture: this side sees an enemy now
    public static void Saw(string side,float now)
    {
        if(off||side=="")return;var s=Get(side);s.Seen=now;s.First=-1;s.Hits=s.Lost=0;
        if(s.Blind){s.Blind=false;s.Back=true;}
    }
    static Side Get(string side){if(!sides.TryGetValue(side,out var s))sides[side]=s=new();return s;}
    // Commander.Picture, every 2 s, after its own pass. sideOf: the side of a unit ("" = not set up yet)
    public static void Tick(float now,EntitySet units,Func<Entity,string> sideOf)
    {
        if(off)return;
        try
        {
            var w=ShootingSystem._gameContext;if(w==null||w._isDisposed)return;
            if(w.Pointer!=world){world=w.Pointer;sides.Clear();hits.Clear();checks.Clear();armed=false;native=null;SightProbe.Forget();MelonLogger.Msg("FREEDOM_ARROW_SIGHT_WATCH battle starts: "+SightProbe.NewBattle()+" | "+SightProbe.Code());}
            if(On)SightProbe.Release(Workers(sideOf,out _),now);
            void Hurt(string side,int hit,int lost){var s=Get(side);if(s.First<0||now-s.Last>Quiet){s.First=now;s.Hits=s.Lost=0;}s.Last=now;s.Hits+=hit;s.Lost+=lost;}
            while(hits.TryDequeue(out var e)){string side=sideOf(e);if(side!="")Hurt(side,1,0);}
            foreach(var g in FaTally.Players.GroupBy(p=>p.Side.ToString()))
            {
                int lost=g.Sum(p=>p.UnitsLost);var s=Get(g.Key);if(s.LostBefore>=0&&lost>s.LostBefore)Hurt(g.Key,0,lost-s.LostBefore);s.LostBefore=lost;
            }
            bool Under(Side s,float time)=>s.First>=0&&now-s.First>=time&&now-s.Last<=Quiet&&s.Hits+s.Lost>=MinHits;
            bool arm=sides.Values.Any(s=>Under(s,Suspect));if(arm&&!armed){checks.Clear();SightProbe.Forget();armedAt=now;}armed=arm;
            foreach(var (side,s) in sides)
            {
                Repair(side,s,now,units,sideOf);
                if(now<s.Next)continue;
                if(Under(s,After)){s.Next=now+60f;s.Blind=true;s.Back=false;s.Lines++;Line(side,s,now,units,sideOf);}
                else if(s.Back){s.Next=now+60f;s.Back=false;MelonLogger.Msg($"FREEDOM_ARROW_SIGHT_WATCH {side} sees enemies again after {s.Lines} line(s)");s.Lines=0;}
            }
        }
        catch(Exception e){Fail(e);}
    }
    static void Line(string side,Side s,float now,EntitySet set,Func<Entity,string> sideOf)
    {
        var own=new List<(Entity e,Vector3 at)>();var foes=new List<Vector3>();var list=set._entities;int n=Math.Min(set.Count,list?.Length??0);
        for(int i=0;i<n;i++)
        {
            var e=list[i];if(!e.IsAlive||!e.Has<FogOfWarComponent>())continue;string x=sideOf(e);if(x=="")continue;
            var at=NativeEcs.Property<TransformComponent,Vector3>(e,"Position");if(x==side)own.Add((e,at));else foes.Add(at);
        }
        float Near(Vector3 a){float d=float.MaxValue;foreach(var f in foes)d=Math.Min(d,(f-a).sqrMagnitude);return foes.Count==0?-1:MathF.Sqrt(d);}
        var mine=own.Select(x=>Key(x.e)).ToHashSet();int c=0,co=0;float r=0;foreach(var (k,v) in checks)if(mine.Contains(k)){c+=v.n;r+=v.range;}else co+=v.n;float span=Math.Max(1f,now-armedAt);checks.Clear();armedAt=now;
        static string N(Func<int> count){try{return count().ToString();}catch{return"?";}}
        float F(Entity e,string f)=>NativeEcs.Field<FogOfWarComponent,float>(e,f);
        var five=own.Select(x=>(x.e,d:Near(x.at))).OrderBy(x=>x.d).Take(Units).Select(x=>
        {
            var u=NativeEcs.Read<UnitComponent>(x.e)?.UnitData;var fog=NativeEcs.Read<FogOfWarComponent>(x.e);
            return $"{u?.Name?.Trim()} (sight {F(x.e,"DistanceGround"):0.#}/{F(x.e,"DistanceLowAlt"):0.#}/{F(x.e,"DistanceHighAlt"):0.#}, stealth {F(x.e,"AntiVisible"):0.##}, flash {F(x.e,"WeaponFlash"):0.##}, spotted {F(x.e,"SpottedPenalty"):0.##}, "
                +$"nearest enemy {x.d:0}, {SightProbe.Asked(x.e)}, {SightProbe.Answers(fog.PotentialSee)}, can shoot {N(()=>fog.Shootable.Count)}, seen by {N(()=>fog.VisibleTo.Count)})";
        }).ToList();
        string seen=s.Seen<0?"never in this match":$"{now-s.Seen:0} s ago";float up=Time.realtimeSinceStartup;
        MelonLogger.Warning($"FREEDOM_ARROW_SIGHT_WATCH {side} takes hits and sees nobody, line {s.Lines}: {s.Hits} hits and {s.Lost} units lost in {now-s.First:0} s, last enemy seen {seen} | game session {(int)up/3600}:{(int)up/60%60:00} h, match {Conquest.Prototype.MatchesSeen} of it, game time {Time.time:0} s | "
            +$"{own.Count} units against {foes.Count}; vision checks in {span:0} s: {c} of this side (mean range {(c>0?r/c:0):0}), {co} of the others | {Engine(sideOf)} | {States(side,own.Select(x=>x.e))} | hooks: {Hooks()} | {SightProbe.Service()} | {SightProbe.ErrorCount()} | {SightProbe.Code()} | {string.Join("; ",five)}");SightProbe.Forget();
    }
    // what else could silence a whole side: units told to hold fire, whose units they are, how the teams stand to each other, the game's own debug views
    static string States(string side,IEnumerable<Entity> own)
    {
        string t="";int hold=0,bots=0,n=0;
        try{foreach(var e in own){n++;if(e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.HoldFireComponent>())hold++;if(NativeEcs.Read<UnitComponent>(e)?.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>()?.IsBot==true)bots++;}t=$"{hold} of {n} hold fire, {bots} are a bot's";}catch(Exception e){t+="units not readable: "+e.GetBaseException().Message;}
        try{var a=Enum.Parse<Il2CppNetworkCommon.Enums.TeamSide>(side);var b=a==Il2CppNetworkCommon.Enums.TeamSide.Alpha?Il2CppNetworkCommon.Enums.TeamSide.Bravo:Il2CppNetworkCommon.Enums.TeamSide.Alpha;t+=$", {a} to {b}: {Il2CppBrokenArrow.Client.Ecs.Controllers.TeamsRelationship.GetRelation(a,b)}, back: {Il2CppBrokenArrow.Client.Ecs.Controllers.TeamsRelationship.GetRelation(b,a)}";}catch(Exception e){t+=", relation not readable: "+e.GetBaseException().Message;}
        try{t+=$", debug views fog {DebugFogOfWarSystem.DebugMode} battle {BattleSystemDebugSystem.DebugMode}";}catch(Exception e){t+=", debug views not readable: "+e.GetBaseException().Message;}
        return t;
    }
    static string Hooks()=>$"spotting cap {(SpottingCap.Off?"OFF":"on")}, helicopter sight {(HeliRange.Off?"OFF":"on")}, quiet spotted {(QuietSpotted.Off?"OFF":"on")}, nlos {(!NlosTrait.FireInstalled?"not installed":NlosTrait.FireBroken?"OFF":"on")}, "
        +$"overkill {(OverkillHooks.Modules.Length==0?"OFF":OverkillHooks.Modules)}, pilot targets {(Conquest.Prototype.PilotTargetsOff?"OFF":"on")}";
    // The game's own fog of war: is it the one of this battle, and what do its workers (one for each team) hold
    static string Engine(Func<Entity,string> sideOf)
    {
        try
        {
            var f=FogOfWarSystem.Instance;if(f==null)return"fog system: none";var gw=f._gameContext;string t=$"fog system of {(gw!=null&&gw.Pointer==world?"this battle":"ANOTHER battle")}, enabled {f.IsEnabled}";
            var all=Workers(sideOf,out string why);if(all.Count==0)return t+", "+why;
            foreach(var (w,team) in all)
            {
                int alive=0,neutral=0,late=0,waits=0;float period=-1,last=-1;
                if(w._teamUnits!=null)foreach(var u in w._teamUnits){if(u==null)continue;if(u.IsAlive)alive++;if(u.IsNeutral)neutral++;if(u._awaitingRaycastResult)waits++;last=Math.Max(last,u._lastScan);period=Math.Max(period,u._scanPeriod);if(Time.time-u._lastScan>u._scanPeriod+5f)late++;}
                // FogOfWarUnit.Update, called by the worker each frame, sets _lastScan when it starts a scan, and starts none while it waits for a raycast. So: the newest scan = when the worker last ran
                t+=$", worker of {(team==""?"?":team)} {(last<0?"NEVER RAN":Time.time-last<=5f?"runs":"STOPPED")}, last scan {(last<0?"-":(Time.time-last).ToString("0.0"))} s ago: {w._teamUnits?.Count??-1} units ({alive} alive, {neutral} neutral, {late} not scanned for 5 s, {waits} waiting for a raycast, period up to {period:0.##}) against {w._enemyUnits?.Count??-1}";
            }
            return t;
        }
        catch(Exception e){return"fog system not readable: "+e.GetBaseException().Message;}
    }
    // FogOfWarSystem._teamsFogWorkers, (TeamData, IFogOfWarWorker)[]: 16 bytes each, from 0x20. The game makes them anew for every battle and calls them one after the other on the main thread (build 27569374)
    internal static unsafe List<(FogOfWarWorker w,string side)> Workers(Func<Entity,string> sideOf,out string why)
    {
        var all=new List<(FogOfWarWorker,string)>();why="no workers";var f=FogOfWarSystem.Instance;if(f==null)return all;
        var field=IL2CPP.il2cpp_class_get_field_from_name(IL2CPP.il2cpp_object_get_class(f.Pointer),"_teamsFogWorkers");if(field==IntPtr.Zero){why="workers not readable";return all;}
        var array=*(IntPtr*)(f.Pointer+(int)IL2CPP.il2cpp_field_get_offset(field));if(array==IntPtr.Zero)return all;long n=*(long*)(array+0x18);if(n is <0 or >16){why=$"{n} workers";return all;}
        for(int i=0;i<n;i++)
        {
            var p=*(IntPtr*)(array+0x20+i*16+8);if(p==IntPtr.Zero||IL2CPP.il2cpp_object_get_class(p)!=Il2CppClassPointerStore<FogOfWarWorker>.NativeClassPtr){why="workers of another kind";continue;}
            var w=new FogOfWarWorker(p);string side="";if(w._teamUnits!=null)foreach(var u in w._teamUnits){if(u==null)continue;side=sideOf(u.UnitEntity);if(side!="")break;}
            all.Add((w,side));
        }
        return all;
    }

    // Repair (Virgil for Osama, 29 Dec 2026, V376: "wait how can there be blind matches wtf happened?"). Only for a side the watch line has called blind, every 2 s until it sees again; server number sight_repair, 1 = on (the server can switch it off for matches with the general).
    // 1. A unit waits over 5 s for the game's line-of-sight answer: released, so that it scans again (the game does the same when the answer comes). SightProbe.Release does this all the time, for every side.
    // 2. No unit of the side was scanned for 10 s and none waits: the game's call does not reach the side's worker. We make that call for it; an error in there comes into the log, which the game's own loop may have swallowed.
    // 3. The worker knows no enemy unit at all although there are some: they are handed to it, as the game does when a unit appears.
    // 4. After 30 s still blind with an enemy well inside its optics: our own two range hooks (spotting cap, helicopter sight) let go of this side until the battle ends.
    // 5. Units of bots that hold fire although the server never told them to: free again (Commander.FreeSide).
    // Log: what was done, then 30 s later whether the side sees an enemy.
    static HashSet<ulong> native;static bool On=>Tune.SightRepair.Value>0f;
    // SpottingCap and HeliRange: leave this observer to the game
    public static bool Native(FogOfWarUnit observer){var n=native;if(n==null)return false;try{return n.Contains(Key(observer.UnitEntity));}catch{return false;}}
    static void Repair(string side,Side s,float now,EntitySet set,Func<Entity,string> sideOf)
    {
        if(s.CheckAt>=0&&(now>=s.CheckAt||!s.Blind))
        {
            bool sees=s.Seen>=s.CheckAt-30f;MelonLogger.Msg($"FREEDOM_ARROW_SIGHT_REPAIR {side}: {(sees?$"SEES an enemy again, {s.Seen-(s.CheckAt-30f):0} s after":"still sees nobody 30 s after")}: {s.Done}");s.CheckAt=-1;s.Done="";
        }
        if(s.Native){var keep=new HashSet<ulong>();var l=set._entities;int c=Math.Min(set.Count,l?.Length??0);for(int i=0;i<c;i++){var e=l[i];if(e.IsAlive&&sideOf(e)==side)keep.Add(Key(e));}native=keep;}
        if(!s.Blind){s.RepairAt=-1;return;}
        if(!On)return;if(s.RepairAt<0)s.RepairAt=now;
        var all=Workers(sideOf,out _);var mine=all.Where(x=>x.side==side).Select(x=>x.w).FirstOrDefault();string did="";
        if(mine?._teamUnits!=null)
        {
            int freed=0,waits=0;float last=-1;foreach(var u in mine._teamUnits){if(u==null)continue;last=Math.Max(last,u._lastScan);if(!u._awaitingRaycastResult)continue;waits++;if(Time.time-u._lastScan>5f){u._awaitingRaycastResult=false;freed++;}}
            if(freed>0)did+=$"released {freed} of {mine._teamUnits.Count} units from a line-of-sight answer that never came; ";
            if(waits==0&&Time.time-last>10f){var t=typeof(FogOfWarWorker);const System.Reflection.BindingFlags all_=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;const string I="BrokenArrow_Client_Ecs_FogOfWar_IFogOfWarWorker_";
                try{t.GetMethod(I+"PreUpdate",all_).Invoke(mine,null);t.GetMethod(I+"Update",all_).Invoke(mine,null);did+=$"ran its worker, last scan {Time.time-last:0} s ago; ";}catch(Exception e){did+="its worker throws: "+e.GetBaseException()+"; ";}}
            var foes=all.Where(x=>x.side!=side&&x.side!=""&&x.w._teamUnits!=null).ToList();
            if((mine._enemyUnits?.Count??-1)==0&&foes.Sum(x=>x.w._teamUnits.Count)>0){int given=0;foreach(var (w,_) in foes)foreach(var u in w._teamUnits)if(u!=null&&u.IsAlive&&!u.IsNeutral&&mine._enemyUnits.Add(u))given++;did+=$"gave its worker {given} enemy units, it had none; ";}
        }
        if(!s.Native&&now-s.RepairAt>=30f&&InView(side,set,sideOf)>=3){s.Native=true;SpottingCap.Forget();did+="our spotting cap and helicopter sight let go of this side; ";}
        if(now-s.RepairAt<3f){int free=Commander.FreeSide(side,set);if(free>0)did+=$"{free} units held fire, free again; ";}
        if(did=="")return;bool first=s.Done=="";if(first){s.Done=did;s.CheckAt=now+30f;MelonLogger.Warning($"FREEDOM_ARROW_SIGHT_REPAIR {side}: {did}match {Conquest.Prototype.MatchesSeen}, game time {Time.time:0} s");}
    }
    // units of the side with an enemy within a third of their ground optics: they should see it
    static int InView(string side,EntitySet set,Func<Entity,string> sideOf)
    {
        var own=new List<(Vector3 at,float r)>();var foes=new List<Vector3>();var l=set._entities;int c=Math.Min(set.Count,l?.Length??0);
        for(int i=0;i<c;i++){var e=l[i];if(!e.IsAlive||!e.Has<FogOfWarComponent>())continue;string x=sideOf(e);if(x=="")continue;var at=NativeEcs.Property<TransformComponent,Vector3>(e,"Position");if(x==side)own.Add((at,NativeEcs.Field<FogOfWarComponent,float>(e,"DistanceGround")/3f));else foes.Add(at);}
        return own.Count(o=>foes.Any(f=>(f-o.at).sqrMagnitude<o.r*o.r));
    }
}
