// FA Commander: recon in front, short-range AA with the group, squads that do not sit still. From what Osama saw in the first two LLM test matches, 22 Dec 2026:
//  - "you need to be buying recon at the start of the game to lead the columns right now both AI just send transports and go to zones basically blind, I'm talking
//    recon helo or vehicles" -> Scouts: a recon-tab vehicle or helicopter goes ahead of the group, sees, and keeps its distance.
//  - "AA is placed too far behind" (measured: 1,900 behind its group), "there are no anti-helo AA, no manpads or SHORAD" -> FrontAa: 250 behind the group's vehicles.
//  - "there's a huge mass of forces here just idling. infantry need to push up if they're healthy and armed ... pushing to contact ... not suicidal but pushing to
//    contact to get information" -> PushUp: a squad left behind for a minute goes for the nearest zone or enemy; against a strong one it stops at 450.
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
    static int scoutLogs;
    static void Go(EcsEventBus bus, List<int> units, Vector3 to, float spread, int node) => MoveC(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
        TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = spread, LimitSpeed = false, UnitList = Ints(units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = node });

    static void Scouts(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        foreach (var u in b.Scouts.Keys.ToList()) if (!b.Units.ContainsKey(u)) b.Scouts.Remove(u);
        // the scouts go ahead of different groups, the strongest first
        // first where a group goes and nobody has looked for 30 s, and not where a scout of another bot already is
        bool Dark(int id) => !looked.TryGetValue((b.Side, id), out float t) || now - t > 30f;
        var goals = b.Army.Groups().Where(g => !bots.Any(o => o != b && o.TeamUid == b.TeamUid && o.Scouts.Values.Any(s => now - s.at < 60f && zones.Any(z => z != null && z.Data != null && z.Data.UID == g.Zone && Flat(s.to, z.transform.position) < 500f)))).DefaultIfEmpty(b.Group).OrderByDescending(g => Dark(g.Zone)).ThenByDescending(g => g.Value).Select(g => zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone)).Where(z => z != null).Distinct().ToList(); if (goals.Count == 0 || b.Scouts.Count == 0) return;
        var es = Known2(b).Where(e => now - e.T < 40f).ToList(); int n = 0;
        foreach (var u in b.Scouts.Keys.ToList())
        {
            var zone = goals[n % goals.Count]; var goal = zone.transform.position; bool ours = zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid; var ahead = b.EnemySpawn - goal; ahead.y = 0f; ahead = ahead.normalized; var side = new Vector3(-ahead.z, 0f, ahead.x);
            var (last, at) = b.Scouts[u]; bool heli = b.Units[u] == Role.Heli; float keep = heli ? 950f : 750f; n++; if (b.Retreating.ContainsKey(u)) continue;
            // past an open zone, further past one of ours; back along the way to our spawn until no known enemy is near
            var want = goal + ahead * (ours ? 800f : 300f) + side * ((n % 2 == 0 ? -1 : 1) * 200f); var back = (b.Spawn - want); back.y = 0f; float len = back.magnitude; back = back.normalized;
            for (float d = 0f; d < len - 200f && es.Any(e => Flat(e.At, want) < keep); d += 100f) want += back * 100f;
            var p = PosOf(u); bool tooNear = p != Vector3.zero && es.Any(e => Flat(e.At, p) < keep * 0.75f); if (now - last < (tooNear ? 5f : 18f) || (!tooNear && Flat(want, at) < 200f && now - last < 90f)) continue;
            b.Scouts[u] = (now, want); if (!heli && FindCover(want, 120f, new HashSet<long>(), out var c, out _, true, forestFirst: true) && Terrain(c) != 3) want = c;
            Go(bus, new List<int> { u }, want, 20f, -9140); Note(b, u, "Scout"); S(b, "scout_order"); if (scoutLogs++ < 24) Log($"bot {b.Uid}: scout {u} t={now - b.BattleAt:0} to {Flat(want, goal):0} from {zone.Data.HUDText}{(tooNear ? ", enemy near" : "")}");
        }
    }

    static List<Seen> Helos(Bot b) => helos.TryGetValue(b.Side, out var d) ? d.Values.ToList() : new List<Seen>();
    static readonly Dictionary<int, float> huntAt = new();
    // An enemy helicopter near our troops is hunted (Osama 23 Dec 2026: "I'm also just not seeing enough manpads", "theyre getting terrorirzed by one helocopter"). Match g14: a
    // Ka-52 stood 300-480 from the front for two minutes; the Stingers (range 900-1,000) stood 830-1,340 from it and no order moved them: not one shot. The nearest three go to
    // 600 from it, in cover on our side.
    static bool HuntHelo(EcsEventBus bus, Bot b, TaskForce tf, float now)
    {
        var p = Vector3.zero; foreach (var u in tf.Units) if (!Aboard(u)) { p = PosOf(u); if (p != Vector3.zero) break; } if (p == Vector3.zero) return false;
        var h = Helos(b).Where(e => now - e.T < 12f && Flat(e.At, p) < 1900f && TeamGroups(b).Any(o => o.WaveValue > 0f && Flat(new Vector3(o.WaveX, 0f, o.WaveZ), e.At) < 1300f)).OrderBy(e => Flat(e.At, p)).FirstOrDefault(); if (h == null) return false; float d = Flat(h.At, p);
        int nearer = 0; foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var f in o.Forces) if (f != tf && f.Front && f.Units.Count > 0) { var q = PosOf(f.Units[0]); if (q != Vector3.zero && Flat(q, h.At) < d) nearer++; } if (nearer >= 3) return false;
        int id = tf.Units[0]; if (now - huntAt.GetValueOrDefault(id, -99f) < 9f) return true; huntAt[id] = now; tf.OrderedAt = now; if (d < 650f) return true;
        var back = b.Spawn - h.At; back.y = 0f; var mix = ((p - h.At).normalized * 2f + back.normalized); mix.y = 0f; var want = h.At + mix.normalized * 600f; want.y = p.y; if (FindCover(want, 80f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3) want = s;
        var foot = tf.Units.Where(b.Infantry.Contains).ToList(); var cars = tf.Units.Where(u => !b.Infantry.Contains(u)).ToList(); tf.Aim = want;
        if (foot.Count > 0 && cars.Count > 0 && foot.Any(Aboard)) Ride(bus, b, cars, p + (want - p).normalized * Math.Min(Flat(p, want), 150f), 120f, foot);
        else { if (foot.Count > 0) { foreach (var u in foot) { b.Cover.Remove(u); var at = PosOf(u); if (Flat(at, want) < 200f || !HopTo(bus, b, u, -9143, at, want, false, now)) Go(bus, new List<int> { u }, want, 15f, -9143); } foreach (var u in foot) try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { } } else Go(bus, cars, want, 20f, -9143); }
        foreach (var u in tf.Units) Note(b, u, "HuntHelo"); S(b, "hunt_helo"); if (scoutLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: AA {string.Join(",", tf.Units)} goes for an enemy helicopter {d:0} away"); return true;
    }
    // Only the MANPADS squad stays short-range AA (Osama 23 Dec 2026: "look at all these wasteful units in the back"). Match g18: every unit of its purchase counted as AA, so the
    // anti-tank squad in the spare seats and the empty ride stood behind the group (9 rides for 200-400 s). Once everybody is out they join the group's fighters.
    static int freeLogs;
    static void FreeRides(Bot b, TaskForce tf, float now)
    {
        if (now - tf.AirEnd < 30f && tf.Units.Any(u => b.Infantry.Contains(u) && b.Units[u] == Role.AA)) return;   // it got out only for a plane: the ride takes it on
        foreach (var u in tf.Units) if (tf.Mates.TryGetValue(unitIdOf.GetValueOrDefault(u), out var r)) b.Units[u] = r;
        var aa = tf.Units.Where(u => b.Units[u] == Role.AA).ToList(); var rest = tf.Units.Where(u => b.Units[u] != Role.AA).ToList(); if (rest.Count == 0) return;
        if (aa.Count > 0 && (tf.OrderedAt < 0f || tf.Units.Any(Aboard) || (now - tf.OrderedAt < 45f && aa.Any(u => Flat(PosOf(u), tf.Aim) > 300f)))) return;
        foreach (var u in rest) tf.Units.Remove(u); var f = new TaskForce { Kind = Role.Inf, StageAt = now }; f.Units.AddRange(rest); b.Forces.Add(f); S(b, "aa_ride_joins_group", rest.Count);
        if (freeLogs++ < 40) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {string.Join(",", rest.Select(u => b.Units[u] + " " + u))} came with AA squad {string.Join(",", aa)}, joins the group");
    }
    // the ride comes back for its MANPADS squad when the group has moved on
    static void CallRide(Bot b, TaskForce tf, Vector3 want)
    {
        if (tf.Units.Any(u => !b.Infantry.Contains(u))) return; var far = tf.Units.Where(u => !Aboard(u) && Flat(PosOf(u), want) > 700f).ToList(); if (far.Count == 0) return;
        if (!b.HomeT.TryGetValue(far[0], out int car) || !b.Units.TryGetValue(car, out var r) || r is not (Role.Transport or Role.Ifv) || aboard.ContainsValue(car) || b.Retreating.ContainsKey(car) || b.Pickup.Values.Any(v => v.t == car) || Posted(b, car) || Flat(PosOf(car), PosOf(far[0])) > 900f) return;
        foreach (var f in b.Forces) f.Units.Remove(car); Leave(b, car); tf.Units.Add(car); S(b, "aa_ride_called");
    }
    static void FrontAa(EcsEventBus bus, Bot b, TaskForce tf, Vector3 front, float now)
    {
        tf.Units.RemoveAll(u => !b.Units.ContainsKey(u)); if (tf.Units.Count == 0) return;
        // SLAMRAAM: its radar works only when it stands (match g18: bought as front AA it never left the spawn, the radar keeper stopped each drive). It parks like the other standing radars
        if (tf.Units.Any(b.StaticRadar.Contains)) { tf.Front = false; tf.FrontSlot = true; tf.Home = false; tf.OrderedAt = -99f; tf.Side = 0; S(b, "front_aa_static"); return; }
        FreeRides(b, tf, now); if (tf.Units.Count == 0) return;
        // the AA is shared out over the groups, the strongest first
        var gs = b.Army.Groups().Where(g => g.Value > 0f).OrderByDescending(g => g.Value).ToList(); var g = gs.Count == 0 ? b.Group : gs[Math.Max(0, b.Forces.Where(f => f.Front && f.Units.Count > 0).ToList().IndexOf(tf)) % gs.Count]; var c = g.WaveValue > 0f ? new Vector3(g.WaveX, front.y, g.WaveZ) : g.MusterX != 0f ? new Vector3(g.MusterX, front.y, g.MusterZ) : front;
        if (HuntHelo(bus, b, tf, now)) return; bool manpads = tf.Units.Any(b.Infantry.Contains); int no = b.Forces.Where(f => f.Front && f.Units.Count > 0 && f.Units.Any(b.Infantry.Contains) == manpads).ToList().IndexOf(tf);
        if (tf.Side == 0) tf.Side = manpads ? (no % 3 == 0 ? 30 : no % 3 == 1 ? 260 : -260) : rng.Next(60, 160) * (rng.Next(2) == 0 ? 1 : -1); var dir = b.Spawn - c; dir.y = 0f; float len = dir.magnitude; dir = dir.normalized; var want = c + dir * Math.Min(manpads ? 120f : 250f, len * 0.5f) + new Vector3(-dir.z, 0f, dir.x) * tf.Side;
        if (tf.OrderedAt > 0f && (now - tf.OrderedAt < (manpads ? 45f : 12f) || Flat(tf.Aim, want) < (manpads ? 350f : 200f))) return; tf.Aim = want; tf.OrderedAt = now; tf.Home = true; CallRide(b, tf, want);
        var squads = tf.Units.Where(b.Infantry.Contains).ToList(); var cars = tf.Units.Where(u => !b.Infantry.Contains(u)).ToList();
        if (FindCover(want, 100f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3) want = s;
        if (squads.Count > 0 && cars.Count > 0 && squads.Any(u => Aboard(u) || Flat(PosOf(u), want) > 500f)) Ride(bus, b, cars, want, 120f, squads);
        else if (squads.Count > 0) foreach (var u in squads) { b.Cover.Remove(u); CoverRoute(bus, b, u, -600, want, now); }
        else Go(bus, cars, want, 25f, -9141);
        foreach (var u in tf.Units) Note(b, u, "FrontAA"); S(b, "front_aa");
    }

    // Helicopters with air-to-air missiles (Osama 22 Dec 2026: "AA helos should be bought at the start, for some reason the AI buys them later and then has them fly
    // low so they never made it to the front line"). Match g8: bought at 9 s, but the common helicopter rule sent them low to the zone being defended, 2,500 behind
    // the front, at a quarter of the scouts' speed. They fly high to 200 behind the group's front and meet enemy helicopters seen within 1,800 of it; back from
    // known short-range AA; low only on station while a long-range SAM is known within 1,800.
    static readonly Dictionary<int, (float at, Vector3 to, bool low)> aaFlight = new();
    static void AaHelis(EcsEventBus bus, Bot b, Vector3 front, float now)
    {
        foreach (var u in b.AaHelis.ToList())
        {
            if (!b.Units.ContainsKey(u)) { b.AaHelis.Remove(u); aaFlight.Remove(u); continue; } foreach (var f in b.Forces) f.Units.Remove(u); if (b.Retreating.ContainsKey(u)) { aaFlight.Remove(u); continue; }
            var p = PosOf(u); if (p == Vector3.zero) continue; var g = Lead(b); var c = g.WaveValue > 0f ? new Vector3(g.WaveX, front.y, g.WaveZ) : g.MusterX != 0f ? new Vector3(g.MusterX, front.y, g.MusterZ) : front; var back = b.Spawn - c; back.y = 0f; back = back.normalized;
            var es = Known2(b).Where(e => now - e.T < 40f).ToList(); var prey = Helos(b).Where(e => Flat(e.At, c) < 1800f).OrderBy(e => Flat(e.At, p)).FirstOrDefault();
            var want = prey != null ? prey.At + (p - prey.At).normalized * Math.Min(800f, Flat(p, prey.At)) : c + back * 200f + new Vector3(-back.z, 0f, back.x) * (u % 2 == 0 ? 120f : -120f); want.y = front.y;
            for (int k = 0; k < 14 && es.Any(e => Flat(e.At, want) < (e.Role == AiUnit.SRSAM ? 900f : 700f)); k++) want += back * 150f;
            // match g16: 12 lost, 7 of them to rifles, machine guns and autocannons over the front: 700 from every known ground enemy (their missiles reach 1,000), away at once when
            // one is within 550, and to the repair at 85 % health
            if (b.Hp.GetValueOrDefault(u, 1f) < 0.85f) { aaFlight.Remove(u); SendToDepot(bus, b, u, now, false); S(b, "aa_heli_hurt"); if (scoutLogs++ < 120) Log($"bot {b.Uid}: AA helicopter {u} at {b.Hp[u]:P0} health: to the repair"); continue; }
            bool close = es.Any(e => Flat(e.At, p) < 550f);
            bool low = Flat(p, want) < 500f && es.Any(e => e.Role == AiUnit.LRSAM && Flat(e.At, p) < 1800f); bool known = aaFlight.TryGetValue(u, out var last);
            if (known && low == last.low && (now - last.at < (close ? 5f : 8f) || (!close && (now - last.at < 45f && Flat(last.to, want) < 200f)))) continue; aaFlight[u] = (now, want, low); var ids = Ints(new List<int> { u });
            if (!known || low != last.low) try { bus.Commands.ChangeAltitudeCommand.Invoke(new AltitudeChangeData { UnitsUIDs = ids, Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = !low, PlanesToHigh = true }); } catch (Exception e) { Err("aa helicopter altitude", e); }
            MoveC(bus, new MoveComplexData { TargetVector = want, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded,
                ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9142 });
            Note(b, u, "AaHeli"); S(b, "aa_heli_order"); if (scoutLogs++ < 80) Log($"bot {b.Uid}: AA helicopter {u} t={now - b.BattleAt:0} {(low ? "low" : "high")} to {(prey != null ? "meet an enemy helicopter" : "the front")}, {Flat(p, want):0} away, {Flat(want, c):0} from its group");
        }
    }

    // No squad idles (Osama 24 Dec 2026: "the infantry are stagnant, the ones that aren't at the front lines just sit in the back, they should be pushing up and filling out the front line or pushing the enemy"). Until then only a squad
    // left behind by its group pushed on, after 2 to 3 minutes. Now every rifle and launcher squad on foot that has stood for 12 s with no known enemy in its own range: towards the nearest enemy or zone that is not ours, however far,
    // from cover to cover. His rule at 02:35: "if they are full health and not going back to rearm or repair, they must slowly move BUILDING TO BUILDING to push until contact, SLOWLY": one building at a time, 12 s in each, no sprint
    // but over an open gap; not under 85 % health or 25 % ammunition. Contact = a known enemy in its own range, somebody aims at it, or stress. Where the enemy is stronger it stops at 80 % of its range and fires from there. Rifles reach 250, machine guns 300 to 400 (table values): a squad that stops 330 or 450 short, as until now, never fires. One squad stays in a middle zone of ours, none in those at home; missile teams keep their high places (Watch) until 60 s without a target
    // Match g66, squad by squad: 232 stood in one building for 140 s and 231 for 150 s, 580 from the enemy (45 of open ground allowed), 240, 244 and 236 for 40 to 55 s after each order: a squad waits 20 s in a building, up to 60 s for
    // the others to get into cover, keeps the end of its old route, and 30 s after the order its group called it back. None of that holds for a squad that pushes (pushing)
    static readonly Dictionary<int, (Vector3 at, float since)> idleAt = new(); static readonly Dictionary<int, float> pushing = new(); static int pushLogs;
    static bool Pushes(int u, float now) => pushing.TryGetValue(u, out float t) && now - t < 90f;
    // the next building on the way: up to 340 ahead, at least 35 nearer to the target, with little open ground before it; trees when there is none
    static bool NextCover(Bot b, int u, Vector3 p, Vector3 to, float keep, bool near, out Vector3 spot, out bool house, float now)
    {
        spot = p; house = false; MenOf(u); var taken = new HashSet<long>(); Shut(taken, now); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (k, c) in o.Cover) if (k != u) taken.Add(Cell(c.at)); float far = Flat(p, to), top = float.MaxValue; var dir = to - p; dir.y = 0f; dir = dir.normalized;
        foreach (bool trees in new[] { false, true })
        {
            foreach (float step in new[] { 90f, 150f, 210f, 270f, 340f })
            {
                foreach (float turn in new[] { 0f, 0.6f, -0.6f })
                {
                    if (step > far + 40f) continue; var q = p + new Vector3(dir.x * Mathf.Cos(turn) - dir.z * Mathf.Sin(turn), 0f, dir.x * Mathf.Sin(turn) + dir.z * Mathf.Cos(turn)) * step;
                    if (!FindCover(q, 60f, taken, out var s, out string kind, false, forestFirst: trees) || kind.Contains("building") == trees) continue; float left = Flat(s, to), open = OpenWay(p, s); if (left > far - 35f || left < keep || Flat(p, s) < 30f || near && open > (trees ? 60f : 160f)) continue;
                    float cost = open + 0.3f * Flat(p, s); if (cost < top) { top = cost; spot = s; house = !trees; }
                }
                if (top < float.MaxValue) return true;
            }
        }
        return false;
    }
    static float Reach(int u) { int id = unitIdOf.GetValueOrDefault(u); float r = AiFacts.SoftRange(id); if (r <= 0f) r = AiFacts.AtRange(id); return r <= 0f ? 250f : Mathf.Clamp(r, 200f, 450f); }
    static void PushUp(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        var es = Known(b, now).Where(e => e.Age < 60f).ToList(); foreach (var u in idleAt.Keys.Where(u => b.Infantry.Contains(u) && Aboard(u)).ToList()) { idleAt.Remove(u); pushing.Remove(u); } int sent = 0;
        foreach (var u in b.Infantry.ToList())
        {
            if (Aboard(u) || !b.Units.TryGetValue(u, out var role) || role is not (Role.Inf or Role.AT or Role.Recon)) continue; var p = PosOf(u); if (p == Vector3.zero) continue;
            if (!idleAt.TryGetValue(u, out var idle) || Flat(idle.at, p) > 40f) { idleAt[u] = (p, now); continue; }
            float reach = Reach(u); if (now - idle.since < 12f || pushing.TryGetValue(u, out float told) && now - told < 12f || sent >= 4 || runIn.ContainsKey(u) || now - fled.GetValueOrDefault(u, -99f) < 40f || b.Retreating.ContainsKey(u) || aimedAt.ContainsKey(u) || b.Watch.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.Raid?.Men.Contains(u) == true || (onWay.TryGetValue(u, out var way0) && now < way0.until) || Contact(b, u, p, now)) continue;
            if (b.Hp.GetValueOrDefault(u, 1f) < 0.85f || StressOf(u) > 0) { S(b, "push_waits_hurt"); continue; }
            var home = zones.FirstOrDefault(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && ShareOf(b, z) >= AiOps.HomeEnd && Flat(z.transform.position, p) < 300f);
            if (home != null && !bots.Any(o => o.TeamUid == b.TeamUid && o.Infantry.Any(q => q != u && !Aboard(q) && Flat(PosOf(q), home.transform.position) < 300f))) continue;
            float ammo = AmmoPct(bus, u); if (ammo >= 0f && ammo < 25f) { S(b, "push_waits_ammo"); continue; }
            Vector3 to = Vector3.zero; float best = 99999f; int id = 0;
            foreach (var z in zones) if (z != null && z.Data != null && (z.CapturedBy == null || z.CapturedBy.UID != b.TeamUid) && Flat(z.transform.position, p) < best) { best = Flat(z.transform.position, p); to = z.transform.position; id = z.Data.UID; }
            foreach (var e in es) { var q = new Vector3(e.X, p.y, e.Z); if (Flat(q, p) < best) { best = Flat(q, p); to = q; id = 900; } }
            if (id == 0) continue; float there = AiOps.EnemyAt(es, to.x, to.z, 500f), mine = b.Garrison.Keys.Where(q => Flat(PosOf(q), p) < 400f).Sum(q => b.Value.GetValueOrDefault(q)) + b.Army.Groups().Where(g => Flat(new Vector3(g.WaveX, p.y, g.WaveZ), to) < 900f).Sum(g => g.WaveValue);
            float stop = there > 1.2f * mine ? 0.8f * reach : id == 900 ? 0.55f * reach : 0f; if (best <= stop + 60f) continue; var goal = to + (p - to).normalized * stop;
            // beside the others, not on the same spot (match g7: 28 apart)
            var way = (p - to).normalized; goal += new Vector3(-way.z, 0f, way.x) * ((u % 2 == 0 ? 1 : -1) * (40f + u % 5 * 45f));
            sent++; b.Garrison[u] = pushing[u] = now; b.Cover.Remove(u); hops.Remove(u); foreach (var g in b.Army.G) if (g.Wave.Remove(u)) g.Peak = Math.Max(0f, g.Peak - b.Value.GetValueOrDefault(u)); idleAt[u] = (p, now); S(b, "push_up");
            bool next = NextCover(b, u, p, to, 0.9f * stop, HopEnemy(b, p, now) < 700f, out var spot, out bool house, now) && HopTo(bus, b, u, -700 - id, p, spot, house, now); if (!next) { S(b, "push_no_next_cover"); CoverRoute(bus, b, u, -700 - id, goal, now); } Note(b, u, "PushUp");
            if (pushLogs++ < 150) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} pushes towards {(id == 900 ? "a known enemy" : zones.First(z => z != null && z.Data != null && z.Data.UID == id).Data.HUDText)}, {best:0} away: {(next ? $"next {(house ? "building" : "trees")} {Flat(p, spot):0}" : "no cover ahead, by route")} ({there:0} known there, {mine:0} with it)");
        }
        // an anti-tank team in a building with nothing to shoot at for 90 s goes on with its group
        foreach (var (u, w) in b.Watch.ToList())
        {
            bool team = MissileTeam(u); if (w.Recon || w.HidAt >= 0f || team && !HasTeam(b, w.Zone, u) && zones.Any(z => z != null && z.Data != null && z.Data.UID == w.Zone && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && ShareOf(b, z) >= AiOps.HomeEnd)) continue; float r = (team ? 1.05f : 1.3f) * AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)); if (es.Any(e => Flat(new Vector3(e.X, 0f, e.Z), w.At) < r)) { w.QuietSince = now; continue; }
            if (w.QuietSince < 0f) w.QuietSince = now; if (now - w.QuietSince < (team ? 60f : 45f)) continue; b.Watch.Remove(u); b.NoWatch[u] = now + 120f; S(b, "watch_quiet_moves_on");
        }
    }
}
