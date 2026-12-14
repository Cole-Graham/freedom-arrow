using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

// Target search guard (Lateralus 13 Dec 2026 20:2x PST, thread 1568104480459722894: "yes proceed with the proposal").
// 0.9.13b 2v2 Jelgavas Pils (fight 10170127): Blitz-War's ZBD-86G ("PLA Catalogue Type 86 — original turret") failed its CombatSystem set-up at spawn
// (IndexOutOfRange in UnitEcsBuilder.SetupWeaponComponents), so its weapon entity has no TurretComponent. TargetSearchHelper.SearchForTargets then threw
// InvalidOperationException ("entity does not have component type=TurretComponent") on every frame (4,759 times in 82 s); GameController.Tick catches it,
// so the rest of the ECS update stopped every frame: the owner's battle froze while the UI kept working. When he left, the unit passed to his teammate,
// whose battle froze the same way (3,222 times): the "freeze when a teammate disconnects".
// Guard: a finalizer on SearchForTargets / SearchForTargetsInZone swallows that exception for the weapon, logs the weapon once (plus a count every
// 60 s), and a prefix then skips that weapon (no target, no exception) for the rest of the match. That weapon cannot fire; everything else runs.
// It is a guard, not the cause: the cause is the unit's data (see the CombatSystem error in the game log).
static class TargetSearchGuard
{
    static readonly HashSet<long> bad=new();
    static int caught,skipped;static float nextSummary;static bool failed;
    static long Key(in Entity e)=>((long)e.WorldId<<32)|(uint)e.EntityId;
    public static void Install(HarmonyLib.Harmony h)
    {
        var ok=new List<string>();
        foreach(var name in new[]{"SearchForTargets","SearchForTargetsInZone"})
        {
            try
            {
                var m=AccessTools.Method(typeof(TargetSearchHelper),name);
                if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_TARGET_GUARD TargetSearchHelper.{name} not found");continue;}
                h.Patch(m,prefix:new HarmonyMethod(typeof(TargetSearchGuard),nameof(Skip)),finalizer:new HarmonyMethod(typeof(TargetSearchGuard),nameof(Finally)));ok.Add(name);
            }
            catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_TARGET_GUARD TargetSearchHelper.{name} not patched: {e.Message}");}
        }
        MelonLogger.Msg($"FREEDOM_ARROW_TARGET_GUARD installed on {ok.Count}/2 (prefix + finalizer on BrokenArrow.Client.Ecs.BattleSystem.TargetSearchHelper.{string.Join(", ",ok)}; runs for every weapon's target search, all units): a weapon whose search throws (unit without TurretComponent) is skipped and logged, the match goes on");
    }
    static bool Skip(ref Entity weaponEntity,ref bool __result)
    {
        if(failed||bad.Count==0)return true;
        if(!bad.Contains(Key(weaponEntity)))return true;
        skipped++;__result=false;return false;
    }
    static Exception Finally(Exception __exception,ref Entity weaponEntity,ref bool __result,System.Reflection.MethodBase __originalMethod)
    {
        if(__exception==null||failed)return __exception;
        var msg=__exception.Message??"";
        if(!(__exception is InvalidOperationException||msg.Contains("InvalidOperationException")||msg.Contains("does not have component")))return __exception;
        try
        {
            caught++;
            if(bad.Add(Key(weaponEntity)))
            {
                MelonLogger.Error($"FREEDOM_ARROW_TARGET_GUARD weapon entity {weaponEntity.WorldId}:{weaponEntity.EntityId} threw in {__originalMethod?.Name}: {msg.Split('\n')[0]} | this weapon gets no targets for the rest of the match, the battle goes on ({bad.Count} weapon(s) so far)");
                try{DiagnosticLog.Write("target_guard",new{world=weaponEntity.WorldId,entity=weaponEntity.EntityId,method=__originalMethod?.Name,exception=msg.Split('\n')[0]});}catch{}
            }
            if(Time.unscaledTime>=nextSummary){nextSummary=Time.unscaledTime+60f;MelonLogger.Warning($"FREEDOM_ARROW_TARGET_GUARD {caught} caught, {skipped} skipped searches so far on {bad.Count} weapon(s)");}
        }
        catch(Exception e){failed=true;MelonLogger.Error("FREEDOM_ARROW_TARGET_GUARD off after its first own error: "+e.Message);return __exception;}
        __result=false;return null;
    }
}
