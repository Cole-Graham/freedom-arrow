using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Components;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Missile performance log (Osama 27 Nov 2026 16:3x PST, bugs thread: "make sure we log missile performance", after the helicopter ATGMs went
// to 160 deg/s). Logging only; it changes nothing in the game. MissileHitChance hands over every guided missile at its first hit-chance roll
// (missile, its target, ammo id). Every 0.2 s this follows the missile and the target by position; when the missile is gone it waits 1.5 s
// for the target's health to settle and writes one FREEDOM_ARROW_MISSILE_RESULT line: flight time, closest approach and last distance to
// the target, the target's average speed during the flight, its health before and after, and "hit" when the target lost health within 20
// world units of the missile's end. Every 60 s one FREEDOM_ARROW_MISSILE_PERF line per ammo gives launches, hits, and hits on moving targets
// (above 3 units/s) and on still ones. Health is read the same way as MatchLog (HealthComponent._health); positions from ViewComponent.
// No game method is patched here: no SetMissileDead hook (that crashed the game in dev.94).
// APS (Lateralus 10 Dec 2026, thread Lateralus: "can we improve the logging to factor in APS"): each sample also reads the target's
// CounterMeasuresComponent.APSCount (as Dazzler.cs). A missile that is not a hit counts as "aps" when the target's APS charges dropped
// between the last sample that saw the missile and the first sample after it was gone (one 0.2 s window). It is left out of the miss
// distance average.
// End reason (Lateralus 10 Dec 2026 14:3x "Fix both of these issues": shot-down missiles counted as misses, fast missiles under-counted as hits):
// - Prefix on NetworkMissileComponent.SelfDestroy(HitType, int targetNetId) (RVA 0x700D90; HudQuick's EndStats already patches it in live).
//   Online, the owner's PC calls it once when a missile ends on something, with what it struck and that object's net id. Runs for every
//   ending missile of every unit; for untracked missiles the prefix only does one dictionary lookup. Logs install, its first 3 uses, its first
//   error, then turns itself off (the 0.2 s rules below still work).
// - Results (APS first: a missile whose target lost an APS charge as it ended is "aps", even if the game reports a unit strike): "hit" (struck its own target by net id: unit, infantry or proximity fuse; an interceptor whose MissileInterceptionHit names its
//   target missile), "aps" (as above), "shot down" (MissileInterceptionHit on something that is not its target: guns, lasers, SAMs),
//   "other unit" (struck a different unit), "ground" (ground, water or building), "miss" (ended with no strike: lost target, out of energy).
// - No end report (offline, or the hook is off): hit = the target lost health and the last sample was within 20 units plus the distance the
//   missile closed in its last 0.2 s step plus its proximity fuse, so a missile that hits between two samples counts.
static class MissilePerf
{
    const float Every=0.2f,Settle=1.5f,HitRange=20f,Moving=3f,Report=60f;
    const int MaxLines=3000,MaxTracked=512;
    sealed class Track
    {
        public Entity Missile,Target;public int Ammo;public float Launch,HpBefore,Closest=float.MaxValue,Last=-1,Ended=-1,Travel;
        public Vector3 TargetStart,TargetLast;public bool HaveTarget,Aps;public int ApsSeen=-1,TargetNet=-1,EndType=-1,EndNet;public float Fuse,Step;
    }
    sealed class Sum{public int Launches,Ended,Hits,Aps,ShotDown,OtherUnit,Ground,MovingShots,MovingHits,StillShots,StillHits;public float MissSum;public int Misses;}
    static readonly List<Track> tracked=new();
    static readonly Dictionary<int,Sum> sums=new();
    static readonly Dictionary<ulong,Track> byMissile=new();
    static bool endBroken;static int endLogged;
    static ulong Key(Entity e)=>System.Runtime.CompilerServices.Unsafe.As<Entity,ulong>(ref e);
    internal static int NetId(Entity e)
    {
        try
        {
            if(!e.IsAlive)return -1;
            if(e.Has<NetworkUnitComponent>())return NativeEcs.Read<NetworkUnitComponent>(e)?.NetEntity?.NetID??-1;
            if(e.Has<NetworkMissileComponent>())return NativeEcs.Read<NetworkMissileComponent>(e)?.NetEntity?.NetID??-1;
        }
        catch{}
        return -1;
    }

    public static void Install(HarmonyLib.Harmony harmony)
    {
        var m=AccessTools.Method(typeof(NetworkMissileComponent),"SelfDestroy",new[]{typeof(HitType),typeof(int)})??throw new MissingMethodException("NetworkMissileComponent.SelfDestroy(HitType, int)");
        harmony.Patch(m,prefix:new HarmonyMethod(typeof(MissilePerf),nameof(EndBefore)));
        MelonLogger.Msg("FREEDOM_ARROW_MISSILE_END installed: NetworkMissileComponent.SelfDestroy prefix (every ending missile, all units; logging only: hit, shot down, other unit, ground)");
    }
    static void EndBefore(NetworkMissileComponent __instance,HitType __0,int __1)
    {
        if(endBroken)return;
        try
        {
            if(__instance!=null)SeadLog.Ended(__instance.Root,(int)__0,__1);if(byMissile.Count==0)return;
            if(__instance==null||!byMissile.TryGetValue(Key(__instance.Root),out var k)||k.EndType>=0)return;
            k.EndType=(int)__0;k.EndNet=__1;
            if(++endLogged<=3)MelonLogger.Msg($"FREEDOM_ARROW_MISSILE_END ammo {k.Ammo}: {__0} on net id {__1}, target net id {k.TargetNet}");
        }
        catch(Exception x){endBroken=true;MelonLogger.Warning("FREEDOM_ARROW_MISSILE_END off for this session (0.2 s rules only): "+x.Message);}
    }
    static float next,nextReport;
    static int lines;
    static bool broken;

    internal static float Health(Entity e)=>e.IsAlive&&e.Has<HealthComponent>()?NativeEcs.Field<HealthComponent,float>(e,"_health"):-1f;
    static int ApsCount(Entity e)=>e.IsAlive&&e.Has<CounterMeasuresComponent>()?NativeEcs.EncodedInt<CounterMeasuresComponent>(e,"APSCount"):-1;
    internal static bool Pos(Entity e,out Vector3 p)
    {
        p=default;
        if(!e.IsAlive||!e.Has<ViewComponent>())return false;
        var t=NativeEcs.Read<ViewComponent>(e).transform;if(t==null)return false;
        p=t.position;return true;
    }

    // Called by MissileHitChance at a missile's first roll.
    public static void Launch(Entity missile,Entity target,int ammo,float fuse=0)
    {
        if(broken||tracked.Count>=MaxTracked)return;
        try
        {
            var k=new Track{Missile=missile,Target=target,Ammo=ammo,Launch=Time.time,HpBefore=Health(target),ApsSeen=ApsCount(target),TargetNet=NetId(target),Fuse=fuse};
            if(Pos(target,out var tp)){k.TargetStart=tp;k.TargetLast=tp;k.HaveTarget=true;}
            tracked.Add(k);byMissile[Key(missile)]=k;
            Get(ammo).Launches++;
        }
        catch(Exception x){Fail(x);}
    }
    static Sum Get(int ammo){if(!sums.TryGetValue(ammo,out var s))sums[ammo]=s=new Sum();return s;}

    public static void Tick()
    {
        if(broken||!Runtime.IsApplied)return;
        float now=Time.time;
        if(now<next&&now>=next-10f)return;
        next=now+Every;
        try
        {
            for(int i=tracked.Count-1;i>=0;i--)
            {
                var k=tracked[i];
                if(k.Ended<0)
                {
                    if(Pos(k.Missile,out var mp))
                    {
                        if(Pos(k.Target,out var tp)){k.Travel+=Vector3.Distance(new Vector3(tp.x,0,tp.z),new Vector3(k.TargetLast.x,0,k.TargetLast.z));k.TargetLast=tp;k.HaveTarget=true;}
                        if(k.HaveTarget){float d=Vector3.Distance(mp,k.TargetLast);if(k.Last>=0)k.Step=k.Last-d;k.Last=d;if(d<k.Closest)k.Closest=d;}
                        k.ApsSeen=ApsCount(k.Target);
                        if(now-k.Launch>60f){k.Ended=now;}
                        continue;
                    }
                    k.Ended=now;
                    int aps=ApsCount(k.Target);
                    k.Aps=k.ApsSeen>0&&aps>=0&&aps<k.ApsSeen;
                    continue;
                }
                if(now-k.Ended<Settle)continue;
                Finish(k,now);
                tracked.RemoveAt(i);byMissile.Remove(Key(k.Missile));
            }
            if(nextReport<=0||now<nextReport-Report-10f)nextReport=now+Report;
            if(now>=nextReport){nextReport=now+Report;Summary();}
        }
        catch(Exception x){Fail(x);}
    }

    static void Finish(Track k,float now)
    {
        float flight=k.Ended-k.Launch;
        float after=Health(k.Target);
        bool lost=k.HpBefore>0&&(after<0||after<k.HpBefore-0.01f);
        bool near=k.Last>=0&&k.Last<=HitRange+Math.Max(0f,k.Step)+k.Fuse;
        var type=(HitType)Math.Max(0,k.EndType);
        bool reported=k.EndType>=0,ownTarget=reported&&k.TargetNet>0&&k.EndNet==k.TargetNet;
        bool struck=type==HitType.UnitHit||type==HitType.InfantryHit||type==HitType.RadioFuseHit;
        bool aps=k.Aps;
        bool hit=!aps&&(reported?(ownTarget&&(struck||type==HitType.MissileInterceptionHit))||(struck&&k.TargetNet<=0&&lost&&near):lost&&near);
        float speed=flight>0.1f?k.Travel/flight:0;
        bool moving=speed>Moving;
        var s=Get(k.Ammo);
        s.Ended++;
        if(moving)s.MovingShots++;else s.StillShots++;
        string result=hit?"hit":aps?"aps":!reported?"miss":type==HitType.MissileInterceptionHit?"shot down":struck?"other unit":type==HitType.GroundHit||type==HitType.WaterHit||type==HitType.BuildingHit?"ground":"miss";
        if(hit){s.Hits++;if(moving)s.MovingHits++;else s.StillHits++;}
        else if(aps)s.Aps++;
        else if(result=="shot down")s.ShotDown++;
        else if(result=="other unit")s.OtherUnit++;
        else{if(result=="ground")s.Ground++;if(k.Last>=0){s.MissSum+=k.Last;s.Misses++;}}
        if(Runtime.DevBuild&&++lines<=MaxLines)
            MelonLogger.Msg($"FREEDOM_ARROW_MISSILE_RESULT ammo {k.Ammo} {result}{(reported?$" ({type} net {k.EndNet}, target net {k.TargetNet})":"")} flight {flight:0.0}s end {(k.Last<0?"n/a":k.Last.ToString("0.#"))} closest {(k.Closest==float.MaxValue?"n/a":k.Closest.ToString("0.#"))} "
                +$"target {k.Target.GetHashCode()} speed {speed:0.0}/s {(moving?"moving":"still")} hp {k.HpBefore:0.#}->{(after<0?"dead":after.ToString("0.#"))} missile {k.Missile.GetHashCode()}");
    }

    static void Summary()
    {
        foreach(var (ammo,s) in sums)
        {
            if(s.Launches==0)continue;
            MelonLogger.Msg($"FREEDOM_ARROW_MISSILE_PERF ammo {ammo}: launches {s.Launches}, ended {s.Ended}, hits {s.Hits} ({(s.Ended>0?100f*s.Hits/s.Ended:0):0}%), APS {s.Aps}, shot down {s.ShotDown}, other unit {s.OtherUnit}, ground {s.Ground}; "
                +$"moving targets {s.MovingHits}/{s.MovingShots}, still {s.StillHits}/{s.StillShots}; average miss distance {(s.Misses>0?s.MissSum/s.Misses:0):0.#}");
        }
    }

    static void Fail(Exception x)
    {
        broken=true;tracked.Clear();byMissile.Clear();
        MelonLogger.Warning("FREEDOM_ARROW_MISSILE_PERF off for this session: "+x.Message);
    }
}
