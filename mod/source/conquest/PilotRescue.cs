using HarmonyLib;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;
using UnityEngine;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.Cleanups;
using Il2CppBrokenArrow.Client.Ecs.Economy.Systems;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppBrokenArrow.MissionEditor.Data.Meta;
using Il2CppBrokenArrow.MissionEditor.Data.SpawnPoint;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.Other;
using Il2CppNetworkCommon.Enums;

namespace FreedomArrow.Conquest;
// 0.6 dev.7 (Osama, 7 November 2026): pilot rescue. A plane shot down nearer an enemy spawn always ejects its pilot;
// a plane that comes down nearer its own team's spawn, or runs out of fuel, ejects nobody (dev.8: nor before any zone is captured). The pilot pays out through
// the game's own back-to-base refund; the table cost is zero so ejected crews add no second loss.
// Read from the game code (GameAssembly 6000.3.24f1): UnitDeathSystem.TrySpawnPilot (RVA 0x7B1C80) spawns the pilot for
// planes inside the map when Random x 100 <= PlanesConfig.DeathChance; fuel-out deaths use FuelOutChance instead.
// The refund (RefundSystem.RefundUnit, RVA 0x6DBEC0) starts from the unit's Cost. Halves come from the map's spawn points,
// so no map needs its own setup.
public sealed partial class Prototype
{
    const int MaxPilotLog=40;
    static bool pilotOff;
    static int pilotLogged;
    static readonly HashSet<int> PilotUnits=new(){322,323,324,325,326,327};
    // 0.9.0-dev.13 (Osama 15 Nov 2026: "Pilots should not be able to be spawned by any of the PLARF planes because they're literally cheaper
    // than the pilots"). The PLARF planes J-8D 975 (80), J-5 1089 (35), J-6W 1091 (40) and J-7 1092 (60) never eject a pilot (pilots cost 100-120).
    static readonly HashSet<int> NoPilotPlanes=new(){975,1089,1091,1092};
    // 0.9.11 (Osama 3 Dec 2026 00:2x PST, thread 1567745029781454889: "We need to make it so drones don't bail out pilots"). Units with the
    // Drone role (Units.Role 100: MQ-1/1C/9/9B, RQ-4/7/170, Orion, Forpost, Korsar, S-70, Wing Loong, GJ-11, MD-22, WZ-7/8, Jiutian,
    // Chung Hsiang II) never eject a pilot, and neither do the drones the tables file under the fighter role (164):
    // X-47B 969, FH-97A 1253, XQ-58A 1307 (the J-5 1089 and J-6W 1091 drones are already in NoPilotPlanes).
    const int DroneRole=100;
    static readonly HashSet<int> NoPilotDrones=new(){969,1253,1307};
    static void InstallPilotRescue()
    {
        // Table costs are zero even when the custom ejection rules are disabled.
        try
        {
            var method=AccessTools.Method(typeof(RefundSystem),nameof(RefundSystem.RefundUnit))
                ??throw new MissingMethodException("RefundSystem.RefundUnit");
            instance!.HarmonyInstance.Patch(method,
                prefix:new HarmonyMethod(typeof(Prototype),nameof(PilotRefundBefore)),
                finalizer:new HarmonyMethod(typeof(Prototype),nameof(PilotRefundFinally)));
            MelonLogger.Msg("FREEDOM_ARROW_PILOT_RESCUE RefundSystem.RefundUnit installed for zero-cost crews");
        }
        catch(Exception ex){DisablePilotRefund(ex);}
        if(!config.PilotRescue){MelonLogger.Msg("FREEDOM_ARROW_PILOT_RESCUE off in settings.json");return;}
        Patch(typeof(UnitDeathSystem),"TrySpawnPilot",nameof(PilotBefore),null);
        MelonLogger.Msg("FREEDOM_ARROW_PILOT_RESCUE installed: enemy half always ejects, own half and fuel-out eject nobody");
    }
    public static bool PilotBefore(UnitDeathSystem __instance,in Entity __0,IPlayerInfo __1,bool __2)
    {
        if(pilotOff)return true;
        try
        {
            var plane=__0;
            var unit=NativeEcs.Read<UnitComponent>(plane);
            var owner=unit.Owner??__1;
            var pos=NativeEcs.Read<ViewComponent>(plane).transform.position;
            var side=owner.TeamSide;
            string name=unit.UnitData?.Name;
            if(__2){PilotLine("fuel_out_no_pilot",name,side,pos,null,null);return false;}
            if(unit.UnitData!=null&&NoPilotPlanes.Contains(unit.UnitData.Id)){PilotLine("plarf_plane_no_pilot",name,side,pos,null,null);return false;}
            if(unit.UnitData!=null&&((int)unit.UnitData.Role==DroneRole||NoPilotDrones.Contains(unit.UnitData.Id))){PilotLine("drone_no_pilot",name,side,pos,null,null);return false;}
            int captured=CapturedZoneCount();
            if(captured==0){PilotLine("no_zones_captured_no_pilot",name,side,pos,null,null);return false;}
            var (own,enemy)=SpawnDistances(pos,side);
            if(own==null||enemy==null){PilotLine("no_spawns_vanilla",name,side,pos,own,enemy);return true;}
            if(own<=enemy){PilotLine("own_half_no_pilot",name,side,pos,own,enemy);return false;}
            var planes=__instance._config.PlanesConfig;
            planes.DeathChance=100;
            PilotLine("enemy_half_pilot",name,side,pos,own,enemy);
            return true;
        }
        catch(Exception e)
        {
            pilotOff=true;
            MelonLogger.Error("FREEDOM_ARROW_PILOT_RESCUE_FAILED: vanilla pilots for this session. "+e.Message);
            return true;
        }
    }
    // dev.8 (Osama): early game, before either team has captured a zone, nobody ejects. -1 without a conquest/war-goals mode.
    static int CapturedZoneCount()
    {
        var owners=view?.CapturedOwners;
        if(owners==null)return -1;
        int n=0;
        foreach(var team in new[]{TeamSide.Alpha,TeamSide.Bravo})
            if(owners.TryGetValue(team,out var ids)&&ids!=null)n+=ids.Count;
        return n;
    }
    // Nearest spawn point of the plane's own team and of any other playing team, measured on the ground plane.
    // dev.27: hidden spawn points count too (FindObjectsOfType skipped them; Osama's 2v2 Chkalovsk log of dev.15 found none
    // for 19 planes), and the team comes from the spawn point's map data when the script field is empty.
    static bool spawnsLogged;
    static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<SpawnPointScript> spawnCache;static int spawnScene;
    static TeamSide SpawnTeam(SpawnPointScript s)
    {
        var team=s._spawnPointTeamSide;
        if(team==TeamSide.Alpha||team==TeamSide.Bravo)return team;
        var data=(s._gameplayData??s._editorData)?.Team?.LinkedData?.TryCast<TeamData>();
        return data!=null?data.TeamSide:team;
    }
    static (float? own,float? enemy) SpawnDistances(Vector3 pos,TeamSide side)
    {
        float? own=null,enemy=null;
        // 0.9.0-dev.37 (5v5 FPS test): FindObjectsOfType walks the whole scene; spawn points do not change during a match, so the list is kept
        // per scene and searched again only in a new scene.
        int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if(spawnCache==null||spawnScene!=scene){spawnCache=UnityEngine.Object.FindObjectsOfType<SpawnPointScript>(true);spawnScene=scene;}
        var all=spawnCache;
        if(!spawnsLogged)
        {
            spawnsLogged=true;
            int active=0,alpha=0,bravo=0,other=0;
            foreach(var s in all){if(s.gameObject.activeInHierarchy)active++;var t=SpawnTeam(s);if(t==TeamSide.Alpha)alpha++;else if(t==TeamSide.Bravo)bravo++;else other++;}
            MelonLogger.Msg($"FREEDOM_ARROW_PILOT_RESCUE spawn points {all.Length} ({active} active): Alpha {alpha}, Bravo {bravo}, other {other}");
        }
        foreach(var s in all)
        {
            var team=SpawnTeam(s);
            if(team!=TeamSide.Alpha&&team!=TeamSide.Bravo)continue;
            var p=s.transform.position;
            float d=new Vector2(p.x-pos.x,p.z-pos.z).magnitude;
            if(team==side)own=Math.Min(own??d,d);else enemy=Math.Min(enemy??d,d);
        }
        return (own,enemy);
    }
    // Only this entity sees the refund basis during the native call. Its shared template stays at zero.
    sealed class PilotRefund { public Entity Crew; public Units Original, Copy; }
    static bool pilotRefundOff;
    static int pilotRefundLogs;
    static void DisablePilotRefund(Exception ex)
    {
        if(pilotRefundOff)return;
        pilotRefundOff=true;
        MelonLogger.Error("FREEDOM_ARROW_PILOT_RESCUE RefundSystem.RefundUnit disabled: "+ex.Message);
    }
    static void PilotRefundBefore(in Entity __0,out PilotRefund __state)
    {
        __state=null;
        if(pilotRefundOff)return;
        try
        {
            var e=__0;
            if(!e.IsAlive||!e.Has<UnitComponent>())return;
            var component=NativeEcs.Read<UnitComponent>(e);
            var unit=component?.UnitData;
            if(unit==null||unit.Cost>=100||!PilotUnits.Contains(unit.Id))return;
            var copy=unit.MemberwiseClone().Cast<Units>();
            copy.Cost=unit.Id is 324 or 327 ? 120 : 100;
            __state=new PilotRefund{Crew=e,Original=unit,Copy=copy};
            if(!NativeEcs.SwapCrewData(e,unit,copy))__state=null;
        }
        catch(Exception ex){DisablePilotRefund(ex);}
    }
    static Exception PilotRefundFinally(bool __1,float __result,Exception __exception,PilotRefund __state)
    {
        if(__state==null)return __exception;
        try
        {
            var e=__state.Crew;
            if(e.IsAlive&&e.Has<UnitComponent>())NativeEcs.SwapCrewData(e,__state.Copy,__state.Original);
            if(__exception!=null){DisablePilotRefund(__exception);return __exception;}
            var unit=__state.Original;
            int basis=__state.Copy.Cost;
            if(++pilotRefundLogs<=MaxPilotLog)
                MelonLogger.Msg($"FREEDOM_ARROW_PILOT_RESCUE RefundSystem.RefundUnit id={unit.Id} preview={__1} basis={basis} cost={unit.Cost} refund={__result:0.##}");
            if(!__1&&stateFile!=null)StateLine("pilot_refund",new{unit.Id,unit.Name,unit.Cost,basis,refund=__result});
        }
        catch(Exception ex){DisablePilotRefund(ex);}
        return __exception;
    }
    static void PilotLine(string rule,string plane,TeamSide side,Vector3 pos,float? own,float? enemy)
    {
        if(++pilotLogged<=MaxPilotLog)
            MelonLogger.Msg($"FREEDOM_ARROW_PILOT_RESCUE {rule} {plane} team {side} at ({pos.x:0},{pos.z:0}); nearest own spawn {own:0}, nearest enemy spawn {enemy:0} (world units)");
        if(stateFile!=null)StateLine("pilot",new{rule,plane,side=side.ToString(),x=pos.x,z=pos.z,own,enemy});
    }
}
