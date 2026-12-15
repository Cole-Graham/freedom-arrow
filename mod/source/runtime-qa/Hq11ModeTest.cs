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
internal static class Hq11ModeTest
{
    const string Log="FREEDOM_ARROW_HQ11_TEST MissileGuidanceSystem.InternalUpdate";
    const int Hq11=2010587, Normal=110, Test=120;
    static int disabled, applied, controls, restored;

    internal static bool Eligible(int id, int type) => type==300 && id is
        34 or 218 or 427 or 439 or 440 or 566 or 903 or 2010363 or 2010375 or
        2010387 or 2010399 or 2017443 or 2017462 or 2018727;

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        try
        {
            if(!NativeEcs.Compiled<MissileGuidanceInfoComponent>() ||
               !NativeEcs.Compiled<WarheadComponent>() || !NativeEcs.Compiled<SeekerComponent>())
                throw new InvalidOperationException("ECS component accessor unavailable");
            var method=AccessTools.Method(typeof(MissileGuidanceSystem),"InternalUpdate",
                new[]{typeof(float),typeof(Entity).MakeByRefType()}) ?? throw new MissingMethodException(Log);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(Hq11ModeTest),nameof(Before)),
                finalizer:new HarmonyMethod(typeof(Hq11ModeTest),nameof(After)));
            MelonLogger.Msg(Log+" installed (dev only, all local guided entities, changes HQ-11 only)");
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
            if(ammo==null || ammo.Id!=Hq11 || (int)ammo.TrajectoryType!=Normal ||
               NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=Normal)return;
            var row=hasRow ? NativeEcs.Read<WarheadComponent>(target).AmmunitionInfo : null;
            if(row==null || !Eligible(row.Id,(int)row.TrajectoryType))
            {
                if(Interlocked.Increment(ref controls)<=5)
                    MelonLogger.Msg($"{Log} unchanged 110 shot {shot.GetHashCode()} target {target.GetHashCode()} targetAmmo {row?.Id ?? 0}");
                return;
            }
            NativeEcs.WriteField<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType",Test);
            __state=true;
            if(Interlocked.Increment(ref applied)<=5)
            {
                if(NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=Test)
                    throw new InvalidOperationException("test mode readback failed");
                MelonLogger.Msg($"{Log} 110 -> 120 shot {shot.GetHashCode()} target {target.GetHashCode()} targetAmmo {row.Id}");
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
               NativeEcs.Field<MissileGuidanceInfoComponent,int>(shot,"TrajectoryType")!=Test)return;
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
