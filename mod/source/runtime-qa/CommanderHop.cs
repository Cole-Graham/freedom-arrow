// FA Commander: squads go from cover to cover. TEST BRANCH ONLY, LLM's team only (Osama 23 Dec 2026, thread 1567745029781454889): "infantry need to sit in cover more,
// right now infantry charge through the open rather than hopping between buildings".
// Seven matches: 145 squads lost, 66 % while they moved outside, 27 % while they stood outside, 4 % in a building. CoverRoute gave its points as one queue, so a squad ran past
// each building without a stop. Now one leg at a time along the chain of covers with the shortest open gaps (CoverPath.cs). It goes into each building; near the enemy it waits there until it is calm and nobody
// aims at it. (Until match g32 it ran past every building with no enemy known within 1,000, and one leg could be 260 of open field.)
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
    sealed class Hop { public int Zone, Legs, Late; public Vector3 End, At; public bool EndIn, In, Last, Bare, Again; public float OrderedAt, ArrivedAt = -1f, BesideAt = -1f; }
    static readonly Dictionary<int, Hop> hops = new(); static int hopLogs; static bool hopOff;
    const int WatchHop = -77;   // on its way to a watch post
    const float HopNear = 1000f;   // table units; an enemy known closer than this: stop in each cover

    // from CoverRoute; false = the old queued route
    static bool HopTo(EcsEventBus bus, Bot b, int u, int zone, Vector3 p, Vector3 end, bool endIn, float now)
    {
        if (hopOff || !b.Group.Plus || coverBroken) return false;
        if (hops.TryGetValue(u, out var cur) && Flat(cur.End, end) < 250f && !cur.Last) { end = cur.End; endIn = cur.EndIn; }   // about the same place: no new way
        // never turned round between two covers: it finishes the leg, then goes for the new place
        if (cur != null && cur.ArrivedAt < 0f && now - cur.OrderedAt < 60f && notes.GetValueOrDefault(u) != "FallBack") { if (Flat(cur.End, end) > 5f) cur.Last = false; cur.Zone = zone; cur.End = end; cur.EndIn = endIn; b.Cover[u] = (zone, end); S(b, "hop_leg_finished_first"); return true; }
        // on a leg that still leads there: only the end changes. Every new order began the route again from where the squad was, mostly in the open (g29: nearly all legs were "leg 1")
        if (hops.TryGetValue(u, out var on) && !on.Last && (on.ArrivedAt >= 0f ? Flat(p, end) > 90f : Flat(on.At, end) < Flat(p, end) - 20f)) { on.Zone = zone; on.End = end; on.EndIn = endIn; b.Cover[u] = (zone, end); S(b, "hop_route_kept"); return true; }
        var h = new Hop { Zone = zone, End = end, EndIn = endIn, OrderedAt = now }; hops[u] = h; b.Cover[u] = (zone, end); S(b, "hop_route");
        if (Fights(b, u, p, zone, now)) { h.At = p; h.In = garrisoned.Contains(u); h.ArrivedAt = now; S(b, "stays_and_fights"); return true; }   // it is in a building with an enemy in range: the new order waits
        if (zone != WatchHop && !Pushes(u, now) && Settled(b, u, p, end, 150f, now)) { h.At = p; h.In = true; h.ArrivedAt = now; h.Last = Flat(p, end) < 150f; S(b, h.Last ? "settled_here" : "settled_first"); return true; }
        Leg(bus, b, u, h, p, HopEnemy(b, p, now), now); return true;
    }
    // Osama 23 Dec 2026, 22:13: "infantry still don't use buildings or at least move building to building". Matches g42 and g44: every squad hopped, but none settled. 41-49 % of the time in a building, 42 % walking in the open;
    // squad 94 made 12 hops in 3 1/2 min between a building and a forest 100 away, because the attack's target changed every few seconds. So a squad stays 20 s at least in a building it has entered, does not leave it
    // for a place within 150, finishes each leg, waits 12 s in each building with an enemy near (4 before), and does not go back to a cover it left in the last 90 s
    static readonly Dictionary<int, (Vector3 at, float since)> insideAt = new(); static readonly Dictionary<int, List<(Vector3 at, float t)>> leftAt = new();
    static bool Settled(Bot b, int u, Vector3 p, Vector3 to, float near, float now)
    {
        if (!garrisoned.Contains(u) || notes.GetValueOrDefault(u) == "FallBack") return false; float since = insideAt.TryGetValue(u, out var i) && Flat(i.at, p) < 60f ? i.since : now; return now - since < 20f || Flat(p, to) < near || now - since < 60f && OthersOut(b, u, p, now);
    }
    static void WasIn(int u, Vector3 at, float now) { if (!leftAt.TryGetValue(u, out var l)) leftAt[u] = l = new(); l.RemoveAll(x => now - x.t > 90f || Flat(x.at, at) < 30f); l.Add((at, now)); }
    // Osama 23 Dec 2026: "infantry are standing next to buildings and fighting rather than using them, this is the priority to fix". Match g35: with an enemy within 450 our squads were outside half of the time. One went
    // 13 times out of the same building and back in 110 s: 4 s inside, out for the next leg with the enemy 430 away, shot at, back in.
    // A squad in a building with an enemy seen in the last 15 s within its range stays and fires from there: 30 s when it attacks (Press, or its group's zone), 90 s else; and 30 s after somebody aimed at it. Then it
    // takes one leg. Not when its group falls back
    static readonly Dictionary<int, float> fightsSince = new(), shotAt = new();
    static bool Fights(Bot b, int u, Vector3 p, int zone, float now)
    {
        if (aimedAt.ContainsKey(u) || StressOf(u) > 0) shotAt[u] = now; if (garrisoned.Contains(u) && notes.GetValueOrDefault(u) != "FallBack") return Contact(b, u, p, now); if (!garrisoned.Contains(u) && !Trees(p) || notes.GetValueOrDefault(u) == "FallBack") { fightsSince.Remove(u); return false; }   // trees are cover too
        int id = unitIdOf.GetValueOrDefault(u); float reach = Mathf.Clamp(0.95f * Math.Max(AiFacts.SoftRange(id), AiFacts.AtRange(id)), 300f, 600f); bool near = false; foreach (var e in Known2(b)) if (now - e.T < 15f && Flat(e.At, p) < reach) { near = true; break; }
        if (!near) { fightsSince.Remove(u); return shotAt.TryGetValue(u, out float hit) && now - hit < 10f; }
        if (!fightsSince.TryGetValue(u, out float since)) fightsSince[u] = since = now; bool attack = zone == -800 || zone > 0 && b.Army.G[b.Army.Of(u)].Zone == zone;
        return now - since < (attack ? 30f : 90f) || shotAt.TryGetValue(u, out float at) && now - at < 30f && now - since < 150f;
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
                if (garrisoned.Contains(u)) { var ip = PosOf(u); if (ip != Vector3.zero && (!insideAt.TryGetValue(u, out var ia) || Flat(ia.at, ip) > 60f)) insideAt[u] = (ip, now); } else if (insideAt.Remove(u, out var gone)) WasIn(u, gone.at, now);
                if (!hops.TryGetValue(u, out var h)) continue;
                // another order took over (rides, watch posts, repair, helicopter hunt, anti-tank positions)
                if (!b.Units.ContainsKey(u) || Aboard(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.Watch.ContainsKey(u) && h.Zone != WatchHop || !b.Cover.TryGetValue(u, out var c) || c.zone != h.Zone || c.at != h.End) { hops.Remove(u); continue; }
                var p = PosOf(u); if (p == Vector3.zero) continue; bool inside = garrisoned.Contains(u), there = inside && Flat(p, h.At) < 110f || !h.In && Flat(p, h.At) < 30f;
                // beside the building and not in it: told once more after 6 s, then that building is left out
                if (h.ArrivedAt < 0f && h.In && !inside && Flat(p, h.At) < 45f && StoodFor(u, p, now) >= 2f)   // standing: until match g70 a squad with 40 still to run counted as beside it and was sent to the next building
                {
                    if (h.BesideAt < 0f) h.BesideAt = now;
                    else if (now - h.BesideAt > 6f)
                    {
                        S(b, h.Again ? "hop_door_shut" : "hop_enter_again"); if (h.Again)
                        {   // the door of the building it was sent to: that order is over, it takes the next cover. Match g49: two anti-tank teams were sent to the same shut door every 13 s and stood in the open beside it for 2 and 8 1/2 min
                            ShutAt(h.At, now); if (Flat(h.At, h.End) < 60f) { hops.Remove(u); b.Cover.Remove(u); if (b.Watch.Remove(u)) b.NoWatch[u] = now + 120f; stillAt[u] = (p, now - 10f, -99f, default); S(b, "hop_end_shut"); if (hopLogs++ < 260) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} cannot get into its building, looks for another"); continue; }
                        }
                        if (h.Again) { Leg(bus, b, u, h, p, HopEnemy(b, p, now), now); continue; }
                        h.Again = true; h.BesideAt = now; EnterNow(bus, u, h.At); continue;
                    }
                }
                if (h.ArrivedAt < 0f && !there)
                {
                    if (now - h.OrderedAt < 30f + Flat(p, h.At) / 2.5f) continue; if (h.In && Flat(p, h.At) < 45f) ShutAt(h.At, now);
                    S(b, "hop_leg_late"); if (++h.Late >= 3) { hops.Remove(u); b.Cover.Remove(u); continue; }   // no way there: the next order starts again
                }
                if (h.ArrivedAt < 0f) h.ArrivedAt = now;
                if (h.Last) { hops.Remove(u); S(b, inside ? "hop_done_in_building" : "hop_done"); continue; }   // stays there; b.Cover holds its place
                if (Fights(b, u, p, h.Zone, now)) { S(b, "fights_from_building"); continue; }
                float enemy = HopEnemy(b, p, now), waited = now - h.ArrivedAt; bool aimed = aimedAt.ContainsKey(u);
                if (!h.Bare && (waited < (inside ? enemy < HopNear || h.Zone <= -700 ? 12f : 3f : enemy < HopNear ? 4f : 1f) || (aimed || StressOf(u) > 0) && waited < 20f)) continue;   // no stop in the open
                if (inside && !Pushes(u, now) && waited < 45f && OthersOut(b, u, p, now)) { S(b, "covers_the_others"); continue; }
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
    // has an order to go to other cover, under 30 s old: it stands for a moment while its men come out of the door. Match g73: squad 101 was called back four times 3 to 5 s after it set out ("stood in the open")
    static bool Running(int u, float now) => hops.TryGetValue(u, out var h) && h.ArrivedAt < 0f && now - h.OrderedAt < 30f;
    static void Shelter(EcsEventBus bus, Bot b, float now)
    {
        if (!b.Group.Plus || coverBroken) return; int sent = 0; HashSet<long> taken = null;
        foreach (var u in b.Infantry.ToList())
        {
            if (!b.Units.ContainsKey(u) || Aboard(u) || garrisoned.Contains(u) || runIn.ContainsKey(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || (onWay.TryGetValue(u, out var way) && way.ride && now < way.until)) { stillAt.Remove(u); continue; }
            var p = PosOf(u); if (p == Vector3.zero) continue; if (!stillAt.TryGetValue(u, out var s)) s = (p, now, -99f, default); if (Flat(p, s.at) > 4f) s = (p, now, s.sent, s.to); stillAt[u] = s; bool hot = HopEnemy(b, p, now) < 500f;
            // in the trees it stays, unless a building it can enter is within 220 (120 with an enemy near); on its way from cover to cover it first gets 12 s. A watch post gets 8 s to settle
            bool trees = Trees(p); if (now - s.since < (b.Watch.ContainsKey(u) || Running(u, now) ? 8f : hot ? 1f : 3f) || now - s.sent < (hot ? 8f : 15f) || sent >= 3 || Bound(u, p, now) || trees && now - s.since < 12f && hops.TryGetValue(u, out var route) && !route.Last) continue;
            if (s.to != Vector3.zero && Terrain(s.to) == 3 && Flat(p, s.to) < 45f) { S(b, "building_shut"); ShutAt(s.to, now); taken = null; }
            if (taken == null) { taken = new(); Shut(taken, now); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var c in o.Cover.Values) taken.Add(Cell(c.at)); } stillAt[u] = (s.at, s.since, now, default); MenOf(u); if (!FindCover(p, trees ? hot ? 120f : 220f : 320f, taken, out var spot, out string kind) || trees && !kind.Contains("building")) { if (!trees) S(b, "no_cover_near"); stillAt[u] = (s.at, s.since, now, default); continue; } if (b.Watch.Remove(u)) b.NoWatch[u] = now + 60f;
            stillAt[u] = (s.at, s.since, now, spot); sent++; taken.Add(Cell(spot)); hops.Remove(u); b.Cover[u] = (b.Cover.TryGetValue(u, out var cv) ? cv.zone : -1, spot);
            MoveS(bus, new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
            S(b, "out_of_the_open"); if (shelterLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} stood in the open, goes to {kind} {Flat(p, spot):0} away");
        }
    }
    static CoverPath paths; static IntPtr pathsMap;
    static void Leg(EcsEventBus bus, Bot b, int u, Hop h, Vector3 p, float enemy, float now)
    {
        MenOf(u); var to = h.End; int kind = h.EndIn ? 3 : 0; h.Last = true; float open = 0f, gap = 0f; int stops = 1; var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData;
        if (map != null && Flat(p, h.End) > 60f)
        {
            Ways();
            var taken = new HashSet<long>(); Shut(taken, now); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (k, q) in hops) if (k != u) taken.Add(Cell(q.At));
            if (h.Legs > 0 && Trees(p)) WasIn(u, p, now); var left = leftAt.TryGetValue(u, out var lf) ? lf.Where(x => now - x.t < 90f && Flat(x.at, p) > 30f).ToList() : null;
            var way = paths.Route(p.x, p.z, h.End.x, h.End.z, h.EndIn, (x, z) => { var q = new Vector3(x, 0f, z); if (taken.Contains(Cell(q)) || RealHouses && HouseAt(q) is { } hq && taken.Contains(Cell(hq.At))) return true; if (left != null) foreach (var o in left) if (Flat(o.at, q) < 45f) return true; return false; }); var s = way[0]; stops = way.Count; open = s.Open; foreach (var w in way) gap = Math.Max(gap, w.Open);
            h.Last = Flat(new Vector3(s.X, 0f, s.Z), h.End) < 5f; if (!h.Last) { to = new Vector3(s.X, h.End.y, s.Z); kind = s.Kind; if (kind == 3 && RealHouses && HouseAt(to) is { } hs) to = new Vector3(hs.At.x, h.End.y, hs.At.z); }
        }
        // Osama 23 Dec 2026, 23:17: "I still see infantry who just charge from buildings at enemies leaving their cover and attacking enemies while standing in the open". Match g50: 16 times in 5 min a squad left its building with an
        // enemy within 600, 10 times towards him: after 30 s a leg of up to 100 of open ground was allowed. With an enemy known within 700 it leaves its cover only for a building or trees behind at most 45 of open ground
        // 24 Dec 2026 ("they must slowly move BUILDING TO BUILDING to push until contact"): with that limit squads waited for minutes in their building (match g66). With nobody in its own range up to 160 to a building, 60 to trees
        if (enemy < 700f && !(kind is 2 or 3 && open <= (enemy <= Reach(u) ? 45f : kind == 3 ? 160f : 60f)) && (garrisoned.Contains(u) || Trees(p)) && notes.GetValueOrDefault(u) != "FallBack") { h.At = p; h.In = garrisoned.Contains(u); h.Last = h.Bare = false; h.ArrivedAt = h.OrderedAt = now; S(b, "waits_too_open"); return; }
        // into every building on the way; only in the first 100 s with nobody known within 2,000 it runs past them
        h.Bare = kind == 0 && !h.Last; h.At = to; h.In = kind == 3 && (h.Last || enemy < 2000f || now - b.BattleAt > 100f); h.OrderedAt = now; h.ArrivedAt = h.BesideAt = -1f; h.Again = false; h.Legs++; fightsSince.Remove(u);
        MoveS(bus, new MoveSimpleData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false,   // into a building without stopping to fight at its wall
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",   // in a building: it shoots from there and does not run out after a target
            AtDestination = h.In ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        if (open > 45f && !(b.SprintAt.TryGetValue(u, out var st) && now - st < 20f)) { b.SprintAt[u] = now; try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { } }   // quickly over the gap
        S(b, kind == 3 ? "hop_building" : kind == 2 ? "hop_forest" : "hop_open"); if (open > 150f) S(b, "hop_long_gap");
        if (hopLogs++ < 200) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} leg {h.Legs}: {Flat(p, to):0} to {(kind == 3 ? "a building" : kind == 2 ? "forest" : "open ground")}, {open:0} of it open; {Flat(to, h.End):0} left, {stops} leg(s) to go, longest gap {gap:0}; nearest known enemy {enemy:0}");
    }
    static void EnterNow(EcsEventBus bus, int u, Vector3 at) => MoveS(bus, new MoveSimpleData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }),
        AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = NodeAtDestinationAction.UnloadAndEnterSingleBuilding });
    static void ShutAt(Vector3 at, float now) { for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) noEntry[Cell(at + new Vector3(20f * x, 0f, 20f * z))] = now + 90f; }
}
