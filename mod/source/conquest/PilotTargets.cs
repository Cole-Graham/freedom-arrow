using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppInterop.Runtime;
using MelonLoader;
using System.Reflection;
using System.Runtime.InteropServices;

namespace FreedomArrow.Conquest;
// Lateralus 28 Dec 2026 (thread 1577770382537134193): "for some reason units don't fire their weapons on enemy pilots automatically". The game scores a target
// as unit Cost x damage and drops a target whose score is not above 0 (TargetSearchHelper.EvaluateTargets, build 27569374 0x8BA54C;
// docs/engine/target-and-ammo-selection.md). Pilots cost 0 since 0.6 so that an ejected crew is not a second loss, so no weapon ever chose one.
// The cost stays 0 (losses, K/D, refund as before). Only the target score of a pilot uses the rescue value of the crew (PilotValue).
// CalculateOverkillScore is the one place for the search, for keeping a target and for missiles in the air. It runs for every unit's target scoring; for a
// score that is not 0 the detour returns at once.
// A native detour, not a Harmony patch (Lateralus 28 Dec 2026 22:06, 1.0.0-dev.11: "FHJ-02 weapon doesn't seem to want to automatically fire"). The method has an "out float", and with a Harmony postfix the loader's
// native->managed wrapper threw a NullReferenceException before our code or the game's own ran: 65 times in his log, one for each search of the idle squad. The wrapper then returns 0, and a target with score 0 is dropped, so
// no weapon found a target by itself. The detour runs the game's method first and gives back its number whatever happens after it.
public sealed partial class Prototype
{
    const string PilotTargetLog="FREEDOM_ARROW_PILOT_TARGET OverkillScoringSystem.CalculateOverkillScore";
    static volatile bool pilotTargetOff;internal static bool PilotTargetsOff=>pilotTargetOff;
    static int pilotTargetLogs;
    // What a rescued crew pays (PilotRefundBefore): bomber crews 120, others 100.
    static int PilotValue(int unitId)=>unitId is 324 or 327 ? 120 : 100;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    unsafe delegate float OverkillScoreNative(Entity* target,float damage,float* finishing,float preCap,float postCap,IntPtr method);
    static unsafe readonly OverkillScoreNative pilotScore=PilotScore;
    static FreedomArrow.DirectHook<OverkillScoreNative> pilotScoreHook;
    static unsafe void InstallPilotTargets()
    {
        try
        {
            var info=(IntPtr)(typeof(OverkillScoringSystem).GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)
                .Single(f=>f.Name.StartsWith("NativeMethodInfoPtr_CalculateOverkillScore_",StringComparison.Ordinal)).GetValue(null)??throw new MissingMethodException("CalculateOverkillScore metadata"));
            if(info==IntPtr.Zero||Marshal.ReadIntPtr(info)==IntPtr.Zero)throw new MissingMethodException("OverkillScoringSystem.CalculateOverkillScore");
            if(sizeof(Entity)!=8)throw new InvalidOperationException("Entity is not 8 bytes");
            pilotScoreHook=new(Marshal.ReadIntPtr(info),Marshal.GetFunctionPointerForDelegate(pilotScore));pilotScoreHook.Attach();
            MelonLogger.Msg($"{PilotTargetLog} installed (native detour, {pilotScoreHook.How}): weapons choose enemy pilots as targets again");
        }
        catch(Exception e){pilotTargetOff=true;MelonLogger.Error(PilotTargetLog+" install failed, units do not fire at pilots by themselves: "+e);}
    }
    // score = min(cost x health, cost x damage x preCap) x postCap. May run off the main thread: it only reads.
    static unsafe float PilotScore(Entity* target,float damage,float* finishing,float preCap,float postCap,IntPtr method)
    {
        float score=pilotScoreHook.Trampoline(target,damage,finishing,preCap,postCap,method);
        if(score!=0f||pilotTargetOff||!(damage>0f))return score;
        try
        {
            var unit=NativeEcs.Read<UnitComponent>(*target)?.UnitData;
            if(unit==null||unit.Cost!=0||!PilotUnits.Contains(unit.Id))return score;
            float health=MissilePerf.Health(*target);if(health<=0f)return score;
            score=PilotValue(unit.Id)*Math.Min(health,damage*preCap)*postCap;
            if(pilotTargetLogs<5&&Interlocked.Increment(ref pilotTargetLogs)<=5)
                MelonLogger.Msg($"{PilotTargetLog} {unit.Name?.Trim()} health {health:0.##}, damage {damage:0.##}: score 0 -> {score:0.##}");
        }
        catch(Exception e){pilotTargetOff=true;MelonLogger.Error(PilotTargetLog+" disabled after error: "+e);}
        return score;
    }
}
