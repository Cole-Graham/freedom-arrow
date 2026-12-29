using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Ballistics.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles.Systems;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components.Movement;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow;

// Lateralus, 15 Dec. Scope the native game preset to this update. Never edit the
// database, persist a change on retarget, or undo a mode change made by the game.
internal static class LrSamPreset
{
    const string Log="FREEDOM_ARROW_LR_SAM MissileGuidanceSystem.InternalUpdate";
    const int Normal=110, FullLead=120;
    const int SharedRow=464, LrLoadout=772;

    // FA card label LR (abilities 59 and 123). These rows are exclusive to LR
    // in the dev.3 database except 464, also used by the non-LR SLAMRAAM.
    internal static bool Candidate(int id) => id is
        138 or 154 or 211 or 216 or 217 or 220 or 225 or 226 or 263 or SharedRow or
        497 or 547 or 548 or 603 or 618 or 2010573 or 2010587 or 2010601 or
        2010615 or 2014535 or 2014550 or 2014556 or 2019953 or 2900010 or 3000001 or
        3300004 or 3300005;   // CAMM and CAMM-ER of the Sky Sabre and the Grifo: the NASAMS rounds 464 (its LR loadout) and 603 under their own names (osama_decided_1228.py)

    static bool SharedLoadout(Entity shot)
    {
        // Match the source loadout, including the two TEST copies. Leave an
        // unresolvable source alone. Use the same ECS fields as NlosTrait.
        var source=NlosTrait.ShooterWeapon(shot);   // BA 1.5.0 has no MissileGuidanceInfoComponent.ShooterWeapon (18 Dec 2026)
        return source.IsAlive && source.Has<WeaponComponent>() &&
            NativeEcs.Read<WeaponComponent>(source)?.WeaponInfo?.Id==LrLoadout;
    }

    static int disabled, applied, controls, restored;

    // Faster lead ramp against hypersonics (Lateralus 20 Dec 2026 19:3x, thread Lateralus2: "can we increase the rate at which lead ramps up
    // (but only against hypersonics)"). 0.9.15-dev.23 shot log: a 9M96M flew the full-lead angle against MAKO only from 1.0 s of a 2.4 s
    // flight. Before that the game's speed ramp held it back: no lead below 40 % of the missile's MaxSpeed, full lead from 90 %
    // (MissileGuidanceSystem._START_LEAD_MISSILE_SPEED_PROPORTION / _FULL_LEAD_MISSILE_SPEED_PROPORTION, one pair for every missile).
    // For the update of an LR missile on full lead whose target is a hypersonic round, the pair is 0.40 / 0.60 (0.15 / 0.45 in
    // 0.9.15-dev.24; Lateralus 20 Dec 20:3x: "The new lead ramping starts too early, causing missiles to take windy paths. I want to try
    // 40% and 60%": lead starts where the game starts it and is full sooner); the finalizer puts the
    // game's values back, so regular ballistic targets, aircraft and every other missile keep the game's ramp. Guidance updates run one
    // after the other on the main thread (the shot log reads Time.time there), so no other missile sees the changed pair.
    const float FastStart=0.40f, FastFull=0.60f;
    static float gameStart=0.4f, gameFull=0.9f; static int rampLogs;
    // The air-launched group is the whole type 200 list; DF-17/ZF and Dark Eagle are the two hypersonic rounds on the ballistic list.
    internal static bool Hypersonic(int id,int type) => type==200 ? Eligible(id,200) : type==300 && id is 2010351 or 2020150;

