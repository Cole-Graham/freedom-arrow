using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Infantry.Components;
using Il2CppBrokenArrow.Client.Ecs.Infantry.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
namespace FreedomArrow;

// Infantry guard (Osama 29 Nov 2026 13:0x PST, thread 1567745029781454889: "Set up the guard but whenever that guard hits please log it").
// Cold Harbor 29 Nov (match 9976348) and Baltiisk (15:27 UTC): the game threw IndexOutOfRangeException in InfantryUnitSystem.TrySetIdle on every
// frame (10,309 times in one match), because one squad's Soldiers[] held an invalid soldier handle (EntityId < 0; read from GameAssembly
// 0x426736-0x42685d: a DefaultEcs Has<T>() on each soldier). GameController.Tick catches the exception, so the whole ECS update stopped every
// frame: "the simulation stopped". InfantryUnitSystem only sets soldier animation states (idle/run/aim/fire/reload/sprint/water); movement,
// damage, death and healing are other systems, and unit state comes from the server, so skipping this one unit's animation update is cosmetic
// and cannot desync. The finalizer swallows the exception for that unit only, logs the unit, its owner and every soldier handle once (and a
// count every 60 s), and the match goes on. It is a guard, not the cause: the log line is what tells us which squad and what happened to it.
static class InfantryGuard
{
    static readonly Dictionary<long,int> seen=new();
    static float nextSummary;static int total;static bool failed;

    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(InfantryUnitSystem),"InternalUpdate")??throw new MissingMethodException("InfantryUnitSystem.InternalUpdate");
        h.Patch(m,finalizer:new HarmonyMethod(typeof(InfantryGuard),nameof(Finally)));
        MelonLogger.Msg("FREEDOM_ARROW_INFANTRY_GUARD installed: an infantry unit whose animation update throws is skipped and logged, the match goes on");
    }

    static Exception Finally(Exception __exception,ref Entity unitEntity)
    {
        if(__exception==null||failed)return __exception;
        try
        {
            total++;
            long key=((long)unitEntity.WorldId<<32)|(uint)unitEntity.EntityId;
            seen[key]=seen.TryGetValue(key,out var n)?n+1:1;
            if(seen[key]==1)Describe(unitEntity,__exception);
            if(Time.unscaledTime>=nextSummary)
            {
                nextSummary=Time.unscaledTime+60f;
                MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD {total} skipped infantry updates so far on {seen.Count} unit(s)");
            }
        }
        catch(Exception e){failed=true;MelonLogger.Error("FREEDOM_ARROW_INFANTRY_GUARD diagnostics off: "+e.Message);}
        return __exception is IndexOutOfRangeException||__exception is ArgumentOutOfRangeException||__exception is NullReferenceException?null:__exception;
    }

    static void Describe(Entity unit,Exception x)
    {
        string unitName="?",owner="?",team="?";int unitId=-1;var sb=new System.Text.StringBuilder();
        try
        {
            if(unit.Has<UnitComponent>())
            {
                var u=NativeEcs.Read<UnitComponent>(unit);unitId=u.UnitData?.Id??-1;unitName=u.UnitData?.Name??"?";
                var pi=u.Owner?.TryCast<PlayerInfo>();owner=pi?.PlayerName??u.Owner?.Pointer.ToString("x")??"?";team=u.Owner?.TeamSide.ToString()??"?";
            }
        }
        catch(Exception e){sb.Append(" (unit read failed: ").Append(e.Message).Append(')');}
        int bad=0,count=0;
        try
        {
            if(unit.Has<InfantryUnitComponent>())
            {
                var inf=NativeEcs.Read<InfantryUnitComponent>(unit);var soldiers=inf.Soldiers;count=soldiers?.Length??-1;
                sb.Append(" alive ").Append(inf.AliveSoldierCount).Append(" size ").Append(inf.CurrentSquadSize.ToString("0.##")).Append(" soldiers[").Append(count).Append("]:");
                for(int i=0;i<(soldiers?.Length??0);i++)
                {
                    var s=soldiers[i];bool ok;
                    try{ok=s.EntityId>=0&&s.IsAlive;}catch{ok=false;}
                    if(!ok)bad++;
                    sb.Append(' ').Append(i).Append(ok?"=ok ":"=BAD ").Append(s.WorldId).Append(':').Append(s.EntityId).Append('.').Append(s.Version);
                }
            }
            else sb.Append(" (no InfantryUnitComponent)");
        }
        catch(Exception e){sb.Append(" (soldiers read failed: ").Append(e.Message).Append(')');}
        MelonLogger.Error($"FREEDOM_ARROW_INFANTRY_GUARD unit {unitId} '{unitName}' owner '{owner}' ({team}) threw {x.GetType().Name} in InfantryUnitSystem; {bad} bad soldier handle(s) of {count};{sb} | this unit's animation update is skipped, the match goes on");
        try{DiagnosticLog.Write("infantry_guard",new{unitId,unitName,owner,team,bad,count,exception=x.GetType().Name,detail=sb.ToString()});}catch{}
    }
}
