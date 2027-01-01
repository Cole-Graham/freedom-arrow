// The LLM's team: the game side of AiSquad.cs. Every second each squad on foot gets its facts (FactsOf), one decision (AiSquad.Decide) and, when that is new, one order (Send). Send is the only place that moves such a squad; the
// planners (GroundGroup, Press, Watch, PushUp, Raids, FrontAa, Retreats) only say what they want of it (SetIntent). The gate drops and counts any other order (rule_bypass).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<int, SquadMind> minds = new(); static readonly Dictionary<int, SquadIntent> intents = new(); static readonly Dictionary<int, float> hpWas = new(), r1At = new(); static readonly Dictionary<int, (float at, bool ok)> armed = new(); static readonly Dictionary<int, float> rounds = new(), firedAt = new(); static int squadLogs;
    // what a planner wants. The same again changes nothing; a squad on a leg finishes it first (Decide)
    static bool SetIntent(Bot b, int u, Vector3 goal, SquadPurpose want, bool house, string by, bool hurry = false)
    {
        if (GoalStandsAgainst(b, u, want, by)) return false; if (!intents.TryGetValue(u, out var i)) intents[u] = i = new(); float now = Time.unscaledTime; if (i.Purpose == want && i.House == house && AiSquad.D(i.X, i.Z, goal.x, goal.z) < 40f) { i.At = now; return true; }
        S(b, "intent_changes"); if (now - i.WasAt < 30f && i.Was == want && AiSquad.D(i.WasX, i.WasZ, goal.x, goal.z) < 40f) { S(b, "intent_flips"); if (Few(squadLogs++, 1500)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} intent back to {want} by {by}, {i.Purpose} by {i.By} in between"); } i.WasX = i.X; i.WasZ = i.Z; i.Was = i.Purpose; i.WasAt = now;
        i.X = goal.x; i.Z = goal.z; i.Purpose = want; i.House = house; i.Hurry = hurry; i.By = by; i.At = now; S(b, "intent_" + want.ToString().ToLowerInvariant()); return true;
    }
    // the game's own order to take a zone, for vehicles; a squad on foot of the LLM's team gets the zone as its goal (this order does not pass the gate)
    static void Capture(EcsEventBus bus, Bot b, CaptureZoneData d)
    {
        var l = d.UnitList?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null && AiRules.SquadMinds.On(b.Army.G[0].Plus) && zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == d.ObjectiveZoneUID) is { } zone)
            for (int i = l.Count - 1; i >= 0; i--) if (OnFoot(b, l[i])) { int u = l[i]; l.RemoveAt(i); MenOf(u); var to = zone.transform.position; bool found = FindCover(to, 150f, new HashSet<long>(), out var s, out string kind); SetIntent(b, u, found ? s : to, SquadPurpose.Advance, found && kind.Contains("building"), "Capture"); }
        if (l == null || l.Count > 0) CmdCapture(bus, d);
    }
    static bool OnFoot(Bot b, int u) => AiRules.SquadMinds.On(b.Army.G[0].Plus) && b.Infantry.Contains(u) && !Aboard(u);
    static void Squads(EcsEventBus bus, Bot b, float now)
    {
        if (stateBroken || coverBroken) return; Officers(b, now); var seen = Known2(b).Select(e => new SquadSeen { X = e.At.x, Z = e.At.z, Age = now - e.T, Foot = e.Type == 2, Air = e.Type is 8 or 16 }).ToList(); var ground = new GameGround { B = b, Now = now };
        foreach (var u in b.Infantry.ToList())
        {
            if (!b.Units.ContainsKey(u)) { minds.Remove(u); intents.Remove(u); continue; } if (Locked(u)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; if (!minds.TryGetValue(u, out var m)) minds[u] = m = new(); var f = FactsOf(bus, b, u, p, m, seen, now); ground.U = u; ground.Y = p.y; MenOf(u);
            if (f.Place == SquadPlace.Building && r1At.Remove(u, out float since)) { S(b, "under_fire_inside"); S(b, now - since <= 15f ? "under_fire_inside_15s" : "under_fire_inside_late"); }
            var act = AiSquad.Decide(m, f, ground, now); S(b, "squad_seconds"); if (act.Why is "too open ahead") S(b, "waits_too_open"); if (act.Why is "no cover on another side") S(b, "waits_other_side"); if (act.Send && act.Why is "takes fire, cover ahead") S(b, "under_fire_forward"); if (f.N.KeepHouse > 0f && f.Threat.Outranged && f.Place == SquadPlace.Building && act.Rule == 2 && f.Intent?.Purpose == SquadPurpose.Advance) S(b, "keeps_house_seconds"); if (act.Rule == 2 && f.Intent?.Purpose is SquadPurpose.FallBack or SquadPurpose.Muster) S(b, "intent_held_by_contact"); if (act.Send && act.Why.StartsWith("to its post")) S(b, act.Why.Contains("house") ? "post_legs_house" : "post_legs_trees"); if (act.Send && act.Rule is 1 or 3 or 4 or 7 && goals.ContainsKey(u)) S(b, "goal_overridden_r" + act.Rule); if (act.Send && act.Rule is 1 or 3 or 4 && f.Intent?.Purpose == SquadPurpose.Advance) SentBack(b, u, p, now); if (act.Send) Send(bus, b, u, p, act, now);
        }
    }
    // "9A: 12 squads sent back by fire before Bravo in 2 min, nearest known enemy 700 m, no tank with them" (Virgil V839, d7). He saw "fights" for nine minutes while every squad ran from house to house
    static readonly Dictionary<BattleGroup, (Dictionary<int, float> who, float told)> sentBack = new();
    static void SentBack(Bot b, int u, Vector3 p, float now)
    {
        var g = b.Army.G[b.Army.Of(u)]; int least = AiRules.TellSentBack.On(g.Plus) ? (int)Tune.TellSentBack.For(b.Uid) : 0; if (least < 1) return; var zone = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone); if (zone == null || zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid || Flat(p, zone.transform.position) > 1000f) return;
        var q = sentBack.TryGetValue(g, out var s) ? s : (who: new(), told: -999f); q.who[u] = now; foreach (int k in q.who.Where(k => now - k.Value > 120f).Select(k => k.Key).ToList()) q.who.Remove(k); int n = q.who.Count;
        if (n >= least && now - q.told >= 120f)
        {
            float near = Known2(b).Where(e => e.Type is not (8 or 16)).Select(e => Flat(e.At, p)).DefaultIfEmpty(-1f).Min(); int tanks = b.Units.Count(k => k.Value == Role.Armor && b.Army.Of(k.Key) == g.Part && !b.Retreating.ContainsKey(k.Key)); q.told = now; S(b, "told_sent_back");
            string text = $"{g.Id}: {n} squads sent back by fire before {zone.Data.HUDText} in 2 min, nearest known enemy {(near < 0f ? "not known" : $"{2f * near:0} m")}, {(tanks == 0 ? "no tank with them" : $"{tanks} tank{(tanks > 1 ? "s" : "")} in the group")}"; llm?.Tell(text); if (Few(squadLogs++, 1500)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {text}");
        }
        sentBack[g] = q;
    }
    // while a group attacks an enemy position (Press): does a squad of it within 700 of the zone fire, with a goal of its officer and without. Every 10 s; only counted
    static void PressLooks(Bot b, int u, float now)
    {
        var g = b.Army.G[b.Army.Of(u)]; if (Aboard(u) || MissileTeam(u) || !b.Units.TryGetValue(u, out var r) || r is not (Role.Inf or Role.AT) || !press.TryGetValue(g, out var s) || now - s.On > 30f || Flat(PosOf(u), s.At) > 700f) return;
        string who = goals.ContainsKey(u) ? "goal" : "none"; S(b, "press_looks_" + who); if (now - firedAt.GetValueOrDefault(u, -999f) < 60f) S(b, "press_fired_" + who);
    }
    static SquadFacts FactsOf(EcsEventBus bus, Bot b, int u, Vector3 p, SquadMind m, List<SquadSeen> seen, float now)
    {
        bool board = Aboard(u); float hp = b.Hp.GetValueOrDefault(u, 1f); bool hurt = hpWas.TryGetValue(u, out float was) && hp < was - 0.01f; hpWas[u] = hp; var (soft, at) = Reaches(u); bool inside = garrisoned.Contains(u), shot = !board && (hurt || aimedAt.ContainsKey(u) || StressOf(u) > 0);
        (float, float, bool)? from = aimFrom.TryGetValue(u, out var a) ? (a.from.x, a.from.z, a.foot) : null; float last = m.LastShot;
        var f = new SquadFacts { X = p.x, Z = p.z, Aboard = board, Place = inside ? SquadPlace.Building : Trees(p) ? SquadPlace.Trees : SquadPlace.Open, House = !inside ? 0 : m.WasIn && m.Was != 0 ? m.Was : m.To.House && Flat(p, new Vector3(m.To.X, p.y, m.To.Z)) < 45f ? m.To.Id : houseAt.TryGetValue(HouseCell(p.x, p.z), out var h) ? Cell(h.At) : Cell(p) };
        f.Seen = seen; f.Threat = SquadThreat.Look(p.x, p.z, soft, at, seen, shot, from, last, now); m.LastShot = f.Threat.ShotLast;
        f.Kind = MissileTeam(u) ? SquadKind.Missile : b.Units[u] == Role.Recon ? SquadKind.Recon : b.Units[u] == Role.AA ? SquadKind.Manpads : SquadKind.Rifle;
        if (!armed.TryGetValue(u, out var am) || now - am.at > 10f) { float ammo = AmmoPct(bus, u); armed[u] = am = (now, ammo < 0f || ammo >= 25f); if (ammo >= 0f) { if (rounds.TryGetValue(u, out float had) && ammo < had - 0.01f) firedAt[u] = now; rounds[u] = ammo; } PressLooks(b, u, now); } f.FiredAt = firedAt.GetValueOrDefault(u, -999f); f.Fit = hp >= 0.85f && am.ok; f.Health = hp; if (AiRules.SquadWays.On(b.Army.G[0].Plus)) f.N = new SquadNumbers { WatchWay = Tune.SquadWatchWay.For(b.Uid), Forward = Tune.SquadForward.For(b.Uid), OtherWay = Tune.SquadOtherWay.For(b.Uid), KeepHouse = Tune.SquadKeepHouse.For(b.Uid) };
        intents.TryGetValue(u, out var i); if (b.Pickup.ContainsKey(u) || onWay.TryGetValue(u, out var w) && w.ride && now < w.until) i = new SquadIntent { Purpose = SquadPurpose.Board, By = "Board" }; else if (i is { Purpose: SquadPurpose.Heal } && !b.Retreating.ContainsKey(u)) { intents.Remove(u); i = null; }
        f.Intent = i; return f;
    }
    // the only order to a squad on foot of the LLM's team
    static void Send(EcsEventBus bus, Bot b, int u, Vector3 p, SquadAct act, float now)
    {
        var to = new Vector3(act.X, p.y, act.Z); float open = OpenWay(p, to); bool run = act.Rule is 1 or 3 or 4;
        MoveS(bus, new MoveSimpleData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
            AtDestination = act.House ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        if (run || open > 45f && !(b.SprintAt.TryGetValue(u, out var st) && now - st < 20f)) { b.SprintAt[u] = now; try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Sprint, true, true); } catch { } }
        string by = act.Rule switch { 1 => "UnderFire", 3 => "Flee", 4 => "InTheOpen", 7 => "Shelter", _ => intents.TryGetValue(u, out var i) ? i.By : "" }; Note(b, u, by); lastOrder[u] = ("R" + act.Rule, now, to); if (squadTest) SquadTestSent(b, u, act, now); S(b, "squad_orders"); S(b, "squad_rule_" + act.Rule); if (act.Rule is 5 or 6) S(b, "leg_" + by);
        if (act.Rule == 1 && act.House && !r1At.ContainsKey(u)) { r1At[u] = now; S(b, "under_fire"); } if (act.Rule == 3) { S(b, "leaves_by_the_far_side"); if (!act.House && !Trees(to)) S(b, "far_side_ends_open"); }
        if (Few(squadLogs++, 1500)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} R{act.Rule} {act.Why} ({by}): {(act.House ? "building" : act.Do == SquadDo.Stay ? "stop" : act.Do == SquadDo.Trees ? "trees" : "leg")} {Flat(p, to):0} away, {open:0} open");
    }
    // the ground as Decide asks for it
    sealed class GameGround : ISquadGround
    {
        internal Bot B; internal int U; internal float Now, Y;
        static bool Trees(Vector3 q) => Commander.Trees(q);
        SquadSpot Spot(Vector3 p, Vector3 q, bool house) => new() { Ok = true, House = house, X = q.x, Z = q.z, Dist = Flat(p, q), Open = OpenWay(p, q), Id = house ? Cell(q) : 0, Wood = !house && Trees(q) };
        // men of ours in each building near, and those on their way to one
        Dictionary<long, int> Full(Vector3 p, float within)
        {
            var full = new Dictionary<long, int>(); foreach (var o in bots) if (o.TeamUid == B.TeamUid) foreach (var k in o.Infantry)
            {
                if (k == U || !minds.TryGetValue(k, out var m)) continue; long id = garrisoned.Contains(k) ? m.Was : m.To.House && m.State is SquadState.RunsToCover or SquadState.LeavesFarSide or SquadState.Moves ? m.To.Id : 0; if (id != 0) full[id] = full.GetValueOrDefault(id) + Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(k)));
            }
            return full;
        }
        public SquadSpot House(float x, float z, float within, Func<long, bool> skip)
        {
            if (!RealHouses) return default; var p = new Vector3(x, Y, z); var full = Full(p, within); int men = menNow; var foes = Known2(B).Where(e => Now - e.T < 40f && e.Type is not (8 or 16) && Flat(e.At, p) < within + 40f).Select(e => e.At).ToList(); House best = null; float top = within;
            foreach (var h in houseList) { float d = Flat(h.At, p); if (d >= top || h.Room - full.GetValueOrDefault(Cell(h.At)) < men || skip(Cell(h.At)) || foes.Any(f => Flat(f, h.At) < 25f)) continue; try { if (!h.E.IsAlive) continue; } catch { continue; } best = h; top = d; }
            return best == null ? default : Spot(p, new Vector3(best.At.x, Y, best.At.z), true);
        }
        public SquadSpot Trees(float x, float z, float within) { var p = new Vector3(x, Y, z); return FindCover(p, within, new HashSet<long>(), out var s, out string kind, forestFirst: true) && kind == "forest" ? Spot(p, s, false) : default; }
        public SquadSpot FarSide(float x, float z, float sx, float sz, Func<long, bool> skip) { var p = new Vector3(x, Y, z); if (!Commander.FarSide(B, U, p, new Vector3(sx, Y, sz), out var s, out bool house)) return default; if (house && HouseAt(s) is { } h) s = new Vector3(h.At.x, Y, h.At.z); return house && skip(Cell(s)) ? default : Spot(p, s, house); }
        public SquadSpot Next(float x, float z, float gx, float gz, bool house, Func<long, bool> skip)
        {
            var p = new Vector3(x, Y, z); var end = new Vector3(gx, Y, gz); if (Ways() == null) return default; var full = Full(p, 1300f); int men = menNow;
            SquadSpot At(Vector3 q, int kind, float open) { bool home = kind == 3; if (home && RealHouses) { if (HouseAt(q) is not { } h) return default; q = new Vector3(h.At.x, Y, h.At.z); } var s = Spot(p, q, home); s.Open = open; return s; }
            if (Flat(p, end) <= 60f) return At(end, house ? 3 : 0, OpenWay(p, end));
            var way = paths.Route(x, z, gx, gz, house, (a, c) => { if (!RealHouses) return false; var q = new Vector3(a, 0f, c); return Terrain(q) == 3 && (HouseAt(q) is not { } h || skip(Cell(h.At)) || h.Room - full.GetValueOrDefault(Cell(h.At)) < men); }); var s = way[0]; return At(new Vector3(s.X, Y, s.Z), s.Kind, s.Open);
        }
    }
}