    // Shot log (Lateralus 20 Dec 2026, thread Lateralus2: "go on the log"). Dev builds only, logging only, no new hook: it runs inside the
    // prefix below. The first-5 lines above cover a whole session, so a later test showed nothing for its own shots.
    // For each LR-card missile whose target is a missile: one line when it is first seen (full lead on, or why not), then at most 8 lines,
    // one each 0.5 s, with the inputs of the game's lead code (MissileGuidanceSystem.InternalUpdate, read in builds 27085931 and 27471703):
    // - speed ramp: 0 below 40 % of MaxSpeed, 1 from 90 % (game settings START_/FULL_LEAD_MISSILE_SPEED_PROPORTION; 1 with no motor);
    // - factor: 1.0 with full lead (type 120), 0.64 without (type 110), times the ramp;
    // - the target's speed across the line of sight, the part of it the missile is asked to match (x factor), and the most it can match
    //   (its current speed x MaxLeadSin, the seeker limit); "CAPPED" when the first is above the second;
    // - the angle the missile flies off the line to the target, and the angle a full lead needs.
    // A ballistic target (type 300) has no SpeedComponent: its speed comes from TrajectoryShellComponent.GetCurrentProjectileVector, the same
    // call the game's BattleSystemHelpers.GetTargetSpeed makes (0.9.15-dev.23 logged "no position or speed" for every Dark Eagle and PrSM).
    // At most 400 shots a session. Its first error is logged once and turns the shot log off; the preset keeps working.
    sealed class Shot { public float First, Next; public int Lines; }
    static readonly Dictionary<ulong,Shot> shots=new();
    const int MaxShots=400, MaxLines=8; const float Every=0.5f, StartLead=0.4f, FullLeadAt=0.9f;
    static int shotCount, logOff; static bool engineKnown, shellKnown; static float lastNow;
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct DirectionSpeed { public Vector3 Direction; public float Speed; }   // ValueTuple<Vector3, float>

    static void ShotLog(Entity shot,Entity target,Ammunitions ammo,Ammunitions row,string why,bool fast)
    {
        if(!Runtime.DevBuild || Volatile.Read(ref logOff)!=0)return;
        try
        {
            float now=Time.time; ulong key=Unsafe.As<Entity,ulong>(ref shot);
            if(now+1f<lastNow)shots.Clear();   // a new match: the clock restarted
            lastNow=now;
            if(!shots.TryGetValue(key,out var s))
            {
                if(shotCount>=MaxShots)return;
                if(shots.Count>=256)foreach(var k in shots.Where(x=>now-x.Value.First>120f).Select(x=>x.Key).ToList())shots.Remove(k);
                shots[key]=s=new Shot{First=now,Next=now};
                MelonLogger.Msg($"{Log} shot {shot.GetHashCode()} ammo {ammo.Id} ({ammo.HUDName}) vs targetAmmo {row?.Id ?? 0} ({row?.HUDName}, type {(row==null?0:(int)row.TrajectoryType)}): "+
                    (why==null?"full lead ON (110 -> 120 in each update)"+(fast?$", fast lead ramp {FastStart}/{FastFull} (hypersonic target)":", game lead ramp"):"full lead off: "+why));
                if(++shotCount==MaxShots)MelonLogger.Msg($"{Log} shot log: {MaxShots} shots logged, no more shot lines this session");
            }
            if(now<s.Next || s.Lines>=MaxLines)return;
            s.Next=now+Every; s.Lines++;
            string head=$"{Log} lead shot {shot.GetHashCode()} t+{now-s.First:0.0}s";
            bool shell=!target.Has<SpeedComponent>() && shellKnown && target.Has<TrajectoryShellComponent>();
            if(!shot.Has<TransformComponent>() || !shot.Has<SpeedComponent>() || !target.Has<TransformComponent>() || !(shell || target.Has<SpeedComponent>()))
            {
                MelonLogger.Msg(head+$": no lead values (missile position {shot.Has<TransformComponent>()} speed {shot.Has<SpeedComponent>()}, target position {target.Has<TransformComponent>()} speed {target.Has<SpeedComponent>()} ballistic path {shell})");
                return;
            }
            var los=NativeEcs.Field<TransformComponent,Vector3>(target,"_globalPositionCache")-NativeEcs.Field<TransformComponent,Vector3>(shot,"_globalPositionCache");
            float dist=los.magnitude; if(dist<0.01f)return; los/=dist;
            var heading=NativeEcs.Field<SpeedComponent,Vector3>(shot,"Direction"); float v=NativeEcs.Field<SpeedComponent,float>(shot,"Value");
            float targetSpeed; Vector3 targetVelocity;
            if(shell){ var path=NativeEcs.Call<TrajectoryShellComponent,DirectionSpeed>(target,"GetCurrentProjectileVector"); targetSpeed=path.Speed; targetVelocity=path.Direction*path.Speed; }
            else{ targetSpeed=NativeEcs.Field<SpeedComponent,float>(target,"Value"); targetVelocity=NativeEcs.Field<SpeedComponent,Vector3>(target,"Direction")*targetSpeed; }
            float sideways=(targetVelocity-los*Vector3.Dot(targetVelocity,los)).magnitude;
            float max=ammo.MaxSpeed; bool motor=!engineKnown || shot.Has<RocketEngineComponent>();
            float from=fast?FastStart:StartLead, to=fast?FastFull:FullLeadAt;
            float ramp=!motor?1f:max<=0f?0f:Mathf.Clamp01((v-from*max)/((to-from)*max));
            float factor=(why==null?1f:0.64f)*ramp, asked=sideways*factor, can=v*NativeEcs.Field<MissileGuidanceInfoComponent,float>(shot,"MaxLeadSin");
            string need=sideways>v?"more than its speed allows":(Mathf.Asin(Mathf.Clamp01(v>0f?sideways/v:1f))*Mathf.Rad2Deg).ToString("0.#")+" deg";
            MelonLogger.Msg(head+$" dist {dist:0} speed {v:0}/{max:0} ramp {ramp:0.00}{(motor?"":" (no motor)")} factor {factor:0.00} | target{(shell?" (ballistic path)":"")} speed {targetSpeed:0} sideways {sideways:0}"+
                $" | asked to match {asked:0}, can match {can:0}{(asked>can?" CAPPED":"")} | flies {Vector3.Angle(heading,los):0.#} deg off the line to the target, full lead needs {need}");
        }
        catch(Exception e)
        {
            if(Interlocked.Exchange(ref logOff,1)==0)MelonLogger.Warning($"{Log} shot log off for this session (the preset keeps working): {e.Message}");
        }
    }

