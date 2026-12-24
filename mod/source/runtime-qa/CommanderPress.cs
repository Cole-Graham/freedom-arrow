// FA Commander, the LLM's team only (BattleGroup.Plus, test branch): clear the zone, then take ground (Osama 22 Dec 2026, after match g7: "the AI is still too
// passive and focused on just capturing points. It needs to be pushing and taking ground ... its just sitting in buildings defending (often times not even
// capturing the zone because the enemy is sitting in the opposite end)"). In that match both teams stood inside Bravo for 232 s and Alpha for 217 s.
// Every order pass (6 s) for a group whose wave has reached its zone:
//  - Clear: it is stronger there than what is known (1.25 times at that spot, 1.1 with the general's "push") -> squads go into cover beside the weakest enemy position in the zone, then right up to it, two
//    thirds from the sides, tanks and IFVs to where they can fire at it, missile teams camp in high places and give fire (CommanderWatch.cs).
//  - Sweep: the game says an enemy is inside but nobody sees it -> squads search the far half of the zone.
//  - Advance: the zone is ours and nobody near -> the line goes forward in hops of 200 towards the next zone, up to 800, and back when the enemy is stronger.
// Measured, not blind (Osama: "obviously he shouldn't be indiscriminately pushing but it should be more like a measured aggression"): only units over 60 % health
// go, at least three and worth 300; the next hop waits until two thirds have arrived; a push that has cost a quarter of its strength stops for 45 s.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class PressState { public int Zone = -1; public float Ahead, Began, Pause; public Vector3 Dir; public readonly Dictionary<int, (float at, Vector3 to)> Units = new(); }
    static readonly Dictionary<BattleGroup, PressState> press = new(); static int pressLogs;
    static Vector3 LineCentre(Bot b, ObjectiveZoneScript z) => (press.TryGetValue(b.Group, out var s) && s.Zone == z.Data.UID) || b.Army.Groups().Any(g => press.TryGetValue(g, out s) && s.Zone == z.Data.UID) ? z.transform.position + s.Dir * s.Ahead : z.transform.position;

    static void Press(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        var g = b.Group; if (!press.TryGetValue(g, out var s)) press[g] = s = new(); var zone = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone);
        if (zone == null) return; if (s.Zone != g.Zone) { s.Zone = g.Zone; s.Ahead = s.Began = 0f; s.Units.Clear(); }
        var goal = zone.transform.position; var c = new Vector3(g.WaveX, goal.y, g.WaveZ); if (g.WaveValue <= 0f || Flat(c, goal) > 700f + s.Ahead) return;
        bool push = g.Command != null && now - b.BattleAt < g.Command.Until && g.Command.Stance is "push" or "attack", ours = zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid, inside = EnemyIn(b, zone);
        var units = g.Wave.Where(u => b.Units.ContainsKey(u) && !Aboard(u) && !saving.ContainsKey(u) && !b.Retreating.ContainsKey(u) && !b.Watch.ContainsKey(u) && !b.DropAt.ContainsKey(u) && b.Hp.GetValueOrDefault(u, 1f) >= 0.6f).ToList(); if (now < s.Pause || units.Count < 3 || g.WaveValue < 300f) return;
        if (s.Began < g.WaveValue) s.Began = g.WaveValue; if (g.WaveValue < 0.75f * s.Began) { s.Pause = now + 45f; s.Began = 0f; S(b, "press_paused"); if (pressLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: a quarter of the push at {zone.Data.HUDText} is lost, holds for 45 s"); return; }
        var near = Known2(b).Where(e => now - e.T < 45f && e.Type is not (8 or 16) && (Flat(e.At, goal) < 700f || Flat(e.At, c) < 700f)).ToList(); float enemy = near.Sum(e => e.Cost), mine = 0f;
        foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (u, r) in o.Units) if (r is Role.Armor or Role.Ifv or Role.Inf or Role.AT && !Aboard(u)) { var p = PosOf(u); if (p != Vector3.zero && (Flat(p, goal) < 800f || Flat(p, c) < 600f)) mine += o.Value.GetValueOrDefault(u); }
        if (near.Count > 0)
        {
            // One enemy position at a time: the weakest one in the zone, ours within 650 of it against what stands within 300 of it. Until match g9 all enemies within
            // 700 of the zone counted, so with the defenders spread over the zone nobody went in ("the AI seems too scared to push infantry OFF the caps, it seems to
            // just hit the edge of the cap and stop"; match g8: enemy squads on a zone, ours in 1.3 times the strength around it 27 % of the time). Against 1.7 times
            // our strength in all it still waits for a second group.
            var fighters = new List<(Vector3 at, float v)>(); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (u, r) in o.Units) if (r is Role.Armor or Role.Ifv or Role.Inf or Role.AT && !Aboard(u)) { var p = PosOf(u); if (p != Vector3.zero && Flat(p, goal) < 1200f) fighters.Add((p, o.Value.GetValueOrDefault(u))); }
            float Ours(Vector3 at) => fighters.Where(f => Flat(f.at, at) < 650f).Sum(f => f.v); float Theirs(Vector3 at) => near.Where(e => Flat(e.At, at) < 300f).Sum(e => e.Cost);
            var t = near.Where(e => Flat(e.At, goal) < 380f).OrderBy(e => Theirs(e.At) / Math.Max(1f, Ours(e.At))).ThenBy(e => Flat(e.At, c)).FirstOrDefault() ?? near.OrderBy(e => Flat(e.At, goal)).First();
            float local = Ours(t.At), against = Theirs(t.At); if (enemy > 1.7f * mine || local < (push ? 1.1f : 1.25f) * against) { if (mine < 0.9f * enemy && s.Ahead > 0f) { s.Ahead = Math.Max(0f, s.Ahead - 200f); foreach (var u in units) b.Cover.Remove(u); HoldLine(bus, b, units, zone, new(), now); S(b, "press_line_back"); }
                Barrage(bus, b, t.At, against, now); S(b, "press_too_weak"); return; }
            if (Barrage(bus, b, t.At, against, now)) { S(b, "press_waits_for_shells"); return; }
            var way = c - t.At; way.y = 0f; if (way.magnitude < 60f) { way = b.Spawn - t.At; way.y = 0f; } way = way.normalized; var side = new Vector3(-way.z, 0f, way.x); int n = 0, sent = 0; bool foot = near.Any(e => e.Type == 2 && Flat(e.At, t.At) < 250f);
            foreach (var u in units.OrderBy(u => u))
            {
                var p = PosOf(u); if (p == Vector3.zero || b.Units[u] is not (Role.Armor or Role.Ifv or Role.Inf or Role.AT)) continue; n++; if (Flat(p, t.At) > 1100f) continue;
                bool inf = b.Infantry.Contains(u); var tu = t; var wu = way;
                // a squad keeps its own target while somebody is known there: the weakest one changed with every pass, and the squads went to and fro (match g44)
                if (inf && s.Units.TryGetValue(u, out var was) && now - was.at < 120f && near.Where(e => Flat(e.At, was.to) < 200f).OrderBy(e => Flat(e.At, was.to)).FirstOrDefault() is { } same) { tu = same; wu = c - tu.At; wu.y = 0f; wu = wu.magnitude < 60f ? way : wu.normalized; }
                if (s.Units.TryGetValue(u, out var last) && (now - last.at < 18f || (now - last.at < (inf ? 60f : 45f) && Flat(last.to, tu.At) < 120f && Flat(p, tu.At) >= 220f))) continue;
                float atr = inf ? AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)) : 0f; float off = n % 3 == 0 ? 0f : (n % 3 == 1 ? 1 : -1) * (110f + n / 3 % 3 * 50f); bool close = Flat(p, tu.At) < 220f;
                if (inf && atr >= 450f && (!foot || MissileTeam(u))) AtCover(bus, b, u, tu.At);
                else if (inf) { if (!Storm(bus, b, u, p, close ? tu.At + (p - tu.At).normalized * 15f : tu.At + wu * 60f + side * off, now, close ? 45f : 90f)) { s.Units[u] = (now - 40f, tu.At); Note(b, u, "Press"); continue; } }   // first beside it, then all the way in
                else
                {   // against squads not closer than 350 (Osama: "they drive tanks into enemy infantry range")
                    float r = Mathf.Clamp((b.Units[u] == Role.AT ? 0.85f : 0.6f) * AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u)), foot ? 350f : 220f, 600f); if (Flat(p, t.At) < r && !inside) continue;
                    var q = t.At + way * r + side * off * 1.3f; Drive(bus, new List<int> { u }, new(), FindCover(q, 60f, new HashSet<long>(), out var cv, out _, true, forestFirst: true) && Terrain(cv) != 3 ? cv : q, 15f, -9150);
                }
                Sent(b, g, s, u, tu.At, now); sent++;
            }
            if (sent > 0) { S(b, "press_clear", sent); if (pressLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: clears {zone.Data.HUDText}: {sent} unit(s) go for an enemy {Flat(t.At, goal):0} from it, {local:0} against {against:0} there, {mine:0} against {enemy:0} in all{(push ? ", push" : "")}"); }
            return;
        }
        var next = zones.Where(z => z != null && z.Data != null && z != zone && (z.CapturedBy == null || z.CapturedBy.UID != b.TeamUid) && ShareOf(b, z) > ShareOf(b, zone) - 0.05f).OrderBy(z => Flat(z.transform.position, goal)).FirstOrDefault();
        var to = next != null ? next.transform.position : b.EnemySpawn; var dir = to - goal; dir.y = 0f; float len = dir.magnitude; dir = dir.normalized; var across = new Vector3(-dir.z, 0f, dir.x);
        if (inside || !ours)
        {   // nobody to be seen: search the far half
            int n = 0, sent = 0; foreach (var u in units.Where(b.Infantry.Contains).OrderBy(u => u))
            {
                n++; if (s.Units.TryGetValue(u, out var last) && now - last.at < 60f) continue; var p = PosOf(u); if (p == Vector3.zero || Flat(p, goal) > 900f) continue;
                var q = goal + dir * (80f + n % 3 * 70f) + across * ((n % 2 == 0 ? 1 : -1) * (40f + n / 2 % 3 * 70f)); Storm(bus, b, u, p, q, now); Sent(b, g, s, u, q, now); sent++;
            }
            if (sent > 0) { S(b, "press_sweep", sent); if (pressLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {sent} squad(s) search the far half of {zone.Data.HUDText}"); }
            return;
        }
        // ours and quiet: the line goes forward; the squad nearest the zone stays on it
        var here = goal + s.Dir * s.Ahead; int there = units.Count(u => Flat(PosOf(u), here) < 420f); if (there * 3 < units.Count * 2) return; float limit = Math.Min(800f, len - 350f); if (s.Ahead + 200f > limit) return;
        s.Dir = dir; s.Ahead += 200f;
        int keep = units.Where(b.Infantry.Contains).OrderBy(u => Flat(PosOf(u), goal)).FirstOrDefault(); var go = units.Where(u => u != keep && !MissileTeam(u)).ToList(); foreach (var u in go) { b.Cover.Remove(u); Sent(b, g, s, u, goal + dir * s.Ahead, now); }
        if (go.Count == 0) return; HoldLine(bus, b, go, zone, new(), now); S(b, "press_advance", go.Count);
        if (pressLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {zone.Data.HUDText} is quiet, the line of {go.Count} goes {s.Ahead:0} forward{(next != null ? " towards " + next.Data.HUDText : "")}");
    }
    static void Sent(Bot b, BattleGroup g, PressState s, int u, Vector3 to, float now)
    {
        s.Units[u] = (now, to); Note(b, u, "Press"); if (g.Last.TryGetValue(u, out var l)) g.Last[u] = (l.kind, l.zone, now);   // the plan does not send it back to the zone's middle
    }
    // a squad closes in: quickly to cover at or beside the point, and from there it attacks what it sees within 250
    static bool Storm(EcsEventBus bus, Bot b, int u, Vector3 p, Vector3 to, float now, float cover = 90f)
    {
        if (Fights(b, u, p, -800, now)) { S(b, "stays_and_fights"); return false; } if (Settled(b, u, p, to, 0f, now)) { S(b, "settled_first"); return false; }
        if (hops.TryGetValue(u, out var on) && on.ArrivedAt < 0f && now - on.OrderedAt < 60f) { S(b, "hop_leg_finished_first"); return false; }
        MenOf(u); var taken = new HashSet<long>(); Shut(taken, now); foreach (var o in bots) foreach (var c in o.Cover.Values) taken.Add(Cell(c.at)); var spot = FindCover(to, cover + 60f, taken, out var s, out string kind) ? s : to;
        if (kind == "") { S(b, "storm_no_cover_there"); return false; }   // it fires from where it is covered; tanks and IFVs go in over open ground
        if (Flat(p, spot) > 220f && HopTo(bus, b, u, -800, p, spot, kind.Contains("building"), now)) { S(b, "storm_through_cover"); return true; }   // from building to building until the last run
        hops.Remove(u); b.Cover[u] = (-800, spot);
        bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = kind.Contains("building") ? RulesOfEngagementEnum.Retaliate : RulesOfEngagementEnum.Aggressive, Queue = false, UnitList = Ints(new List<int> { u }),
            AggressiveRadius = kind.Contains("building") ? new AggressiveRadiusData(0, 0, 0) : new AggressiveRadiusData(250, 250, 0), GroupName = "", AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        if (Flat(p, spot) > 60f) try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { }
        return true;
    }
}
