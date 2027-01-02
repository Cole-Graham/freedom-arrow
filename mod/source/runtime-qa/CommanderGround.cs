// FA Commander, ground fighting (Lateralus 22 Dec 2026): hands AiOps (battle groups, no game types) what the bot's side knows and turns its orders into
// the game's commands. It also writes ai-track-*.jsonl on the host of a Player vs. AI match and in an offline test (every unit, its order and its group's reason, every 5 s) so a match can be
// followed afterwards (tools: work/ai-sim-1222/track).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static int groupLogs, raidLogs;
    // A detachment (Lateralus 22 Dec 2026: "it looks like neither side tried to contest Delta?"): one loaded transport and its squads take a zone the team does not
    // hold, that no group is going for and where no enemy worth 100 or more is known. The squads stay there; the vehicle goes back to the group.
    // A zone where one failed is left alone by the whole team for 4 min per failure (tracked match 9: seven lone squads went to Golf one after another and died to the
    // same defenders), and an enemy-held zone gets a tank or IFV with it.
    static readonly Dictionary<(int team, int zone), (int n, float at)> raidFails = new();
    internal sealed class Raid { public int Zone, Car, Escort; public List<int> Men = new(); public float At, OrderedAt = -99f; }
    static readonly Dictionary<(int team, int zone), float> raidTold = new();
    static void Raids(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, Dictionary<int, List<int>> riders, float now)
    {
        var r = b.Raid;
        if (r != null)
        {
            var z = zones.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == r.Zone); r.Men.RemoveAll(u => !b.Units.ContainsKey(u) || b.Retreating.ContainsKey(u)); bool car = b.Units.ContainsKey(r.Car) && !b.Retreating.ContainsKey(r.Car);
            bool ours = z != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid; float enemy = z == null ? 0f : AiOps.EnemyAt(Known(b, now), z.transform.position.x, z.transform.position.z, 900f), mine = r.Men.Sum(u => b.Value.GetValueOrDefault(u)) + b.Value.GetValueOrDefault(r.Car) + b.Value.GetValueOrDefault(r.Escort);
            string end = z == null ? "zone gone" : r.Men.Count == 0 ? "squads lost" : ours && r.Men.All(u => !Aboard(u)) ? "taken" : enemy > 2f * mine ? "too strong" : now - r.At > 300f ? "5 min" : AiRules.Raids.On(b.Group.Plus) && !car && r.Men.All(u => !Aboard(u)) && r.Men.Min(u => Flat(PosOf(u), z.transform.position)) > 900f ? "no ride, too far to walk" : null;
            if (end != null)
            {
                if (end is "squads lost" or "too strong") { var k = (b.TeamUid, r.Zone); raidFails[k] = (raidFails.GetValueOrDefault(k).n + 1, now); }
                if (AiRules.Raids.On(b.Group.Plus)) foreach (var u in r.Men) if (!Aboard(u)) b.Garrison[u] = now; b.Raid = null; b.RaidAt = end == "taken" ? now : now + 120f;   // a failed one: not again for almost 3 min
                S(b, end == "taken" ? "raid_taken" : "raid_failed"); if (Few(raidLogs++, 60)) Log($"bot {b.Uid} detachment t={now - b.BattleAt:0}: {(z == null ? "?" : z.Data.HUDText)} {end}, {r.Men.Count} squad(s) stay"); return;
            }
            if (now - r.OrderedAt < 45f && r.Men.Any(Aboard)) return; r.OrderedAt = now;
            if (car && r.Men.Any(Aboard)) Ride(bus, b, new List<int> { r.Car }, z.transform.position, 220f, r.Men);
            foreach (var u in r.Men) { Note(b, u, "Detachment"); if (!Aboard(u)) CoverRoute(bus, b, u, r.Zone, z.transform.position, now, SquadPurpose.Advance); }
            if (r.Escort != 0 && b.Units.ContainsKey(r.Escort) && !b.Retreating.ContainsKey(r.Escort))
            {   // the escort goes in with them
                Note(b, r.Escort, "Detachment"); Capture(bus, b, new CaptureZoneData { ObjectiveZoneUID = r.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, UnitList = Ints(new List<int> { r.Escort }), AggressiveRadius = new AggressiveRadiusData(300, 300, 0) });
            }
            Note(b, r.Car, "Detachment"); return;
        }
        if (now - b.BattleAt < 200f || now - b.RaidAt < 45f || b.Group.Value < 500f || riders.Count == 0) return;
        var es = Known(b, now); int bestCar = 0; ObjectiveZoneScript bestZone = null; float best = 6000f;
        foreach (var z in zones)
        {
            if (z == null || z.Data == null || (z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid)) continue; int id = z.Data.UID; var p = z.transform.position;
            if (bots.Any(o => o.TeamUid == b.TeamUid && (o.Army.Groups().Any(q => q.Zone == id) || o.Raid?.Zone == id || o.Cappers.ContainsKey(id))) || AiOps.EnemyAt(es, p.x, p.z, 900f) >= 100f || (z.CapturedBy != null && EnemyIn(b, z))) continue;
            if (raidFails.TryGetValue((b.TeamUid, id), out var rf) && now - rf.at < 240f * rf.n) continue;
            foreach (var c in riders.Keys) { if (b.Group.Wave.Contains(c) || b.Retreating.ContainsKey(c) || Kept(b, c, now)) continue; float d = Flat(PosOf(c), p) - (z.CapturedBy == null ? 500f : 0f) - 250f * ZoneValue(z); if (d < best) { best = d; bestCar = c; bestZone = z; } }
        }
        if (bestCar == 0) return;
        int escort = 0; if (bestZone.CapturedBy != null)
        {   // held by the enemy: a tank or IFV of the group that is not in the wave and within 1,500 goes along; without one the detachment waits
            float ed = 1500f; var cp = PosOf(bestCar); foreach (var kv in b.Units) if (kv.Value is Role.Armor or Role.Ifv && kv.Key != bestCar && !riders.ContainsKey(kv.Key) && !b.Group.Wave.Contains(kv.Key) && !b.Retreating.ContainsKey(kv.Key) && !b.Cappers.Values.Any(c => c.u == kv.Key) && !Posted(b, kv.Key)) { float d = Flat(PosOf(kv.Key), cp); if (d < ed) { ed = d; escort = kv.Key; } }
            if (escort == 0) return;
        }
        if (AiRules.GeneralFirst.On(b.Group.Plus) && Tune.GeneralFirst.For(b.Uid) > 0f)
        {   // his units, his choice (Virgil, V199): the staff sends no detachment of its own, it tells him of the zone. In 90 matches 134 went off, 113 with a tank or IFV of his group, 17 took their zone
            b.RaidAt = now; if (now - raidTold.GetValueOrDefault((b.TeamUid, bestZone.Data.UID), -999f) < 120f) return; raidTold[(b.TeamUid, bestZone.Data.UID)] = now; S(b, "raid_left_to_him");
            llm?.Tell($"no enemy known at {bestZone.Data.HUDText} ({ZoneValue(bestZone)} points) and no group goes there; a ride of {b.Army.G[b.Army.Of(bestCar)].Id} with {riders[bestCar].Count} squad(s) is {2f * Flat(PosOf(bestCar), bestZone.transform.position) / 1000f:0.0} km away, it goes only if you name a group for it"); return;
        }
        b.Raid = new Raid { Zone = bestZone.Data.UID, Car = bestCar, Escort = escort, Men = new List<int>(riders[bestCar]), At = now }; S(b, "raid_started");
        if (Few(raidLogs++, 60)) Log($"bot {b.Uid} detachment t={now - b.BattleAt:0}: transport {bestCar} with {riders[bestCar].Count} squad(s){(escort != 0 ? $" and {b.Units[escort]} {escort}" : "")} goes for {bestZone.Data.HUDText}, no enemy known there");
        Raids(bus, b, zones, riders, now);
    }
    static int postLogs;
    static Vector3 PosOf(int u)
    {
        if (entByUid.TryGetValue(u, out var e) && e.IsAlive && e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent>()) return NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position");
        return Vector3.zero;
    }
    // every enemy ground unit the side has spotted in the last 75 s
    static List<OpsEnemy> Known(Bot b, float now) => seen.TryGetValue(b.Side, out var d) ? d.Values.Select(s => new OpsEnemy { X = s.At.x, Z = s.At.z, Value = s.Cost, Age = now - s.T }).ToList() : new();
    static IEnumerable<Seen> Known2(Bot b) => seen.TryGetValue(b.Side, out var d) ? d.Values.ToList() : new List<Seen>();
    static List<OpsZone> OpsZones(Bot b, ObjectiveZoneScript[] zones, List<ObjectiveZoneScript> rear) => zones.Where(z => z != null && z.Data != null).Select(z => new OpsZone { Id = z.Data.UID, X = z.transform.position.x, Z = z.transform.position.z, Points = ZoneValue(z),
        Owner = z.CapturedBy == null ? 0 : z.CapturedBy.UID == b.TeamUid ? 1 : -1, EnemyIn = EnemyIn(b, z), LostAgo = LostAgo(b, z), Rear = rear.Contains(z), Share = ShareOf(b, z) }).ToList();
    // 0 at our spawns, 0.5 in the middle, 1 at the enemy's (OpsZone.Share); spawns and zones do not move, so once per team and zone
    static readonly Dictionary<(int, int), float> shares = new();
    static readonly Dictionary<string, (int zone, string why)> refusedLog = new();
    // seconds since the team lost this zone
    static readonly Dictionary<(int team, int zone), (bool ours, float lost)> heldZone = new();
    static float LostAgo(Bot b, ObjectiveZoneScript z)
    {
        var k = (b.TeamUid, z.Data.UID); float now = Time.unscaledTime; bool ours = z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid; var was = heldZone.TryGetValue(k, out var w) ? w : (ours: false, lost: -9999f);
        if (was.ours && !ours) was.lost = now; heldZone[k] = (ours, was.lost); return now - was.lost;
    }
    static float ShareOf(Bot b, ObjectiveZoneScript z)
    {
        var k = (b.TeamUid, z.Data.UID); if (shares.TryGetValue(k, out float s)) return s; var p = z.transform.position;
        float own = b.Spawns.Count > 0 ? b.Spawns.Min(x => Flat(x.pos, p)) : Flat(b.Spawn, p), their = b.EnemySpawns.Count > 0 ? b.EnemySpawns.Min(x => Flat(x, p)) : Flat(b.EnemySpawn, p);
        return shares[k] = own + their < 1f ? 0.5f : own / (own + their);
    }

    static void Ground(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, List<ObjectiveZoneScript> rear, List<TaskForce> line, float now)
    {
        if (!b.Group.Plus) { GroundGroup(bus, b, zones, rear, line, now); return; }
        Regroup(b, line, now);
        float all = 0f, wood = 0f; foreach (var g in b.Army.Groups()) { var z = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == (g.Command?.Zone ?? g.Zone)); if (z == null) continue; float v = Math.Max(100f, g.Value); all += v; wood += v * GroundOf(z).forest / 100f; } b.Plan.Forest = all > 0f ? wood / all : 0f;
        foreach (var g in b.Army.Groups().ToList()) { b.Group = g; try { GroundGroup(bus, b, zones, rear, line, now); } finally { b.Group = b.Army.G[0]; } }
    }
    static int Beside(int n) { n %= 7; return (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2); }   // 0, -1, 1, -2, 2, -3, 3
    static void GroundGroup(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, List<ObjectiveZoneScript> rear, List<TaskForce> line, float now)
    {
        // the bot's free fighters; riders and the vehicle that carries them count as one unit (the vehicle), value of both
        var g = b.Group; var units = new List<OpsUnit>(); var at = new Dictionary<int, Vector3>(); var riders = new Dictionary<int, List<int>>(); var empties = new List<int>();
        var all = new HashSet<int>(); foreach (var f in line) foreach (var u in f.Units) if (b.Army.Of(u) == g.Part) all.Add(u);
        var mine = all.Where(u => !b.Retreating.ContainsKey(u) && !b.Pickup.ContainsKey(u) && !b.Pickup.Values.Any(v => v.t == u)).ToList();
        foreach (var u in mine) if (aboard.TryGetValue(u, out int c) && c != 0 && b.Units.ContainsKey(c)) { if (!riders.TryGetValue(c, out var l)) riders[c] = l = new(); l.Add(u); }
        if (g.Part == 0) Raids(bus, b, zones, riders, now);
        if (b.Raid != null) { var r = b.Raid; mine.RemoveAll(u => u == r.Car || u == r.Escort || r.Men.Contains(u)); }
        // squads left behind on foot hold the nearest zone of ours; they come back when the group fights within 900 of them
        foreach (var u in b.Garrison.Keys.ToList()) if (!b.Units.ContainsKey(u) || Aboard(u) || (b.Army.Of(u) == g.Part && !OnGuard(b, u) && now - b.Garrison[u] > 30f && Near(zones, g.Zone, PosOf(u), g.WaveValue > 0f ? Math.Min(Tune.AllIn.For(b.Uid), AiOps.FootArea) : 0f))) b.Garrison.Remove(u);
        // two bots that push on to a deeper zone take their squads along from the zone they hold, 1,600 from the next one at most; each leaves one there
        if (g.PushesDeeper && g.WaveValue <= 0f) foreach (var u in b.Garrison.Keys.Where(u => now - b.Garrison[u] > 30f && !b.Watch.ContainsKey(u) && !b.Retreating.ContainsKey(u) && Near(zones, g.Zone, PosOf(u), 1600f)).Where(u => !OnGuard(b, u)).OrderBy(u => u).Skip(1).ToList()) { b.Garrison.Remove(u); b.Cover.Remove(u); S(b, "deeper_squad_comes"); }
        mine.RemoveAll(u => b.Garrison.ContainsKey(u) || b.Watch.ContainsKey(u) || Posted(b, u) || !b.Infantry.Contains(u) && onWay.TryGetValue(u, out var gone) && gone.ride && now < gone.until);   // onWay: a ride that fetches a squad
        foreach (var u in mine)
        {
            if (Aboard(u)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; at[u] = p; b.LastPos[u] = p;
            bool loaded = riders.TryGetValue(u, out var rs); if (!loaded && b.Units[u] == Role.Transport) { empties.Add(u); continue; }   // an empty transport is no fighter
            units.Add(new OpsUnit { Id = u, Foot = b.Infantry.Contains(u) || loaded, Squads = loaded ? rs.Count(r => b.Units.GetValueOrDefault(r) is Role.Inf or Role.AT) : b.Infantry.Contains(u) && b.Units[u] is Role.Inf or Role.AT ? 1 : 0, Rides = loaded, Team = !loaded && b.Infantry.Contains(u) && AtTeam(b, u), Busy = saving.ContainsKey(u), X = p.x, Z = p.z, Value = b.Value.GetValueOrDefault(u) + (loaded ? rs.Sum(r => b.Value.GetValueOrDefault(r)) : 0f) });
        }
        if (g.Command != null && !g.Command.Seen) { g.Command.Seen = true; Log($"bot {b.Uid} t={now - b.BattleAt:0}: {g.Id} order taken, {g.Command.Stance} zone {zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Command.Zone)?.Data.HUDText}, {(now - b.BattleAt < g.Command.Until ? "valid" : "RUN OUT")}"); }
        var zone0 = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone);
        Park(bus, b, now); SupplyRides(bus, b, now); if (zone0 != null) { ReconWith(bus, b, units, at, zone0.transform.position, now); Watch(bus, b, units.Where(u => b.Infantry.Contains(u.Id) && !OnGuard(b, u.Id)).Select(u => u.Id).ToList(), at, zone0.transform.position, now); units.RemoveAll(u => b.Watch.ContainsKey(u.Id) || Posted(b, u.Id)); empties.RemoveAll(u => Posted(b, u));
            float near = Tune.AloneCompany.For(b.Uid); g.Company = !AiRules.NobodyAlone.On(g.Plus) || near <= 0f ? 0f : b.Garrison.Keys.Where(u => b.Units.ContainsKey(u) && !b.Watch.ContainsKey(u) && b.Army.Of(u) == g.Part && !Aboard(u) && Flat(PosOf(u), zone0.transform.position) < near).Sum(u => b.Value.GetValueOrDefault(u));
            g.Support = 0f; foreach (var kv in b.Watch) if (Flat(kv.Value.At, zone0.transform.position) < 1000f) g.Support += b.Value.GetValueOrDefault(kv.Key); }
        // a squad that just got out of its vehicle stays in the wave the vehicle was in
        foreach (var u in units) if (b.HomeT.TryGetValue(u.Id, out int ht) && g.Wave.Contains(ht) && b.OutAt.TryGetValue(u.Id, out float o) && now - o < 15f) g.Wave.Add(u.Id);
        var oz = OpsZones(b, zones, rear);
        if (SmallGuard(b, g, all, oz.FirstOrDefault(z => z.Id == g.Zone), Known(b, now), now)) return;
        var mates = TeamGroups(b).Where(o => o != g).ToList(); int before = g.Zone; string was = g.State; bool guards = AiOps.Guards(g) > 1; if (guards) Guards(b, g, all, riders, units, zone0, now); else g.Sitting.Clear();
        g.Hidden = zone0 == null ? 0f : HiddenAt(b, zone0.transform.position, 600f, now).Sum(h => h.Cost); if (g.Hidden > 0f) S(b, "hidden_passes");
        var orders = AiOps.Plan(g, units, Known(b, now), oz, mates, b.Spawn.x, b.Spawn.z, now, now - b.BattleAt, (x, z) => { var q = new Vector3(x, b.Spawn.y, z); return FindCover(q, 150f, new HashSet<long>(), out var s, out _, true, forestFirst: true) ? (s.x, s.z) : (x, z); });
        if (guards) { if (before != g.Zone) GuardsLeft(b, g, zones, before, now); units.RemoveAll(u => g.Post.ContainsKey(u.Id)); }   // the guard is no part of what follows: creeping forward, the wave, the drive
        if (g.Stayed > 0) { S(b, "squad_stays_and_holds", g.Stayed); if (Few(groupLogs++, 400)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {g.Id} at {zone0?.Data.HUDText}: {g.StayedSaid}"); g.Stayed = 0; }
        if (g.WentNow > 0) { S(b, "go_now", g.WentNow); g.WentNow = 0; }
        if (g.AreaTaken > 0) { S(b, "all_in_units", g.AreaTaken); g.AreaTaken = 0; } if (g.AreaJoined > 0) { S(b, "all_in_second_group", g.AreaJoined); g.AreaJoined = 0; }
        if (g.Refused != null && g.RefusedAt >= now - b.BattleAt - 0.01f && refusedLog.GetValueOrDefault(g.Id) != (g.RefusedZone, g.Refused)) { refusedLog[g.Id] = (g.RefusedZone, g.Refused); S(b, "order_refused"); Log($"bot {b.Uid} t={now - b.BattleAt:0}: {g.Id} does not do the order for {zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.RefusedZone)?.Data.HUDText}: {g.Refused}"); }
        var zone = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone); if (zone == null) return;
        var goal = zone.transform.position; var muster = new Vector3(g.MusterX, goal.y, g.MusterZ); if (g.Part == 0) { b.Goal = goal; foreach (var f in line) f.Zone = g.Zone; }
        if ((before != g.Zone || (was != g.State && (g.State.StartsWith("wave") || g.State.StartsWith("falls")))) && Few(groupLogs++, 400)) Log($"bot {b.Uid} group{(g.Part == 0 ? "" : " " + g.Id)} t={now - b.BattleAt:0}: zone {zone.Data.HUDText} ({g.Why}): {g.State}; {units.Count} units worth {g.Value:0}, muster {Flat(muster, goal):0} short of it");
        if (orders.Count == 0 && empties.Count == 0 && !AiRules.CreepForward.On(g.Plus)) return;   // Plus: the squads that creep forward

        // muster / fall back: quiet moves; assault: tanks and IFVs first, loaded transports 10 s later behind them, squads on foot through cover
        var kinds = orders.GroupBy(o => o.Kind).ToDictionary(k => k.Key, k => k.Select(o => o.Unit).ToList()); var none = new List<int>();
        List<int> Of(OpsKind k) => kinds.TryGetValue(k, out var l) ? l : none;
        foreach (var o in orders) Note(b, o.Unit, o.Kind.ToString());
        var ms = Of(OpsKind.Muster); var camp = g.Camp < 0 ? null : zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Camp);
        foreach (var p in orders.Where(o => o.Kind == OpsKind.Post).GroupBy(o => o.Zone)) { var pz = zones.First(z => z != null && z.Data != null && z.Data.UID == p.Key); var l = p.Select(o => o.Unit).ToList(); HoldLine(bus, b, guards ? l.Where(u => !GuardFar(bus, b, u, at, pz, now) && !GuardPost(bus, b, u, pz, now)).ToList() : l, pz, riders, now); S(b, "left_on_zone", l.Count); if (Few(postLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {l.Count} unit(s) ({string.Join(", ", l.Select(u => b.Units[u]))}) stay on {pz.Data.HUDText}, the group goes for {zone.Data.HUDText}"); }
        var places = orders.Where(o => o.Kind == OpsKind.Muster).ToDictionary(o => o.Unit, o => new Vector3(o.X, goal.y, o.Z));   // Plus: a place for each unit (AiOps.Place); else all the same
        // Osama 23 Dec 2026: "Infantry should be creeping up cover to cover to help scout and tanks and ifvs should be supporting from a range". While the group gathers for a zone that is not ours, its two squads
        // nearest to it go from cover to cover to 450 short of it and look. Since 24 Dec 2026 all its squads do ("it still has infantry sitting in the back": match g63, 13 squads sat for one to two
        // minutes at the gathering points, 370-740 from the enemy, two crept): to 400 short, side by side 110 apart, so they stand in front of the tanks, a known enemy at 80 % of their own range
        // a squad that is further forward than that, or has a known enemy in range, is not called back to the gathering point (it pushed there by itself, PushUp)
        var creep = new HashSet<int>(); var known0 = Known(b, now).Where(e => e.Age < 60f).ToList(); bool Forward(int u) => AiRules.CreepForward.On(g.Plus) && g.Command?.Stance is not ("retreat" or "gather") && !Aboard(u) && (Flat(at[u], goal) < Math.Min(420f, Flat(muster, goal) - 50f) || AiOps.EnemyAt(known0, at[u].x, at[u].z, Reach(u)) > 0f);
        if (AiRules.CreepForward.On(g.Plus) && !g.Off("creep", "sent squads ahead of it") && camp == null && !(zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid) && g.Command?.Stance is not ("retreat" or "gather"))
            foreach (var u in units.Where(u => !g.Wave.Contains(u.Id) && b.Infantry.Contains(u.Id) && b.Units[u.Id] is Role.Inf or Role.AT && Flat(at[u.Id], muster) < 1000f && !Forward(u.Id) && !(onWay.TryGetValue(u.Id, out var w) && now < w.until)).Select(u => u.Id).OrderBy(u => Flat(at[u], goal)).Take(9))
            {
                creep.Add(u); var back = muster - goal; back.y = 0f; float len = back.magnitude; back = back.normalized; var to = goal + back * Math.Min(400f, 0.6f * len) + new Vector3(-back.z, 0f, back.x) * (110f * Beside(creep.Count - 1)); var es = Known2(b).Where(e => now - e.T < 60f).ToList();
                for (int k = 0; k < 8 && es.Any(e => Flat(e.At, to) < 0.8f * Reach(u)); k++) to += back * 60f; if (Flat(to, goal) > len) continue; if (!b.Cover.TryGetValue(u, out var cv) || cv.zone != -1300 - g.Zone) S(b, "creep_forward"); CoverRoute(bus, b, u, -1300 - g.Zone, to, now, SquadPurpose.Advance); Note(b, u, "Creep");
            }
        foreach (var u in ms.Where(u => b.Infantry.Contains(u) && !creep.Contains(u)))
        {
            if (Forward(u)) { S(b, "squad_stays_forward"); continue; }
            if (onWay.TryGetValue(u, out var way) && now < way.until) { if (!way.ride && Flat(at[u], muster) > 300f) { CoverRoute(bus, b, u, -200 - g.Zone, places[u], now, SquadPurpose.Muster); continue; } if (way.ride) continue; }
            if (Reboard(bus, b, u, at, muster, now)) continue;
            if (camp != null && Flat(at[u], muster) <= 1000f) { HoldLine(bus, b, new List<int> { u }, camp, riders, now); continue; }
            if (Flat(at[u], muster) > 1000f) StayBehind(bus, b, u, at[u], zones, now);   // no 2 km walks in the open (tracked match 4: most squads lost while gathering were on one)
            else CoverRoute(bus, b, u, -200 - g.Zone, places[u], now, SquadPurpose.Muster);
        }
        // Loaded vehicles (Osama 22 Dec 2026, watching the first LLM match: "drive around with its vehicles while there are troops in the ifv's meaning they all
        // die together"; 8 of the 10 squads that died aboard were on their way to the muster point): the squads get out on contact, and at once when an enemy is
        // known within 1,000 of the vehicle or of the muster point.
        if (!AiRules.EarlyDismount.On(g.Plus)) Drive(bus, ms.Where(u => !b.Infantry.Contains(u)).ToList(), riders, muster, 90f, -9120);
        var full = AiRules.EarlyDismount.On(g.Plus) ? ms.Where(riders.ContainsKey).ToList() : none;
        foreach (var u in full) { float alarm = Tune.DismountAt.For(b.Uid); bool near = AiOps.EnemyAt(Known(b, now), at[u].x, at[u].z, alarm) > 0f, hot = AiOps.EnemyAt(Known(b, now), muster.x, muster.z, alarm) > 0f; if ((near || hot) && !g.Off("dismount", "let its squads out on the way")) { Ride(bus, b, new List<int> { u }, near ? at[u] : places[u], near ? 9999f : 200f, riders[u]); S(b, "early_dismount"); } else Ride(bus, b, new List<int> { u }, places[u], 150f, riders[u]); }
        var msCars = !AiRules.EarlyDismount.On(g.Plus) ? none : ms.Where(u => !b.Infantry.Contains(u) && !riders.ContainsKey(u)).ToList(); if (camp != null) HoldLine(bus, b, msCars, camp, riders, now); else foreach (var u in msCars) Drive(bus, new List<int> { u }, riders, FindCover(places[u], 40f, new HashSet<long>(), out var ps, out _, true, forestFirst: true) && Terrain(ps) != 3 ? ps : places[u], 15f, -9120);
        foreach (var u in Of(OpsKind.FallBack))
        {
            if (b.Infantry.Contains(u)) { b.Cover.Remove(u); var p = at[u]; var back = p + (muster - p).normalized * Math.Min(200f, Flat(p, muster)); CoverRoute(bus, b, u, -200 - g.Zone, FindCover(back, 120f, new HashSet<long>(), out var s, out _, true) ? s : back, now, SquadPurpose.FallBack); }
            else if (!Reverse(u, at[u] + (muster - at[u]).normalized * Math.Min(300f, Flat(at[u], muster)))) Drive(bus, new List<int> { u }, riders, muster, 60f, -9121);
            S(b, "fell_back");
        }
        var so = Of(OpsKind.StandOff);
        if (so.Count > 0)
        {   // firing line: every vehicle at 80 % of its own range from the enemy, spread sideways, in cover; squads get out behind it
            var face = Facing(b, goal, now); if (Flat(face, goal) > 700f) face = goal; var dir = muster - face; dir.y = 0f; dir = dir.normalized; var side = new Vector3(-dir.z, 0f, dir.x); int n = 0;
            foreach (var u in so)
            {
                float off = (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2) * (AiRules.SpreadOut.On(g.Plus) ? 100f : 70f); n++;
                if (riders.TryGetValue(u, out var rs)) { Ride(bus, b, new List<int> { u }, face + dir * 560f + side * off, 120f, rs); continue; }
                if (b.Infantry.Contains(u)) { if (b.Units[u] == Role.AT && AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)) >= 450f) AtCover(bus, b, u, face); else CoverRoute(bus, b, u, -400 - g.Zone, face + dir * (AiRules.CreepForward.On(g.Plus) ? 0.8f * Reach(u) : 420f) + side * off, now, SquadPurpose.Advance); continue; }
                float r = Mathf.Clamp(0.8f * AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u)), 350f, 640f); var q = face + dir * r + side * off;
                Stand(bus, b, u, riders, FindCover(q, 90f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 ? s : q, 12f, -9126);
            }
            S(b, "stand_off", so.Count);
        }
        var asl = Of(OpsKind.Assault); var hold = Of(OpsKind.Hold);
        if (asl.Count > 0)
        {
            // armour in the whole wave, not only among the units ordered in this pass
            // light_support: a light tank is no armour, and it does not drive in; it does when nobody else of the wave could take the zone
            bool Light(int u) => AiClass.Support(gameDb?.Get(unitIdOf.GetValueOrDefault(u)), AiRules.LightTanksSupport.On(g.Plus), Tune.LightSupport.For(b.Uid)); bool fire = g.Wave.Any(u => b.Infantry.Contains(u) || b.Units.TryGetValue(u, out var or) && or is Role.Armor or Role.Ifv && !Light(u));
            bool armour = g.Wave.Any(u => b.Units.TryGetValue(u, out var wr) && wr == Role.Armor && !(fire && Light(u))); var tanksAt = Groups(b).Where(x => x.armour && Flat(x.at, goal) < 1500f).OrderBy(x => Flat(x.at, goal)).Select(x => x.at).ToList();
            var fight = asl.Where(u => !b.Infantry.Contains(u) && !riders.ContainsKey(u)).ToList(); var stand = fight.Where(u => b.Units[u] is Role.AT or Role.Recon || (armour && b.Units[u] == Role.Ifv)).ToList();   // IFVs behind the tanks (tracked match 7: 960 points killed for 1,840 lost)
            fight.RemoveAll(stand.Contains);
            // Tanks against infantry (Osama 22 Dec 2026: "they drive tanks into enemy infantry range and they die too often"; 19 of 22 tanks died with an enemy squad
            // within 700): with enemy squads known at the zone the tanks fire from 80 % of their range, in cover, and the squads go in first. The tanks follow
            // when a squad of ours is at the zone, or the enemy squads are gone, or the wave has no squad and has fired for 60 s.
            bool squadsThere = Known2(b).Any(e => e.Type == 2 && now - e.T < 60f && Flat(e.At, goal) < 500f), ourSquads = g.Wave.Any(u => b.Infantry.Contains(u)), first = g.Wave.Any(u => b.Infantry.Contains(u) && !Aboard(u) && Flat(PosOf(u), goal) < 250f);
            // Since 23 Dec evening at every zone the enemy holds or is known at ("tanks and ifvs should be supporting from a range"): 150 s at most while squads are on their way
            bool held = zone.CapturedBy != null && zone.CapturedBy.UID != b.TeamUid || AiOps.EnemyAt(Known(b, now), goal.x, goal.z, 700f) > 0f;
            float stood = now - g.StandsSince(AiRules.TanksClockFirst.On(g.Plus) && Tune.TanksClockFirst.For(b.Uid) >= 0.5f); if (held && ourSquads && !squadsThere && fight.Count > 0 && now - g.LaunchedAt < 150f && now - g.StandsSince(true) >= 150f) S(b, "tanks_clock_restarted");   // how often the old clock holds them longer than 150 s
            if (AiRules.TanksWaitForSquads.On(g.Plus) && fight.Count > 0 && !first && !g.Off("wait_squads", null) && (squadsThere && !ourSquads ? stood < 90f : ourSquads && (squadsThere || held && stood < Tune.TanksRange.For(b.Uid))))
            {
                var face = Facing(b, goal, now); if (Flat(face, goal) > 700f) face = goal; var dir = muster - face; dir.y = 0f; dir = dir.normalized; var side = new Vector3(-dir.z, 0f, dir.x); int n = 0;
                foreach (var u in fight)
                {
                    float off = (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2) * 100f, r = Mathf.Clamp(0.8f * AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u)), 350f, 640f); n++; var q = face + dir * r + side * off;
                    Stand(bus, b, u, riders, FindCover(q, 90f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 ? s : q, 12f, -9127); g.Last[u] = (OpsKind.Assault, g.Zone, now - 45f);   // looked at again in 15 s
                }
                S(b, "tanks_wait_for_squads", fight.Count); fight.Clear();
            }
            if (fire && fight.Where(Light).ToList() is { Count: > 0 } light) { fight.RemoveAll(light.Contains); stand.AddRange(light); S(b, "light_tank_supports", light.Count); }   // until here it waited with the tanks, at 80 % of its range
            GoIn(bus, b, fight, riders, goal, muster, now); if (Keeps(b)) foreach (var u in fight) lastTo[u] = goal;   // keep_tanks (CommanderKeep.cs)
            // three or more vehicles go in as a line, each to its own part of the zone (Osama 23 Dec 2026: "armies blob"); fewer take it by the game's own order
            var into = goal - muster; into.y = 0f; into = into.normalized; var beside = new Vector3(-into.z, 0f, into.x);
            if (AiRules.SpreadOut.On(g.Plus) && fight.Count >= 3)
            {
                int n = 0; foreach (var u in fight.OrderBy(u => u)) { float off = Beside(n) * 70f, deep = n / 7 * 70f; n++; MoveC(bus, new MoveComplexData { TargetVector = goal + beside * off - into * deep, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 15f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(400, 400, 0), NodeID = -9128 }); }
                S(b, "assault_line", fight.Count);
            }
            else if (fight.Count > 0) Capture(bus, b, new CaptureZoneData { ObjectiveZoneUID = g.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, UnitList = Ints(fight), AggressiveRadius = new AggressiveRadiusData(400, 400, 0) });
            // missile and recon vehicles support from cover 350 short of the zone, they do not lead
            foreach (var u in stand) { var q = goal + (muster - goal).normalized * 350f + new Vector3(rng.Next(-150, 150), 0, rng.Next(-150, 150)); Stand(bus, b, u, riders, FindCover(q, 100f, new HashSet<long>(), out var s, out _, true, forestFirst: true) ? s : q, 20f, -9122); }
            var car = asl.Where(u => riders.ContainsKey(u)).ToList();
            // the squads get out beside a building or forest: in the zone when nobody holds it and no enemy is known, else 430 short of it (before: anywhere within 450-650, mostly in a field)
            void Drop(int u, float off) { var q = goal - into * (held ? 430f : 40f) + beside * off; bool near = FindCover(q, 200f, new HashSet<long>(), out var s, out _); Ride(bus, b, new List<int> { u }, near ? s : q, near ? 110f : held ? 220f : DropRange, riders[u]); }
            if (car.Count > 0 && armour && now - g.LaunchedAt < 5f && fight.Count > 0) { foreach (var u in car) g.Last.Remove(u); }   // given again on the next pass, so the tanks are in front
            else if (AiRules.SpreadOut.On(g.Plus) && car.Count > 1) { int n = 0; foreach (var u in car) { float off = Beside(n) * 70f; n++; Drop(u, off); } }
            else if (AiRules.SpreadOut.On(g.Plus) && car.Count > 0) Drop(car[0], 0f);
            else if (car.Count > 0) Ride(bus, b, car, goal + (muster - goal).normalized * 60f + new Vector3(rng.Next(-60, 60), 0, rng.Next(-60, 60)), zone.CapturedBy != null && zone.CapturedBy.UID != b.TeamUid ? AtDropRange : DropRange, RidersOf(car, riders));
            foreach (var u in asl.Where(b.Infantry.Contains)) { if (Reboard(bus, b, u, at, muster, now)) { g.Wave.Add(b.HomeT[u]); continue; } if (Flat(at[u], goal) > Tune.WalkMost.For(b.Uid)) { StayBehind(bus, b, u, at[u], zones, now); continue; } if (b.Units[u] == Role.AT && (tanksAt.Count > 0 || AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)) >= 450f)) AtCover(bus, b, u, tanksAt.Count > 0 ? tanksAt[0] : Facing(b, goal, now)); else CoverRoute(bus, b, u, g.Zone, goal, now, SquadPurpose.Advance); }
        }
        if (hold.Count > 0)
        {   // hold: vehicles in cover on our side of the zone, squads in the zone's cover (get out if aboard)
            if (AiRules.HoldLine.On(g.Plus)) HoldLine(bus, b, hold, zone, riders, now);
            else
            {
                var car = hold.Where(u => riders.ContainsKey(u)).ToList(); if (car.Count > 0) Ride(bus, b, car, goal, DropRange, RidersOf(car, riders));
                foreach (var u in hold.Where(b.Infantry.Contains)) { if (b.Units[u] == Role.AT && AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)) >= 450f) AtCover(bus, b, u, Facing(b, goal, now)); else CoverRoute(bus, b, u, g.Zone, goal, now); }
                foreach (var u in hold.Where(u => !b.Infantry.Contains(u) && !riders.ContainsKey(u))) { var q = goal + (b.Spawn - goal).normalized * 60f + new Vector3(rng.Next(-160, 160), 0, rng.Next(-160, 160)); Drive(bus, new List<int> { u }, riders, FindCover(q, 80f, new HashSet<long>(), out var s, out _, true, forestFirst: true) ? s : q, 20f, -9123); }
            }
        }
        // LLM test AI: they stay 220 behind the wave and give its squads their supply, not parked where the squads got out (Osama 23 Dec 2026, match g18)
        if (AiRules.RidesFollowWave.On(g.Plus))
        {
            var c = g.WaveValue > 0f ? new Vector3(g.WaveX, goal.y, g.WaveZ) : muster; var back = b.Spawn - c; back.y = 0f; back = back.normalized; var side = new Vector3(-back.z, 0f, back.x); var es = Known2(b).Where(e => now - e.T < 60f).ToList(); int n = 0;
            foreach (var u in empties.OrderBy(u => u))
            {
                float off = (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2) * 80f; n++; if (saving.ContainsKey(u)) continue; var q = c + back * 220f + side * off; for (int k = 0; k < 8 && es.Any(e => Flat(e.At, q) < 600f); k++) q += back * 100f;
                if (Flat(at[u], q) < 200f || now - b.EmptyAt.GetValueOrDefault(u, -99f) < 25f) continue; b.EmptyAt[u] = now; Note(b, u, "FollowUp"); S(b, "ride_follows_wave");
                Stand(bus, b, u, riders, FindCover(q, 80f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 ? s : q, 15f, -9124);
            }
            return;
        }
        // empty transports wait at the muster point (until 22 Dec they drove into the zone with the tanks: 38 transports lost in the first tracked match)
        var away = empties.Where(u => Flat(at[u], muster) > 300f && now - b.EmptyAt.GetValueOrDefault(u, -99f) > 45f).ToList(); foreach (var u in away) { b.EmptyAt[u] = now; Note(b, u, "WaitEmpty"); }
        Drive(bus, away, riders, muster, 100f, -9124);
    }
    // ---- the infantry that stays on a middle zone (leave_infantry above 1; AiOps.LeavePost chooses it) ----
    static bool AtTeam(Bot b, int u) => b.Units.GetValueOrDefault(u) == Role.AT || MissileTeam(u);
    // a squad of such a guard: nobody fetches it, sends it on or takes it off its post while the guard stands
    static bool OnGuard(Bot b, int u) => AiOps.Guards(b.Army.G[0]) > 1 && b.Army.G.Any(g => g.Post.ContainsKey(u));
    static bool Returns(Bot b) => AiOps.Guards(b.Army.G[0]) > 1 && Tune.GuardReturns.For(b.Uid) > 0f;
    // the zone of a squad of the guard that is over 700 away from it, healed and on its way back (guard_returns); null for all others
    static ObjectiveZoneScript GuardZone(Bot b, int u)
    {
        if (!Returns(b)) return null; foreach (var g in b.Army.G) if (g.Post.TryGetValue(u, out int id)) { var z = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id); return z != null && Flat(z.transform.position, PosOf(u)) > 700f ? z : null; } return null;
    }
    static void Guards(Bot b, BattleGroup g, HashSet<int> all, Dictionary<int, List<int>> riders, List<OpsUnit> units, ObjectiveZoneScript zone, float now)
    {
        // squads that were still aboard when the guard was chosen: once they are out they are the guard, their ride goes on
        foreach (var (car, z) in g.Post.ToList())
        {
            if (b.Infantry.Contains(car) || riders.ContainsKey(car)) continue; var p = PosOf(car); if (p == Vector3.zero) continue;
            var men = all.Where(u => b.Infantry.Contains(u) && b.HomeT.GetValueOrDefault(u) == car && !Aboard(u) && Flat(PosOf(u), p) < 400f).ToList(); if (men.Count == 0) continue;
            foreach (var u in men) g.Post[u] = z; g.Post.Remove(car); g.Last.Remove(car); S(b, "guard_got_out", men.Count);
        }
        g.Away.Clear(); if (Returns(b))
        {   // a ride that brings a squad of the guard back drives to the guard's zone, not to its group; there it lets them out (HoldLine)
            foreach (var x in units) if (x.Rides && !g.Post.ContainsKey(x.Id) && riders.TryGetValue(x.Id, out var rs) && rs.FirstOrDefault(g.Post.ContainsKey) is var man && man != 0) { g.Post[x.Id] = g.Post[man]; foreach (var r in rs) g.Post.Remove(r); g.Last.Remove(x.Id); S(b, "guard_rides_back"); }
            foreach (var u in g.Post.Keys) if (b.Units.ContainsKey(u) && (b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || Aboard(u) || onWay.TryGetValue(u, out var way) && way.ride && now < way.until)) { g.Away.Add(u); if (b.Retreating.ContainsKey(u)) S(b, "guard_heals_seconds"); }
        }
        g.Sitting.Clear(); foreach (var u in all)
        {
            if (!b.Infantry.Contains(u) || b.Units.GetValueOrDefault(u) is not (Role.Inf or Role.AT) || Aboard(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || !b.Garrison.ContainsKey(u) && !b.Watch.ContainsKey(u)) continue;
            var p = PosOf(u); if (p == Vector3.zero || !g.Post.ContainsKey(u) && (zone == null || Flat(p, zone.transform.position) >= 600f)) continue;
            g.Sitting.Add(new OpsUnit { Id = u, X = p.x, Z = p.z, Value = b.Value.GetValueOrDefault(u), Foot = true, Squads = 1, Sits = true, Team = AtTeam(b, u) });
        }
    }
    // healed at the dump and over 1,000 from its zone: it waits in cover there until a ride fetches it (Fetch, CommanderForces.cs: its own from any distance, an empty transport, an IFV near it; without one it walks 1,800 at most)
    static bool GuardFar(EcsEventBus bus, Bot b, int u, Dictionary<int, Vector3> at, ObjectiveZoneScript z, float now)
    {
        if (!Returns(b) || !b.Infantry.Contains(u) || !at.TryGetValue(u, out var p) || Flat(p, z.transform.position) <= 1000f || onWay.TryGetValue(u, out var w) && !w.ride && now < w.until) return false;
        b.Garrison[u] = now; CoverRoute(bus, b, u, -300, p, now); S(b, "guard_waits_for_ride"); if (Few(postLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} of the guard on {z.Data.HUDText} is {Flat(p, z.transform.position):0} away from it (it healed): waits for a ride back"); return true;
    }
    // an anti-tank team of the guard takes the best house with a view of the enemy's side of ITS zone (as Watch does for the zone of the group); none there: cover near it (HoldLine)
    static bool GuardPost(EcsEventBus bus, Bot b, int u, ObjectiveZoneScript z, float now)
    {
        if (!b.Infantry.Contains(u) || !MissileTeam(u) || Aboard(u) || b.Watch.ContainsKey(u)) return false; var l = Posts(b, u, z.transform.position, now, out var face); if (l.Count == 0) { S(b, "guard_no_post"); return false; }
        var top = l[0]; if (garrisoned.Contains(u) && l.FirstOrDefault(x => x.far < 45f) is { h: not null } own && own.worth >= 0.5f * top.worth) top = own;   // it sits in a good one already
        b.Watch[u] = new Watcher { At = top.h.At, Face = face, Zone = z.Data.UID, Since = now, OrderedAt = now }; b.Cover.Remove(u); b.Garrison.Remove(u); EnterBuilding(bus, b, u, top.h.At); Note(b, u, "Watch"); S(b, "guard_post"); return true;
    }
    static void GuardsLeft(Bot b, BattleGroup g, ObjectiveZoneScript[] zones, int from, float now)
    {
        var l = g.Post.Where(p => p.Value == from).Select(p => p.Key).ToList(); if (l.Count == 0) return; int teams = l.Count(u => b.Infantry.Contains(u) && AtTeam(b, u)); S(b, "guard_left"); S(b, "guard_left_units", l.Count); S(b, "guard_left_teams", teams);
        if (Few(postLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {g.Id} leaves a guard on {zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == from)?.Data.HUDText}: {l.Count} units, {teams} anti-tank, {l.Count(u => g.Sitting.Any(q => q.Id == u))} of them in houses already ({string.Join(", ", l.Select(u => $"{b.Units.GetValueOrDefault(u)} {u}"))})");
    }
    static bool Near(ObjectiveZoneScript[] zones, int zone, Vector3 p, float area = 0f) { foreach (var z in zones) if (z != null && z.Data != null && z.Data.UID == zone) return Flat(z.transform.position, p) < Math.Max(900f, area); return false; }
    static void StayBehind(EcsEventBus bus, Bot b, int u, Vector3 p, ObjectiveZoneScript[] zones, float now)
    {
        // Osama 23 Dec 2026, 22:18: "I see 3 marines near alpha just walking around". Match g44: three squads whose group had driven off to Golf walked 950-1,300 in 4 min and got 120-350 away: this order sent them back to
        // Alpha, PushUp away from it, and both began again every time. A squad left behind keeps its building, or the way it is on, for 3 min
        if (AiRules.GarrisonStays.On(b.Group.Plus) && b.Garrison.TryGetValue(u, out float stays) && now - stays < Tune.GuardTime.For(b.Uid) && (garrisoned.Contains(u) || b.Cover.ContainsKey(u))) { b.Group.Wave.Remove(u); return; }
        if (Aside("stay_behind", b, u, "put it into a house, too far from the zone on foot") && zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == b.Group.Zone) is { } on) { b.Garrison.Remove(u); CoverRoute(bus, b, u, b.Group.Zone, on.transform.position, now, SquadPurpose.Advance); return; }
        b.Garrison[u] = now; b.Group.Wave.Remove(u); Note(b, u, "Garrison"); S(b, "garrison"); ObjectiveZoneScript best = null; float d = 900f;
        foreach (var z in zones) if (z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(z.transform.position, p) < d) { d = Flat(z.transform.position, p); best = z; }
        // the LLM's team: the cover beside it, unless it is at the zone already (match g48: 25 of 60 times in the open with an enemy within 450 it was on this walk)
        if (best != null && !(AiRules.GarrisonStays.On(b.Group.Plus) && d > 300f)) CoverRoute(bus, b, u, best.Data.UID, best.transform.position, now); else CoverRoute(bus, b, u, -300, p, now);
    }
    static List<int> RidersOf(List<int> cars, Dictionary<int, List<int>> riders) { var l = new List<int>(); foreach (var c in cars) if (riders.TryGetValue(c, out var r)) l.AddRange(r); return l; }
    // a plain move that shoots back but does not chase; riders stay aboard
    static void Drive(EcsEventBus bus, List<int> units, Dictionary<int, List<int>> riders, Vector3 to, float spread, int node)
    {
        if (units.Count == 0) return; foreach (var b in bots) foreach (var u in units) b.DropAt.Remove(u);
        MoveC(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded,
            ErrorRadius = spread, LimitSpeed = false, UnitList = Ints(units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = node });
    }
    // a damaged vehicle does not take its squads along to the repair (3 of the 10 squads that died aboard in the first LLM match)
    static void DropRiders(EcsEventBus bus, Bot b, int car)
    {
        if (!aboard.ContainsValue(car)) return; S(b, "drop_before_repair");
        CmdUnload(bus, new UnloadCommandData { UnitsList = Ints(new List<int> { car }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
    }
    static bool Reverse(int u, Vector3 to)
    {
        if (HeldOne(u)) return false;
        if (resupplyBroken || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false;
        try
        {
            if (AiRules.LeaveGroupDrive.On(plusNow)) LeaveWay(theBus, u);
            var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); if (cc == null) return false;
            var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null;
            cc.Commands.Enqueue(new Il2CppBrokenArrow.Client.Ecs.Commands.ReverseMoveCommand(to, new Il2CppSystem.Nullable<float>()).Cast<Il2CppBrokenArrow.Shared.Ecs.Commands.ICommand>()); GunGoes(u, to, Time.unscaledTime); return true;
        }
        catch (Exception x) { Err("reverse", x); return false; }
    }
    // a squad on foot more than 1,500 from where it must go, out of contact, whose own empty transport is within 800, rides there
    static bool Reboard(EcsEventBus bus, Bot b, int u, Dictionary<int, Vector3> at, Vector3 to, float now)
    {
        if (!b.HomeT.TryGetValue(u, out int ht) || !at.TryGetValue(ht, out var pt) || b.DropAt.ContainsKey(ht) || aboard.ContainsValue(ht) || Flat(at[u], to) <= (AiRules.RideBack.On(b.Group.Plus) ? 600f : 1000f) || Flat(at[u], pt) > 800f) return false;
        if (aimedAt.ContainsKey(u) || aimedAt.ContainsKey(ht) || Threats(b).Any(g => Flat(g, at[u]) < 900f) || (b.OutAt.TryGetValue(u, out float o) && now - o < 60f)) return false;
        MoveC(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged,
            ErrorRadius = 90f, LimitSpeed = false, UnitList = Ints(new List<int> { u, ht }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9125 });
        b.Cover.Remove(u); if (AiRules.RideBack.On(b.Group.Plus)) onWay[u] = onWay[ht] = (now + 30f, true); S(b, "reboard"); return true;
    }

    // ---- what each unit was told, for the match tracker ----
    // Lateralus 22 Dec 2026: "we should probably make sure that your analytics for offline testing and the data coming from games played in live releases are
    // congruent with each other". The same file in every match the commander plays, online or offline test; LogUpload sends it with the host's game log,
    // together with the shots file. One file per game session, one "match" line at the start of each battle (tools/ai-sim/match/ba-ai-match reads it).
    static readonly Dictionary<int, string> notes = new(); static StreamWriter track; static float trackAt, trackBattle = -2f; static int trackErrors;
    internal static string TrackFile = "";
    static void Note(Bot b, int u, string what) { notes[u] = what; }
    static void TrackHead(float now)
    {
        trackBattle = bots[0].BattleAt; notes.Clear();
        var players = new Dictionary<string, int>(); foreach (var b in bots) players[b.Side] = HumansOf(b.TeamUid);
        track.WriteLine(System.Text.Json.JsonSerializer.Serialize(new
        {
            match = MatchLog.FightId, scenario = sc?.ScenarioData?.FileName ?? "", map = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, version = LogUpload.Version, offline = offlineTest,
            utc = DateTime.UtcNow.ToString("u"), time = Math.Round(Time.time, 2), snap = Math.Round(Time.time - MatchLog.BattleStart, 1), battle = Math.Round(now - trackBattle, 1),
            humans = players, general = llmSide != "" ? llmMatch : null,   // the id of the LLM general's match, as his bridge has it: joins this file to what he was told and answered (tools/ai-general/live.py; Osama 26 Dec 2026: "we need detailed replay and logging so that AI can learn")
            bots = bots.Select(b => new { uid = b.Uid, side = b.Side, country = b.Country, deck = b.Deck, marked = marked.GetValueOrDefault(b.Uid) }).ToList(),
        }));
    }
    static void Track(float now)
    {
        if (now - trackAt < 5f || stateBroken || trackErrors > 3) return; trackAt = now; Drives(now);
        try
        {
            if (track == null) { var dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "diagnostics"); Directory.CreateDirectory(dir); TrackFile = Path.Combine(dir, $"ai-track-{(LogUpload.Session.Length > 0 ? LogUpload.Session : DateTime.Now.ToString("yyyyMMdd-HHmmss"))}.jsonl"); track = new StreamWriter(new FileStream(TrackFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true }; }
            if (bots.Count == 0 || bots[0].BattleAt < 0f) return; if (trackBattle != bots[0].BattleAt) TrackHead(now);
            var ic = System.Globalization.CultureInfo.InvariantCulture; string J(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'");
            foreach (var b in bots)
            {
                var g = b.Group; var sb = new System.Text.StringBuilder(); string zn = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone)?.Data.HUDText;
                sb.Append(string.Create(ic, $"{{\"t\":{now - b.BattleAt:0},\"bot\":{b.Uid},\"side\":\"{b.Side}\",\"money\":{sc._eventBus.Gameplay.GetMoney.Invoke(b.Uid):0},\"zone\":\"{J(zn)}\",\"why\":\"{J(g.Why)}\",\"state\":\"{J(g.State)}\",\"mx\":{g.MusterX:0},\"mz\":{g.MusterZ:0},\"known\":{Known(b, now).Sum(e => e.Value):0},\"units\":["));
                bool first = true;
                foreach (var kv in b.Units)
                {
                    int u = kv.Key; var p = PosOf(u); int h = entByUid.TryGetValue(u, out var e) ? e.GetHashCode() : 0;
                    string f = Aboard(u) ? "aboard" : radars.TryGetValue(u, out var rd) ? (rd.on ? "radar on" : rd.asked ? "radar asked" : b.RadarDry.Contains(u) ? "radar off dry" : "radar off") : garrisoned.Contains(u) && !b.Army.G.Any(q => q.Wave.Contains(u)) ? "building" : b.Retreating.ContainsKey(u) ? "repair" : b.Raid != null && (b.Raid.Car == u || b.Raid.Escort == u || b.Raid.Men.Contains(u)) ? "detachment" : b.Watch.ContainsKey(u) ? (garrisoned.Contains(u) ? "watch in building" : "watch") : b.Garrison.ContainsKey(u) ? "garrison" : b.Cappers.Values.Any(c => c.u == u) ? "capper" : b.Army.G.Any(q => q.Wave.Contains(u)) ? "wave" : "";
                    if (!first) sb.Append(','); first = false; sb.Append(string.Create(ic, $"[{u},{h},{unitIdOf.GetValueOrDefault(u)},\"{kv.Value}\",{p.x:0},{p.z:0},\"{f}\",\"{notes.GetValueOrDefault(u)}\",{(b.Infantry.Contains(u) && !Aboard(u) ? garrisoned.Contains(u) ? 9 : Terrain(p) : -1)}]"));   // last: what a squad on foot stands in: 9 inside a building, 3 building cell, 2 forest, 1 hedge, else open
                }
                // the LLM's groups: letter, zone, state, muster point, value, units
                if (g.Plus) sb.Append("],\"groups\":[").Append(string.Join(",", b.Army.Groups().Select(q => string.Create(ic, $"[\"{"ABCD"[q.Part]}\",\"{J(zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == q.Zone)?.Data.HUDText)}\",\"{J(q.State)}\",{q.MusterX:0},{q.MusterZ:0},{q.Value:0},[{string.Join(",", b.Units.Keys.Where(u => b.Army.Of(u) == q.Part))}]]"))));
                track.WriteLine(sb.Append("]}").ToString());
            }
            if (zones != null) track.WriteLine("{\"t\":" + (now - bots[0].BattleAt).ToString("0", ic) + ",\"zones\":[" + string.Join(",", zones.Where(z => z != null && z.Data != null).Select(z => string.Create(ic, $"[\"{J(z.Data.HUDText)}\",{z.transform.position.x:0},{z.transform.position.z:0},{ZoneValue(z)},\"{(z.CapturedBy == null ? "" : z.CapturedBy.UID == bots[0].TeamUid ? bots[0].Side : bots.FirstOrDefault(o => o.TeamUid == z.CapturedBy.UID)?.Side ?? "?")}\"]"))) + "]}");
        }
        catch (Exception e) { trackErrors++; Err("track", e); }
    }
}
