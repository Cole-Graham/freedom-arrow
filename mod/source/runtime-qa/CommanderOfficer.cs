// The LLM's team: an officer for each battle group, who gives its squads on foot their goals (Osama 24 Dec 2026, 04:21: "muse is so cheap I think it needs to be allowed to have more granular control of units", 04:22: "yes I like that, and
// muse can get more granular control right?"; Virgil's audit, part 6, and his six points of 07:05). Only in an offline test match whose flag file has "officers".
// A goal is a job: a named place (B7 a building, T2 a piece of forest) and a task (push, hold, anchor, fall_back). It stands for 60 s at least and until something happens to the squad (Open below); the officer is asked at most every 25 s,
// when a squad of his group is at such a point or has no goal, and answers for those squads only. No answer for 45 s: the squad goes on as without him.
// It gives no orders: a goal goes in through SetIntent, and AiSquad.Decide follows it at rank R6 (R5 for an anchor). Taking fire, an enemy in range and standing in the open (R1 to R4, R7) stay the code's. While a goal stands no planner
// changes it, but for getting into a vehicle, healing and falling back.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using UnityEngine;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class OfficerPlace { public string Name; public Vector3 At; public bool House; public int Room; public float High; public long Id; }
    sealed class OfficerGoal { public OfficerPlace Place; public string Task; public int Zone, Bot; public float Since, ArrivedAt = -1f, StuckAt = -1f, AskedAt = -1f, StaySince = -1f; public string Why = ""; }
    sealed class OfficerDesk
    {
        public readonly Dictionary<long, OfficerPlace> Known = new(); public int Buildings, Forests; public List<OfficerPlace> List = new(); public float AskedAt = -999f; public Task<string> Call; public float CallAt; public float AnsweredAt = -999f; public readonly HashSet<int> Asked = new();
        public readonly Dictionary<int, (string why, float at)> Open = new(); public readonly List<string> News = new(); public string Plan = ""; public readonly Dictionary<int, List<(OfficerPlace at, float sees, int foes)>> Posts = new();
        // a place keeps its name for the whole match: he can only keep a plan when B7 stays B7
        public OfficerPlace Of(Vector3 at, bool house, int room, float high) { long id = Cell(at) * 2 + (house ? 1 : 0); if (!Known.TryGetValue(id, out var p)) Known[id] = p = new() { Name = house ? "B" + ++Buildings : "T" + ++Forests, At = at, House = house, Id = Cell(at) }; p.Room = room; p.High = high; return p; }
    }
    static bool officers; static int officerFails, officerLogs; static readonly Dictionary<string, OfficerDesk> desks = new(); static readonly Dictionary<int, OfficerGoal> goals = new(); static readonly Dictionary<int, List<Vector3>> forests = new(); static Func<string, string, Task<string>> askAi;
    static void OfficersReset(string flag) { officers = offlineTest && (flag ?? "").Contains(", officers"); officerFails = officerLogs = 0; desks.Clear(); goals.Clear(); forests.Clear(); if (officers) Log("officers on: each group has one, he gives its squads their goals"); }
    // a post at most this far from the team (Virgil's review of g88 and g89): in g85 to g91 27 were farther, 2 of those were reached
    const float AnchorFar = 300f;
    // The posts of an anti-tank team, the best first: the code ranks, the officer picks among the good ones. "Right now I see 2 tow teams in buildings that face the wrong way" (Osama 24 Dec 2026, match g96). In 20 matches (g76 to g96) such a team
    // saw none of the enemies in its range for half of the time (tools/ai-general/view.py). On their records the house with the best worth below saw an enemy one to two minutes later in 59 % of the looks, the one with the most ground in sight in
    // 45 %, the tallest in 46 %, the one the team was in in 35 %.
    // worth: half the ground in sight towards the nearest known enemy on the ground within 1.2 of its range, else from the zone (Facing), one point for all houses, so they can be compared; half the known enemies in range and in sight, 4 are enough;
    // less 0.2 for 300 of way. While the zone is out of its range and no enemy is near, 0.5 more for 300 nearer to it, so it comes forward from house to house
    static List<(House h, float sees, int foes, float worth, float far)> Posts(Bot b, int u, Vector3 goal, float now)
    {
        var l = new List<(House h, float sees, int foes, float worth, float far)>(); var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return l; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var p = PosOf(u); float range = Reaches(u).at, at = 1.2f * range; Vector3 face = Vector3.zero; MenOf(u); int men = menNow; var foes = Known2(b).Where(e => now - e.T < 60f && e.Type is not (8 or 16) && Flat(e.At, p) < range + AnchorFar).Select(e => e.At).ToList();
        foreach (var f in foes) if (Flat(f, p) < at) { at = Flat(f, p); face = f; } bool behind = face == Vector3.zero && Flat(p, goal) > range; if (face == Vector3.zero) face = Facing(b, goal, now); var m = minds.GetValueOrDefault(u);
        foreach (var h in houseList)
        {
            float far = Flat(h.At, p); if (far > AnchorFar || foes.Any(f => Flat(f, h.At) < 150f) || !Stands(h)) continue; long id = Cell(h.At); if (h.Room - MenIn(b, id, u) < men || m != null && !float.IsNaN(m.OutOfX) && now - m.FledAt < 180f && Flat(h.At, new Vector3(m.OutOfX, 0f, m.OutOfZ)) < 45f) continue;
            if (far > 45f && goals.Any(o => o.Key != u && o.Value.Place.Id == id && o.Value.Place.House && MissileTeam(o.Key))) continue;   // one team to a house
            float sees = View(h.At, face, range); int n = 0; foreach (var f in foes) if (n < 4 && Flat(f, h.At) <= range && SeesFrom(map, h.At, f)) n++; l.Add((h, sees, n, 0.5f * sees + n / 8f - far / 1500f + (behind ? (Flat(p, goal) - Flat(h.At, goal)) / 600f : 0f), far));
        }
        l.Sort((x, y) => y.worth.CompareTo(x.worth)); S(b, "posts_looked"); S(b, "posts_us", (int)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000000.0 / System.Diagnostics.Stopwatch.Frequency)); return l;
    }
    // his pick for an anti-tank team stands when it is worth 70 % of the best post in reach (half, when the team is in it already); else the best one. null: keep his
    static OfficerPlace Better(Bot b, OfficerDesk d, int u, OfficerPlace his, Vector3 goal, float now, out string why)
    {
        why = ""; var p = PosOf(u); if (Known2(b).Any(e => now - e.T < 60f && e.Type is not (8 or 16) && Flat(e.At, p) < 150f)) { S(b, "post_enemy_close"); return null; }   // no walk with an enemy that near
        var l = Posts(b, u, goal, now); if (l.Count == 0) { S(b, "post_none"); return null; } var top = l[0]; var pick = his is { House: true } ? l.FirstOrDefault(x => Cell(x.h.At) == his.Id) : default;
        if (pick.h != null && pick.worth >= (There(u, his) ? 0.5f : 0.7f) * top.worth) { S(b, "post_kept"); return null; }
        S(b, "post_changed"); why = $"{(his == null ? "that place" : his.Name)} {(pick.h == null ? "is no post for it" : $"sees {100f * pick.sees:0} % and {pick.foes} enemies")}"; var place = d.Of(top.h.At, true, top.h.Room, Tall(top.h)); why += $", the code sends it to {place.Name}: {100f * top.sees:0} % and {top.foes} enemies, {top.far:0} away"; return place;
    }
    static float Tall(House h) { var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return 0f; float roof = Pixel(map, h.At).Height; return roof - Ground(map, h.At, roof); }
    const float GoalStands = 60f, OfficerEvery = 25f, OfficerSilent = 45f;

    // a planner wants something else of a squad that has a goal. true: the goal stands. Falling back, healing and boarding end it
    static bool GoalStandsAgainst(Bot b, int u, SquadPurpose want, string by)
    {
        if (!officers || by == "Officer" || !goals.TryGetValue(u, out var o)) return false; if (want is SquadPurpose.FallBack or SquadPurpose.Heal or SquadPurpose.Board || want == SquadPurpose.Muster && !Keeps(u, o)) { EndGoal(b, u, want.ToString().ToLowerInvariant()); return false; }
        S(b, "planner_held_off"); S(b, $"held_off_{want.ToString().ToLowerInvariant()}_{(by == "" ? "none" : by)}"); return true;
    }
    static bool There(int u, OfficerPlace p) => p.House ? garrisoned.Contains(u) && Flat(PosOf(u), p.At) < 45f : Flat(PosOf(u), p.At) < 60f;
    // while its group gathers a squad keeps its goal only when that is to stay where it is ("stay in the building and fight"), or to fall back. A push would send it ahead of the wave, alone (Virgil's review of 1af87ec1)
    static bool Keeps(int u, OfficerGoal o) => o.Task == "fall_back" || o.Task != "push" && There(u, o.Place);
    static void EndGoal(Bot b, int u, string why)
    {
        if (!goals.Remove(u)) return; S(b, "goal_ended_" + why); foreach (var d in desks.Values) d.Open.Remove(u); if (intents.TryGetValue(u, out var i) && i.By == "Officer") { intents.Remove(u); b.Cover.Remove(u); }   // Cover: so the planners give it something to do again
    }
    static int MenIn(Bot b, long id, int but)
    {
        int n = 0; foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var k in o.Infantry) if (k != but && minds.TryGetValue(k, out var m) && (garrisoned.Contains(k) ? m.Was : m.To.House && m.State is SquadState.RunsToCover or SquadState.LeavesFarSide or SquadState.Moves ? m.To.Id : 0) == id) n += Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(k)));
        return n;
    }
    static bool Stands(House h) { try { return h.E.IsAlive; } catch { return false; } }
    static bool PlaceLeft(OfficerPlace p) => !p.House || houseAt.TryGetValue(HouseCell(p.At.x, p.At.z), out var h) && Stands(h);

    // once a second for each bot of the LLM's team, before its squads decide
    static void Officers(Bot b, float now)
    {
        if (!officers || officerFails > 20 || askAi == null || b.BattleAt < 0f || zones == null) return;
        try
        {
            foreach (var u in goals.Where(g => g.Value.Bot == b.Uid && (!b.Units.ContainsKey(g.Key) || !b.Infantry.Contains(g.Key))).Select(g => g.Key).ToList()) EndGoal(b, u, "lost");
            foreach (var g in b.Army.Groups().ToList()) if (zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone) is { } zone) Officer(b, g, zone, now);
        }
        catch (Exception e) { officerFails++; Err("officer", e); }
    }
    static void Officer(Bot b, BattleGroup g, ObjectiveZoneScript zone, float now)
    {
        if (!desks.TryGetValue(g.Id, out var d)) desks[g.Id] = d = new(); var goal = zone.transform.position; bool ours = zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid; float age = now - b.BattleAt;
        var mine = b.Infantry.Where(u => b.Army.Of(u) == g.Part && b.Units.TryGetValue(u, out var r) && r is Role.Inf or Role.AT or Role.Recon && !b.Scouts.ContainsKey(u) && !g.Post.ContainsKey(u) && !(b.Raid?.Men.Contains(u) == true) && minds.ContainsKey(u)).ToList();
        bool Away(int u) => Aboard(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || onWay.TryGetValue(u, out var w) && w.ride && now < w.until;
        foreach (var u in mine) if (goals.ContainsKey(u) && Away(u)) EndGoal(b, u, "board_or_heal");
        // an anti-tank team in its post stays when the new zone is within its range: in g84 35 of 44 goals ended because the group got another zone, in g87 21 of 35 (Virgil's review of g84)
        foreach (var u in b.Infantry) if (goals.TryGetValue(u, out var o) && b.Army.Of(u) == g.Part && o.Zone != g.Zone)
        {
            if (o.Task == "anchor" && MissileTeam(u) && There(u, o.Place) && Flat(o.Place.At, goal) <= Reaches(u).at) { o.Zone = g.Zone; S(b, "anchor_stands"); d.News.Add($"squad {u} stays in its post {o.Place.Name}: the new zone is within its range"); continue; }
            d.News.Add($"squad {u}: the group goes to another zone, its goal {o.Task} {o.Place.Name} is over"); EndGoal(b, u, "group_zone"); if (o.Task == "anchor") S(b, "anchor_ended_by_zone");
        }
        // like PushUp: while the group gathers or falls back its squads stay with it
        bool may = (ours || g.Wave.Count > 0) && !(g.Command != null && age < g.Command.Until && g.Command.Stance is "gather" or "retreat");
        var near = mine.Where(u => !Away(u) && PosOf(u) is var p && p != Vector3.zero && Flat(p, goal) < 1000f).ToList(); foreach (var u in d.Open.Keys.Where(u => !near.Contains(u)).ToList()) d.Open.Remove(u);
        foreach (var u in near)
        {
            if (!goals.TryGetValue(u, out var o)) { if (may) { if (d.Open.TryAdd(u, ("no goal", now))) S(b, "goal_open_none"); } else d.Open.Remove(u); continue; }
            if (!may) { d.Open.Remove(u); if (!Keeps(u, o)) EndGoal(b, u, "group_gathers"); continue; }
            if (d.Open.TryGetValue(u, out var open)) { if (now - open.at > OfficerSilent && d.Call == null) { string how = d.AnsweredAt > open.at ? "skipped" : "silent"; S(b, "officer_" + how); EndGoal(b, u, how); } continue; }   // skipped: he answered, but not for this squad
            var p = PosOf(u); var m = minds[u]; MenOf(u); string why = "", key = ""; bool there = There(u, o.Place);
            if (!there) o.ArrivedAt = -1f; else if (o.ArrivedAt < 0f) o.ArrivedAt = now; if (there || m.Why is not ("too open ahead" or "no way on")) o.StuckAt = -1f; else if (o.StuckAt < 0f) o.StuckAt = now;
            if (!PlaceLeft(o.Place)) (why, key) = ($"{o.Place.Name} is destroyed", "place_gone");
            else if (!there && o.Place.House && o.Place.Room - MenIn(b, o.Place.Id, u) < menNow) (why, key) = ($"{o.Place.Name} is full", "place_full");
            else if (now - o.Since < GoalStands) continue;
            else if (m.DrivenAt > o.Since && m.DrivenAt > o.AskedAt) (why, key) = ($"fire drove it from its way or place {now - m.DrivenAt:0} s ago", "driven");
            else if (o.StuckAt >= 0f && now - o.StuckAt >= 30f) (why, key) = ($"it cannot get to {o.Place.Name}: {(m.Why == "no way on" ? "no way from cover to cover" : "the way is too open")}", "stuck");
            else if (o.Task != "fall_back" && o.AskedAt < 0f && (b.Hp.GetValueOrDefault(u, 1f) < 0.85f || armed.TryGetValue(u, out var am) && !am.ok)) (why, key) = ("it is hurt or short of ammunition", "unfit");
            else if (there && now - o.ArrivedAt >= 20f && now - Math.Max(o.StaySince, o.ArrivedAt) >= (o.StaySince < 0f ? 20f : 120f)) (why, key) = ($"it is in {o.Place.Name}, {(m.State == SquadState.Fights ? "fights from it" : "no contact there")}", "arrived");
            if (why == "") continue; o.AskedAt = now; d.Open[u] = (why, now); S(b, "goal_open_" + key);
        }
        if (d.Call != null) { if (d.Call.IsCompleted) Answer(b, g, d, goal, now); return; }
        if (d.Open.Count == 0 || now - d.AskedAt < OfficerEvery) return;
        d.AskedAt = d.CallAt = now; d.Asked.Clear(); foreach (var u in d.Open.Keys) d.Asked.Add(u); string state = OfficerState(b, g, d, zone, goal, ours, near, now); d.News.Clear(); S(b, "officer_calls"); S(b, "officer_squads_asked", d.Asked.Count);
        try { d.Call = askAi("officer2", state); } catch (Exception e) { d.Call = Task.FromException<string>(e); }
    }

    // some 14 buildings and 4 pieces of forest: the posts of the anti-tank teams he is asked about, where his squads are or go, the middle of the zone, its side towards the enemy, high ones with a view, and what is near the squads he is asked about
    static void Places(Bot b, OfficerDesk d, int zone, Vector3 goal, Vector3 face, List<int> near, float now)
    {
        var foes = Known2(b).Where(e => now - e.T < 40f && e.Type is not (8 or 16)).Select(e => e.At).ToList(); var list = new List<OfficerPlace>(); var high = new Dictionary<long, float>();
        foreach (var (at, h) in Talls(zone, goal)) if (houseAt.TryGetValue(HouseCell(at.x, at.z), out var t)) high[Cell(t.At)] = Math.Max(h, high.GetValueOrDefault(Cell(t.At)));
        bool Good(Vector3 at, float apart) => !list.Any(q => Flat(q.At, at) < apart) && !foes.Any(f => Flat(f, at) < 40f);
        void Add(House h, float apart) { if (h != null && Stands(h) && Good(h.At, apart)) list.Add(d.Of(h.At, true, h.Room, Tall(h))); }
        foreach (var u in near) { if (goals.TryGetValue(u, out var o) && PlaceLeft(o.Place) && !list.Contains(o.Place)) list.Add(o.Place); if (garrisoned.Contains(u) && houseAt.TryGetValue(HouseCell(PosOf(u).x, PosOf(u).z), out var h) && !list.Any(q => q.Id == Cell(h.At))) list.Add(d.Of(h.At, true, h.Room, Tall(h))); }
        var way = face - goal; way.y = 0f; way = way.normalized; var around = houseList.Where(h => Flat(h.At, goal) < 550f).ToList(); int most = 14; int Cap(int n) => Math.Min(most, list.Count + n); void Take(IEnumerable<House> l, int n) { int cap = Cap(n); foreach (var h in l) { if (list.Count >= cap) return; Add(h, 60f); } }
        d.Posts.Clear(); foreach (var u in d.Asked.Where(u => near.Contains(u) && MissileTeam(u)).OrderBy(u => u))
        {
            var mine = d.Posts[u] = new(); foreach (var x in Posts(b, u, goal, now)) { if (mine.Count >= 3) break; if (mine.Any(q => Flat(q.at.At, x.h.At) < 30f)) continue; var q = d.Of(x.h.At, true, x.h.Room, Tall(x.h)); mine.Add((q, x.sees, x.foes)); if (!list.Contains(q)) list.Add(q); }
        }
        most = Math.Max(14, list.Count + 9);   // the posts take no place away from the riflemen
        Take(around.OrderBy(h => Flat(h.At, goal)).Take(12), 3); Take(around.OrderBy(h => Flat(h.At, goal + way * 250f)).Take(20), 3); Take(around.Where(h => high.ContainsKey(Cell(h.At))).OrderByDescending(h => View(h.At, face, 900f) * Math.Min(1f, high[Cell(h.At)] / 15f)).Take(12), 3);
        foreach (var u in d.Asked.Where(near.Contains).OrderBy(u => u).Take(4)) { var p = PosOf(u); Take(houseList.Where(h => Flat(h.At, p) < 300f).OrderBy(h => Flat(h.At, p + way * 100f)).Take(8), 1); }
        if (!forests.TryGetValue(zone, out var trees)) { forests[zone] = trees = new(); for (int k = 0; k < 9; k++) { var at = k == 0 ? goal : goal + new Vector3(Mathf.Cos(k * Mathf.PI / 4f), 0f, Mathf.Sin(k * Mathf.PI / 4f)) * 280f; if (FindCover(at, 100f, new HashSet<long>(), out var s, out string kind, forestFirst: true) && kind == "forest" && Trees(s) && !trees.Any(q => Flat(q, s) < 80f)) trees.Add(s); } }
        foreach (var s in trees.Where(s => Good(s, 60f)).OrderBy(s => Flat(s, goal + way * 150f)).Take(Math.Max(0, 4 - list.Count(q => !q.House)))) list.Add(d.Of(s, false, 0, 0f));
        d.List = list;
    }
    static string OfficerState(Bot b, BattleGroup g, OfficerDesk d, ObjectiveZoneScript zone, Vector3 goal, bool ours, List<int> near, float now)
    {
        var face = Facing(b, goal, now); Places(b, d, g.Zone, goal, face, near, now); int[] Pos(Vector3 v) => new[] { Mathf.RoundToInt((v.x - goal.x) / 10f) * 10, Mathf.RoundToInt((v.z - goal.z) / 10f) * 10 };
        var foes = Known2(b).Where(e => now - e.T < 75f && e.Type is not (8 or 16) && (Flat(e.At, goal) < 900f || near.Any(u => Flat(PosOf(u), e.At) < 700f))).OrderBy(e => Flat(e.At, goal)).Take(14).ToList();
        object Squad(int u)
        {
            var p = PosOf(u); goals.TryGetValue(u, out var o); d.Open.TryGetValue(u, out var open); var (soft, at) = Reaches(u); bool missile = MissileTeam(u), asked = d.Asked.Contains(u); lastOrder.TryGetValue(u, out var last); var m = minds[u];
            return new { squad = u, kind = missile ? "anti-tank team" : b.Units[u] == Role.Recon ? "scouts" : "riflemen", men = Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(u))), health = (int)(100f * b.Hp.GetValueOrDefault(u, 1f)), range = (int)soft, range_vehicles = (int)at, pos = Pos(p),
                @in = d.List.Where(q => q.House ? garrisoned.Contains(u) && Flat(q.At, p) < 45f : Flat(q.At, p) < 60f).Select(q => q.Name).FirstOrDefault() ?? (garrisoned.Contains(u) ? "a building" : Trees(p) ? "trees" : "the open"), goal = o == null ? null : $"{o.Task} {o.Place.Name}", decide = asked ? open.why : null,
                rule = last.by is "R1" or "R2" or "R3" or "R4" or "R7" && now - last.at < 90f ? $"{last.by} {now - last.at:0} s ago: {m.Why}" : null, near = asked ? d.List.Select(q => (q, far: Flat(q.At, p))).Where(x => x.far < 700f).OrderBy(x => x.far).Take(7).Select(x => $"{x.q.Name} {x.far:0}").ToArray() : null,
                posts = d.Posts.TryGetValue(u, out var ps) ? ps.Select(x => $"{x.at.Name} {Flat(x.at.At, p):0}, sees {100f * x.sees:0}, enemies in sight {x.foes}").ToArray() : null };
        }
        return JsonSerializer.Serialize(new
        {
            t = (int)(now - b.BattleAt), group = g.Id, job = g.Command == null || now - b.BattleAt >= g.Command.Until ? "own decision" : $"{AiGeneral.JobOf(g.Command.Stance)} {ZoneName(g.Command.Zone)}", wave = g.State, plan = d.Plan == "" ? null : d.Plan, news = d.News.Count == 0 ? null : d.News.TakeLast(8).ToArray(),
            zone = new { name = zone.Data.HUDText, owner = ours ? "ours" : zone.CapturedBy == null ? "nobody" : "enemy", enemy_inside = EnemyIn(b, zone), enemy_is_towards = Pos(goal + (face - goal).normalized * 300f) },
            places = d.List.Select(q => new { name = q.Name, kind = q.House ? "building" : "forest", pos = Pos(q.At), room_left = q.House ? (int?)Math.Max(0, q.Room - MenIn(b, q.Id, 0)) : null, height = q.House ? (int?)(int)q.High : null, view = q.House ? (int?)(int)(100f * View(q.At, face, 700f)) : null, nearest_enemy = foes.Count == 0 ? null : (int?)(int)foes.Min(e => Flat(e.At, q.At)) }),
            squads = near.OrderBy(u => u).Take(14).Select(Squad), vehicles = b.Units.Where(k => k.Value is Role.Armor or Role.Ifv && b.Army.Of(k.Key) == g.Part && !Aboard(k.Key)).Select(k => (k.Value, p: PosOf(k.Key))).Where(k => k.p != Vector3.zero && Flat(k.p, goal) < 1000f).Take(8).Select(k => new { kind = k.Value == Role.Armor ? "tank" : "IFV", pos = Pos(k.p) }),
            enemies = foes.Select(e => new { kind = KindName(e), points = e.Cost, pos = Pos(e.At), seen_seconds_ago = (int)(now - e.T) }),
        }, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
    }
    static void Answer(Bot b, BattleGroup g, OfficerDesk d, Vector3 goal, float now)
    {
        var call = d.Call; d.Call = null; if (!call.IsCompletedSuccessfully) { S(b, "officer_failed"); if (Few(officerLogs++, 100)) Log($"officer {g.Id}: no answer after {now - d.CallAt:0.0} s: {call.Exception?.GetBaseException().Message}"); return; }
        d.AnsweredAt = now; S(b, "officer_answers"); S(b, "officer_ms", (int)(1000f * (now - d.CallAt))); var said = new List<string>();
        try
        {
            using var j = JsonDocument.Parse(call.Result); var r = j.RootElement; string T(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString().Trim() : ""; if (T(r, "plan") is { Length: > 0 } plan) d.Plan = plan.Length > 160 ? plan[..160] : plan;
            if (r.TryGetProperty("goals", out var l) && l.ValueKind == JsonValueKind.Array) foreach (var o in l.EnumerateArray())
            {
                if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty("squad", out var id) || !(id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out int u) || id.ValueKind == JsonValueKind.String && int.TryParse(id.GetString(), out u))) { S(b, "officer_bad"); continue; }
                string task = T(o, "task"), name = T(o, "place").ToUpperInvariant(), no = null, kind = ""; var place = d.List.FirstOrDefault(q => q.Name == name);
                if (!d.Asked.Contains(u)) { S(b, "officer_not_asked"); continue; } string late = !b.Units.ContainsKey(u) ? "lost" : Aboard(u) ? "aboard" : b.Retreating.ContainsKey(u) ? "heals" : b.Army.Of(u) != g.Part ? "other_group" : !d.Open.ContainsKey(u) ? "no_longer_asked" : ""; if (late != "") { S(b, "officer_late"); S(b, "officer_late_" + late); said.Add($"squad {u}: too late, {late.Replace('_', ' ')}"); continue; } var open = d.Open[u]; var p = PosOf(u); goals.TryGetValue(u, out var was);
                if (MissileTeam(u) && task != "fall_back" && Better(b, d, u, place, goal, now, out string better) is { } other) { place = other; name = other.Name; task = "anchor"; d.News.Add($"squad {u}: {better}"); said.Add($"squad {u}: {better}"); } MenOf(u);
                if (task is not ("push" or "hold" or "anchor" or "fall_back")) (no, kind) = ($"there is no task {task}", "task"); else if (place == null) (no, kind) = ($"there is no place {name}", "place"); else if (task == "push" && MissileTeam(u)) (no, kind) = ("an anti-tank team gets a post (anchor), it never pushes", "anti_tank_push"); else if (!PlaceLeft(place)) (no, kind) = ($"{name} is destroyed", "destroyed");
                else if (place.House && was?.Place != place && place.Room - MenIn(b, place.Id, u) < menNow) (no, kind) = ($"{name} has no room for {menNow} men", "full"); else if ((task == "anchor" || task == "hold" && MissileTeam(u)) && Flat(p, place.At) > AnchorFar) (no, kind) = ($"{name} is {Flat(p, place.At):0} away, a post is at most {AnchorFar:0} away: name a nearer one", "anchor_far"); else if (Flat(p, place.At) > 900f) (no, kind) = ($"{name} is {Flat(p, place.At):0} away, too far for one goal", "far");
                if (no != null) { S(b, "officer_refused"); S(b, "officer_no_" + kind); d.News.Add($"squad {u} to {name}: {no}"); said.Add($"squad {u}: {no}"); continue; }
                d.Open.Remove(u); bool same = was != null && was.Place == place && was.Task == task; var next = same ? was : goals[u] = new OfficerGoal { Place = place, Task = task, Zone = g.Zone, Bot = b.Uid, Since = now }; if (same) { was.StaySince = now; was.StuckAt = -1f; if (was.ArrivedAt < 0f) was.Since = now; } S(b, same ? "officer_same" : "officer_goals"); S(b, "goal_" + task);
                SetIntent(b, u, new Vector3(place.At.x, p.y, place.At.z), task switch { "push" => SquadPurpose.Advance, "anchor" => SquadPurpose.Anchor, "fall_back" => SquadPurpose.FallBack, _ => SquadPurpose.Hold }, place.House, "Officer"); if (intents.TryGetValue(u, out var set)) set.By = "Officer"; said.Add($"squad {u} {(same ? "stays: " : "")}{task} {name} {Flat(p, place.At):0} away [{open.why}]");
            }
        }
        catch (Exception e) { S(b, "officer_bad"); said.Add("not understood: " + e.Message); }
        if (Few(officerLogs++, 100)) Log($"officer {g.Id} t={now - b.BattleAt:0} ({now - d.CallAt:0.0} s, {d.Asked.Count} asked): {d.Plan} | {(said.Count == 0 ? "nothing" : string.Join("; ", said))}");
    }
}
