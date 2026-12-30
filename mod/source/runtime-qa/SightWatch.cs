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
// Sight watch: a log line, nothing else; it changes nothing in play (Virgil for Osama, 29 Dec 2026, V367). Fight 10360512 on 1.0.0: the bots' side
// lost all sight 328 s into the battle and stayed blind through the next two matches of that game session (10360634, 10360736), without an error in the
// log and without a restart. The state sticks across matches, so the line also says how long the session runs and how many matches it has seen.
// When: a side has taken hits or losses for 60 s and has not seen one enemy since the first of them. At most one line a minute for each side, and
// one when it sees again. Works where the Commander runs (Commander.Picture, on the host of a vs AI match). No hook of its own: hits come from the
// shot log, sight from Picture, vision checks from the prefix SpottingCap already has (counted only while a side is under suspicion).
static class SightWatch
{
    const float After=60f,Suspect=30f,Quiet=20f;const int MinHits=5,Units=5;
    sealed class Side{public float First=-1,Last,Seen=-1,Next;public int Hits,Lost,LostBefore=-1,Lines;public bool Blind,Back;}
    static readonly Dictionary<string,Side> sides=new();
    static readonly ConcurrentQueue<Entity> hits=new();
    static readonly ConcurrentDictionary<ulong,(int n,float range)> checks=new();
    static volatile bool armed;static bool off;static float armedAt;static IntPtr world;
    public static void Install()=>MelonLogger.Msg($"FREEDOM_ARROW_SIGHT_WATCH installed: one line a minute when a side takes hits for {After:0} s and sees no enemy; log only, no hook of its own");
    static void Fail(Exception e){off=true;armed=false;checks.Clear();MelonLogger.Error("FREEDOM_ARROW_SIGHT_WATCH_FAILED: off for this session, nothing else changes. "+e);}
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
            if(w.Pointer!=world){world=w.Pointer;sides.Clear();hits.Clear();checks.Clear();armed=false;}
            void Hurt(string side,int hit,int lost){var s=Get(side);if(s.First<0||now-s.Last>Quiet){s.First=now;s.Hits=s.Lost=0;}s.Last=now;s.Hits+=hit;s.Lost+=lost;}
            while(hits.TryDequeue(out var e)){string side=sideOf(e);if(side!="")Hurt(side,1,0);}
            foreach(var g in FaTally.Players.GroupBy(p=>p.Side.ToString()))
            {
                int lost=g.Sum(p=>p.UnitsLost);var s=Get(g.Key);if(s.LostBefore>=0&&lost>s.LostBefore)Hurt(g.Key,0,lost-s.LostBefore);s.LostBefore=lost;
            }
            bool Under(Side s,float time)=>s.First>=0&&now-s.First>=time&&now-s.Last<=Quiet&&s.Hits+s.Lost>=MinHits;
            bool arm=sides.Values.Any(s=>Under(s,Suspect));if(arm&&!armed){checks.Clear();armedAt=now;}armed=arm;
            foreach(var (side,s) in sides)
            {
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
                +$"nearest enemy {x.d:0}, in question {N(()=>fog.PotentialSee.Count)}, can shoot {N(()=>fog.Shootable.Count)}, seen by {N(()=>fog.VisibleTo.Count)})";
        }).ToList();
        string seen=s.Seen<0?"never in this match":$"{now-s.Seen:0} s ago";float up=Time.realtimeSinceStartup;
        MelonLogger.Warning($"FREEDOM_ARROW_SIGHT_WATCH {side} takes hits and sees nobody, line {s.Lines}: {s.Hits} hits and {s.Lost} units lost in {now-s.First:0} s, last enemy seen {seen} | game session {(int)up/3600}:{(int)up/60%60:00} h, match {Conquest.Prototype.MatchesSeen} of it, game time {Time.time:0} s | "
            +$"{own.Count} units against {foes.Count}; vision checks in {span:0} s: {c} of this side (mean range {(c>0?r/c:0):0}), {co} of the others | {Engine(sideOf)} | hooks: {Hooks()} | {string.Join("; ",five)}");
    }
    static string Hooks()=>$"spotting cap {(SpottingCap.Off?"OFF":"on")}, helicopter sight {(HeliRange.Off?"OFF":"on")}, quiet spotted {(QuietSpotted.Off?"OFF":"on")}, nlos {(!NlosTrait.FireInstalled?"not installed":NlosTrait.FireBroken?"OFF":"on")}, "
        +$"overkill {(OverkillHooks.Modules.Length==0?"OFF":OverkillHooks.Modules)}, pilot targets {(Conquest.Prototype.PilotTargetsOff?"OFF":"on")}";
    // The game's own fog of war: is it the one of this battle, and what do its workers (one for each team) hold
    static unsafe string Engine(Func<Entity,string> sideOf)
    {
        try
        {
            var f=FogOfWarSystem.Instance;if(f==null)return"fog system: none";var gw=f._gameContext;string t=$"fog system of {(gw!=null&&gw.Pointer==world?"this battle":"ANOTHER battle")}, enabled {f.IsEnabled}";
            var field=IL2CPP.il2cpp_class_get_field_from_name(IL2CPP.il2cpp_object_get_class(f.Pointer),"_teamsFogWorkers");if(field==IntPtr.Zero)return t+", workers not readable";
            var array=*(IntPtr*)(f.Pointer+(int)IL2CPP.il2cpp_field_get_offset(field));if(array==IntPtr.Zero)return t+", no workers";
            long n=*(long*)(array+0x18);if(n is <0 or >16)return t+$", {n} workers";   // (TeamData, IFogOfWarWorker)[]: 16 bytes each, from 0x20
            for(int i=0;i<n;i++)
            {
                var p=*(IntPtr*)(array+0x20+i*16+8);if(p==IntPtr.Zero){t+=$", worker {i} none";continue;}
                if(IL2CPP.il2cpp_object_get_class(p)!=Il2CppClassPointerStore<FogOfWarWorker>.NativeClassPtr){t+=$", worker {i} of another kind";continue;}
                var w=new FogOfWarWorker(p);int alive=0,neutral=0,late=0,waits=0;float period=-1,last=-1;string team="";
                if(w._teamUnits!=null)foreach(var u in w._teamUnits){if(u==null)continue;if(u.IsAlive)alive++;if(u.IsNeutral)neutral++;if(u._awaitingRaycastResult)waits++;last=Math.Max(last,u._lastScan);if(team=="")team=sideOf(u.UnitEntity);period=Math.Max(period,u._scanPeriod);if(Time.time-u._lastScan>u._scanPeriod+5f)late++;}
                // FogOfWarUnit.Update, called by the worker each frame, sets _lastScan when it starts a scan, and starts none while it waits for a raycast. So: the newest scan = when the worker last ran
                t+=$", worker of {(team==""?"?":team)} {(last<0?"NEVER RAN":Time.time-last<=5f?"runs":"STOPPED")}, last scan {(last<0?"-":(Time.time-last).ToString("0.0"))} s ago: {w._teamUnits?.Count??-1} units ({alive} alive, {neutral} neutral, {late} not scanned for 5 s, {waits} waiting for a raycast, period up to {period:0.##}) against {w._enemyUnits?.Count??-1}";
            }
            return t;
        }
        catch(Exception e){return"fog system not readable: "+e.GetBaseException().Message;}
    }
}
