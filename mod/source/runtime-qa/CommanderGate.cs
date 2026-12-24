// FA Commander, the LLM's team only: one gate for every order that moves a squad (Osama 23 Dec 2026, 23:24: "how are you enforcing these rules? are these guidelines?"). Ten parts of the commander move squads (attack, hold,
// watch, left behind, out of a vehicle, AA ...). Each had the cover rules on its own, and one was always forgotten: matches g45-g51. Now all of them give their order here, and one that breaks a rule is not sent:
//  0. "I also again watched infantry run OUT of a building when fighting a vehicle instead of staying in the building and fighting" (24 Dec 2026, 02:38): a squad in a building with an enemy in its weapon range, or that somebody
//     shoots at, stays there, whoever sends it (Contact). It may go on when nobody has shot at it for 30 s and the enemy has stood in its range for 90 s: then they cannot see each other.
//     Shot at from beyond its own range it leaves by the far side (Flee, CommanderFlee.cs).
//     Takes fire outside a building: only into the nearest one (CommanderUnderFire.cs), no other order until it is inside.
//  1. "leaving their cover": from a building or trees, with an enemy known within 700, only into a building or trees behind at most 45 of open ground; while no enemy is in its range up to 160 to a building and 60 to trees.
//  2. "they NEVER fight while in the open": outside, with an enemy within its own range (300-600) or somebody aiming at it, only to a building or trees; else it is sent to the nearest one at once.
// Not held back: a squad that falls back or goes to be healed (from a building only when nobody shoots at it), one that gets into a vehicle beside it, and squads aboard. Rules(): once a second, what is broken all the same, with the order it came from.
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
        if (Refused(bus, d.UnitList, d.TargetVector, d.AtDestination == NodeAtDestinationAction.UnloadAndEnterSingleBuilding, false, by)) return; LeaveWays(bus, d.UnitList); bus.Commands.MoveSimple.Invoke(d);
    }
    static void MoveC(EcsEventBus bus, MoveComplexData d, [CallerMemberName] string by = "")
    {
        if (Refused(bus, d.UnitList, d.TargetVector, false, d.TransportBehavior == TransportBehaviorEnum.LoadInTransport, by)) return; bus.Commands.MoveComplex.Invoke(d);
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
            if (left == n) return false; if (wayLogs++ < 12) Log($"unit {u} leaves group drive {way.WayID}: {n} units in it, {left} after"); return true;
        }
        catch (Exception x) { wayOff = true; Log("units cannot be taken out of a group drive: " + (x.InnerException ?? x)); return false; }
    }
    static void LeaveWays(EcsEventBus bus, Il2CppSystem.Collections.Generic.IReadOnlyList<int> list)
    {
        if (!plusNow || wayOff) return; var l = list?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null) for (int i = 0; i < l.Count; i++) if (!Aboard(l[i])) LeaveWay(bus, l[i]);
    }
    // a fight from where it stands: an enemy seen in the last 20 s in the squad's own range (against vehicles that of its launcher too), somebody aims at it, or stress
    static (float soft, float at) Reaches(int u) { int id = unitIdOf.GetValueOrDefault(u); float soft = Mathf.Clamp(AiFacts.SoftRange(id), 250f, 450f); return (soft, Mathf.Clamp(Math.Max(AiFacts.AtRange(id), soft), 250f, 700f)); }
    static readonly Dictionary<int, (float since, float hit)> contactOf = new();
    static bool Contact(Bot b, int u, Vector3 p, float now)
    {
        var (soft, at) = Reaches(u); if (now - lastFire.GetValueOrDefault(u, -99f) < 30f) return true;   // match g70: squad 108 was sent over 120 of open ground 5 s after a tank had shot at it, because the tank stood outside the squad's own range
        bool near = false;
        foreach (var e in Known2(b)) if (now - e.T < 20f && e.Type is not (8 or 16)) { float d = Flat(e.At, p); if (d < (e.Type == 2 ? soft : at)) near = true; }
        bool hit = aimedAt.ContainsKey(u) || StressOf(u) > 0; bool known = contactOf.TryGetValue(u, out var c); if (!near && !hit) { if (known && now - c.hit < 10f) return true; contactOf.Remove(u); return false; }
        contactOf[u] = c = (known ? c.since : now, hit ? now : known ? c.hit : -99f); return now - c.hit < 30f || now - c.since < 90f;
    }
    static bool InCover(int u, Vector3 p) => garrisoned.Contains(u) || Trees(p);
    static bool Healing(Bot b, int u) => b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || notes.GetValueOrDefault(u) == "FallBack";
    static bool Refused(EcsEventBus bus, Il2CppSystem.Collections.Generic.IReadOnlyList<int> list, Vector3 to, bool enter, bool board, string by)
    {
        if (gateOff || list == null) return false;
        try
        {
            var l = list.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l == null || l.Count == 0) return false; float now = Time.unscaledTime;
            for (int i = 0; i < l.Count; i++)
            {
                int u = l[i]; Bot b = null; foreach (var o in bots) if (o.Group.Plus && o.Infantry.Contains(u)) { b = o; break; } if (b == null || Aboard(u)) continue;
                if (runIn.ContainsKey(u) && by != nameof(GoIn)) { S(b, "under_fire_other_order"); if (l.Count == 1) return true; continue; }
                // hurt and shot at: it stays in its building until nobody has shot at it for 10 s, then it goes to be healed. Match g70: squad 115 left its building for the depot while a BMP-3 shot at it
                if (garrisoned.Contains(u) && by is not (nameof(Flee) or nameof(GoIn)) && Healing(b, u)) { if (now - lastFire.GetValueOrDefault(u, -99f) < 10f) { S(b, "heals_later"); if (l.Count == 1) return true; continue; } }
                if (Healing(b, u) || by is nameof(Flee) or nameof(GoIn) || coverBroken) { bound.Remove(u); lastOrder[u] = (by, now, to); continue; } var p = PosOf(u); if (p == Vector3.zero) continue;
                if (!board && by != nameof(EnterNow) && Bound(u, p, now)) { S(b, "keeps_to_its_cover"); if (l.Count == 1) return true; continue; }   // one cover at a time (CommanderHouses.cs)
                lastOrder[u] = (by, now, to); if (Flat(p, to) < 30f && !enter) continue;
                if (garrisoned.Contains(u) && !(enter && Flat(p, to) < 40f) && Contact(b, u, p, now)) { S(b, "stays_in_its_building"); if (gateLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} stays in its building and fights, {by} wanted it {Flat(p, to):0} away"); if (l.Count == 1) return true; continue; }
                if (board) { bool beside = false; for (int k = 0; k < l.Count; k++) if (l[k] != u && Flat(PosOf(l[k]), p) < 60f) beside = true; if (beside) continue; }
                plusNow = true; MenOf(u); bool cover = InCover(u, p), into = enter || CoverType(to) is 2 or 3; if (into && !cover && !board && l.Count == 1 && Flat(p, to) < 350f) bound[u] = (to, now + 8f + Flat(p, to) / 3f, enter);
                float enemy = HopEnemy(b, p, now); if (enemy > 700f && !aimedAt.ContainsKey(u) || Flat(p, to) < 30f) continue;
                if (cover) { if (into && OpenWay(p, to) <= (enemy <= Reach(u) ? 45f : enter || CoverType(to) == 3 ? 160f : 60f)) continue; }
                else { int id = unitIdOf.GetValueOrDefault(u); if (into || !aimedAt.ContainsKey(u) && enemy > Mathf.Clamp(Math.Max(AiFacts.SoftRange(id), AiFacts.AtRange(id)), 300f, 600f)) continue; }
                S(b, "gate_refused"); if (gateLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: gate: {by} may not send squad {u} {Flat(p, to):0} {(into ? "to other cover" : "into the open")}, it is {(cover ? "in cover" : "in the open")}, enemy {enemy:0}");
                if (!cover) { justOut.Add(u); if (by != nameof(NeverInTheOpen)) NeverInTheOpen(bus, b, u, now); } if (l.Count == 1) return true;
            }
        }
        catch (Exception e) { gateOff = true; Log("gate off: " + (e.InnerException ?? e)); }
        return false;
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
        if (!b.Group.Plus) return;
        foreach (var u in b.Infantry)
        {
            if (!b.Units.ContainsKey(u) || Aboard(u)) { exposed.Remove(u); continue; } var p = PosOf(u); if (p == Vector3.zero) continue; S(b, "rule_seconds"); float enemy;
            if (InCover(u, p) || Healing(b, u) || (enemy = HopEnemy(b, p, now)) > 500f) { exposed.Remove(u); continue; } S(b, "rule_exposed_seconds");
            if (!exposed.TryGetValue(u, out var x)) exposed[u] = (now, false); else if (!x.told && now - x.since > 10f) { exposed[u] = (x.since, true); S(b, "rule_broken"); if (ruleLogs++ < 150) { var o = lastOrder.GetValueOrDefault(u); Log($"bot {b.Uid} t={now - b.BattleAt:0}: RULE broken: squad {u} 10 s in the open, enemy {enemy:0}, task {notes.GetValueOrDefault(u)}, last order {o.by ?? "none"} {(o.by == null ? "" : $"{now - o.at:0} s ago, {Flat(o.to, p):0} to go")}"); } }
        }
    }
}
