// FA Commander: vehicles that save themselves, and the line on a zone. TEST BRANCH ONLY (Osama 22 Dec 2026, thread 1567745029781454889):
//  - "does the AI have a sense of unit preservation? like when a unit is in trouble, will he try to move it and cover it so it doesn't just die?" Until now only
//    health counted: of 210 vehicles that died in three test matches 116 went from over half health to dead in one hit, so the rule at 50 % never ran.
//    Now, every second: an enemy weapon that aims at a vehicle, is in range and goes through its armour is a danger. The vehicle reverses to the nearest place
//    within 240 that those weapons cannot see (ground weapons only: nothing hides from a plane; match g7: AA reversed 30 from Kh-31s 3,500 away), waits there until nobody has aimed at it for 6 s (25 s at most), and goes on with its group.
//  - "the AI likes to blob units ... instead of creating a sort of front line" -> HoldLine: squads in front, vehicles behind them, 90 apart, facing the enemy.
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
    sealed class Aim { public Vector3 From; public float Dist, Range, Damage; public string Name; public bool Foot; }
    sealed class Saving { public float At, Until, LastAimed; public Vector3 Spot, Was; public int Zone; public bool Held; }   // Was, Zone, Held: CommanderKeep.cs
    static readonly Dictionary<int, List<Aim>> dangers = new();           // our vehicle -> weapons aiming at it that go through its armour
    static readonly Dictionary<int, Saving> saving = new(); static readonly Dictionary<int, float> savedAt = new();
    static readonly Dictionary<int, (float kin, float heat, float top, float kinTop, float hp)> armourOf = new(); static int saveLogs, saveSearches; static float saveSecond; static bool saveOff;

    // the round goes through this vehicle's armour from there and takes a quarter of its health
    static bool Pierces(int uid, Il2CppBrokenArrow.DataBase.Models.Ammunitions am, float dist, float range)
    {
        var a = armourOf[uid]; float pen = Mathf.Lerp(am.PenetrationAtMinRange, am.PenetrationAtGroundRange, range > 0f ? dist / range : 1f); bool heat = am.ArmorTargeted.ToString().StartsWith("H", StringComparison.OrdinalIgnoreCase);
            float arm = am.TopArmorAttack ? (heat ? a.top : a.kinTop) : heat ? a.heat : a.kin; return pen > arm && am.Damage >= 0.25f * a.hp;
    }
    static bool Danger(int uid, Il2CppBrokenArrow.DataBase.Models.Ammunitions am, Vector3 from, float dist, float range, bool foot)
    {
        if (saveOff || !armourOf.ContainsKey(uid)) return false;
        try
        {
            if (!Pierces(uid, am, dist, range)) return false;
            if (!dangers.TryGetValue(uid, out var l)) dangers[uid] = l = new(); l.Add(new Aim { From = from, Dist = dist, Range = range, Damage = am.Damage, Name = am.Name, Foot = foot }); return true;
        }
        catch (Exception e) { saveOff = true; Log("vehicles do not save themselves: round or armour not readable: " + (e.InnerException ?? e).Message); return false; }
    }

    // tank_threat_back (Osama 28 Dec 2026, live match: "there's no tank preservation, after getting low health and smoking, he should return to the backline to repair"; Virgil, V199). hitAt: when a unit last lost health (looked at every 2 s)
    static readonly Dictionary<int, float> hitAt = new(), threatAt = new();
    static bool ThreatBack(Bot b, int u) => AiRules.TankThreatBack.On(b.Group.Plus) && Tune.TankThreatBack.For(b.Uid) >= 0.5f && b.Units.TryGetValue(u, out var r) && r is Role.Armor or Role.Ifv;
    static ObjectiveZoneScript OurZoneAt(Bot b, Vector3 p) => zones?.FirstOrDefault(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(z.transform.position, p) < 400f); static bool OnOurZone(Bot b, Vector3 p) => OurZoneAt(b, p) != null;
    static bool LastOnZone(Bot b, int u, Vector3 p)
    {
        if (Tune.HoldStays.For(b.Uid) < 0.5f || OurZoneAt(b, p) is not { } z) return false; bool Here(int x) => PosOf(x) is var q && q != Vector3.zero && Flat(q, z.transform.position) < 400f;
        var team = bots.Where(o => o.TeamUid == b.TeamUid).ToList(); return !team.Any(o => o.Units.Any(k => k.Key != u && k.Value is (Role.Armor or Role.Ifv) && !o.Retreating.ContainsKey(k.Key) && Here(k.Key))) && team.Any(o => o.Infantry.Any(x => o.Units.ContainsKey(x) && Here(x)));
    }

    static void Save(EcsEventBus bus, Bot b, float now)
    {
        if (!AiRules.SaveVehicles.On(b.Group.Plus)) return; GetOut(bus, b, now);
        if (now - saveSecond >= 1f) { saveSecond = now; saveSearches = 0; }
        foreach (var u in saving.Keys.Where(u => b.Units.ContainsKey(u)).ToList())
        {
            var s = saving[u]; if (dangers.ContainsKey(u)) s.LastAimed = now;
            if (!b.Retreating.ContainsKey(u) && now < s.Until && now - s.LastAimed < 6f) continue; if (StaysHidden(b, u, s, now)) continue;
            saving.Remove(u); savedAt[u] = now; foreach (var g in b.Army.G) g.Last.Remove(u); foreach (var f in b.Forces) if (f.Support && f.Units.Contains(u)) f.OrderedAt = -99f; S(b, "saved_goes_on");
        }
        foreach (var (u, l) in dangers)
        {
            bool keep = Keeps(b), team = keep && l.Any(x => x.Foot);   // keep_tanks: no pause between two saves, and no duel with an infantry weapon
            bool threat = ThreatBack(b, u) && AiOps.BacksOff(b.Hp.GetValueOrDefault(u, 1f), Tune.TankThreatHealth.For(b.Uid), now - hitAt.GetValueOrDefault(u, -99f));
            if (!b.Units.TryGetValue(u, out var role) || saving.ContainsKey(u) || b.Retreating.ContainsKey(u) || b.DropAt.ContainsKey(u) || !(keep && (team || !keepFoot)) && now - savedAt.GetValueOrDefault(u, -99f) < (threat ? 5f : 30f) || saveSearches >= 4) continue;
            var p = PosOf(u); if (p == Vector3.zero) continue; float hp = b.Hp.GetValueOrDefault(u, 1f), left = hp * armourOf[u].hp, mine = AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u)); var near = l.OrderBy(x => x.Dist).First();
            bool tank = role == Role.Armor && !AiClass.Support(gameDb?.Get(unitIdOf.GetValueOrDefault(u)), AiRules.LightTanksSupport.On(b.Group.Plus), Tune.LightBacksOff.For(b.Uid)); if (role == Role.Armor && !tank) S(b, "light_tank_under_fire");   // light_backs_off
            bool deadly = l.Sum(x => x.Damage) >= 0.9f * left, reply = mine >= near.Dist && role is Role.Armor or Role.Ifv or Role.AT, assault = notes.GetValueOrDefault(u) == "Assault";
            // a healthy tank or IFV that can shoot back at a single opponent fights on, and a wave that goes in is not stopped by one gun
            if (!threat && !team && (reply && !(deadly && (l.Count >= 2 || hp < 0.7f || !tank)) || (assault && l.Count < 2 && hp >= 0.7f))) continue;
            if (Aside("back_off", b, u, $"backed it into cover from {near.Name}")) continue;
            saveSearches++; bool holds = threat && LastOnZone(b, u, p); bool hid = Hide(p, l, out var spot); if (holds && (!hid || !OnOurZone(b, spot))) { S(b, "tank_threat_stays"); continue; }   // the last vehicle with squads that hold: cover on the zone or none
            if (!hid) { if (threat) { var rear = b.Spawn - p; rear.y = 0f; spot = p + rear.normalized * Math.Min(300f, rear.magnitude); S(b, "tank_threat_no_cover"); } else if (l.All(x => x.Dist + 200f > x.Range)) spot = p + (p - near.From).normalized * 220f; else { S(b, "save_no_cover"); continue; } }
            if (!Reverse(u, spot)) continue; saving[u] = new Saving { At = now, Until = now + 25f, LastAimed = now, Spot = spot, Was = p, Zone = b.Army.G[b.Army.Of(u)].Zone }; Note(b, u, "Save"); S(b, "save_itself"); if (threat) { threatAt[u] = now; S(b, "tank_threat_back"); RetreatSmoke(bus, b, u, role, now); }
            if (Few(saveLogs++, 60)) Log($"bot {b.Uid}: {role} {u} ({hp:P0} health) aimed at by {l.Count}, first {near.Name} at {near.Dist:0} of {near.Range:0}{(reply ? "" : ", cannot shoot back")}: reverses {Flat(p, spot):0} out of sight");
        }
    }

    // Osama 23 Dec 2026: "often times in the opener wheeled transports get there and just don't unload the infantry", "why can't we just have it so it unloads the moment it gets to a
    // spot?" Rides unload on arrival (Ride, CommanderGround.cs); this catches one that stops short of its spot: a loaded ride that stands 5 s lets its squads out.
    static readonly Dictionary<int, (Vector3 at, float since)> stood = new(); static readonly Dictionary<int, int> droveOn = new(); static int outLogs;
    static void GetOut(EcsEventBus bus, Bot b, float now)
    {
        if (stateBroken || b.BattleAt < 0f) return;
        foreach (var c in new HashSet<int>(aboard.Values.Where(c => !Locked(c))))
        {
            if (!b.Units.TryGetValue(c, out var role) || role is Role.Heli or Role.Air or Role.AirAssault or Role.Supply || b.Retreating.ContainsKey(c)) continue;
            var p = PosOf(c); if (p == Vector3.zero) continue; if (!stood.TryGetValue(c, out var s) || Flat(s.at, p) > 15f) { stood[c] = (p, now); continue; }
            if (now - s.since < 5f || Flat(p, b.Spawn) < 500f || b.Spawns.Any(x => Flat(x.pos, p) < 500f) || (b.UnloadAt.TryGetValue(c, out float last) && now - last < 10f)) continue;
            // Osama 23 Dec 2026, match g22: "why are there troops in the far back line?" Three squads got out at the team's second spawn point (only the first was known here), one on the road 3,900 from
            // its zone. Far from where it goes and with nobody near, the ride gets its order again, three times at most
            float left = b.DropAt.TryGetValue(c, out var drop) ? Flat(p, drop.at) : Flat(p, b.Goal); if (left > 600f && !aimedAt.ContainsKey(c) && HopEnemy(b, p, now) > 1000f && droveOn.GetValueOrDefault(c) < 3) { droveOn[c] = droveOn.GetValueOrDefault(c) + 1; stood[c] = (p, now); foreach (var g in b.Army.G) g.Last.Remove(c); S(b, "ride_drives_on"); continue; }
            b.UnloadAt[c] = now; b.Unloads++; S(b, "ride_stood_unload");
            CmdUnload(bus, new UnloadCommandData { UnitsList = Ints(new List<int> { c }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
            if (Few(outLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: loaded ride {c} stands, {left:0} from where it goes: squads get out");
        }
    }

    // nearest place within 240 that none of the weapons can see: a building, a rise or 60 of forest between them (map cells, 10 per step)
    static bool Hide(Vector3 p, List<Aim> l, out Vector3 spot)
    {
        spot = p; if (coverBroken) return false;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return false; var away = p - l[0].From; away.y = 0f; away = away.normalized;
            for (float d = 30f; d <= 240f; d += 30f)
                foreach (int deg in new[] { 0, 30, -30, 60, -60, 90, -90 })
                {
                    var q = p + Quaternion.Euler(0f, deg, 0f) * away * d; int t = (int)Pixel(map, q).TerrainData; if (t is 3 or 5 || CrossesWater(p, q)) continue;
                    if (l.Take(3).All(x => !Sees(map, x.From, q))) { spot = q; return true; }
                }
        }
        catch (Exception e) { Err("hide", e); }
        return false;
    }
    static bool Sees(Il2CppBrokenArrow.Client.Ecs.Navigation.MapMetaData map, Vector3 a, Vector3 q)
    {
        float d = Flat(a, q), ha = Pixel(map, a).Height + 2.5f, hq = Pixel(map, q).Height + 2f; int wood = 0;
        for (float s = 15f; s < d - 5f; s += 10f)
        {
            var px = Pixel(map, Vector3.Lerp(a, q, s / d)); if (px.Height > Mathf.Lerp(ha, hq, s / d)) return false;
            if ((int)px.TerrainData == 2 && ++wood >= 6) return false;
        }
        return true;
    }

    // the line on a zone: every unit has its own place, kept until it dies or goes elsewhere; the groups of a team share the places
    static readonly Dictionary<int, (int team, int zone, int slot)> line = new();
    static Vector3 LinePlace(Bot b, int u, ObjectiveZoneScript z, float now)
    {
        bool foot = b.Infantry.Contains(u); var c = LineCentre(b, z); int zone = z.Data.UID; if (!line.TryGetValue(u, out var at) || at.zone != zone)
        {
            foreach (var k in line.Keys.Where(k => !entByUid.ContainsKey(k)).ToList()) line.Remove(k); line.Remove(u);
            var used = line.Where(k => k.Value.team == b.TeamUid && k.Value.zone == zone && bots.Any(o => o.Infantry.Contains(k.Key)) == foot).Select(k => k.Value.slot).ToHashSet(); int n = 0; while (used.Contains(n)) n++; line[u] = at = (b.TeamUid, zone, n);
        }
        var dir = Facing(b, c, now) - c; dir.y = 0f; if (dir.magnitude < 60f) dir = b.EnemySpawn - c; dir.y = 0f; dir = dir.normalized; var side = new Vector3(-dir.z, 0f, dir.x);
        int col = at.slot % 7, row = at.slot / 7; float off = (col % 2 == 0 ? 1 : -1) * ((col + 1) / 2) * 90f + (row % 2) * 45f; return c + dir * ((foot ? 110f : 0f) - row * 80f) + side * off;
    }
    static void HoldLine(EcsEventBus bus, Bot b, List<int> units, ObjectiveZoneScript z, Dictionary<int, List<int>> riders, float now)
    {
        var goal = z.transform.position; var car = units.Where(riders.ContainsKey).ToList(); if (car.Count > 0) { bool quiet = AiOps.EnemyAt(Known(b, now), goal.x, goal.z, 800f) <= 0f && FindCover(goal, 250f, new HashSet<long>(), out _, out _); FindCover(goal, 250f, new HashSet<long>(), out var door, out _); Ride(bus, b, car, quiet ? door : goal, quiet ? 110f : DropRange, RidersOf(car, riders)); }   // beside a building
        foreach (var u in units.Where(u => !riders.ContainsKey(u)))
        {
            var q = LinePlace(b, u, z, now);
            if (b.Infantry.Contains(u)) { if (b.Units[u] == Role.AT && AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)) >= 450f) AtCover(bus, b, u, Facing(b, goal, now)); else CoverRoute(bus, b, u, z.Data.UID, q, now); }
            else Stand(bus, b, u, riders, FindCover(q, 60f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 ? s : q, 15f, -9123);
        }
    }
}
