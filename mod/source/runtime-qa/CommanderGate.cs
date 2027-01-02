// FA Commander, the LLM's team only: every order that moves a unit goes through MoveS or MoveC. A squad on foot is moved by its one decision a second (CommanderSquad.cs) and by nothing else: Refused drops and counts the rest.
// Rules(): once a second, the squads that stand in the open with an enemy near, by its own measure, not by that of the decision.
using Card = FreedomArrow.AiCard;
using Il2CppBrokenArrow.Client.Ecs.AI.Systems;
using Il2CppBrokenArrow.Client.Ecs.AI;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data.SpawnPoint;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Inspector;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.ScriptEngine.Nodes.Spawn;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using Role = FreedomArrow.AiRole;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System;
using UnityEngine;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<int, (string by, float at, Vector3 to)> lastOrder = new(); static int gateLogs, ruleLogs; static bool gateOff;
    static void MoveS(EcsEventBus bus, MoveSimpleData d, [CallerMemberName] string by = "")
    {
        if (!directNow && (Held(d.UnitList, by) || Refused(d.UnitList, false, by))) return; Ordered(d.UnitList, d.TargetVector, by); GunsGo(d.UnitList, d.TargetVector); LeaveWays(bus, d.UnitList); bus.Commands.MoveSimple.Invoke(d);
    }
    static void MoveC(EcsEventBus bus, MoveComplexData d, [CallerMemberName] string by = "")
    {
        if (!directNow && (Held(d.UnitList, by) || Refused(d.UnitList, d.TransportBehavior == TransportBehaviorEnum.LoadInTransport, by))) return; Ordered(d.UnitList, d.TargetVector, by); GunsGo(d.UnitList, d.TargetVector); TripDriven(d.UnitList, d.TargetVector, by); bus.Commands.MoveComplex.Invoke(d);
    }
    // who gave each unit its last order, only while the server wants the list of units (CommanderDirect.cs)
    static void Ordered(Il2CppSystem.Collections.Generic.IReadOnlyList<int> list, Vector3 to, string by)
    {
        if (directNow || llm?.Box.Units != true || by == nameof(Send)) return; var l = list?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null) for (int i = 0; i < l.Count; i++) lastOrder[l[i]] = (by, Time.unscaledTime, to);
    }
    // Osama 24 Dec 2026: "so why is it failing? is it because there's another command that overrides it?" Yes. A group drive (MoveComplex: rides with their squads, SAMs) is kept by the game's MoveComplexSystem, which sends each of its
    // units to the drive's target again whenever that unit has no order left (UnitGroupHasNoCommands, ForceMoveToTarget). A squad that got out stayed in it: match g56, squad 276 was sent to a building 41 away, walked on 100 to where
    // its ride had been going and only then turned round. So before a single order (MoveSimple), a stop, a reverse or a resupply the unit leaves the drive
    static bool wayOff; static int wayLogs;
    static bool LeaveWay(EcsEventBus bus, int u)
    {
        if (wayOff || !entByUid.TryGetValue(u, out var e) || !e.IsAlive) return false;
        try
        {
            if (!NativeEcs.Compiled<Il2CppBrokenArrow.MissionEditor.Components.MoveComplexComponent>()) { wayOff = true; Log("group drives cannot be read: units stay in them"); return false; }
            if (!e.Has<Il2CppBrokenArrow.MissionEditor.Components.MoveComplexComponent>()) return false;
            var way = NativeEcs.Read<Il2CppBrokenArrow.MissionEditor.Components.MoveComplexComponent>(e).WayData; var l = way?.Units; int n = l?.Count ?? 0, left = n;
            // only out of the list. The game's cancel order (CancelUnitCommands) as well was wrong: match g57, squad 246 got the same leg 8 times in 95 s and never left its building; the likely cause is that it took the new order away too
            if (l != null) { long me = Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e); for (int i = l.Count - 1; i >= 0; i--) { var o = l[i]; if (Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref o) == me) l.RemoveAt(i); } left = l.Count; }
            if (left == n) return false; if (Few(wayLogs++, 12)) Log($"unit {u} leaves group drive {way.WayID}: {n} units in it, {left} after"); return true;
        }
        catch (Exception x) { wayOff = true; Log("units cannot be taken out of a group drive: " + (x.InnerException ?? x)); return false; }
    }
    static void LeaveWays(EcsEventBus bus, Il2CppSystem.Collections.Generic.IReadOnlyList<int> list)
    {
        if (!AiRules.LeaveGroupDrive.On(plusNow) || wayOff) return; var l = list?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null) for (int i = 0; i < l.Count; i++) if (!Aboard(l[i])) LeaveWay(bus, l[i]);
    }
    static (float soft, float at) Reaches(int u) { int id = unitIdOf.GetValueOrDefault(u); float soft = Mathf.Clamp(AiFacts.SoftRange(id), 250f, 450f); return (soft, Mathf.Clamp(Math.Max(AiFacts.AtRange(id), soft), 250f, 700f)); }
    static bool InCover(int u, Vector3 p) => garrisoned.Contains(u) || Trees(p);
    static bool Healing(Bot b, int u) => b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || notes.GetValueOrDefault(u) == "FallBack";
    // the tripwire: a squad on foot of the LLM's team moves by Send alone (CommanderSquad.cs), or gets into a vehicle. Anything else is taken out of the order and counted; the count has to be 0. true: nobody is left in the order
    static bool Refused(Il2CppSystem.Collections.Generic.IReadOnlyList<int> list, bool board, string by)
    {
        if (gateOff || list == null || by == nameof(Send)) return false;
        try
        {
            var l = list.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l == null || l.Count == 0) return false;
            for (int i = l.Count - 1; i >= 0; i--)
            {
                int u = l[i]; Bot b = null; foreach (var o in bots) if (OnFoot(o, u)) { b = o; break; } if (b == null) continue; if (board) { onWay[u] = (Time.unscaledTime + 30f, true); continue; } l.RemoveAt(i); S(b, "rule_bypass"); if (Few(gateLogs++, 200)) Log($"bot {b.Uid} t={Time.unscaledTime - b.BattleAt:0}: BYPASS {by} moved squad {u} without a decision, dropped");
            }
            return l.Count == 0;
        }
        catch (Exception e) { gateOff = true; Log("gate off: " + (e.InnerException ?? e)); return false; }
    }
    static CoverPath Ways()
    {
        var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return null;
        if (paths == null || pathsMap != map.Pointer) { pathsMap = map.Pointer; paths = new CoverPath((x, z) => CoverType(new Vector3(x, 0f, z))); } return paths;
    }
    static float OpenWay(Vector3 a, Vector3 b) => Ways()?.Open(a.x, a.z, b.x, b.z) ?? 0f;

    // the check: a squad outside cover with an enemy known within 500 for more than 10 s, logged once per case with the last order it had
    static readonly Dictionary<int, (float since, bool told)> exposed = new();
    static void Rules(Bot b, float now)
    {
        if (!AiRules.SquadMinds.On(b.Group.Plus)) return;
        foreach (var u in b.Infantry)
        {
            if (!b.Units.ContainsKey(u) || Aboard(u)) { exposed.Remove(u); continue; } var p = PosOf(u); if (p == Vector3.zero) continue; S(b, "rule_seconds"); float enemy;
            if (InCover(u, p) || Healing(b, u) || (enemy = HopEnemy(b, p, now)) > 500f) { exposed.Remove(u); continue; } S(b, "rule_exposed_seconds");
            if (!exposed.TryGetValue(u, out var x)) exposed[u] = (now, false); else if (!x.told && now - x.since > 10f) { exposed[u] = (x.since, true); S(b, "rule_broken"); if (Few(ruleLogs++, 150)) { var o = lastOrder.GetValueOrDefault(u); Log($"bot {b.Uid} t={now - b.BattleAt:0}: RULE broken: squad {u} 10 s in the open, enemy {enemy:0}, task {notes.GetValueOrDefault(u)}, last order {o.by ?? "none"} {(o.by == null ? "" : $"{now - o.at:0} s ago, {Flat(o.to, p):0} to go")}"); } }
        }
    }
}
