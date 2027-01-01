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
        int away = AiRules.LookZone.On(b.Group.Plus) ? LookTrip(bus, b, zones, now) : -1;
        // the scouts go ahead of different groups, the strongest first
        // first where a group goes and nobody has looked for 30 s, and not where a scout of another bot already is
        bool Dark(int id) => !looked.TryGetValue((b.Side, id), out float t) || now - t > 30f;
        var goals = b.Army.Groups().Where(g => !bots.Any(o => o != b && o.TeamUid == b.TeamUid && o.Scouts.Values.Any(s => now - s.at < 60f && zones.Any(z => z != null && z.Data != null && z.Data.UID == g.Zone && Flat(s.to, z.transform.position) < 500f)))).DefaultIfEmpty(b.Group).OrderByDescending(g => Dark(g.Zone)).ThenByDescending(g => g.Value).Select(g => zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone)).Where(z => z != null).Distinct().ToList(); if (goals.Count == 0 || b.Scouts.Count == 0) return;
        var es = Known2(b).Where(e => now - e.T < 40f).ToList(); int n = 0;
        foreach (var u in b.Scouts.Keys.ToList())
        {
            if (u == away) continue; Drive(bus, b, u, goals[n % goals.Count], ++n, es, now);
        }
    }

    // one scout on its way: ahead of a group, or to a zone nobody has looked at. n: which one, for the side of the zone it goes to
    static void Drive(EcsEventBus bus, Bot b, int u, ObjectiveZoneScript zone, int n, List<Seen> es, float now)
    {
        var goal = zone.transform.position; bool ours = zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid; var ahead = b.EnemySpawn - goal; ahead.y = 0f; ahead = ahead.normalized; var side = new Vector3(-ahead.z, 0f, ahead.x);
        var (last, at) = b.Scouts[u]; bool heli = b.Units[u] == Role.Heli; float keep = (heli ? Tune.ScoutHeliKeep : Tune.ScoutKeep).For(b.Uid); if (b.Retreating.ContainsKey(u) || Locked(u) || Aside("scout_lead", b, u, "sent it ahead of the groups")) return;
        // past an open zone, further past one of ours; back along the way to our spawn until no known enemy is near
        var want = goal + ahead * (ours ? 800f : 300f) + side * ((n % 2 == 0 ? -1 : 1) * 200f); var back = (b.Spawn - want); back.y = 0f; float len = back.magnitude; back = back.normalized;
        for (float d = 0f; d < len - 200f && es.Any(e => Flat(e.At, want) < keep); d += 100f) want += back * 100f;
        var p = PosOf(u); bool tooNear = p != Vector3.zero && es.Any(e => Flat(e.At, p) < keep * 0.75f); if (now - last < (tooNear ? 5f : 18f) || (!tooNear && Flat(want, at) < 200f && now - last < 90f)) return;
        b.Scouts[u] = (now, want); if (!heli && FindCover(want, 120f, new HashSet<long>(), out var c, out _, true, forestFirst: true) && Terrain(c) != 3) want = c;
        Go(bus, new List<int> { u }, want, 20f, -9140); Note(b, u, "Scout"); S(b, "scout_order"); if (Few(scoutLogs++, 24)) Log($"bot {b.Uid}: scout {u} t={now - b.BattleAt:0} to {Flat(want, goal):0} from {zone.Data.HUDText}{(tooNear ? ", enemy near" : "")}");
    }

    // a zone nobody has looked at gets one scout of the team, look_zone 1 (Virgil V920; AiLook.cs has the why and the choice). One trip at a time for each side, no helicopter: it would go alone over his air defence. Each bot calls this for itself, the one whose
    // scout it is drives and ends it. Gives back the scout of this bot that is away, -1: none
    static readonly Dictionary<string, (float battle, AiLook look)> lookTrips = new(); static int lookTripLogs;
    static int LookTrip(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        bool on = Tune.LookZone.For(b.Uid) > 0f; if (!on && !lookTrips.ContainsKey(b.Side)) return -1; var team = bots.Where(o => o.TeamUid == b.TeamUid).ToList(); float began = team.Min(o => o.BattleAt);
        if (!lookTrips.TryGetValue(b.Side, out var x) || x.battle != began) lookTrips[b.Side] = x = (began, new AiLook()); var l = x.look; float age = now - began; if (!on) { if (l.On && l.Bot == b.Uid) { Log($"bot {b.Uid}: scout {l.Unit} t={age:0} called off its trip, look_zone is 0"); l.Stop(); } return -1; }
        if (l.On && l.Bot != b.Uid && bots.Any(o => o.Uid == l.Bot)) return -1;
        var open = zones.Where(z => z != null && z.Data != null).ToList();
        var places = open.Select(z => new AiLook.Place { Id = z.Data.UID, Points = ZoneValue(z), Owner = z.CapturedBy == null ? 0 : z.CapturedBy.UID == b.TeamUid ? 1 : -1, X = z.transform.position.x, Z = z.transform.position.z,
            Looked = looked.TryGetValue((b.Side, z.Data.UID), out float t) && t >= b.BattleAt ? (int)(now - t) : -1, Going = team.Any(o => o.Army.Groups().Any(g => g.Zone == z.Data.UID)) }).ToList();
        string name(int id) => open.FirstOrDefault(z => z.Data.UID == id)?.Data.HUDText ?? id.ToString();
        if (l.On)
        {
            int u = l.Unit, z = l.Zone; bool lives = b.Scouts.ContainsKey(u); var at = lives ? PosOf(u) : Vector3.zero; string how = l.End(age, places, lives, at == Vector3.zero ? null : (at.x, at.z));
            if (how != "")
            {
                S(b, how == "looked at" ? "look_trip_seen" : how == "lost" ? "look_trip_lost" : "look_trip_time_over"); if (how == "lost") S(b, "look_trip_lost_points", (int)l.Cost);
                if (Few(lookTripLogs++, 80)) Log($"bot {b.Uid}: scout {u} ({l.Cost:0} points) t={age:0} trip to {name(z)}, {how}: left at {l.Left:0}, {age - l.Left:0} s, {l.Way:0} to go at the start, nearest {l.Nearest:0}{(b.Retreating.ContainsKey(u) ? ", in repair" : "")}");
            }
        }
        else if (l.Start(age, places, team.Where(o => AiRules.LookZone.On(o.Group.Plus)).SelectMany(o => o.Scouts.Keys.Where(o.Units.ContainsKey).Select(u => (o, u, p: PosOf(u)))).Where(s => s.p != Vector3.zero)
            .Select(s => new AiLook.Scout { Unit = s.u, Bot = s.o.Uid, X = s.p.x, Z = s.p.z, Cost = s.o.Value.GetValueOrDefault(s.u), Drives = s.o.Units[s.u] != Role.Heli, Free = !s.o.Retreating.ContainsKey(s.u) && !Locked(s.u) }).ToList()))
        {
            var o = team.First(o => o.Uid == l.Bot); o.Scouts[l.Unit] = (-99f, Vector3.zero); S(o, "look_trip"); if (Few(lookTripLogs++, 80)) Log($"bot {o.Uid}: scout {l.Unit} ({l.Cost:0} points) t={age:0} leaves for {name(l.Zone)}, nobody has looked at it, {l.Way:0} to go");
        }
        if (!l.On || l.Bot != b.Uid) return -1;
        Drive(bus, b, l.Unit, open.First(z => z.Data.UID == l.Zone), 1, Known2(b).Where(e => now - e.T < 40f).ToList(), now); return l.Unit;
    }

    static List<Seen> Helos(Bot b) => helos.TryGetValue(b.Side, out var d) ? d.Values.ToList() : new List<Seen>();
    static readonly Dictionary<int, float> huntAt = new(), huntSeen = new();
    // An enemy helicopter near our troops is hunted (Osama 23 Dec 2026: "I'm also just not seeing enough manpads", "theyre getting terrorirzed by one helocopter"). Match g14: a
    // Ka-52 stood 300-480 from the front for two minutes; the Stingers (range 900-1,000) stood 830-1,340 from it and no order moved them: not one shot. The nearest three go to
    // 600 from it, in cover on our side.
    // Since 27 Dec 2026 with bounds (PlaneRules.HuntPlace): it stays when it reaches the helicopter from where it is, its place is away from known ground enemies and behind the wave (c), and a vehicle that gets near one goes back to its place
    static bool HuntHelo(EcsEventBus bus, Bot b, TaskForce tf, Vector3 c, float now)
    {
        if (tf.Units.All(u => Aside("aa_hunt", b, u, null))) return false;
        var p = Vector3.zero; foreach (var u in tf.Units) if (!Aboard(u)) { p = PosOf(u); if (p != Vector3.zero) break; } if (p == Vector3.zero) return false;
        float quiet = Tune.HuntQuiet.For(b.Uid), fresh = PlaneRules.HuntFresh(quiet); bool hunts = tf.Units.Any(u => notes.GetValueOrDefault(u) == "HuntHelo");
        bool Back(string stat) { if (hunts) { tf.OrderedAt = -99f; foreach (var u in tf.Units) Note(b, u, ""); S(b, stat); } return false; }   // FrontAa gives it its place at once
        var h = Helos(b).Where(e => now - e.T < fresh && Flat(e.At, p) < 1900f && TeamGroups(b).Any(o => o.WaveValue > 0f && Flat(new Vector3(o.WaveX, 0f, o.WaveZ), e.At) < 1300f)).OrderBy(e => Flat(e.At, p)).FirstOrDefault();
        if (h == null) return PlaneRules.HuntOver(quiet, hunts, now - tf.Units.Max(u => huntSeen.GetValueOrDefault(u, -99f))) && Back("hunt_helo_quiet"); foreach (var u in tf.Units) huntSeen[u] = h.T; float d = Flat(h.At, p);
        bool vehicle = tf.Units.Any(u => !b.Infantry.Contains(u) && b.Units[u] == Role.AA); var foes = Known2(b).Where(e => now - e.T < 40f && e.Type is 2 or 4).Select(e => (e.At.x, e.At.z)).ToList();
        if (vehicle && foes.Any(f => Flat(new Vector3(f.x, 0f, f.z), p) < PlaneRules.PullBack)) return Back("hunt_helo_pulled_back");
        int nearer = 0; foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var f in o.Forces) if (f != tf && f.Front && f.Units.Count > 0) { var q = PosOf(f.Units[0]); if (q != Vector3.zero && Flat(q, h.At) < d) nearer++; } if (nearer >= 3) return false;
        int id = tf.Units[0]; if (now - huntAt.GetValueOrDefault(id, -99f) < 9f) return true; huntAt[id] = now; float reach = tf.Units.Where(u => b.Units[u] == Role.AA).Select(u => AiFacts.HeliRange(unitIdOf.GetValueOrDefault(u))).DefaultIfEmpty(0f).Max(); if (reach <= 0f) reach = PlaneRules.HuntReach; if (d <= Tune.HuntReachShare.For(b.Uid) * reach) { tf.OrderedAt = now; S(b, "hunt_helo_in_reach"); return true; }
        float keep = (vehicle ? Tune.AaKeepVehicle : Tune.AaKeepFoot).For(b.Uid); if (!PlaneRules.HuntPlace(h.At.x, h.At.z, p.x, p.z, b.Spawn.x, b.Spawn.z, c.x, c.z, vehicle, reach, foes, keep, out float wx, out float wz)) { S(b, "hunt_helo_no_place"); return Back("hunt_helo_gives_up"); }
        tf.OrderedAt = now; var want = new Vector3(wx, p.y, wz); if (FindCover(want, 80f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 && !foes.Any(f => Flat(new Vector3(f.x, 0f, f.z), s) < keep)) want = s;
        var foot = tf.Units.Where(b.Infantry.Contains).ToList(); var cars = tf.Units.Where(u => !b.Infantry.Contains(u)).ToList(); tf.Aim = want;
        if (foot.Count > 0 && cars.Count > 0 && foot.Any(Aboard)) Ride(bus, b, cars, p + (want - p).normalized * Math.Min(Flat(p, want), 150f), 120f, foot);
        else { if (foot.Count > 0) foreach (var u in foot) { b.Cover.Remove(u); SetIntent(b, u, want, SquadPurpose.Advance, false, "HuntHelo", true); } else Go(bus, cars, want, 20f, -9143); }
        foreach (var u in tf.Units) Note(b, u, "HuntHelo"); S(b, "hunt_helo"); if (Few(scoutLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: AA {string.Join(",", tf.Units)} goes for an enemy helicopter {d:0} away"); return true;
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
        if (Few(freeLogs++, 40)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {string.Join(",", rest.Select(u => b.Units[u] + " " + u))} came with AA squad {string.Join(",", aa)}, joins the group");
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
        var gs = b.Army.Groups().Where(g => g.Value > 0f).OrderByDescending(g => g.Value).ToList(); var g = gs.Count == 0 ? b.Group : gs[Math.Max(0, b.Forces.Where(f => f.Front && f.Units.Count > 0).ToList().IndexOf(tf)) % gs.Count]; tf.Escorts = g.Part; var c = g.WaveValue > 0f ? new Vector3(g.WaveX, front.y, g.WaveZ) : g.MusterX != 0f ? new Vector3(g.MusterX, front.y, g.MusterZ) : front;
        if (HuntHelo(bus, b, tf, c, now)) return; bool manpads = tf.Units.Any(b.Infantry.Contains); int no = b.Forces.Where(f => f.Front && f.Units.Count > 0 && f.Units.Any(b.Infantry.Contains) == manpads).ToList().IndexOf(tf);
        if (tf.Side == 0) tf.Side = manpads ? (no % 3 == 0 ? 30 : no % 3 == 1 ? 260 : -260) : rng.Next(60, 160) * (rng.Next(2) == 0 ? 1 : -1); var dir = b.Spawn - c; dir.y = 0f; float len = dir.magnitude; dir = dir.normalized; var want = c + dir * Math.Min((manpads ? Tune.AaBehindFoot : Tune.AaBehindVehicle).For(b.Uid), len * 0.5f) + new Vector3(-dir.z, 0f, dir.x) * tf.Side;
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
            if (!b.Units.ContainsKey(u)) { b.AaHelis.Remove(u); aaFlight.Remove(u); continue; } foreach (var f in b.Forces) f.Units.Remove(u); if (Locked(u) || Aside("aa_heli", b, u, "kept it with the strongest group")) continue; if (b.Retreating.ContainsKey(u)) { aaFlight.Remove(u); continue; }
            var p = PosOf(u); if (p == Vector3.zero) continue; var g = Lead(b); var c = g.WaveValue > 0f ? new Vector3(g.WaveX, front.y, g.WaveZ) : g.MusterX != 0f ? new Vector3(g.MusterX, front.y, g.MusterZ) : front; var back = b.Spawn - c; back.y = 0f; back = back.normalized;
            var es = Known2(b).Where(e => now - e.T < 40f).ToList(); var prey = Helos(b).Where(e => Flat(e.At, c) < 1800f).OrderBy(e => Flat(e.At, p)).FirstOrDefault();
            var want = prey != null ? prey.At + (p - prey.At).normalized * Math.Min(800f, Flat(p, prey.At)) : c + back * 200f + new Vector3(-back.z, 0f, back.x) * (u % 2 == 0 ? 120f : -120f); want.y = front.y;
            float keep = Tune.HeliKeep.For(b.Uid); for (int k = 0; k < 14 && es.Any(e => Flat(e.At, want) < (e.Role == AiUnit.SRSAM ? Math.Max(900f, keep) : keep)); k++) want += back * 150f;
            // match g16: 12 lost, 7 of them to rifles, machine guns and autocannons over the front: 700 from every known ground enemy (their missiles reach 1,000), away at once when
            // one is within 550, and to the repair at 85 % health
            if (b.Hp.GetValueOrDefault(u, 1f) < Tune.AaHeliRetreat.For(b.Uid)) { aaFlight.Remove(u); SendToDepot(bus, b, u, now, false); S(b, "aa_heli_hurt"); if (Few(scoutLogs++, 120)) Log($"bot {b.Uid}: AA helicopter {u} at {b.Hp[u]:P0} health: to the repair"); continue; }
            bool close = es.Any(e => Flat(e.At, p) < keep - 150f);
            bool low = Flat(p, want) < 500f && es.Any(e => e.Role == AiUnit.LRSAM && Flat(e.At, p) < 1800f); bool known = aaFlight.TryGetValue(u, out var last);
            if (known && low == last.low && (now - last.at < (close ? 5f : 8f) || (!close && (now - last.at < 45f && Flat(last.to, want) < 200f)))) continue; aaFlight[u] = (now, want, low); var ids = Ints(new List<int> { u });
            if (!known || low != last.low) try { CmdHeight(bus, new AltitudeChangeData { UnitsUIDs = ids, Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = !low, PlanesToHigh = true }); } catch (Exception e) { Err("aa helicopter altitude", e); }
            MoveC(bus, new MoveComplexData { TargetVector = want, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded,
                ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9142 });
            Note(b, u, "AaHeli"); S(b, "aa_heli_order"); if (Few(scoutLogs++, 80)) Log($"bot {b.Uid}: AA helicopter {u} t={now - b.BattleAt:0} {(low ? "low" : "high")} to {(prey != null ? "meet an enemy helicopter" : "the front")}, {Flat(p, want):0} away, {Flat(want, c):0} from its group");
        }
    }

    static float Reach(int u) { int id = unitIdOf.GetValueOrDefault(u); float r = AiFacts.SoftRange(id); if (r <= 0f) r = AiFacts.AtRange(id); return r <= 0f ? 250f : Mathf.Clamp(r, 200f, 450f); }
    // No squad idles (Osama 24 Dec 2026: "the ones that aren't at the front lines just sit in the back, they should be pushing up and filling out the front line or pushing the enemy"). A squad that has stood for 12 s without contact and is where
    // it was sent goes to its place at what the general ordered its GROUP: on the line of the zone when it is ours, else to the zone. Until 24 Dec 2026 it went for the nearest enemy, out of its group: 58 to 80 % of all ways on foot, so the
    // general led the vehicles only. Not when the group gathers or falls back; one squad stays on a middle zone of ours; missile teams are anchors
    static void PushUp(Bot b, ObjectiveZoneScript[] zones, float now)
    {
        foreach (var u in b.Infantry.ToList())
        {
            if (Aboard(u) || MissileTeam(u) || OnGuard(b, u) || !b.Units.TryGetValue(u, out var role) || role is not (Role.Inf or Role.AT or Role.Recon) || b.Watch.ContainsKey(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.Raid?.Men.Contains(u) == true || !minds.TryGetValue(u, out var m) || Aside("creep", b, u, null)) continue;
            var p = PosOf(u); if (p == Vector3.zero || onWay.TryGetValue(u, out var way) && way.ride && now < way.until) continue;
            var g = b.Army.G[b.Army.Of(u)]; if (intents.TryGetValue(u, out var i) && i.Purpose != SquadPurpose.None && Flat(p, new Vector3(i.X, p.y, i.Z)) > 90f) continue;   // it has somewhere to go
            var zone = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone); if (zone == null) continue; bool ours = zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid;
            if (!AiSquad.MayPush(ours, g.Wave.Count > 0, g.Command != null && now - b.BattleAt < g.Command.Until ? g.Command.Stance : "", now - m.StillSince, now - m.ContactAt)) continue;
            var home = zones.FirstOrDefault(z => z != null && z.Data != null && z != zone && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && ShareOf(b, z) >= AiOps.HomeEnd && Flat(z.transform.position, p) < 300f); if (home != null && !bots.Any(o => o.TeamUid == b.TeamUid && o.Infantry.Any(q => q != u && !Aboard(q) && Flat(PosOf(q), home.transform.position) < 300f))) continue;
            var to = ours ? LinePlace(b, u, zone, now) : zone.transform.position; if (Flat(p, to) <= 90f) continue; MenOf(u); bool found = FindCover(to, 200f, new HashSet<long>(), out var s, out string kind); if (found && Flat(p, s) <= 60f) continue;
            b.Garrison.Remove(u); SetIntent(b, u, found ? s : to, SquadPurpose.Advance, found && kind.Contains("building"), "PushUp"); S(b, "push_up");
        }
    }
}
