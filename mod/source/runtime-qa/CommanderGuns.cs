// FA Commander, the general's team: what the choice of a place for a gun needs to know (AiGuns.cs; Virgil V950, V956), one gun at a dump, and what the match report says about our guns. The looks and the counters run with every number at 0;
// orders differ from before only when the server sends gun_apart, gun_salvos, gun_missions or gun_dump
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static GunBook gunBook = new(); static readonly Dictionary<int, (Vector3 to, float at)> gunTo = new(); static readonly Dictionary<string, string> artyShown = new(); static readonly List<(string side, Vector3 at, float t)> gunHot = new();
    static readonly Dictionary<int, int> lossById = new(); static readonly Dictionary<int, float> gunHitSeen = new(), gunWaits = new(), gunLeaves = new(); static readonly Dictionary<int, (float since, float at)> gunDue = new(); static float gunLookAt; static int gunLostLogs; static bool gunBookBroken; static readonly HashSet<int> gunHalt = new();   // gunHalt: a fire order or a stop ended its order to go. It rolls on a little and stands where it stands, not where it was sent
    static void GunsReset() { gunBook = new(); gunTo.Clear(); artyShown.Clear(); gunHot.Clear(); lossById.Clear(); gunHitSeen.Clear(); gunWaits.Clear(); gunLeaves.Clear(); gunDue.Clear(); gunHalt.Clear(); gunLookAt = 0f; gunLostLogs = 0; gunBookBroken = false; }
    // a fire order ends an order to go: in 141 recorded matches a gun that stood and got one within 5 s after it went 16 units in 35 s instead of 227. It does not go on after the salvo: of 525 that stopped 8 did, 50 left for another place, the others stood or got a new order. And the other way round: an order to go within 3 s after a fire order, and the salvo fell in 24 % of 143, without one in 82 %. So a gun the rule sends away from its place gets none until it is there, 45 s at most
    static bool GunLeaves(int u, Vector3 p, float now) => gunLeaves.TryGetValue(u, out float until) && now < until && !gunHalt.Contains(u) && gunTo.TryGetValue(u, out var g) && Flat(g.to, p) > AiGuns.Inside;
    // it has fired its number, or a gun near it was hit, and a free place is there: only the 25 s after its last order or the 60 s after its last move still keep it. When both are over within one look at the places (6 s), or when it has been free to go for 30 s and every order put it off again, it gets no order from Barrage until it goes.
    // Without this, shells every 30 s (looked at every 3 s, before the places, every 6 s) began the 25 s anew each time and a howitzer with three targets never left (TARS #937). 13 s: two looks at the places; where nobody looks, nobody is kept silent. The general's direct order is not refused
    static void GunDue(int u, AiGuns.Look l)
    {
        if (l.Missions <= 0) { gunDue.Remove(u); return; } float fired = l.Fired, moved = l.Moved; l.Fired = l.Moved = -99f; var go = AiGuns.Move(l); l.Fired = fired; l.Moved = moved; if (go?.why is not ("it has fired" or "a gun near it was hit") && !(go != null && l.HasFired)) { gunDue.Remove(u); return; }   // also when its zone is another one by now and the way is called "to its zone"
        gunDue[u] = (gunDue.TryGetValue(u, out var d) ? d.since : Math.Max(l.Now, moved + AiGuns.Settle), l.Now);
    }
    static bool GunGoesNext(int u, float now) => gunDue.TryGetValue(u, out var d) && now - d.at < 13f && (Math.Max(gunFired.GetValueOrDefault(u, -99f) + AiGuns.Mission, gunMoved.GetValueOrDefault(u, -99f) + AiGuns.Settle) <= now + 6f || now - d.since > 30f);
    static int GunRole(int u) => gameDb?.Get(unitIdOf.GetValueOrDefault(u))?.Role ?? 0;
    static bool BigGun(Bot b, int u) => b.Units.TryGetValue(u, out var r) && r == Role.Arty && !b.Mortars.Contains(u) && GunRange(b, u).max >= 900f;
    // every launcher and howitzer of the team but this one: at, where it stands; to, where it goes, on a trip its dump, else the same place. A gun on its way counts at both: TARS #920, a second gun was sent onto one that had not set out yet
    static List<(Vector3 at, Vector3 to)> GunSpots(Bot b, int but, float now)
    {
        var l = new List<(Vector3, Vector3)>();
        foreach (var o in bots.Where(o => o.TeamUid == b.TeamUid)) foreach (var u in o.Units.Keys.Where(u => u != but && BigGun(o, u)).ToList())
        {
            var p = PosOf(u); bool booked = gunBook.Guns.TryGetValue(u, out var e); if (p == Vector3.zero && booked) p = new Vector3(e.X, 0f, e.Z);   // its place cannot be read at this moment: the one of the last look, however old
            var to = o.Retreating.ContainsKey(u) && o.RepairAt.TryGetValue(u, out var d) ? d : !gunHalt.Contains(u) && gunTo.TryGetValue(u, out var g) && (now - g.at < 240f || booked && e.Where == "road") ? g.to : p; if (to == Vector3.zero) to = p; if (p == Vector3.zero) p = to; if (p != Vector3.zero) l.Add((p, to));
        }
        return l;
    }
    static AiGuns.Look GunLook(Bot b, int u, float now, Vector3 p, Vector3 goal, float min, float max, bool busy)
    {
        var l = new AiGuns.Look { Unit = u, Now = now, X = p.x, Z = p.z, GoalX = goal.x, GoalZ = goal.z, HomeX = b.Spawn.x, HomeZ = b.Spawn.z, Min = min, Max = max, Fired = gunFired.GetValueOrDefault(u, -99f), Moved = gunMoved.GetValueOrDefault(u, -99f), Busy = busy, Mortar = b.Mortars.Contains(u), Foes = Threats(b).Select(g => (g.x, g.z)).ToList() };
        if (l.Mortar || !AiRules.GunsApart.On(b.Group.Plus)) return l; l.Apart = Tune.GunApart.For(b.Uid); l.Salvos = (int)Tune.GunSalvos.For(b.Uid); l.Howitzer = (int)Tune.GunMissions.For(b.Uid); if (l.Apart <= 0f && l.Salvos <= 0 && l.Howitzer <= 0) return l;
        l.Launcher = GunRole(u) is AiUnit.MLRS or AiUnit.LAM; l.Shown = artyShown.ContainsKey(b.Side); l.Missions = gunBook.Since(u); l.Fresh = !gunTo.ContainsKey(u); var spots = GunSpots(b, u, now); l.Others = spots.Select(o => (o.to.x, o.to.z)).ToList(); l.Leaving = spots.Where(o => o.at != o.to).Select(o => (o.at.x, o.at.z)).ToList(); l.Targets = Masses(b, now).Select(m => (m.at.x, m.at.z)).ToList(); l.Ground = (x, z) => GunGround(x, z);
        l.Hot = gunHot.Any(h => h.side == b.Side && now - h.t < AiGuns.HotFor && h.t > l.Moved && Flat(h.at, p) < AiGuns.HotNear); return l;
    }
    static bool GunGround(float x, float z)
    {
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return true; int px = map.WorldToPixelX(x), pz = map.WorldToPixelY(z); if (px < 0 || pz < 0 || px > map._maxX || pz > map._maxY) return false;
            return (int)Pixel(map, new Vector3(x, 0f, z)).TerrainData is not (3 or 5);   // a building, water
        }
        catch { return true; }
    }
    // gun_dump 1: the dumps that have no gun of ours at them or on its way; 0, or no such dump: all of them
    static bool OneGunADump(Bot b, int u) => AiRules.GunsApart.On(b.Group.Plus) && Tune.GunDump.For(b.Uid) >= 0.5f && BigGun(b, u);
    static List<(Vector3 at, float kg, Il2CppDefaultEcs.Entity e)> FreeDumps(Bot b, int u) => AiGuns.Free(Dumps(b).Where(c => c.kg >= 300f).ToList(), c => (c.at.x, c.at.z), GunSpots(b, u, Time.unscaledTime).SelectMany(o => new[] { (o.at.x, o.at.z), (o.to.x, o.to.z) }).ToList());
    // every dump with 300 kg has a gun and this one does not go yet
    static bool GunWaits(Bot b, int u, float ammo, float now)
    {
        bool taken = Dumps(b).Any(c => c.kg >= 300f) && FreeDumps(b, u).Count == 0; if (taken) gunWaits.TryAdd(u, now); if (taken && !AiGuns.Leaves(ammo, true, now - gunWaits[u])) return true; gunWaits.Remove(u); return false;
    }
    // every fire order of a gun goes through here: when, and its ammunition at that moment (below 0: not readable)
    // It ends an order to go: a gun on its way stops, after 11 units (a howitzer) or 9 (a launcher), 90 % under 30 (368 cases in 112 matches, looks 5 s apart). So its place is where it stands at each look, not where it was at the order (TARS #931: the next gun waited for a dump 295 away from a gun that stood at 329)
    static void GunOrdered(EcsEventBus bus, int u, float now) { gunFired[u] = now; gunBook.Ordered(u, now, GunAmmo(bus, u)); gunLeaves.Remove(u); gunHalt.Add(u); }
    // every order to go, whoever gives it, goes through here (MoveC, MoveS, Reverse, the direct "capture"): what it fired until now belongs to the old place. An order to a dump only ends the count, the trip has its own place (RepairAt)
    static void GunGoes(int u, Vector3 to, float now, bool trip = false)
    {
        if (GunRole(u) is not (AiUnit.MLRS or AiUnit.LAM or AiUnit.Artillery)) return; gunBook.Sent(u); gunLeaves.Remove(u); gunDue.Remove(u); gunHalt.Remove(u); if (trip) gunTo.Remove(u); else gunTo[u] = (to, now);
    }
    static void GunsGo(Il2CppSystem.Collections.Generic.IReadOnlyList<int> list, Vector3 to) { var l = list?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null) for (int i = 0; i < l.Count; i++) GunGoes(l[i], to, Time.unscaledTime); }
    // 23 of 204 orders in the logs of 1 Jan 2027 fired nothing; such a one is no mission and moves no gun. Less ammunition once = one mission, and it is over; also over, with none: a trip, and 30 s after the time the gun needs to aim (TARS #923: a silent order that stays open takes a drop of two minutes later for its own)
    static void GunShot(EcsEventBus bus, int u, bool away, float now)
    {
        if (away) { gunBook.Over(u); return; } if (gunBook.Open(u) is not { } at) return; gunBook.Read(u, GunAmmo(bus, u)); if (now - at > AiFacts.GunAim(unitIdOf.GetValueOrDefault(u)) + 30f) gunBook.Over(u);
    }
    static void GunShown(string side, string why, Bot b, float now) { if (artyShown.TryAdd(side, why)) Log($"GUNS {side} t={now - b.BattleAt:0}: the enemy has shown artillery: {why}"); }
    // nobody we know of is near enough to have done it with a gun or a missile of his own: shells
    static bool FromFar(Bot b, Vector3 p, float now) => !Known2(b).Any(e => now - e.T < 60f && Flat(e.At, p) < 1250f);
    static void GunsLook(EcsEventBus bus, List<Bot> team, float now)
    {
        if (gunBookBroken || team.Count == 0 || now - gunLookAt < 5f && now >= gunLookAt) return; gunLookAt = now;
        try
        {
            gunHot.RemoveAll(h => now - h.t > 60f); if (!artyShown.ContainsKey(team[0].Side) && Known2(team[0]).FirstOrDefault(e => e.Role is AiUnit.MLRS or AiUnit.LAM or AiUnit.Artillery) is { } his) GunShown(team[0].Side, "one was seen", team[0], now);
            bool ours(int u) => bots.Any(b => b.Units.ContainsKey(u)); gunBook.Forget(ours); gunHalt.RemoveWhere(u => !ours(u)); foreach (int u in gunTo.Keys.Concat(gunLeaves.Keys).Concat(gunWaits.Keys).Concat(gunDue.Keys).Where(u => !ours(u)).ToList()) { gunTo.Remove(u); gunLeaves.Remove(u); gunWaits.Remove(u); gunDue.Remove(u); }   // sold, or lost in a way GunLost does not see
            foreach (var b in team) foreach (var u in b.Units.Keys.Where(u => BigGun(b, u)).ToList())
            {
                var p = PosOf(u); if (p == Vector3.zero) continue; bool away = b.Retreating.ContainsKey(u), there = away && b.RepairAt.TryGetValue(u, out var d) && Flat(d, p) < 60f; if (away) gunTo.Remove(u);
                var e = gunBook.Of(u, GunRole(u) is AiUnit.MLRS or AiUnit.LAM); GunShot(bus, u, away, now); float dt = gunBook.Seen(e, now, p.x, p.z, away, there, Flat(b.Spawn, p)); if (dt > 0f) S(b, $"gun_s_{(e.Launcher ? "launcher" : "howitzer")}_{(away ? "away" : e.Where)}", (int)Math.Round(dt));
                float hit = hitAt.GetValueOrDefault(u, -99f); if (hit > gunHitSeen.GetValueOrDefault(u, -99f)) { gunHitSeen[u] = hit; if (now - hit < 15f && FromFar(b, p, now)) { gunHot.Add((b.Side, p, now)); GunShown(b.Side, $"gun {u} was hit and no enemy is known within 2,500 m", b, now); } }
            }
        }
        catch (Exception x) { gunBookBroken = true; Log("our guns are not written down in this match: " + (x.InnerException ?? x).Message); }
    }
    static void GunLost(Bot b, int u, float now)
    {
        if (gunBookBroken || !gunBook.Guns.TryGetValue(u, out var e)) return;
        try
        {
            var killer = gameDb?.Get(lossById.GetValueOrDefault(u)); var at = new Vector3(e.X, 0f, e.Z); bool arty = killer != null ? killer.Role is AiUnit.MLRS or AiUnit.LAM or AiUnit.Artillery or AiUnit.Mortar : FromFar(b, at, now); if (arty) { gunHot.Add((b.Side, at, now)); if (killer == null || killer.Role != AiUnit.Mortar) GunShown(b.Side, $"gun {u} was lost to {killer?.Name.Trim() ?? "shells, as it seems: no enemy is known within 2,500 m"}", b, now); }
            int n = gunBook.Lost(u, now); S(b, "guns_lost"); S(b, "guns_lost_" + e.Where); if (arty) S(b, killer != null ? "guns_lost_to_artillery" : "guns_lost_from_far"); if (n > 0) S(b, "guns_lost_together", n);
            if (Few(gunLostLogs++, 80)) Log($"GUN LOST bot {b.Uid} t={now - b.BattleAt:0}: {gameDb?.Get(unitIdOf.GetValueOrDefault(u))?.Name.Trim()} {u} {(e.Where == "place" ? "at its place" : e.Where == "road" ? "on the road" : e.Where == "dump" ? "at a dump" : "at the spawn")}, {(e.First >= 0f ? $"{now - e.First:0} s after its first shot from there, {e.Missions} missions" : "no shot from there")}, {(n > 0 ? "another gun of ours within 600 m and 20 s" : "alone")}, by {killer?.Name.Trim() ?? "nothing named"}");
        }
        catch (Exception x) { gunBookBroken = true; Log("our guns are not written down in this match: " + (x.InnerException ?? x).Message); }
        gunTo.Remove(u); gunWaits.Remove(u); gunLeaves.Remove(u); gunDue.Remove(u); gunHalt.Remove(u);
    }
}
