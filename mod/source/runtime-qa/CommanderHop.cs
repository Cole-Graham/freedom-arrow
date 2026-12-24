// FA Commander: squads go from cover to cover. TEST BRANCH ONLY, LLM's team only (Osama 23 Dec 2026, thread 1567745029781454889): "infantry need to sit in cover more,
// right now infantry charge through the open rather than hopping between buildings".
// Seven matches: 145 squads lost, 66 % while they moved outside, 27 % while they stood outside, 4 % in a building. CoverRoute gave its points as one queue, so a squad ran past
// each building without a stop. Now one leg at a time: the cover that brings it forward with the least open ground on the way. Near the enemy it goes into the building,
// waits until it is calm and nobody aims at it, and takes the next leg; far from him it goes on at once.
// 23 Dec 18:26 ("the AI really need to prioritize putting infantry in buildings and hopping from buidling (or forest) to building"): the map's type 1, taken for hedgerows until then, is Vegetation: it covers
// most of the map and gives nothing (sight cost and damage as in the open). Match g29: 71 % of the way on foot led over it and 11 of 14 squads lost on foot stood on it. Only buildings and forest count now.
using System.Collections.Generic;
using System.Linq;
using System;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppNetworkCommon.Enums.Common;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class Hop { public int Zone, Legs, Late; public Vector3 End, At; public bool EndIn, In, Last, Bare; public float OrderedAt, ArrivedAt = -1f; }
    static readonly Dictionary<int, Hop> hops = new(); static int hopLogs; static bool hopOff;
    const float Reach = 260f;      // the longest leg
    const float HopNear = 1000f;   // table units; an enemy known closer than this: stop in each cover

    // from CoverRoute; false = the old queued route
    static bool HopTo(EcsEventBus bus, Bot b, int u, int zone, Vector3 p, Vector3 end, bool endIn, float now)
    {
        if (hopOff || !b.Group.Plus || coverBroken) return false;
        // on a leg that still leads there: only the end changes. Every new order began the route again from where the squad was, mostly in the open (g29: nearly all legs were "leg 1")
        if (hops.TryGetValue(u, out var on) && !on.Last && (on.ArrivedAt >= 0f ? Flat(p, end) > 90f : Flat(on.At, end) < Flat(p, end) - 20f)) { on.Zone = zone; on.End = end; on.EndIn = endIn; b.Cover[u] = (zone, end); S(b, "hop_route_kept"); return true; }
        var h = new Hop { Zone = zone, End = end, EndIn = endIn, OrderedAt = now }; hops[u] = h; b.Cover[u] = (zone, end); S(b, "hop_route"); Leg(bus, b, u, h, p, HopEnemy(b, p, now), now); return true;
    }
    static float HopEnemy(Bot b, Vector3 p, float now) { float d = 9999f; foreach (var e in Known2(b)) if (now - e.T < 60f) d = Math.Min(d, Flat(e.At, p)); return d; }
    static int StressOf(int u)
    {
        try { return entByUid.TryGetValue(u, out var e) && e.IsAlive && NativeEcs.Compiled<StressComponent>() && e.Has<StressComponent>() ? NativeEcs.Field<StressComponent, byte>(e, "CurrentStressLevel") : 0; } catch { return 0; }
    }
    // every second
    static void Hops(EcsEventBus bus, Bot b, float now)
    {
        if (hopOff || !b.Group.Plus) return; int legs = 0;
        try
        {
            foreach (var u in b.Infantry.ToList())
            {
                if (!hops.TryGetValue(u, out var h)) continue;
                // another order took over (rides, watch posts, repair, helicopter hunt, anti-tank positions)
                if (!b.Units.ContainsKey(u) || Aboard(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.Watch.ContainsKey(u) || !b.Cover.TryGetValue(u, out var c) || c.zone != h.Zone || c.at != h.End) { hops.Remove(u); continue; }
                var p = PosOf(u); if (p == Vector3.zero) continue; bool inside = garrisoned.Contains(u), there = inside && Flat(p, h.At) < 60f || !h.In && Flat(p, h.At) < 30f;
                if (h.ArrivedAt < 0f && !there)
                {
                    if (now - h.OrderedAt < 25f + Flat(p, h.At) / 3f) continue;
                    S(b, "hop_leg_late"); if (++h.Late >= 3) { hops.Remove(u); b.Cover.Remove(u); continue; }   // no way there: the next order starts again
                }
                if (h.ArrivedAt < 0f) h.ArrivedAt = now;
                if (h.Last) { hops.Remove(u); S(b, inside ? "hop_done_in_building" : "hop_done"); continue; }   // stays there; b.Cover holds its place
                float enemy = HopEnemy(b, p, now), waited = now - h.ArrivedAt; bool aimed = aimedAt.ContainsKey(u);
                if (!h.Bare && (enemy < HopNear && waited < 4f || (aimed || StressOf(u) > 0) && waited < 20f)) continue;   // no stop in the open
                if (legs++ >= 3) continue; Leg(bus, b, u, h, p, enemy, now);
            }
        }
        catch (Exception e) { hopOff = true; hops.Clear(); Log("cover to cover off, queued routes again: " + (e.InnerException ?? e)); }
    }
    // Osama 23 Dec 2026: "infantry should never be hanging out in the open, there is a massive cover bonus between buildings vs open, infantry should either be in cover or moving to cover". Every second: a squad
    // on foot that has stood for 3 s outside a building and forest goes to the nearest building within 320, else the nearest forest (g28: 27 % of the time standing was outside)
    // A squad that was sent into a building and stands beside it 15 s later could not get in (full or destroyed): nobody is sent there for 90 s (match g31: one squad was sent to the building next to it 11 times)
    static readonly Dictionary<long, float> noEntry = new();
    static void Shut(HashSet<long> taken, float now) { foreach (var (k, t) in noEntry) if (t > now) taken.Add(k); }
    static readonly Dictionary<int, (Vector3 at, float since, float sent, Vector3 to)> stillAt = new(); static int shelterLogs;
    static void Shelter(EcsEventBus bus, Bot b, float now)
    {
        if (!b.Group.Plus || coverBroken) return; int sent = 0; HashSet<long> taken = null;
        foreach (var u in b.Infantry.ToList())
        {
            if (!b.Units.ContainsKey(u) || Aboard(u) || garrisoned.Contains(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.Watch.ContainsKey(u) || (onWay.TryGetValue(u, out var way) && way.ride && now < way.until)) { stillAt.Remove(u); continue; }
            var p = PosOf(u); if (p == Vector3.zero) continue; if (!stillAt.TryGetValue(u, out var s)) s = (p, now, -99f, default); if (Flat(p, s.at) > 4f) s = (p, now, s.sent, s.to); stillAt[u] = s; if (now - s.since < 3f || now - s.sent < 15f || sent >= 3 || Terrain(p) == 2) continue;
            if (s.to != Vector3.zero && Terrain(s.to) == 3 && Flat(p, s.to) < 45f) { S(b, "building_shut"); for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) noEntry[Cell(s.to + new Vector3(20f * x, 0f, 20f * z))] = now + 90f; taken = null; }
            if (taken == null) { taken = new(); Shut(taken, now); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var c in o.Cover.Values) taken.Add(Cell(c.at)); } stillAt[u] = (s.at, s.since, now, default); if (!FindCover(p, 320f, taken, out var spot, out string kind)) { S(b, "no_cover_near"); continue; }
            stillAt[u] = (s.at, s.since, now, spot); sent++; taken.Add(Cell(spot)); hops.Remove(u); b.Cover[u] = (b.Cover.TryGetValue(u, out var cv) ? cv.zone : -1, spot);
            bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
            S(b, "out_of_the_open"); if (shelterLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} stood in the open, goes to {kind} {Flat(p, spot):0} away");
        }
    }
    static void Leg(EcsEventBus bus, Bot b, int u, Hop h, Vector3 p, float enemy, float now)
    {
        bool near = enemy < HopNear; float left = Flat(p, h.End); var to = h.End; int kind = h.EndIn ? 3 : 0; h.Last = true;
        var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData;
        if (map != null && left > 90f)
        {
            // progress towards the end less the open ground on the way: in reach of the enemy 1 of open ground costs as much as 1 of progress
            float weight = near ? 1f : 0.4f, best = left <= 180f ? left - weight * Open(map, p, h.End) : float.MinValue; if (best == float.MinValue) h.Last = false; bool found = best > float.MinValue;
            var taken = new HashSet<long>(); Shut(taken, now); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (k, q) in hops) if (k != u) taken.Add(Cell(q.At));
            for (float dx = -Reach; dx <= Reach; dx += 20f)
                for (float dz = -Reach; dz <= Reach; dz += 20f)
                {
                    var q = new Vector3(p.x + dx, p.y, p.z + dz); float d = Flat(p, q); if (d < 45f || d > Reach) continue; float gain = left - Flat(q, h.End); if (gain < 30f) continue;
                    int t = (int)Pixel(map, q).TerrainData; if (t is not (2 or 3) || taken.Contains(Cell(q))) continue;
                    float s = gain - (t == 3 ? 0f : 15f); if (s <= best) continue; s -= weight * Open(map, p, q); if (s <= best) continue;
                    best = s; to = q; kind = t; found = true; h.Last = false;
                }
            if (!found) { to = p + (h.End - p).normalized * Math.Min(120f, left); kind = 0; S(b, "hop_no_cover"); if (CrossesWater(p, h.End)) { to = h.End; kind = h.EndIn ? 3 : 0; h.Last = true; } }
        }
        h.Bare = kind == 0 && !h.Last; h.At = to; h.In = kind == 3 && (near || h.Last); h.OrderedAt = now; h.ArrivedAt = -1f; h.Legs++;
        bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = h.Last ? RulesOfEngagementEnum.Aggressive : RulesOfEngagementEnum.Retaliate, Queue = false,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = h.Last && !h.In ? new AggressiveRadiusData(150, 150, 0) : new AggressiveRadiusData(0, 0, 0), GroupName = "",   // in a building: it shoots from there and does not run out after a target
            AtDestination = h.In ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        S(b, kind == 3 ? "hop_building" : kind == 2 ? "hop_forest" : "hop_open");
        if (hopLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} leg {h.Legs}: {Flat(p, to):0} to {(kind == 3 ? "a building" : kind == 2 ? "forest" : "open ground")}, {Flat(to, h.End):0} left, nearest known enemy {enemy:0}");
    }
    // open ground on the straight line; water counts four times
    static float Open(Il2CppBrokenArrow.Client.Ecs.Navigation.MapMetaData map, Vector3 a, Vector3 q)
    {
        float d = Flat(a, q), o = 0f; for (float s = 10f; s < d; s += 15f) { int t = (int)Pixel(map, Vector3.Lerp(a, q, s / d)).TerrainData; if (t is not (2 or 3)) o += t == 5 ? 60f : 15f; }
        return o;
    }
}