    // Match game records explicitly. Other rows share these trajectory types.
    internal static bool Eligible(int id, int type) => type switch
    {
        // Regular ballistics plus DF-17/ZF and Dark Eagle.
        300 => id is 34 or 218 or 427 or 439 or 440 or 566 or 903 or 2010363 or 2010375 or
                     2010387 or 2010399 or 2017443 or 2017462 or 2018727 or 2010351 or 2020150,
        // Three Kinzhal variants, ARRW, MAKO, YJ-12 and YJ-21.
        200 => id is 340 or 455 or 919 or 2001364 or 2002024 or 2016948 or 2016952,
        _ => false
    };

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        try
        {
            if(!NativeEcs.Compiled<MissileGuidanceInfoComponent>() ||
               !NativeEcs.Compiled<WeaponComponent>() ||
               !NativeEcs.Compiled<WarheadComponent>() || !NativeEcs.Compiled<SeekerComponent>())
                throw new InvalidOperationException("ECS component accessor unavailable");
            var method=AccessTools.Method(typeof(MissileGuidanceSystem),"InternalUpdate",
                new[]{typeof(float),typeof(Entity).MakeByRefType()}) ?? throw new MissingMethodException(Log);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(LrSamPreset),nameof(Before)),
                finalizer:new HarmonyMethod(typeof(LrSamPreset),nameof(After)));
            engineKnown=NativeEcs.Compiled<RocketEngineComponent>(); shellKnown=NativeEcs.Compiled<TrajectoryShellComponent>();
            MelonLogger.Msg(Log+$" installed (all local guided entities, LR cards vs listed ballistic and hypersonic targets; lead ramp {FastStart}/{FastFull} vs hypersonic targets)"+
                (Runtime.DevBuild?"; shot log on (dev build: one line per LR missile fired at a missile, then lead values each 0.5 s)":"; shot log off (dev builds only)"));
        }
        catch(Exception e){Fail("install",e);}
    }

    static void Fail(string step,Exception e)
    {
        if(Interlocked.Exchange(ref disabled,1)==0)
            MelonLogger.Error($"{Log} failed at {step}, off for session: {e.Message}");
    }

    // __state: 0 nothing changed, 1 guidance type switched, 3 guidance type switched and lead ramp changed
    static void Before(MissileGuidanceSystem __instance,in Entity __1,out int __state)
    {
        __state=0;
        if(Volatile.Read(ref disabled)!=0 || !Runtime.IsApplied)return;
        try
        {
            var shot=__1;
            if(!MissileHitChance.Target(shot,out var target) || !shot.Has<MissileGuidanceInfoComponent>())return;
            bool hasRow=target.Has<WarheadComponent>();
            if(!hasRow && Volatile.Read(ref controls)>=5)return;
            var ammo=NativeEcs.Read<MissileGuidanceInfoComponent>(shot).AmmunitionInfo;
            if(ammo==null || !Candidate(ammo.Id) || (int)ammo.TrajectoryType!=Normal ||
               NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=Normal)return;
            var row=hasRow ? NativeEcs.Read<WarheadComponent>(target).AmmunitionInfo : null;
            string why=row==null ? "the target has no round data" :
                !Eligible(row.Id,(int)row.TrajectoryType) ? "the target round is not on the ballistic or hypersonic list" :
                ammo.Id==SharedRow && !SharedLoadout(shot) ? "the shared AMRAAM round was not fired by the LR launcher" : null;
            bool fast=why==null && __instance!=null && Hypersonic(row.Id,(int)row.TrajectoryType);
            if(hasRow)ShotLog(shot,target,ammo,row,why,fast);
            if(why!=null)
            {
                if(Interlocked.Increment(ref controls)<=5)
                    MelonLogger.Msg($"{Log} unchanged 110 ammo {ammo.Id} shot {shot.GetHashCode()} target {target.GetHashCode()} targetAmmo {row?.Id ?? 0}");
                return;
            }
            NativeEcs.WriteField<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType",FullLead);
            __state=1;
            if(fast)
            {
                float start=__instance._START_LEAD_MISSILE_SPEED_PROPORTION, full=__instance._FULL_LEAD_MISSILE_SPEED_PROPORTION;
                // never later than the game's own pair, and only when the pair differs; this also keeps gameStart/gameFull the game's values
                if(start>=FastStart && full>=FastFull && (start>FastStart || full>FastFull))
                {
                    gameStart=start; gameFull=full;
                    __state=3;   // before the writes: the finalizer restores the pair whatever happens next
                    __instance._START_LEAD_MISSILE_SPEED_PROPORTION=FastStart; __instance._FULL_LEAD_MISSILE_SPEED_PROPORTION=FastFull;
                    if(Interlocked.Increment(ref rampLogs)<=5)
                        MelonLogger.Msg($"{Log} lead ramp {start}/{full} -> {FastStart}/{FastFull} for this update: ammo {ammo.Id} shot {shot.GetHashCode()} targetAmmo {row.Id}");
                }
            }
            if(Interlocked.Increment(ref applied)<=5)
            {
                if(NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=FullLead)
                    throw new InvalidOperationException("preset readback failed");
                MelonLogger.Msg($"{Log} 110 -> 120 ammo {ammo.Id} shot {shot.GetHashCode()} target {target.GetHashCode()} targetAmmo {row.Id}");
            }
        }
        catch(Exception e){Fail("before",e);}
    }

    static void After(MissileGuidanceSystem __instance,in Entity __1,int __state)
    {
        if(__state==0)return;
        try
        {
            if((__state&2)!=0)   // first, so the game's pair is back even when the rest fails
            {
                __instance._START_LEAD_MISSILE_SPEED_PROPORTION=gameStart; __instance._FULL_LEAD_MISSILE_SPEED_PROPORTION=gameFull;
                if(Volatile.Read(ref rampLogs)<=5 && (__instance._START_LEAD_MISSILE_SPEED_PROPORTION!=gameStart || __instance._FULL_LEAD_MISSILE_SPEED_PROPORTION!=gameFull))
                    throw new InvalidOperationException("lead ramp restore readback failed");
            }
            var shot=__1;
            if(!shot.IsAlive || !shot.Has<MissileGuidanceInfoComponent>() ||
               NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=FullLead)return;
            NativeEcs.WriteField<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType",Normal);
            if(Interlocked.Increment(ref restored)<=5)
            {
                if(NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=Normal)
                    throw new InvalidOperationException("restore readback failed");
                MelonLogger.Msg($"{Log} restored 110 shot {shot.GetHashCode()}");
            }
        }
        catch(Exception e){Fail("restore",e);}
    }
}
