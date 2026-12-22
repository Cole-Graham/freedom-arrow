// FA Commander, ground fighting (Lateralus 22 Dec 2026): hands AiOps (battle groups, no game types) what the bot's side knows and turns its orders into
// the game's commands. In an offline test it also writes ai-track-*.jsonl (every unit, its order and its group's reason, every 5 s) so a match can be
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
    internal sealed class Raid { public int Zone, Car; public List<int> Men = new(); public float At, OrderedAt = -99f; }
    static void Raids(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, Dictionary<int, List<int>> riders, float now)
    {
        var r = b.Raid;
        if (r != null)
        {
            var z = zones.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == r.Zone); r.Men.RemoveAll(u => !b.Units.ContainsKey(u) || b.Retreating.ContainsKey(u)); bool car = b.Units.ContainsKey(r.Car) && !b.Retreating.ContainsKey(r.Car);
            bool ours = z != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid; float enemy = z == null ? 0f : AiOps.EnemyAt(Known(b, now), z.transform.position.x, z.transform.position.z, 900f), mine = r.Men.Sum(u => b.Value.GetValueOrDefault(u)) + b.Value.GetValueOrDefault(r.Car);
            string end = z == null ? "zone gone" : r.Men.Count == 0 ? "squads lost" : ours && r.Men.All(u => !Aboard(u)) ? "taken" : enemy > 2f * mine ? "too strong" : now - r.At > 300f ? "5 min" : null;
            if (end != null)
            {
                b.Raid = null; b.RaidAt = now; foreach (var u in r.Men) if (!Aboard(u)) b.Garrison[u] = now;
                S(b, end == "taken" ? "raid_taken" : "raid_failed"); if (raidLogs++ < 60) Log($"bot {b.Uid} detachment t={now - b.BattleAt:0}: {(z == null ? "?" : z.Data.HUDText)} {end}, {r.Men.Count} squad(s) stay"); return;
            }
            if (now - r.OrderedAt < 45f && r.Men.Any(Aboard)) return; r.OrderedAt = now;
            if (car && r.Men.Any(Aboard)) Ride(bus, b, new List<int> { r.Car }, z.transform.position, 220f, r.Men);
            foreach (var u in r.Men) { Note(b, u, "Detachment"); if (!Aboard(u)) CoverRoute(bus, b, u, r.Zone, z.transform.position, now); }
            Note(b, r.Car, "Detachment"); return;
        }
        if (now - b.BattleAt < 200f || now - b.RaidAt < 45f || b.Group.Value < 500f || riders.Count == 0) return;
        var es = Known(b, now); int bestCar = 0; ObjectiveZoneScript bestZone = null; float best = 4500f;
        foreach (var z in zones)
        {
            if (z == null || z.Data == null || (z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid)) continue; int id = z.Data.UID; var p = z.transform.position;
            if (bots.Any(o => o.TeamUid == b.TeamUid && (o.Group.Zone == id || o.Raid?.Zone == id || o.Cappers.ContainsKey(id))) || AiOps.EnemyAt(es, p.x, p.z, 900f) >= 100f || (z.CapturedBy != null && EnemyIn(b, z))) continue;
            foreach (var c in riders.Keys) { if (b.Group.Wave.Contains(c) || b.Retreating.ContainsKey(c)) continue; float d = Flat(PosOf(c), p) - (z.CapturedBy == null ? 500f : 0f); if (d < best) { best = d; bestCar = c; bestZone = z; } }
        }
        if (bestCar == 0) return;
        b.Raid = new Raid { Zone = bestZone.Data.UID, Car = bestCar, Men = new List<int>(riders[bestCar]), At = now }; S(b, "raid_started");
        if (raidLogs++ < 60) Log($"bot {b.Uid} detachment t={now - b.BattleAt:0}: transport {bestCar} with {riders[bestCar].Count} squad(s) goes for {bestZone.Data.HUDText}, {best:0} away, no enemy known there");
        Raids(bus, b, zones, riders, now);
    }
    static Vector3 PosOf(int u)
    {
        if (entByUid.TryGetValue(u, out var e) && e.IsAlive && e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent>()) return NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position");
        return Vector3.zero;
    }
    // every enemy ground unit the side has spotted in the last 75 s
    static List<OpsEnemy> Known(Bot b, float now) => seen.TryGetValue(b.Side, out var d) ? d.Values.Select(s => new OpsEnemy { X = s.At.x, Z = s.At.z, Value = s.Cost, Age = now - s.T }).ToList() : new();
    static IEnumerable<Seen> Known2(Bot b) => seen.TryGetValue(b.Side, out var d) ? d.Values.ToList() : new List<Seen>();
    static List<OpsZone> OpsZones(Bot b, ObjectiveZoneScript[] zones, List<ObjectiveZoneScript> rear) => zones.Where(z => z != null && z.Data != null).Select(z => new OpsZone { Id = z.Data.UID, X = z.transform.position.x, Z = z.transform.position.z, Points = ZoneValue(z),
        Owner = z.CapturedBy == null ? 0 : z.CapturedBy.UID == b.TeamUid ? 1 : -1, EnemyIn = EnemyIn(b, z), Rear = rear.Contains(z) }).ToList();

    static void Ground(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, List<ObjectiveZoneScript> rear, List<TaskForce> line, float now)
    {
        // the bot's free fighters; riders and the vehicle that carries them count as one unit (the vehicle), value of both
        var g = b.Group; var units = new List<OpsUnit>(); var at = new Dictionary<int, Vector3>(); var riders = new Dictionary<int, List<int>>(); var empties = new List<int>();
        var all = new HashSet<int>(); foreach (var f in line) foreach (var u in f.Units) all.Add(u);
        var mine = all.Where(u => !b.Retreating.ContainsKey(u) && !b.Pickup.ContainsKey(u) && !b.Pickup.Values.Any(v => v.t == u)).ToList();
        foreach (var u in mine) if (aboard.TryGetValue(u, out int c) && c != 0 && b.Units.ContainsKey(c)) { if (!riders.TryGetValue(c, out var l)) riders[c] = l = new(); l.Add(u); }
        Raids(bus, b, zones, riders, now);
        if (b.Raid != null) { var r = b.Raid; mine.RemoveAll(u => u == r.Car || r.Men.Contains(u)); }
        // squads left behind on foot hold the nearest zone of ours; they come back when the group fights within 900 of them
        foreach (var u in b.Garrison.Keys.ToList()) if (!b.Units.ContainsKey(u) || Aboard(u) || (now - b.Garrison[u] > 30f && Near(zones, g.Zone, PosOf(u)))) b.Garrison.Remove(u);
        mine.RemoveAll(u => b.Garrison.ContainsKey(u) || b.Watch.ContainsKey(u) || b.Watch.Values.Any(w => w.Car == u));
        foreach (var u in mine)
        {
            if (Aboard(u)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; at[u] = p; b.LastPos[u] = p;
            bool loaded = riders.TryGetValue(u, out var rs); if (!loaded && b.Units[u] == Role.Transport) { empties.Add(u); continue; }   // an empty transport is no fighter
            units.Add(new OpsUnit { Id = u, X = p.x, Z = p.z, Value = b.Value.GetValueOrDefault(u) + (loaded ? rs.Sum(r => b.Value.GetValueOrDefault(r)) : 0f) });
        }
        var zone0 = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone);
        if (zone0 != null) { Watch(bus, b, units.Where(u => b.Infantry.Contains(u.Id)).Select(u => u.Id).ToList(), at, zone0.transform.position, now); units.RemoveAll(u => b.Watch.ContainsKey(u.Id) || b.Watch.Values.Any(w => w.Car == u.Id)); empties.RemoveAll(u => b.Watch.Values.Any(w => w.Car == u));
            g.Support = 0f; foreach (var kv in b.Watch) if (Flat(kv.Value.At, zone0.transform.position) < 1000f) g.Support += b.Value.GetValueOrDefault(kv.Key); }
        // a squad that just got out of its vehicle stays in the wave the vehicle was in
        foreach (var u in units) if (b.HomeT.TryGetValue(u.Id, out int ht) && g.Wave.Contains(ht) && b.OutAt.TryGetValue(u.Id, out float o) && now - o < 15f) g.Wave.Add(u.Id);
        var mates = bots.Where(o => o != b && o.TeamUid == b.TeamUid).Select(o => o.Group).ToList(); int before = g.Zone; string was = g.State;
        var orders = AiOps.Plan(g, units, Known(b, now), OpsZones(b, zones, rear), mates, b.Spawn.x, b.Spawn.z, now, now - b.BattleAt, (x, z) => { var q = new Vector3(x, b.Spawn.y, z); return FindCover(q, 150f, new HashSet<long>(), out var s, out _, true, forestFirst: true) ? (s.x, s.z) : (x, z); });
        var zone = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone); if (zone == null) return;
        var goal = zone.transform.position; var muster = new Vector3(g.MusterX, goal.y, g.MusterZ); b.Goal = goal; foreach (var f in line) f.Zone = g.Zone;
        if ((before != g.Zone || (was != g.State && (g.State.StartsWith("wave") || g.State.StartsWith("falls")))) && groupLogs++ < 400) Log($"bot {b.Uid} group t={now - b.BattleAt:0}: zone {zone.Data.HUDText} ({g.Why}): {g.State}; {units.Count} units worth {g.Value:0}, muster {Flat(muster, goal):0} short of it");
        if (orders.Count == 0 && empties.Count == 0) return;

        // muster / fall back: quiet moves; assault: tanks and IFVs first, loaded transports 10 s later behind them, squads on foot through cover
        var kinds = orders.GroupBy(o => o.Kind).ToDictionary(k => k.Key, k => k.Select(o => o.Unit).ToList()); var none = new List<int>();
        List<int> Of(OpsKind k) => kinds.TryGetValue(k, out var l) ? l : none;
        foreach (var o in orders) Note(b, o.Unit, o.Kind.ToString());
        var ms = Of(OpsKind.Muster);
        foreach (var u in ms.Where(b.Infantry.Contains))
        {
            if (Reboard(bus, b, u, at, muster, now)) continue;
            if (Flat(at[u], muster) > 1000f) StayBehind(bus, b, u, at[u], zones, now);   // no 2 km walks in the open (tracked match 4: most squads lost while gathering were on one)
            else CoverRoute(bus, b, u, -200 - g.Zone, muster, now);
        }
        Drive(bus, ms.Where(u => !b.Infantry.Contains(u)).ToList(), riders, muster, 90f, -9120);
        foreach (var u in Of(OpsKind.FallBack))
        {
            if (b.Infantry.Contains(u)) { b.Cover.Remove(u); var p = at[u]; var back = p + (muster - p).normalized * Math.Min(200f, Flat(p, muster)); CoverRoute(bus, b, u, -200 - g.Zone, FindCover(back, 120f, new HashSet<long>(), out var s, out _, true) ? s : back, now); }
            else if (!Reverse(u, at[u] + (muster - at[u]).normalized * Math.Min(300f, Flat(at[u], muster)))) Drive(bus, new List<int> { u }, riders, muster, 60f, -9121);
            S(b, "fell_back");
        }
        var so = Of(OpsKind.StandOff);
        if (so.Count > 0)
        {   // firing line: every vehicle at 80 % of its own range from the enemy, spread sideways, in cover; squads get out behind it
            var face = Facing(b, goal, now); if (Flat(face, goal) > 700f) face = goal; var dir = muster - face; dir.y = 0f; dir = dir.normalized; var side = new Vector3(-dir.z, 0f, dir.x); int n = 0;
            foreach (var u in so)
            {
                float off = (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2) * 70f; n++;
                if (riders.TryGetValue(u, out var rs)) { Ride(bus, b, new List<int> { u }, face + dir * 560f + side * off, 120f, rs); continue; }
                if (b.Infantry.Contains(u)) { if (b.Units[u] == Role.AT && AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)) >= 450f) AtCover(bus, b, u, face); else CoverRoute(bus, b, u, -400 - g.Zone, face + dir * 420f + side * off, now); continue; }
                float r = Mathf.Clamp(0.8f * AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u)), 350f, 640f); var q = face + dir * r + side * off;
                Drive(bus, new List<int> { u }, riders, FindCover(q, 90f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 ? s : q, 12f, -9126);
            }
            S(b, "stand_off", so.Count);
        }
        var asl = Of(OpsKind.Assault); var hold = Of(OpsKind.Hold);
        if (asl.Count > 0)
        {
            bool armour = asl.Any(u => b.Units[u] is Role.Armor); var tanksAt = Groups(b).Where(x => x.armour && Flat(x.at, goal) < 1500f).OrderBy(x => Flat(x.at, goal)).Select(x => x.at).ToList();
            var fight = asl.Where(u => !b.Infantry.Contains(u) && !riders.ContainsKey(u)).ToList(); var stand = fight.Where(u => b.Units[u] is Role.AT or Role.Recon).ToList(); fight.RemoveAll(stand.Contains);
            if (fight.Count > 0) bus.Commands.CaptureObjective.Invoke(new CaptureZoneData { ObjectiveZoneUID = g.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, UnitList = Ints(fight), AggressiveRadius = new AggressiveRadiusData(400, 400, 0) });
            // missile and recon vehicles support from cover 350 short of the zone, they do not lead
            foreach (var u in stand) { var q = goal + (muster - goal).normalized * 350f + new Vector3(rng.Next(-150, 150), 0, rng.Next(-150, 150)); Drive(bus, new List<int> { u }, riders, FindCover(q, 100f, new HashSet<long>(), out var s, out _, true, forestFirst: true) ? s : q, 20f, -9122); }
            var car = asl.Where(u => riders.ContainsKey(u)).ToList();
            if (car.Count > 0 && armour && now - g.LaunchedAt < 5f && fight.Count > 0) { foreach (var u in car) g.Last.Remove(u); }   // given again on the next pass, so the tanks are in front
            else if (car.Count > 0) Ride(bus, b, car, goal + (muster - goal).normalized * 60f + new Vector3(rng.Next(-60, 60), 0, rng.Next(-60, 60)), zone.CapturedBy != null && zone.CapturedBy.UID != b.TeamUid ? AtDropRange : DropRange, RidersOf(car, riders));
            foreach (var u in asl.Where(b.Infantry.Contains)) { if (Reboard(bus, b, u, at, muster, now)) { g.Wave.Add(b.HomeT[u]); continue; } if (Flat(at[u], goal) > 1200f) { StayBehind(bus, b, u, at[u], zones, now); continue; } if (b.Units[u] == Role.AT && tanksAt.Count > 0) AtCover(bus, b, u, tanksAt[0]); else CoverRoute(bus, b, u, g.Zone, goal, now); }
        }
        if (hold.Count > 0)
        {   // hold: vehicles in cover on our side of the zone, squads in the zone's cover (get out if aboard)
            var car = hold.Where(u => riders.ContainsKey(u)).ToList(); if (car.Count > 0) Ride(bus, b, car, goal, DropRange, RidersOf(car, riders));
            foreach (var u in hold.Where(b.Infantry.Contains)) CoverRoute(bus, b, u, g.Zone, goal, now);
            foreach (var u in hold.Where(u => !b.Infantry.Contains(u) && !riders.ContainsKey(u))) { var q = goal + (b.Spawn - goal).normalized * 60f + new Vector3(rng.Next(-160, 160), 0, rng.Next(-160, 160)); Drive(bus, new List<int> { u }, riders, FindCover(q, 80f, new HashSet<long>(), out var s, out _, true, forestFirst: true) ? s : q, 20f, -9123); }
        }
        // empty transports wait at the muster point (until 22 Dec they drove into the zone with the tanks: 38 transports lost in the first tracked match)
        var away = empties.Where(u => Flat(at[u], muster) > 300f && now - b.EmptyAt.GetValueOrDefault(u, -99f) > 45f).ToList(); foreach (var u in away) { b.EmptyAt[u] = now; Note(b, u, "WaitEmpty"); }
        Drive(bus, away, riders, muster, 100f, -9124);
    }
    static bool Near(ObjectiveZoneScript[] zones, int zone, Vector3 p) { foreach (var z in zones) if (z != null && z.Data != null && z.Data.UID == zone) return Flat(z.transform.position, p) < 900f; return false; }
    static void StayBehind(EcsEventBus bus, Bot b, int u, Vector3 p, ObjectiveZoneScript[] zones, float now)
    {
        b.Garrison[u] = now; b.Group.Wave.Remove(u); Note(b, u, "Garrison"); S(b, "garrison"); ObjectiveZoneScript best = null; float d = 900f;
        foreach (var z in zones) if (z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(z.transform.position, p) < d) { d = Flat(z.transform.position, p); best = z; }
        if (best != null) CoverRoute(bus, b, u, best.Data.UID, best.transform.position, now); else CoverRoute(bus, b, u, -300, p, now);
    }
    static List<int> RidersOf(List<int> cars, Dictionary<int, List<int>> riders) { var l = new List<int>(); foreach (var c in cars) if (riders.TryGetValue(c, out var r)) l.AddRange(r); return l; }
    // a plain move that shoots back but does not chase; riders stay aboard
    static void Drive(EcsEventBus bus, List<int> units, Dictionary<int, List<int>> riders, Vector3 to, float spread, int node)
    {
        if (units.Count == 0) return; foreach (var b in bots) foreach (var u in units) b.DropAt.Remove(u);
        bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded,
            ErrorRadius = spread, LimitSpeed = false, UnitList = Ints(units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = node });
    }
    // stops a unit: drops every order it still has. A parked SAM that cannot reach the exact spot keeps its move order, and the game refuses a static radar to
    // a unit with one (tracked match 3: three SAMs stood still for minutes, the radar was asked for every 20 s and never came on)
    static void Halt(int u)
    {
        if (resupplyBroken || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return;
        try { var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); if (cc == null) return; var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null; }
        catch (Exception x) { Err("halt", x); }
    }
    static bool Reverse(int u, Vector3 to)
    {
        if (resupplyBroken || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false;
        try
        {
            var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); if (cc == null) return false;
            var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null;
            cc.Commands.Enqueue(new Il2CppBrokenArrow.Client.Ecs.Commands.ReverseMoveCommand(to, new Il2CppSystem.Nullable<float>()).Cast<Il2CppBrokenArrow.Shared.Ecs.Commands.ICommand>()); return true;
        }
        catch (Exception x) { Err("reverse", x); return false; }
    }
    // a squad on foot more than 1,500 from where it must go, out of contact, whose own empty transport is within 800, rides there
    static bool Reboard(EcsEventBus bus, Bot b, int u, Dictionary<int, Vector3> at, Vector3 to, float now)
    {
        if (!b.HomeT.TryGetValue(u, out int ht) || !at.TryGetValue(ht, out var pt) || b.DropAt.ContainsKey(ht) || aboard.ContainsValue(ht) || Flat(at[u], to) <= 1000f || Flat(at[u], pt) > 800f) return false;
        if (aimedAt.ContainsKey(u) || aimedAt.ContainsKey(ht) || Threats(b).Any(g => Flat(g, at[u]) < 900f) || (b.OutAt.TryGetValue(u, out float o) && now - o < 60f)) return false;
        bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged,
            ErrorRadius = 90f, LimitSpeed = false, UnitList = Ints(new List<int> { u, ht }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9125 });
        b.Cover.Remove(u); S(b, "reboard"); return true;
    }

    // ---- what each unit was told, for the match tracker (offline tests only) ----
    static readonly Dictionary<int, string> notes = new(); static StreamWriter track; static float trackAt;
    static void Note(Bot b, int u, string what) { if (offlineTest) notes[u] = what; }
    static void Track(float now)
    {
        if (!offlineTest || now - trackAt < 5f || stateBroken) return; trackAt = now;
        try
        {
            if (track == null) { var dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "diagnostics"); track = new StreamWriter(Path.Combine(dir, $"ai-track-{DateTime.Now:yyyyMMdd-HHmmss}.jsonl")) { AutoFlush = true }; }
            var ic = System.Globalization.CultureInfo.InvariantCulture; string J(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'");
            foreach (var b in bots)
            {
                var g = b.Group; var sb = new System.Text.StringBuilder(); string zn = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone)?.Data.HUDText;
                sb.Append(string.Create(ic, $"{{\"t\":{now - b.BattleAt:0},\"bot\":{b.Uid},\"side\":\"{b.Side}\",\"money\":{sc._eventBus.Gameplay.GetMoney.Invoke(b.Uid):0},\"zone\":\"{J(zn)}\",\"why\":\"{J(g.Why)}\",\"state\":\"{J(g.State)}\",\"mx\":{g.MusterX:0},\"mz\":{g.MusterZ:0},\"known\":{Known(b, now).Sum(e => e.Value):0},\"units\":["));
                bool first = true;
                foreach (var kv in b.Units)
                {
                    int u = kv.Key; var p = PosOf(u); int h = entByUid.TryGetValue(u, out var e) ? e.GetHashCode() : 0;
                    string f = Aboard(u) ? "aboard" : radars.TryGetValue(u, out var rd) ? (rd.on ? "radar on" : rd.asked ? "radar asked" : b.RadarDry.Contains(u) ? "radar off dry" : "radar off") : garrisoned.Contains(u) && !g.Wave.Contains(u) ? "building" : b.Retreating.ContainsKey(u) ? "repair" : b.Raid != null && (b.Raid.Car == u || b.Raid.Men.Contains(u)) ? "detachment" : b.Watch.ContainsKey(u) ? (garrisoned.Contains(u) ? "watch in building" : "watch") : b.Garrison.ContainsKey(u) ? "garrison" : b.Cappers.Values.Any(c => c.u == u) ? "capper" : g.Wave.Contains(u) ? "wave" : "";
                    if (!first) sb.Append(','); first = false; sb.Append(string.Create(ic, $"[{u},{h},{unitIdOf.GetValueOrDefault(u)},\"{kv.Value}\",{p.x:0},{p.z:0},\"{f}\",\"{notes.GetValueOrDefault(u)}\"]"));
                }
                track.WriteLine(sb.Append("]}").ToString());
            }
            if (zones != null) track.WriteLine("{\"t\":" + (now - bots[0].BattleAt).ToString("0", ic) + ",\"zones\":[" + string.Join(",", zones.Where(z => z != null && z.Data != null).Select(z => string.Create(ic, $"[\"{J(z.Data.HUDText)}\",{z.transform.position.x:0},{z.transform.position.z:0},{ZoneValue(z)},\"{(z.CapturedBy == null ? "" : z.CapturedBy.UID == bots[0].TeamUid ? bots[0].Side : bots.FirstOrDefault(o => o.TeamUid == z.CapturedBy.UID)?.Side ?? "?")}\"]"))) + "]}");
        }
        catch (Exception e) { Err("track", e); }
    }
}
