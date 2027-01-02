// FA Commander, the LLM's team only (BattleGroup.Plus): a bot's army in up to four groups, and shells where the general wants them (Osama 23 Dec 2026, proposal v2; AiForces.cs has the rules).
//  - Regroup: every order pass the game's units become pieces (a vehicle with its squads, a squad on foot) and AiForces brings the groups to what the general wants. Empty rides follow their squads.
//  - Each group is planned by the code that planned the whole army: Bot.Group is the group being planned, group A outside these calls.
//  - Fires: every gun in range shells the strongest known enemy at the named zone; "wait" holds the groups that go there while shells are on their way, once an attack. When no gun can fire it holds nobody, and the general is told why.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppNetworkCommon.Enums.Common;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static int forceLogs;
    static IEnumerable<BattleGroup> TeamGroups(Bot b) => bots.Where(o => o.TeamUid == b.TeamUid).SelectMany(o => o.Army.Groups());
    // the group the bot's helicopters and other single helpers go with: the strongest one
    static BattleGroup Lead(Bot b) => b.Army.Groups().OrderByDescending(g => g.Value).First();
    static void Leave(Bot b, int u) { foreach (var g in b.Army.G) g.Wave.Remove(u); }

    // by his order on a zone of ours (general_first)
    static bool HoldsOurs(Bot b, BattleGroup g, float now) => g.Command != null && now - b.BattleAt < g.Command.Until && g.Command.Stance != "retreat" && zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Command.Zone) is { } z && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid;
    // the staff takes nobody of a group that holds a zone of ours for a task of its own
    static bool Kept(Bot b, int u, float now) => AiRules.GeneralFirst.On(b.Group.Plus) && Tune.GeneralFirst.For(b.Uid) > 0f && HoldsOurs(b, b.Army.G[b.Army.Of(u)], now);
    static void Regroup(Bot b, List<TaskForce> line, float now)
    {
        var l = line.SelectMany(f => f.Units).Distinct().Where(b.Units.ContainsKey).ToList(); var riders = l.Where(u => aboard.TryGetValue(u, out int c) && c != 0 && b.Units.ContainsKey(c)).GroupBy(u => aboard[u]).ToDictionary(k => k.Key, k => k.ToList()); var es = Known(b, now); var pieces = new List<ForcePiece>(); bool all0 = AsideBot("not_free", b, null); b.Army.Leaves = all0 ? 0 : BotForces.Least;   // not_free: units on watch, in a fight and in repair may change group too, and A keeps none for itself
        foreach (var u in l)
        {
            if (Aboard(u)) continue; var r = b.Units[u]; bool foot = b.Infantry.Contains(u); if (r == Role.Transport && !riders.ContainsKey(u)) continue; var p = PosOf(u); if (p == Vector3.zero) p = b.LastPos.GetValueOrDefault(u, b.Spawn);
            var piece = new ForcePiece { Id = u, X = p.x, Z = p.z }; if (r != Role.Transport) piece.Add(r); if (riders.TryGetValue(u, out var rs)) foreach (var x in rs) { piece.With.Add(x); piece.Add(b.Units[x]); }
            // a squad on foot without its ride does not walk to another group across the map
            if (foot && !(b.HomeT.TryGetValue(u, out int car) && b.Units.ContainsKey(car) && Flat(PosOf(car), p) < 800f)) piece.Reach = 1200f;
            piece.Free = !saving.ContainsKey(u) && !aimedAt.ContainsKey(u) && !b.Retreating.ContainsKey(u) && !b.Pickup.ContainsKey(u) && !b.Watch.ContainsKey(u) && !Posted(b, u) && !b.Cappers.Values.Any(c => c.u == u) && !b.Army.G.Any(g => g.Post.ContainsKey(u))
                && !(b.Raid != null && (b.Raid.Car == u || b.Raid.Escort == u || b.Raid.Men.Contains(u) || piece.With.Any(b.Raid.Men.Contains))) && AiOps.EnemyAt(es, p.x, p.z, 700f) < 60f;
            if (!piece.Free && all0 && !b.Pickup.ContainsKey(u)) { piece.Free = true; S(b, "rule_off_not_free"); }
            if (!piece.Free) piece.Why = b.Retreating.ContainsKey(u) ? "in repair" : b.Watch.ContainsKey(u) ? "on watch" : Posted(b, u) || b.Army.G.Any(g => g.Post.ContainsKey(u)) ? "on a post" : b.Pickup.ContainsKey(u) || b.Raid != null && (b.Raid.Car == u || b.Raid.Escort == u || b.Raid.Men.Contains(u)) || b.Cappers.Values.Any(c => c.u == u) ? "on another task" : "in a fight";
            piece.Value = b.Value.GetValueOrDefault(u) + piece.With.Sum(x => b.Value.GetValueOrDefault(x)); piece.House = foot && b.Garrison.ContainsKey(u) && !b.Watch.ContainsKey(u) && !b.Army.G.Any(g => g.Post.ContainsKey(u));
            if (foot && Tune.SplitWatch.For(b.Uid) > 0f && b.Watch.TryGetValue(u, out var watch) && !watch.Recon && !b.Retreating.ContainsKey(u)) piece.Watches = watch.Zone;
            pieces.Add(piece);
        }
        (float, float) Where(int n) { int id = b.Army.G[n].Command?.Zone ?? b.Army.G[n].Zone; var z = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id); var p = z != null ? z.transform.position : b.Spawn; return (p.x, p.z); }
        var moved = b.Army.Assign(pieces, Where, n => b.Plan.Requests.Any(q => q.For == n) || (b.Sink != null && b.Bought?.For == n), Tune.GeneralFirst.For(b.Uid) > 0f ? n => HoldsOurs(b, b.Army.G[n], now) : null); foreach (var u in moved.Keys) { b.Garrison.Remove(u); if (all0) b.Watch.Remove(u); } int teams = moved.Keys.Count(b.Watch.ContainsKey); if (teams > 0) S(b, "watch_joins_guard", teams);
        if (AiOps.Guards(b.Army.G[0]) > 1 && Tune.GuardReturns.For(b.Uid) > 0f) foreach (var g in b.Army.G) foreach (var u in g.Post.Keys) if (b.Units.ContainsKey(u) && b.Army.Of(u) != g.Part) b.Army.Set(u, g.Part);   // one that heals is in no force and had lost its group
        foreach (var u in l.Where(u => !Aboard(u) && b.Units[u] == Role.Transport && !riders.ContainsKey(u))) { var own = b.HomeT.Where(k => k.Value == u && b.Units.ContainsKey(k.Key)).Select(k => k.Key).ToList(); b.Army.Set(u, own.Count > 0 ? b.Army.Of(own[0]) : 0); }
        if (moved.Count > 0) { S(b, "group_moves", moved.Count); if (Few(forceLogs++, 150)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: groups {string.Join(", ", b.Army.Groups().Select(g => $"{g.Id} {pieces.Where(p => b.Army.Of(p.Id) == g.Part).Sum(p => p.Size)}"))} ({moved.Count} piece(s) changed: {string.Join(", ", moved.GroupBy(m => m.Value).Select(m => $"{m.Count()} to {"ABCD"[m.Key]}"))})"); }
    }

    // ---- squads left far behind (Osama 23 Dec 2026: "why are there troops in the far back line?") ----
    // 24 Dec 2026, match g61 ("there's fucking infantry just [...] in the backlines"): only empty transports came for them, but since the rule for rides with an autocannon most rides are IFVs, which had driven on with the tanks.
    // Now its own ride comes back whatever it is, else the nearest empty transport, else an empty IFV within 1,200; after 25 s, from 700 behind the group, with no known enemy within 600 (before: 45 s, 1,200 and 1,200)
    // A calm squad that has sat for 25 s more than 700 from its group, and is not the only one on a zone of ours: the nearest empty ride with seats for it fetches it; without one it walks,
    // from cover to cover. onWay: until when nobody orders it otherwise, and whether it rides
    // Behind = 300 or more further from the enemy's spawn than the group's place: in match g71 rides fetched squads that had pushed ahead, 350 to 650 from the enemy, 14 times
    static readonly Dictionary<int, (float until, bool ride)> onWay = new(); static int fetchLogs; static readonly Dictionary<int, float> leftSince = new();
    static void Fetch(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        var used = new HashSet<int>();
        foreach (var u in b.Garrison.Keys.ToList())
        {
            if (!b.Units.ContainsKey(u) || Aboard(u) || b.Retreating.ContainsKey(u) || aimedAt.ContainsKey(u) || Aside("fetch", b, u, null)) continue; var p = PosOf(u); var g = b.Army.G[b.Army.Of(u)]; var post = GuardZone(b, u); if (p == Vector3.zero || post == null && (OnGuard(b, u) || g.MusterX == 0f && g.MusterZ == 0f)) continue;
            var to = post != null ? new Vector3(post.transform.position.x, p.y, post.transform.position.z) : new Vector3(g.MusterX, p.y, g.MusterZ); if (Flat(p, to) < 700f || HopEnemy(b, p, now) < 600f || Flat(p, b.EnemySpawn) < Flat(to, b.EnemySpawn) + Tune.FetchBehind.For(b.Uid)) { leftSince.Remove(u); continue; } if (!leftSince.TryGetValue(u, out float since)) { leftSince[u] = now; continue; } if (now - since < 25f) continue;
            var home = zones.FirstOrDefault(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(z.transform.position, p) < 300f); if (post == null && home != null && !bots.Any(o => o.TeamUid == b.TeamUid && o.Infantry.Any(q => q != u && !Aboard(q) && Flat(PosOf(q), home.transform.position) < 300f))) continue;
            int men = Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(u))), own = b.HomeT.GetValueOrDefault(u);
            bool Free(int c) => b.Units.TryGetValue(c, out var r) && r is Role.Transport or Role.Ifv && !used.Contains(c) && !aboard.ContainsValue(c) && !b.Retreating.ContainsKey(c) && !saving.ContainsKey(c) && !b.DropAt.ContainsKey(c) && !b.CargoTrucks.Contains(c) && !b.Cappers.Values.Any(k => k.u == c) && b.Raid?.Car != c && !b.Pickup.Values.Any(v => v.t == c) && seatsOf.GetValueOrDefault(c) >= men;
            int car = own != 0 && Free(own) ? own : b.Units.Keys.Where(c => Free(c) && !Posted(b, c) && (b.Units[c] == Role.Transport || Flat(PosOf(c), p) < 1200f)).OrderBy(c => b.Units[c] == Role.Transport ? 0 : 1).ThenBy(c => Flat(PosOf(c), p)).FirstOrDefault();
            if (car != 0) { parked.Remove(car); foreach (var w0 in b.Watch.Values) if (w0.Car == car) w0.Car = 0; foreach (var g0 in b.Army.G) g0.Wave.Remove(car); LeaveWay(bus, car); }
            if (car == 0 && Flat(p, to) > 1800f) { S(b, "left_behind_stays"); continue; }   // too far on foot: it keeps its building until a ride is free
            if (car == 0) { b.Garrison.Remove(u); onWay[u] = (now + 400f, false); S(b, "left_behind_walks"); if (Few(fetchLogs++, 40)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u}, {Flat(p, to):0} behind its group, walks to it"); continue; }
            used.Add(car); b.EmptyAt[car] = now; float d = Flat(PosOf(car), p);
            if (d > 200f) { if (!onWay.TryGetValue(car, out var w) || now > w.until) { onWay[car] = (now + 20f, true); Drive(bus, new List<int> { car }, new(), p, 20f, -9129); Note(b, car, "Fetch"); S(b, "ride_fetches_squad"); if (Few(fetchLogs++, 40)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: ride {car} fetches squad {u}, {d:0} away, {Flat(p, to):0} behind its group"); } continue; }
            b.Garrison.Remove(u); b.Cover.Remove(u); b.HomeT[u] = car; onWay[u] = onWay[car] = (now + 30f, true);
            MoveC(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged, ErrorRadius = 90f, LimitSpeed = false, UnitList = Ints(new List<int> { u, car }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9125 });
            S(b, "left_behind_picked_up");
        }
    }

    // ---- what the ground is like around a zone ----
    // Osama 23 Dec 2026: "generally speaking in heavy forest, the AI needs to buy infantry, tanks and vehicles die very fast in this game". Per cent of the map cells within 450 of the zone
    static readonly Dictionary<(int, float), (int forest, int town)> grounds = new(); static int groundLogs;
    static (int forest, int town) GroundOf(ObjectiveZoneScript z)
    {
        var p = z.transform.position; var k = (z.Data.UID, p.x); if (grounds.TryGetValue(k, out var g)) return g; int n = 0, f = 0, t = 0;
        for (float x = -450f; x <= 450f; x += 30f) for (float y = -450f; y <= 450f; y += 30f) { if (x * x + y * y > 450f * 450f) continue; int c = Terrain(new Vector3(p.x + x, p.y, p.z + y)); if (c < 0) return (0, 0); n++; if (c == 2) f++; else if (c == 3) t++; }
        g = grounds[k] = (100 * f / n, 100 * t / n); if (Few(groundLogs++, 40)) Log($"zone {z.Data.HUDText}: {g.forest} % forest, {g.town} % buildings within 450"); return g;
    }

    // the most enemy points known within 300 of one of them, seen in the last 60 s
    static int BigMass(Bot b, float now) { var l = Known2(b).Where(e => now - e.T < 60f && e.Type is not (8 or 16)).ToList(); int m = 0; foreach (var e in l) m = Math.Max(m, l.Where(o => Flat(o.At, e.At) < 300f).Sum(o => o.Cost)); return m; }

    // ---- ground nobody has looked at (Osama 23 Dec 2026: "the AI doesn't use recon to cover ground it can't see") ----
    // A zone counts as looked at when one of ours was within 700 of it, less in forest (at 32 % 430), a recon helicopter 900. The scouts go first where nobody has looked, the general is told how long ago it was.
    // No guess of what may stand there: a number that comes and goes with every look would turn the groups round (Osama 23 Dec 2026: "doesn't that make the AI schizo?")
    static readonly Dictionary<(string side, int zone), float> looked = new(); static float lookAt;
    static void LookAround(ObjectiveZoneScript[] zones, float now)
    {
        if (now - lookAt < 2f || zones == null) return; lookAt = now;
        foreach (var o in bots.Where(o => o.Group.Plus)) foreach (var u in o.Units.Keys)
        {
            if (Aboard(u)) continue; var p = o.Scouts.ContainsKey(u) || !o.LastPos.TryGetValue(u, out var lp) ? PosOf(u) : lp; if (p == Vector3.zero) continue; bool eye = o.Scouts.ContainsKey(u) && o.Units[u] == Role.Heli;
            foreach (var z in zones) if (z != null && z.Data != null && Flat(p, z.transform.position) < (eye ? 900f : 700f) * Math.Max(0.4f, 1f - 1.2f * GroundOf(z).forest / 100f)) looked[(o.Side, z.Data.UID)] = now;
        }
    }
    static void Looked(Bot b, List<OpsZone> zones, float now) { foreach (var z in zones) z.Looked = looked.TryGetValue((b.Side, z.Id), out float t) && t >= b.BattleAt ? (int)(now - t) : -1; }

    // ---- one ride for each squad, the spare ones are sold ----
    // Osama 23 Dec 2026: "the AI should know it can sell transports especially the lightly armed ones like humvees", "maybe it should be pairing a transport with an infantry squad and if it starts to have more
    // transports than infantry it starts selling?". A squad keeps the ride it came in. A ride without a living squad for 20 s goes to the nearest squad without one that fits in, else it is sold (the game pays
    // back up to 90 % of the price). Rides with an autocannon are Role.Ifv: they fight on. A sold ride still carries supply for squads, so this departs from Lateralus's rule of 19 Dec (sold only when that is
    // used up): the general's bots only
    static readonly Dictionary<int, float> spareAt = new(); static int sellLogs;
    static void SpareRides(EcsEventBus bus, Bot b, float now)
    {
        var line = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).SelectMany(f => f.Units).ToHashSet(); var paired = b.HomeT.Where(h => b.Units.ContainsKey(h.Key)).Select(h => h.Value).ToHashSet(); float age = now - b.BattleAt;
        foreach (var car in b.Units.Where(k => k.Value == Role.Transport && !Locked(k.Key)).Select(k => k.Key).ToList())
        {
            if (paired.Contains(car) || !line.Contains(car) || aboard.ContainsValue(car) || b.CargoTrucks.Contains(car) || b.Retreating.ContainsKey(car) || saving.ContainsKey(car) || b.DropAt.ContainsKey(car) || Posted(b, car) || b.Pickup.Values.Any(v => v.t == car)
                || b.Cappers.Values.Any(c => c.u == car) || b.Raid?.Car == car || (onWay.TryGetValue(car, out var w) && now < w.until)) { spareAt.Remove(car); continue; }
            if (!spareAt.TryGetValue(car, out float since)) { spareAt[car] = now; continue; } if (now - since < 20f || AsideBot("sell_rides", b, "sold a ride without a squad")) continue; spareAt.Remove(car); var p = PosOf(car);
            int squad = b.Infantry.Where(u => b.Units.ContainsKey(u) && !Aboard(u) && !(b.HomeT.TryGetValue(u, out int own) && b.Units.ContainsKey(own)) && AiFacts.SquadSize(unitIdOf.GetValueOrDefault(u)) <= seatsOf.GetValueOrDefault(car)).OrderBy(u => Flat(PosOf(u), p)).FirstOrDefault();
            if (squad != 0) { b.HomeT[squad] = car; S(b, "ride_new_squad"); if (Few(sellLogs++, 80)) Log($"bot {b.Uid} t={age:0}: ride {car} lost its squads, it now belongs to squad {squad}"); continue; }
            b.Units[car] = Role.Other; foreach (var f in b.Forces) f.Units.Remove(car); Leave(b, car); Note(b, car, "Sold");
            CmdRefund(bus, new NodeRefundData { UnitList = Ints(new List<int> { car }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
            S(b, "spare_ride_sold"); if (Few(sellLogs++, 80)) Log($"bot {b.Uid} t={age:0}: ride {car} has no squad left, back to base and sold ({b.Units.Count(k => k.Value == Role.Transport)} ride(s), {b.Infantry.Count(b.Units.ContainsKey)} squad(s) stay)");
        }
    }

    // ---- the general's fire orders ----
    static float fireAt; static int fireLogs;
    static void Fires(EcsEventBus bus, float now, float age)
    {
        if (llm == null || now - fireAt < 3f) return; fireAt = now; var team = bots.Where(b => b.Side == llmSide && b.Group.Plus).ToList(); if (team.Count == 0) return; var a = team[0]; foreach (var g in TeamGroups(a)) g.WaitFire = false;
        foreach (var f in llm.Fires.ToList())
        {
            if (f.Target != "") { FireTarget(bus, a, f, now, age); continue; }
            var zone = age >= f.Until ? null : zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == f.Zone); if (zone == null) continue; var goal = zone.transform.position; var near = Known2(a).Where(e => now - e.T < 75f && e.Type is not (8 or 16) && Flat(e.At, goal) < 600f).ToList();
            var foes = MissileFoes(near); float factor = MissileWorth(a); float Round(Vector3 at) => near.Select((e, i) => Flat(e.At, at) < 200f ? AiMissiles.Worth(foes[i], factor) : 0f).Sum(); bool fired = false; var marks = near.OrderByDescending(e => Round(e.At)).Take(3).ToList();
            foreach (var t in marks) if (Barrage(bus, a, t.At, Math.Max(80f, Round(t.At)), now)) { fired = true; if (f.FiredAt < f.WaitAt || f.FiredAt < 0f) { f.FiredAt = age; if (Few(fireLogs++, 60)) Log($"t={age:0}: shells on {zone.Data.HUDText} as ordered, an enemy position worth {Round(t.At):0}{AimedAt(a, t.At, 200f, now)}"); } break; }
            f.Note = near.Count == 0 ? "no known enemy there" : fired ? "firing now" : WhyNoShells(bus, a, marks[0].At, now); bool waits = AiGeneral.Waits(f, age, near.Count > 0);
            if (waits) foreach (var g in TeamGroups(a)) if (g.Zone == f.Zone) { g.WaitFire = true; S(a, "fire_wait_3s"); }
            string told = waits ? "waits for the shells" : f.Wait ? "does not wait: " + new string(f.Note.Where(c => !char.IsDigit(c)).ToArray()) : ""; if (told != f.Told) { f.Told = told; if (told != "" && Few(fireLogs++, 60)) Log($"t={age:0}: the attack on {zone.Data.HUDText} {(waits ? told : "does not wait: " + f.Note)}"); }
        }
        Advances(bus, a, team, now, age);
        GunsLook(bus, team, now); OwnFire(bus, team, now); if (AsideBot("staff_shells", a, "fired guns without an order")) return; MortarInfantry(bus, team, now);
        // Osama 24 Dec 2026: "I never see the AI LLM use arty or bombing with planes": without an order the guns and mortars that are loaded shell the dearest enemy position in their range by themselves
        foreach (var m in Masses(a, now)) if (Barrage(bus, a, m.at, m.worth, now)) { S(a, "shells_unordered"); break; }
    }
    // where the guns of a bot are placed: at the zone to be shelled when one of its groups goes there, else at the first one of the list, else at its strongest group's zone
    static int GunZone(Bot b)
    {
        if (!AiRules.Artillery.On(b.Group.Plus)) return b.Group.Zone; var l = llm?.Fires; float age = Time.unscaledTime - b.BattleAt; var f = l?.FirstOrDefault(f => age < f.Until && b.Army.Groups().Any(g => g.Zone == f.Zone)) ?? l?.FirstOrDefault(f => age < f.Until); return f?.Zone ?? Lead(b).Zone;
    }
}
