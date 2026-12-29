using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;

namespace FreedomArrow.Conquest;
// Lateralus 28 Dec 2026 (thread 1577770382537134193): "for some reason units don't fire their weapons on enemy pilots automatically". The game scores a target
// as unit Cost x damage and drops a target whose score is not above 0 (TargetSearchHelper.EvaluateTargets, build 27569374 0x8BA54C;
// docs/engine/target-and-ammo-selection.md). Pilots cost 0 since 0.6 so that an ejected crew is not a second loss, so no weapon ever chose one.
// The cost stays 0 (losses, K/D, refund as before). Only the target score of a pilot uses the rescue value of the crew (PilotValue).
// CalculateOverkillScore is the one place for the search, for keeping a target and for missiles in the air. It runs for every unit's target scoring; for a
// score that is not 0 the postfix returns at once.
public sealed partial class Prototype
{
    const string PilotTargetLog="FREEDOM_ARROW_PILOT_TARGET OverkillScoringSystem.CalculateOverkillScore";
    static volatile bool pilotTargetOff;
    static int pilotTargetLogs;
    // What a rescued crew pays (PilotRefundBefore): bomber crews 120, others 100.
    static int PilotValue(int unitId)=>unitId is 324 or 327 ? 120 : 100;
    static void InstallPilotTargets()
    {
        try
        {
            Patch(typeof(OverkillScoringSystem),"CalculateOverkillScore",null,nameof(PilotScoreAfter));
            MelonLogger.Msg(PilotTargetLog+" installed (postfix): weapons choose enemy pilots as targets again");
        }
        catch(Exception e){pilotTargetOff=true;MelonLogger.Error(PilotTargetLog+" install failed, units do not fire at pilots by themselves: "+e);}
    }
    // score = min(cost x health, cost x damage x __3) x __4. May run off the main thread: it only reads.
    public static void PilotScoreAfter(ref Entity __0,float __1,float __3,float __4,ref float __result)
    {
        if(__result!=0f||pilotTargetOff||!(__1>0f))return;
        try
        {
            var target=__0;
            var unit=NativeEcs.Read<UnitComponent>(target)?.UnitData;
            if(unit==null||unit.Cost!=0||!PilotUnits.Contains(unit.Id))return;
            float health=MissilePerf.Health(target);if(health<=0f)return;
            __result=PilotValue(unit.Id)*Math.Min(health,__1*__3)*__4;
            if(pilotTargetLogs<5&&Interlocked.Increment(ref pilotTargetLogs)<=5)
                MelonLogger.Msg($"{PilotTargetLog} {unit.Name?.Trim()} health {health:0.##}, damage {__1:0.##}: score 0 -> {__result:0.##}");
        }
        catch(Exception e){pilotTargetOff=true;MelonLogger.Error(PilotTargetLog+" disabled after error: "+e);}
    }
}
