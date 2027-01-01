// FA Commander: overwatch (Lateralus 22 Dec 2026: "Bots should have a lot more success if they spam cheap ATGMs and learn to put them in tall buildings,
// especially if we can get bots to learn to park vehicles with IFV-style supply immediately behind the building", "jump out and hide behind the building
// when they reach panicked state, and jump back in when they are calm", "buy a lot of the cheap recon teams, and find tall buildings to put them in and
// leave them there just to spot"). Anti-tank teams with 500 or more range and recon teams on foot near their group's zone take the best free tall building.
// The tall buildings around each zone are found once per match from the map's cells.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    internal sealed class Watcher { public Vector3 At, Face; public int Zone, Car, Tries; public bool Recon; public float Since, OrderedAt, HidAt = -1f, FarSince = -1f, EmptySince = -1f, DoorSince = -1f; }   // EmptySince: no known enemy in its range and in sight since then; DoorSince: in front of its house since then
    static readonly Dictionary<int, List<(Vector3 at, float h)>> talls = new(); static int watchLogs; static bool stressBroken;
    static List<(Vector3 at, float h)> Talls(int zone, Vector3 c)
    {
        if (talls.TryGetValue(zone, out var l)) return l; talls[zone] = l = new(); if (coverBroken) return l;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) { talls.Remove(zone); return l; }
            var best = new Dictionary<(int, int), (Vector3 at, float h)>(); long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (float dx = -700f; dx <= 700f; dx += 20f)
                for (float dz = -700f; dz <= 700f; dz += 20f)
                {
                    if (dx * dx + dz * dz > 490000f) continue; var q = new Vector3(c.x + dx, c.y, c.z + dz); var px = Pixel(map, q); if ((int)px.TerrainData != 3) continue;
                    float h = px.Height - Ground(map, q, px.Height); if (h < 8f) continue; var k = (Mathf.RoundToInt(q.x / 60f), Mathf.RoundToInt(q.z / 60f));
                    if (!best.TryGetValue(k, out var o) || h > o.h) best[k] = (q, h);
                }
            l.AddRange(best.Values);
            if (talls.Count <= 14) Log($"zone {zone}: {l.Count} tall buildings within 700 (highest {(l.Count > 0 ? l.Max(x => x.h) : 0f):0} m), {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
        }
        catch (Exception e) { Err("tall buildings", e); }
        return l;
    }
    // where the enemy is, seen from a zone: the nearest known enemy (for the LLM's team: on the ground) within 1,500, else the ground 400 beyond the zone
    static Vector3 Facing(Bot b, Vector3 goal, float now)
    {
        float d = 1500f; Vector3 f = Vector3.zero; foreach (var e in Known2(b)) if (now - e.T < 60f && !(AiRules.WatchPosts.On(b.Group.Plus) && e.Type is 8 or 16) && Flat(e.At, goal) < d) { d = Flat(e.At, goal); f = e.At; }
        if (f != Vector3.zero) return f; var dir = b.EnemySpawn - goal; dir.y = 0f; return goal + dir.normalized * 400f;
    }
    // "atgm teams need to prioritize taller buildings that are facing the enemy, oftentimes they take buildings that can't see much" (Osama 24 Dec 2026): the share of the ground a squad in this building sees within
    // its range, 45 degrees to each side of the way to the enemy. By the game's own rules: a squad in a building shoots from its middle, at 80 % of its height (ShootPosition); ground and houses block, trees do not as a wall, only after some
    // 60 of woods on the line (docs/engine/low-altitude-and-air-sight.md, 3b to 3d). Until 24 Dec 2026 one row of trees was a wall and the first 40 did not count, so a higher house next door did not either
    static readonly Dictionary<(int, int, int, int), float> views = new();
    static float View(Vector3 at, Vector3 face, float range)
    {
        float to = Mathf.Atan2(face.z - at.z, face.x - at.x); int dir = Mathf.RoundToInt(to * 8f / Mathf.PI); to = dir * Mathf.PI / 8f; var key = (Mathf.RoundToInt(at.x / 10f), Mathf.RoundToInt(at.z / 10f), dir, Mathf.RoundToInt(range / 100f)); if (views.TryGetValue(key, out float v)) return v;
        var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return 1f; float eye = Eye(map, at); int seen = 0, all = 0; var woods = new List<(float d, float top)>();
        for (int k = -4; k <= 4; k++)
        {
            float a = to + k * Mathf.PI / 16f, steep = float.MinValue, x = Mathf.Cos(a), z = Mathf.Sin(a); woods.Clear();
            for (int i = 2; i * 10f <= range; i++)
            {
                float d = i * 10f; var px = Pixel(map, new Vector3(at.x + x * d, 0f, at.z + z * d)); int kind = (int)px.TerrainData;
                if (i % 2 == 0 && kind is not (2 or 3 or 5)) { all++; float t = (px.Height + 2f - eye) / d; if (t >= steep) { int n = 0; foreach (var w in woods) if (eye + t * w.d < w.top) n++; if (n <= 6) seen++; } }
                if (kind == 2) woods.Add((d, px.Height + 15f)); else steep = Math.Max(steep, (px.Height - eye) / d);
            }
        }
        return views[key] = all == 0 ? 0f : seen / (float)all;
    }
    static float Eye(Il2CppBrokenArrow.Client.Ecs.Navigation.MapMetaData map, Vector3 at) { var key = (Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.z)); if (eyes.TryGetValue(key, out float e)) return e; float roof = Pixel(map, at).Height, low = Ground(map, at, roof); return eyes[key] = low + 0.8f * (roof - low); }
    static readonly Dictionary<(int, int), float> eyes = new();
    // does a squad in the house at "at" see an enemy at q? The same rules as View
    static bool SeesFrom(Il2CppBrokenArrow.Client.Ecs.Navigation.MapMetaData map, Vector3 at, Vector3 q)
    {
        float d = Flat(at, q), eye = Eye(map, at); var there = Pixel(map, q); bool inside = (int)there.TerrainData == 3; float top = inside ? Eye(map, q) : there.Height + 2f, end = d - (inside ? 28f : 10f); int woods = 0;
        for (float s = 20f; s < end; s += 10f) { var px = Pixel(map, new Vector3(at.x + (q.x - at.x) * s / d, 0f, at.z + (q.z - at.z) * s / d)); float line = eye + (top - eye) * s / d; if ((int)px.TerrainData == 2) { if (line < px.Height + 15f && ++woods > 6) return false; } else if (px.Height > line) return false; }
        return true;
    }
    // The posts of an anti-tank team, the best first. The only ranking: the code's own pick (Watch), the second look (Look) and the officers of the test matches use it. "atgm teams prioritize taller buildings with better view? Right now I see
    // 2 tow teams in buildings that face the wrong way" (Osama 24 Dec 2026, match g96). In 20 matches (g76 to g96) such a team saw none of the enemies in its range for half of the time (tools/ai-general/view.py). On their records the house
    // with the best worth saw an enemy one to two minutes later in 59 % of the looks, the one with the most ground in sight in 45 %, the tallest in 46 %, the one the team was in in 35 %.
    // worth: half the ground in sight towards the nearest known enemy on the ground within 1.2 of its range, else from the zone (Facing), one point for all houses, so they can be compared; half the known enemies in range and in sight, 4 are enough;
    // less 0.2 for 300 of way. A house counts only with the enemy's side in range: a known enemy, else the ground towards him (Facing). None within 300 counts: no post, the team stays with its group until one fits, as a human keeps it (Osama
    // 24 Dec 2026, 13:34: "Playing human like can be worse vs AI"). In matches g102 and g103 a zone in range was enough: 11 of 22 first posts were out of reach of the enemy's side, and the teams came forward from house to house behind the fight
    const float AnchorFar = 300f;   // in g85 to g91 27 posts were farther, 2 of those were reached
    static readonly HashSet<long> noDoor = new();   // houses a team stood in front of for 40 s and did not get into (match g103: one team for five minutes)
    static List<Vector3> GroundFoes(Bot b, float now) => Known2(b).Where(e => now - e.T < 60f && e.Type is not (8 or 16)).Select(e => e.At).ToList();
    static List<(House h, float sees, int foes, float worth, float far)> Posts(Bot b, int u, Vector3 goal, float now, out Vector3 face)
    {
        var l = new List<(House h, float sees, int foes, float worth, float far)>(); face = goal; var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return l; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var p = PosOf(u); float range = Reaches(u).at, at = 1.2f * range; MenOf(u); int men = menNow; var foes = GroundFoes(b, now); foes.RemoveAll(f => Flat(f, p) > range + AnchorFar); bool any = false; foreach (var f in foes) if (Flat(f, p) < at) { at = Flat(f, p); face = f; any = true; } var side = Facing(b, goal, now); if (!any) face = side; var m = minds.GetValueOrDefault(u);
        var taken = goals.Where(o => o.Key != u && o.Value.Place.House && MissileTeam(o.Key)).Select(o => o.Value.Place.At).Concat(bots.Where(o => o.TeamUid == b.TeamUid).SelectMany(o => o.Watch).Where(o => o.Key != u && MissileTeam(o.Key)).Select(o => o.Value.At)).ToList();
        foreach (var h in houseList)
        {
            float far = Flat(h.At, p); if (far > AnchorFar || Flat(h.At, side) > range && !foes.Any(f => Flat(f, h.At) <= range) || foes.Any(f => Flat(f, h.At) < 150f) || noDoor.Contains(Cell(h.At)) || !Stands(h)) continue;
            if (h.Room - MenIn(b, Cell(h.At), u) < men || m != null && !float.IsNaN(m.OutOfX) && now - m.FledAt < 180f && Flat(h.At, new Vector3(m.OutOfX, 0f, m.OutOfZ)) < 45f || m != null && Tune.SquadWatchWay.For(b.Uid) >= 0.5f && m.Avoid.TryGetValue(Cell(h.At), out float no) && now < no || far > 45f && taken.Any(q => Flat(q, h.At) < 40f)) continue;   // one team to a house
            float sees = View(h.At, face, range); int n = 0; foreach (var f in foes) if (n < 4 && Flat(f, h.At) <= range && SeesFrom(map, h.At, f)) n++; l.Add((h, sees, n, 0.5f * sees + n / 8f - far / 1500f, far));
        }
        l.Sort((x, y) => y.worth.CompareTo(x.worth)); S(b, "posts_looked"); S(b, "posts_us", (int)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000000.0 / System.Diagnostics.Stopwatch.Frequency)); return l;
    }
    // A team in its house is looked at again when it has had no known enemy in its range and in sight for 90 s. It stays when its house is worth half of the best one, with an enemy within 150 of it, and as
    // the last team of a zone of ours ("each zone should have at least 1 atgm team"). No house with the enemy's side in range, not its own either: the front has moved on, back to its group. true: it has left its post
    static bool Look(EcsEventBus bus, Bot b, int u, Watcher w, Vector3 goal, float now)
    {
        var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; float range = Reaches(u).at; var foes = GroundFoes(b, now); if (map == null || !garrisoned.Contains(u) || Flat(PosOf(u), w.At) > 45f || foes.Any(f => Flat(f, w.At) < 150f || Flat(f, w.At) <= range && SeesFrom(map, w.At, f))) { w.EmptySince = -1f; return false; }
        if (w.EmptySince < 0f) w.EmptySince = now; if (now - w.EmptySince < 90f) return false; w.EmptySince = now; S(b, "post_looks");
        if (zones.Any(q => q != null && q.Data != null && q.Data.UID == w.Zone && q.CapturedBy != null && q.CapturedBy.UID == b.TeamUid) && !HasTeam(b, w.Zone, u)) { S(b, "watch_keeps_zone"); return false; }
        var l = Posts(b, u, goal, now, out var face); if (l.Count == 0) { S(b, "post_look_to_group"); if (Few(lookLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: anti-tank squad {u} has the enemy's side out of range, {Flat(w.At, face):0} away: back to its group"); b.Watch.Remove(u); b.Garrison.Remove(u); return true; } var top = l[0]; var his = l.FirstOrDefault(x => Flat(x.h.At, w.At) < 1f); if (his.h != null && his.worth >= 0.5f * top.worth) { S(b, "post_look_stays"); return false; }
        S(b, "post_look_moves"); if (Few(lookLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: anti-tank squad {u} sees no enemy for 90 s, goes {top.far:0} on to a post that sees {top.sees:P0} of the ground and {top.foes} enemies{(his.h != null ? $" (here {his.sees:P0} and {his.foes})" : "")}, {Flat(top.h.At, goal):0} from its zone");
        w.At = top.h.At; w.Face = face; w.Zone = b.Group.Zone; w.OrderedAt = now; w.Tries = 0; w.EmptySince = w.DoorSince = -1f; EnterBuilding(bus, b, u, w.At); return false;
    }
    // it stands in front of its house and does not get in: after 40 s that house is out for every team and it takes another one
    static bool NoWayIn(Bot b, int u, Watcher w, float now)
    {
        if (garrisoned.Contains(u) || Flat(PosOf(u), w.At) > 45f || minds.TryGetValue(u, out var m) && now - m.LastShot < 10f) { w.DoorSince = -1f; return false; } if (w.DoorSince < 0f) w.DoorSince = now; if (now - w.DoorSince < 40f) return false;
        noDoor.Add(Cell(w.At)); S(b, "post_no_way_in"); if (Few(lookLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: anti-tank squad {u} stands {Flat(PosOf(u), w.At):0} from its house for 40 s and does not get in, that house is out"); b.Watch.Remove(u); b.NoWatch.Remove(u); return true;
    }
    static int lookLogs;
    static void EnterBuilding(EcsEventBus bus, Bot b, int u, Vector3 at)
    {
        if (AiRules.SquadMinds.On(b.Group.Plus)) { SetIntent(b, u, at, SquadPurpose.Anchor, true, "Watch"); return; }
        MoveS(bus, new MoveSimpleData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, Queue = false, UnitList = Ints(new List<int> { u }),
            AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = NodeAtDestinationAction.UnloadAndEnterSingleBuilding });
        try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Sprint, true, true); } catch { }
    }
    // a team whose job is the long-range launcher (ATGM or SPG-9), not a rifle squad that has one
    static bool MissileTeam(int u) { int id = unitIdOf.GetValueOrDefault(u); return AiFacts.AtRange(id) >= 450f && ((gameDb?.Get(id)?.Role ?? 0) == AiUnit.ATGMInf || AiFacts.SquadSize(id) is > 0 and <= 5); }
    // "each zone should have at least 1 atgm team" (Osama 24 Dec 2026). A zone has one when a missile team stands within 700 of it or belongs to a group that goes there and is not posted somewhere else
    static bool HasTeam(Bot b, int zone, int but = 0)
    {
        var z = zones?.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == zone); if (z == null) return true; var at = z.transform.position;
        foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var u in o.Infantry)
        {
            if (u == but || !o.Units.ContainsKey(u) || !MissileTeam(u)) continue; if (o.Watch.TryGetValue(u, out var w)) { if (w.Zone == zone) return true; continue; }
            var g = o.Army.G[o.Army.Of(u)]; if ((g.Command?.Zone ?? g.Zone) == zone) return true; if (!Aboard(u)) { var p = PosOf(u); if (p != Vector3.zero && Flat(p, at) < 700f) return true; }
        }
        return false;
    }
    // a bit for each group of this bot whose zone has no missile team
    static int NeedsTeam(Bot b) { int need = 0; for (int n = 0; n < BotForces.Max; n++) { var g = b.Army.G[n]; int z = g.Command?.Zone ?? g.Zone; if ((b.Army.Live(n) || g.Command != null) && z > 0 && !HasTeam(b, z)) need |= 1 << n; } return need; }
    // every order pass: keep, release and post watchers. free = the bot's squads on foot that the group may order
    static void Watch(EcsEventBus bus, Bot b, List<int> free, Dictionary<int, Vector3> at, Vector3 goal, float now)
    {
        free.RemoveAll(u => Aside("watch_posts", b, u, null));
        foreach (var kv in b.Watch.ToList())
        {
            int u = kv.Key; var w = kv.Value; if (!b.Units.ContainsKey(u) || b.Retreating.ContainsKey(u) || Aboard(u) || Aside("watch_posts", b, u, "kept it on watch")) { b.Watch.Remove(u); continue; } if (b.Army.Of(u) != b.Group.Part || garrisoned.Contains(u) && OnGuard(b, u)) continue;
            if (w.Car != 0 && (!b.Units.ContainsKey(w.Car) || b.Retreating.ContainsKey(w.Car))) w.Car = 0;
            // recon stays and spots; an anti-tank team goes on with its group once that fights more than 1,100 away for 45 s
            // "ATGM teams should be prioritizing securing good buildings, that means one with elevation and can see a lot into the enemy's territory. they should NOT be the infantry that is advancing, it is important that they are the
            // anchors" (Osama 24 Dec 2026): a missile team of the LLM's team never pushes and leaves its building only for a better one (Look)
            bool anchor = AiRules.WatchPosts.On(b.Group.Plus) && MissileTeam(u); var front = AiRules.WatchPosts.On(b.Group.Plus) ? press.TryGetValue(b.Group, out var ps) ? goal + ps.Dir * ps.Ahead : goal : goal;
            if (anchor) { if (NoWayIn(b, u, w, now) || Look(bus, b, u, w, goal, now)) continue; }
            else if (OnGuard(b, u)) w.FarSince = -1f;
            else if (!w.Recon && Flat(w.At, front) > 1100f && AiRules.WatchPosts.On(b.Group.Plus) && zones.Any(q => q != null && q.Data != null && q.Data.UID == w.Zone && q.CapturedBy != null && q.CapturedBy.UID == b.TeamUid) && !HasTeam(b, w.Zone, u)) { w.FarSince = -1f; S(b, "watch_keeps_zone"); }   // the last team of a zone of ours stays
            else if (!w.Recon && Flat(w.At, front) > 1100f) { if (w.FarSince < 0f) w.FarSince = now; else if (now - w.FarSince > 45f) { b.Watch.Remove(u); b.Garrison.Remove(u); S(b, "watch_moves_on"); continue; } } else w.FarSince = -1f;
            if (garrisoned.Contains(u)) S(b, w.Recon ? "watch_recon_in_building" : "watch_at_in_building");
            else if (AiRules.SquadMinds.On(b.Group.Plus) && minds.TryGetValue(u, out var mind) && (mind.State != SquadState.Waits && mind.State != SquadState.Idle || now - mind.ContactAt < 60f)) w.OrderedAt = now;   // on its way, or held up by the enemy
            else if (w.HidAt < 0f && now - w.OrderedAt > 40f) { if (w.Tries++ < 3) { w.OrderedAt = now; EnterBuilding(bus, b, u, w.At); } else { b.Watch.Remove(u); S(b, "watch_no_way_in"); } }
        }
        var none = new HashSet<long>();
        foreach (var u in free)
        {
            if (b.Watch.ContainsKey(u) || b.NoWatch.GetValueOrDefault(u) > now || !at.TryGetValue(u, out var p) || Flat(p, goal) > 1100f || !b.Units.TryGetValue(u, out var role) || role is not (Role.AT or Role.Recon)) continue;
            bool recon = role == Role.Recon; float range = recon ? 550f : AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)); if (range < 450f) continue;
            // the LLM's team: missile teams camp in high places ("there are certain units that should be camping, like ATGM teams in high vantage points or
            // buildings"); of the ordinary squads with a launcher one at most, the others go with the attack ("its just sitting in buildings") (Osama 22 Dec 2026)
            if (AiRules.WatchPosts.On(b.Group.Plus) && !recon && !MissileTeam(u) && b.Watch.Any(w => !w.Value.Recon && b.Army.Of(w.Key) == b.Group.Part)) continue;
            if (AiRules.WatchPosts.On(b.Group.Plus) && !recon && Tune.WatchCap.For(b.Uid) is > 0f and var cap && bots.Where(o => o.TeamUid == b.TeamUid).Sum(o => o.Watch.Values.Count(w => !w.Recon && w.Zone == b.Group.Zone)) >= cap) { S(b, "watch_at_cap"); continue; }
            var face = Facing(b, goal, now); (Vector3 at, float h) best = default; float top = float.MinValue, sees = 0f; var fits = new List<((Vector3 at, float h) c, float s)>();
            bool anchors = AiRules.WatchPosts.On(b.Group.Plus) && !recon && MissileTeam(u); int foes = 0;
            if (anchors)
            {
                if (GroundFoes(b, now).Any(f => Flat(f, p) < 150f)) { S(b, "post_enemy_close"); continue; } b.NoWatch[u] = now + 10f; var l = Posts(b, u, goal, now, out face); if (l.Count == 0) { S(b, "post_waits_with_group"); continue; }
                var pick = l[0]; if (garrisoned.Contains(u) && l.FirstOrDefault(x => x.far < 45f) is { h: not null } here && here.worth >= 0.5f * pick.worth) pick = here; best = (pick.h.At, Tall(pick.h)); top = pick.worth; sees = pick.sees; foes = pick.foes; S(b, "post_taken");
            }
            else foreach (var c in Talls(b.Group.Zone, goal))
            {
                float walk = Flat(c.at, p), d = Flat(c.at, face); if (walk > 600f || d > range * 0.95f || d < range * 0.3f || Flat(c.at, b.Spawn) > Flat(face, b.Spawn)) continue;
                if (bots.Any(o => o.TeamUid == b.TeamUid && o.Watch.Values.Any(w => Flat(w.At, c.at) < 40f)) || Known2(b).Any(e => now - e.T < 60f && Flat(e.At, c.at) < 220f)) continue;
                float s = Math.Min(c.h, 30f) - Math.Abs(d - 0.7f * range) / 30f - walk / 60f; if (AiRules.WatchPosts.On(b.Group.Plus)) fits.Add((c, s + Math.Clamp(c.h - 30f, 0f, 30f) * 0.5f)); else if (s > top) { top = s; best = c; }
            }
            // the LLM's team: of the 15 best by height and way, the one with the best view; nothing that sees less than a fifth of the ground in front of it
            foreach (var (c, s) in fits.OrderByDescending(x => x.s).Take(15)) { float v = View(c.at, face, range), all = s + 60f * v; if (v >= 0.2f && all > top) { top = all; best = c; sees = v; } }
            if (fits.Count > 0 && top == float.MinValue) S(b, "watch_no_view");
            if (top == float.MinValue) { S(b, "watch_no_building"); continue; }
            var wa = new Watcher { At = best.at, Face = face, Zone = b.Group.Zone, Recon = recon, Since = now, OrderedAt = now }; b.Watch[u] = wa; b.Cover.Remove(u); b.Garrison.Remove(u); b.Group.Wave.Remove(u);
            EnterBuilding(bus, b, u, best.at); Note(b, u, "Watch"); S(b, recon ? "watch_recon" : "watch_at");
            // its vehicle with an infantry supply ability parks right behind the building, away from the enemy (the ordinary bots: SupplyRides, CommanderSupply.cs)
            if (AiRules.RideBehindBuilding.On(b.Group.Plus) && b.HomeT.TryGetValue(u, out int car) && b.Units.ContainsKey(car) && !aboard.ContainsValue(car) && !b.Retreating.ContainsKey(car) && AiFacts.Supply(unitIdOf.GetValueOrDefault(car)) && !Posted(b, car))
            {
                wa.Car = car; var behind = Behind(best.at, face, 40f); b.Group.Wave.Remove(car); Drive(bus, new List<int> { car }, new(), behind, 8f, -9130); Note(b, car, "WatchSupply"); S(b, "watch_supply_car");
            }
            if (Few(watchLogs++, 40)) Log($"bot {b.Uid}: {(recon ? "recon" : "anti-tank")} squad {u} takes a {best.h:0} m building {Flat(best.at, goal):0} from its zone, {Flat(best.at, face):0} from the enemy side (range {range:0}{(AiRules.WatchPosts.On(b.Group.Plus) ? $", sees {sees:P0} of the ground there{(anchors ? $" and {foes} enemies" : "")}" : "")}){(wa.Car != 0 ? $", supply vehicle {wa.Car} behind it" : "")}");
        }
    }
    // The ride behind the building (Osama 24 Dec 2026: "what happened to the transports staying behind the buildings with the infantry teams to resupply?"). It was sent there once, 40 behind an anti-tank team's building, but the
    // game's group drive that brought the squad kept running and took it on into the zone (match g61: ride 108 was ordered behind its building and drove 540 past it), and one that had backed away under fire never came back. For
    // the LLM's team now: it leaves that drive, every 12 s it is sent back when it stands more than 45 off, and the ordinary squads in buildings get one too: one ride with supply for the buildings within 100 of each other, the
    // others stay with the tanks. It goes with its squad again when that leaves the building
    static readonly Dictionary<int, (int bot, int squad, Vector3 at, float sent)> parked = new(); static readonly Dictionary<int, float> parkSent = new(); static int parkedLogs;
    static bool Posted(Bot b, int u) => parked.ContainsKey(u) || b.Watch.Values.Any(w => w.Car == u);
    static void Park(EcsEventBus bus, Bot b, float now)
    {
        if (!AiRules.RideBehindBuilding.On(b.Group.Plus) || now < b.NextPark) return; b.NextPark = now + 2.5f;
        bool Fit(int car) => b.Units.TryGetValue(car, out var r) && r is Role.Transport or Role.Ifv && !aboard.ContainsValue(car) && !b.Retreating.ContainsKey(car) && !b.DropAt.ContainsKey(car) && !b.CargoTrucks.Contains(car) && AiFacts.Supply(unitIdOf.GetValueOrDefault(car))
            && !b.Cappers.Values.Any(c => c.u == car) && b.Raid?.Car != car && !b.Pickup.Values.Any(x => x.t == car);
        void Hold(int car, Vector3 at, int squad)
        {
            S(b, "ride_behind_seconds"); var p = PosOf(car); if (p == Vector3.zero || saving.ContainsKey(car)) return; var spot = Behind(at, Facing(b, at, now), 40f); if (Flat(p, spot) <= 45f) { S(b, "ride_behind_there"); return; }
            if (now - parkSent.GetValueOrDefault(car, -99f) < 12f) return; parkSent[car] = now; bool drove = LeaveWay(bus, car); b.Army.G.ToList().ForEach(g => g.Wave.Remove(car)); Drive(bus, new List<int> { car }, new(), spot, 8f, -9130); Note(b, car, "WatchSupply"); S(b, "ride_behind_sent");
            if (Few(parkedLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: ride {car} goes behind the building of squad {squad}, {Flat(p, spot):0} away{(drove ? ", taken out of the old drive" : "")}");
        }
        foreach (var (u, w) in b.Watch)
        {
            if (w.Car == 0 && b.HomeT.TryGetValue(u, out int car) && Fit(car) && !Posted(b, car)) { w.Car = car; S(b, "watch_supply_car"); }
            if (w.Car != 0) { var p = garrisoned.Contains(u) ? PosOf(u) : Vector3.zero; Hold(w.Car, p != Vector3.zero && Flat(p, w.At) > 80f ? p : w.At, u); }   // the building it is in now, on its way to a better one
        }
        foreach (var (car, k) in parked.Where(k => k.Value.bot == b.Uid).ToList()) if (!garrisoned.Contains(k.squad) || !b.Units.ContainsKey(k.squad) || b.Watch.ContainsKey(k.squad) || !Fit(car)) { parked.Remove(car); S(b, "ride_behind_free"); }
        var posts = bots.Where(o => o.TeamUid == b.TeamUid).SelectMany(o => o.Watch.Values.Where(w => w.Car != 0).Select(w => w.At)).Concat(parked.Values.Select(k => k.at)).ToList();
        foreach (var u in b.Infantry)
        {
            if (!garrisoned.Contains(u) || b.Watch.ContainsKey(u) || !b.HomeT.TryGetValue(u, out int car) || Posted(b, car) || !Fit(car)) continue; var p = PosOf(u); if (p == Vector3.zero || Flat(PosOf(car), p) > 700f || posts.Any(q => Flat(q, p) < 100f)) continue;
            parked[car] = (b.Uid, u, p, now); posts.Add(p); S(b, "ride_behind_building");
        }
        foreach (var (car, k) in parked) if (k.bot == b.Uid) Hold(car, k.at, k.squad);
    }
    // a spot on the far side of a building from the enemy, not in a building
    static Vector3 Behind(Vector3 at, Vector3 face, float from)
    {
        var dir = at - face; dir.y = 0f; dir = dir.sqrMagnitude < 1f ? Vector3.right : dir.normalized;
        for (float d = from; d <= from + 60f; d += 10f) { var q = at + dir * d; if (Terrain(q) != 3) return q; }
        return at + dir * from;
    }
    // every second: panicked in the building -> out and behind it; calm again -> back in
    static void Panic(EcsEventBus bus, Bot b, float now)
    {
        if (AiRules.SquadMinds.On(b.Group.Plus) || stressBroken || b.Watch.Count == 0) return;   // the LLM's team: AiSquad.cs, R2 and R3
        foreach (var (u, w) in b.Watch)
        {
            if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) continue; int level;
            try { if (!NativeEcs.Compiled<StressComponent>()) { stressBroken = true; Log("panic rule off: stress reader not compiled"); return; } if (!e.Has<StressComponent>()) continue; level = NativeEcs.Field<StressComponent, byte>(e, "CurrentStressLevel"); }
            catch (Exception x) { stressBroken = true; Log("panic rule off: " + (x.InnerException ?? x).Message); return; }
            if (level == 2 && w.HidAt < 0f && garrisoned.Contains(u))
            {
                w.HidAt = now; var hide = Behind(w.At, Facing(b, w.At, now), 25f); S(b, "watch_panic_hides");
                MoveS(bus, new MoveSimpleData { TargetVector = hide, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "" });
                if (Few(watchLogs++, 60)) Log($"bot {b.Uid}: squad {u} panicked: out of the building, hides behind it");
            }
            else if (w.HidAt >= 0f && level == 0 && now - w.HidAt > 6f) { w.HidAt = -1f; w.OrderedAt = now; w.Tries = 0; EnterBuilding(bus, b, u, w.At); S(b, "watch_calm_returns"); if (Few(watchLogs++, 60)) Log($"bot {b.Uid}: squad {u} calm again: back into the building"); }
        }
    }
    // planes that an enemy plane has targeted, by the time it was last seen
    static readonly Dictionary<int, float> hunted = new();
    static bool Hunted(TaskForce tf, float now) => tf.Units.Any(u => hunted.TryGetValue(u, out var t) && now - t < 5f);
}
