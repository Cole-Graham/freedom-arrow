using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Infantry.Components;
using Il2CppBrokenArrow.Client.Ecs.Infantry.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using System.IO;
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

    // 29 Nov 14:53 F9 test on Osama's PC: the guard caught InfantryUnitSystem, but InfantrySoldierMoveSystem.InternalUpdate then threw on the same bad
    // handle (ComponentPool.Get) and the match froze. Every infantry system that walks a squad's Soldiers[] per unit is guarded now.
    static readonly (Type t,string m)[] Targets={(typeof(InfantryUnitSystem),"InternalUpdate"),(typeof(InfantrySoldierMoveSystem),"InternalUpdate"),
        (typeof(InfantryNavigationSystem),"InternalUpdate"),(typeof(InfantryDeathHealSystem),"InternalUpdate")};
    public static void Install(HarmonyLib.Harmony h)
    {
        var ok=new List<string>();
        foreach(var (t,name) in Targets)
        {
            try{var m=AccessTools.Method(t,name);if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD {t.Name}.{name} not found");continue;}
                h.Patch(m,finalizer:new HarmonyMethod(typeof(InfantryGuard),nameof(Finally)));ok.Add(t.Name);}
            catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD {t.Name}.{name} not patched: {e.Message}");}
        }
        MelonLogger.Msg($"FREEDOM_ARROW_INFANTRY_GUARD installed on {ok.Count}/{Targets.Length} systems ({string.Join(", ",ok)}): an infantry unit whose update throws is skipped and logged, the match goes on");
    }

    // QA fault injection (Osama 29 Nov 2026 13:4x: "how do we replicate the crash to make sure the guard is working"): with the marker file
    // UserData/FreedomArrow/diagnostics/guard-test.txt present, in an OFFLINE battle only (no room fight id), F9 writes EntityId -1 into soldier
    // slot 0 of one of the local player's infantry squads: the same invalid handle the Cold Harbor squad had. Without the guard this stops the
    // whole simulation on the next frame; with it, FREEDOM_ARROW_INFANTRY_GUARD names the unit and the game goes on. Never fires online.
    static float testCooldown;static bool testOff;
    // 29 Nov 15:08 F9 test: with four systems guarded the match ran on for 2 min, then the transport unloading system
    // (UnitUnloadingSystem.UnloadInfantry/UnloadSoldier) and the LOD switch (BaLodGroup.SetInfantrySoldiersState) hit the same bad handle and the
    // match froze again. Every system that walks Soldiers[] trips on it, so guarding them one by one cannot hold. Repair instead: after the
    // ECS update, each squad the guard caught has every bad slot (EntityId < 0, or a dead/foreign entity) overwritten with a healthy soldier
    // of the same squad. Entity is an 8-byte value (no object pointer), so the in-place array write needs no GC barrier. The squad then shows
    // one soldier twice (cosmetic); the soldier count (AliveSoldierCount) and health are not touched.
    static readonly List<Entity> repairQueue=new();static int repaired;
    public static void Repair()
    {
        if(repairQueue.Count==0)return;
        foreach(var unit in repairQueue)
        {
            try
            {
                if(!unit.IsAlive||!unit.Has<InfantryUnitComponent>())continue;
                var arr=NativeEcs.Read<InfantryUnitComponent>(unit).Soldiers;if(arr==null||arr.Length==0)continue;
                int n=arr.Length;var good=new List<int>();var bad=new List<int>();
                for(int i=0;i<n;i++){var e=arr[i];bool ok=e.EntityId>=0&&e.WorldId==unit.WorldId&&e.IsAlive;(ok?good:bad).Add(i);}
                if(bad.Count==0)continue;
                if(good.Count==0){MelonLogger.Error($"FREEDOM_ARROW_INFANTRY_GUARD repair impossible for unit {unit.EntityId}: no healthy soldier in {n} slots");continue;}
                long src=System.Runtime.InteropServices.Marshal.ReadInt64(arr.Pointer+0x20+8*good[0]);
                foreach(int i in bad)System.Runtime.InteropServices.Marshal.WriteInt64(arr.Pointer+0x20+8*i,src);
                repaired+=bad.Count;
                MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD repaired unit {unit.EntityId}: {bad.Count} bad soldier slot(s) [{string.Join(",",bad)}] now point at slot {good[0]} ({repaired} slot(s) repaired this session)");
                DiagnosticLog.Write("infantry_guard_repair",$"unit {unit.EntityId} slots {string.Join(",",bad)} -> {good[0]}");
            }
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_INFANTRY_GUARD repair failed: "+e.Message);}
        }
        repairQueue.Clear();
    }
    public static void Tick()
    {
        try
        {
            if(testOff)return;
            if(!Input.GetKeyDown(KeyCode.F9)||Time.unscaledTime<testCooldown)return;
            testCooldown=Time.unscaledTime+2f;
            string marker=Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"FreedomArrow","diagnostics","guard-test.txt");
            if(!File.Exists(marker))return;
            // Skirmish is a private room with bots (0.9.8): allowed when this player is the only human; never with another human in the room.
            if(MatchLog.FightId!=0&&MatchLog.Humans!=1){MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD TEST refused: online match with {MatchLog.Humans} human(s)");return;}
            var ctx=Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;if(ctx==null||ctx._isDisposed){MelonLogger.Warning("FREEDOM_ARROW_INFANTRY_GUARD TEST: no battle");return;}
            var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;
            var set=ctx.GetEntities().With<InfantryUnitComponent>().With<UnitComponent>().AsSet();Entity pick=default;bool found=false;
            try
            {
                var list=set._entities;int n=Math.Min(set.Count,list?.Length??0);
                for(int i=0;i<n;i++)
                {
                    var e=list[i];if(!e.IsAlive)continue;
                    var u=NativeEcs.Read<UnitComponent>(e);
                    if(me!=null&&u.Owner?.Pointer!=me.Pointer)continue;
                    pick=e;found=true;break;
                }
            }
            finally{set.Dispose();}
            if(!found){MelonLogger.Warning("FREEDOM_ARROW_INFANTRY_GUARD TEST: no infantry squad of the local player in the battle");return;}
            var inf=NativeEcs.Read<InfantryUnitComponent>(pick);var soldiers=inf.Soldiers;
            if(soldiers==null||soldiers.Length==0){MelonLogger.Warning("FREEDOM_ARROW_INFANTRY_GUARD TEST: squad has no soldiers array");return;}
            // il2cpp array: 0x20 header, 8-byte Entity elements (Version 0, WorldId 2, EntityId 4)
            var before=soldiers[0];
            System.Runtime.InteropServices.Marshal.WriteInt32(soldiers.Pointer+0x20+4,-1);
            var after=soldiers[0];
            var uc=NativeEcs.Read<UnitComponent>(pick);
            MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD TEST: unit {uc.UnitData?.Id} '{uc.UnitData?.Name}' soldier slot 0 handle {before.WorldId}:{before.EntityId}.{before.Version} -> {after.WorldId}:{after.EntityId}.{after.Version}; the guard should report this unit within a frame");
        }
        catch(Exception e){testOff=true;MelonLogger.Warning("FREEDOM_ARROW_INFANTRY_GUARD TEST failed, trigger off for this session: "+e.Message);}
    }

    static Exception Finally(Exception __exception,ref Entity unitEntity,System.Reflection.MethodBase __originalMethod)
    {
        if(__exception==null||failed)return __exception;
        try
        {
            total++;
            long key=(((long)unitEntity.WorldId<<32)|(uint)unitEntity.EntityId)^((long)(__originalMethod?.DeclaringType?.Name.GetHashCode()??0)<<40);
            seen[key]=seen.TryGetValue(key,out var n)?n+1:1;
            if(seen[key]==1){MelonLogger.Warning("FREEDOM_ARROW_INFANTRY_GUARD system "+__originalMethod?.DeclaringType?.Name);Describe(unitEntity,__exception);}
            if(repairQueue.Count<64)repairQueue.Add(unitEntity);
            if(Time.unscaledTime>=nextSummary)
            {
                nextSummary=Time.unscaledTime+60f;
                MelonLogger.Warning($"FREEDOM_ARROW_INFANTRY_GUARD {total} skipped infantry updates so far on {seen.Count} unit(s)");
            }
        }
        catch(Exception e){failed=true;MelonLogger.Error("FREEDOM_ARROW_INFANTRY_GUARD diagnostics off: "+e.Message);}
        return Swallow(__exception)?null:__exception;
    }
    // The game's own exceptions arrive wrapped in Il2CppException (14:53 test: "threw Il2CppException"); match the inner type by name.
    static bool Swallow(Exception x)
    {
        if(x is IndexOutOfRangeException||x is ArgumentOutOfRangeException||x is NullReferenceException)return true;
        var msg=x.Message??"";
        return x is Il2CppInterop.Runtime.Il2CppException&&(msg.Contains("IndexOutOfRangeException")||msg.Contains("ArgumentOutOfRangeException")||msg.Contains("NullReferenceException"));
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
