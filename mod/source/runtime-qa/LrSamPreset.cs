using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles.Systems;
using Il2CppDefaultEcs;
using MelonLoader;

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
        2010615 or 2014535 or 2014550 or 2014556 or 2019953 or 2900010 or 3000001;

    static bool SharedLoadout(Entity shot)
    {
        // Match the source loadout, including the two TEST copies. Leave an
        // unresolvable source alone. Use the same ECS fields as NlosTrait.
        var source=NativeEcs.Field<MissileGuidanceInfoComponent,Entity>(shot,"ShooterWeapon");
        if(!source.IsAlive && shot.Has<WarheadComponent>())
            source=NativeEcs.Field<WarheadComponent,Entity>(shot,"ShooterWeapon");
        return source.IsAlive && source.Has<WeaponComponent>() &&
            NativeEcs.Read<WeaponComponent>(source)?.WeaponInfo?.Id==LrLoadout;
    }

    static int disabled, applied, controls, restored;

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
            MelonLogger.Msg(Log+" installed (dev only, all local guided entities, LR cards vs listed ballistic and hypersonic targets)");
        }
        catch(Exception e){Fail("install",e);}
    }

    static void Fail(string step,Exception e)
    {
        if(Interlocked.Exchange(ref disabled,1)==0)
            MelonLogger.Error($"{Log} failed at {step}, off for session: {e.Message}");
    }

    static void Before(in Entity __1,out bool __state)
    {
        __state=false;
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
            if(row==null || !Eligible(row.Id,(int)row.TrajectoryType) ||
               (ammo.Id==SharedRow && !SharedLoadout(shot)))
            {
                if(Interlocked.Increment(ref controls)<=5)
                    MelonLogger.Msg($"{Log} unchanged 110 ammo {ammo.Id} shot {shot.GetHashCode()} target {target.GetHashCode()} targetAmmo {row?.Id ?? 0}");
                return;
            }
            NativeEcs.WriteField<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType",FullLead);
            __state=true;
            if(Interlocked.Increment(ref applied)<=5)
            {
                if(NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=FullLead)
                    throw new InvalidOperationException("preset readback failed");
                MelonLogger.Msg($"{Log} 110 -> 120 ammo {ammo.Id} shot {shot.GetHashCode()} target {target.GetHashCode()} targetAmmo {row.Id}");
            }
        }
        catch(Exception e){Fail("before",e);}
    }

    static void After(in Entity __1,bool __state)
    {
        if(!__state)return;
        try
        {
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
