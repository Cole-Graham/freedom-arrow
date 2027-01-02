// FA Commander, the LLM's team only: an attack goes by the shells (AiAdvance.cs has the why and the clock; Osama 31 Dec 2026, 20:50; Virgil V782 2). Every 3 s, for each group with an order to take a zone where an enemy is known:
//  - advance_fire 1: shells on the dearest known position so that they come down before the first unit is in sight of it. A wave that is not out yet stays at its gathering point, which lies in cover and out of sight, until they are down; advance_wait seconds
//    at most, and not at all when no gun can fire in that time. It waits for nobody else. His own word beats it: "go": "now" and "wait": false.
//  - advance_smoke 1: then smoke from a mortar that has smoke shells on the dearest known tank or anti-tank team, before the first vehicle is in sight. Never where one of ours is in sight of that place: nobody fires through our own smoke (Osama 20:57).
//  - both 0 (today): no order, no wait, the attacks are only counted and logged, so that the matches show what it was like before.
// Log: one line for each attack at its first contact. Counters: advance, advance_shells_first, advance_smoke_first, advance_waited (attacks), advance_wait_s, advance_no_fire_<why>. No hook. One fault turns it off for the match
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class Advance { public float Shells = -1f, Down = -1f, Smoke = -1f, Stands = -1f, Held; public bool Over, Ordered; public string Why = "", Front = ""; public int Places; public float Mortar = -1f; public bool MortarReach; public bool CouldWall, Walled; public string NoWall = ""; }
    static readonly Dictionary<(int bot, int part, int zone), Advance> advances = new(); static int advanceLogs; static bool advancesOff; static float advanceBattle = -1f;
    static void Advances(EcsEventBus bus, Bot a, List<Bot> team, float now, float age)
    {
        if (advancesOff || !AiRules.ShellsFirst.On(a.Group.Plus)) return; if (advanceBattle != a.BattleAt) { advanceBattle = a.BattleAt; advances.Clear(); }
        try
        {
            var known = Known2(a).Where(e => now - e.T < 75f && e.Type is not (8 or 16)).ToList(); float sight = Tune.AdvanceSight.For(a.Uid); bool on = Tune.AdvanceFire.For(a.Uid) >= 0.5f, smokes = on && Tune.AdvanceSmoke.For(a.Uid) >= 0.5f;
            foreach (var g in TeamGroups(a))
            {
                var key = (g.Bot, g.Part, g.Zone); var b = team.FirstOrDefault(o => o.Uid == g.Bot); var zone = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone);
                if (b == null || zone == null || zone.CapturedBy != null && zone.CapturedBy.UID == a.TeamUid || g.Command?.Stance is not ("push" or "attack")) { advances.Remove(key); continue; }
                var goal = zone.transform.position; var near = known.Where(e => Flat(e.At, goal) < 600f).ToList(); var hidden = HiddenAt(a, goal, 600f, now); if (hidden.Count > 0) { near.AddRange(hidden); S(a, "advance_hidden"); } if (near.Count == 0) continue;
                bool gone = g.WaveValue > 0f; advances.TryGetValue(key, out var x); if (x != null && x.Over && !gone) { advances.Remove(key); x = null; }   // that attack is over, the group gathers for the next one
                if (x == null)
                {   // where the nearest quick mortar with smoke shells stood when the attack was ordered (Virgil V799 3c): nobody waits for one, it is counted
                    advances[key] = x = new Advance(); foreach (var o in team) foreach (int u in o.Mortars.Where(u => o.Units.ContainsKey(u) && AiFacts.SmokeSalvo(unitIdOf.GetValueOrDefault(u)) > 0 && AiAdvance.Quick(AiFacts.SmokeAim(unitIdOf.GetValueOrDefault(u))))) { var mp = PosOf(u); if (mp == Vector3.zero) continue; float md = near.Min(e => Flat(e.At, mp)); if (x.Mortar < 0f || md < x.Mortar) x.Mortar = md; x.MortarReach |= md < 0.97f * SmokeReach(o, u).max; }
                    S(a, x.Mortar < 0f ? "wave_mortar_none" : x.MortarReach ? "wave_mortar_in_reach" : "wave_mortar_out_of_reach");
                } if (x.Over) continue;
                var men = (gone ? g.Wave : g.Last.Keys.AsEnumerable()).Where(u => b.Units.ContainsKey(u) && !Aboard(u) && !b.Retreating.ContainsKey(u)).Select(u => (u, p: PosOf(u), car: b.Units[u] is Role.Armor or Role.Ifv)).Where(q => q.p != Vector3.zero).ToList(); if (men.Count == 0) continue;
                if (men.Any(q => q.car)) men.RemoveAll(q => !q.car); float front = men.Min(q => near.Min(e => Flat(e.At, q.p))), eta = AiAdvance.Eta(front, sight);
                if (gone && (front <= sight || men.Any(q => now - hitAt.GetValueOrDefault(q.u, -99f) < 3.5f))) { Contact(a, g, x, zone.Data.HUDText, front, now, on); continue; }
                float Round(Vector3 at) => near.Where(e => Flat(e.At, at) < 200f).Sum(e => e.Cost); var marks = near.OrderByDescending(e => Round(e.At)).Take(3).Select(e => e.At).ToList();
                if (x.Shells >= 0f && now - x.Down > 60f) { x.Shells = x.Down = -1f; x.Ordered = false; } // too long ago: the shells again, the smoke not (one cloud or wall for one push, Virgil V790, V794)
                // shells on this zone that somebody ordered: his own fire order, the staff, another group's attack
                if (x.Shells < 0f) { var l = barrages.Where(q => q.side == a.Side && marks.Any(m => Flat(m, q.at) < 200f)).ToList(); if (l.Count > 0) { var q = l.OrderByDescending(q => q.t).First(); if (q.t > x.Shells) { x.Shells = q.t; x.Down = q.t + AiAdvance.Land(q.aim); } } }
                var gun = GunFor(bus, a, marks[0], now, false); bool noWait = g.Command.Word == "now" || llm?.Fires.Any(f => f.Zone == g.Zone && age < f.Until && !f.Wait) == true;
                var look = new AiAdvance.Look { Eta = eta, Ready = gun.ready, Land = gun.land, Falls = x.Shells < 0f ? float.NaN : x.Down - now, Held = x.Held, Most = Tune.AdvanceWait.For(a.Uid), Out = gone, NoWait = noWait };
                var (order, hold) = AiAdvance.Decide(look); if (x.Shells < 0f) x.Why = gun.ready < 0f ? gun.why : gun.ready > 0f ? "reloading" : eta > gun.land + AiAdvance.Lead ? "still far" : "own units too close";
                // the wall: on the known positions of this front when one cloud does not cover them. Written down for every attack, ordered only with push_wall 1
                var seen = near.Where(e => e.Cost > 0f && Flat(e.At, goal) < 400f).Select(e => (e.At.x, e.At.z, (float)e.Cost)).ToList(); var wall = AiAdvance.Wall(seen, 3); x.Places = seen.Count; x.CouldWall = wall != null;
                x.Front = $"{x.Places} known positions{(wall is { } w0 ? $", a wall of {Math.Sqrt(Math.Pow(w0.to.x - w0.from.x, 2) + Math.Pow(w0.to.z - w0.from.z, 2)):0} would cover {w0.covered} of them worth {w0.worth:0}" : x.Places > 1 ? ", one cloud covers as much as a wall" : "")}";
                if (!on) continue;
                if (order) foreach (var m in marks) if (Barrage(bus, a, m, Math.Max(80f, Round(m)), now)) { x.Shells = now; x.Down = now + gun.land; x.Ordered = true; S(a, "advance_ordered"); break; }
                if (smokes && x.Smoke < 0f && near.Where(e => now - e.T < 40f && e.Role is AiUnit.ATGMInf or AiUnit.Tank).OrderByDescending(e => e.Cost).FirstOrDefault() is { } foe)
                {
                    var tube = GunFor(bus, a, foe.At, now, true); bool clear = !team.Any(o => o.Units.Keys.Any(u => !Aboard(u) && o.Units[u] is not (Role.Air or Role.Heli) && PosOf(u) is var p && p != Vector3.zero && Flat(p, foe.At) < sight));
                    var s = AiAdvance.Smoke(new AiAdvance.Look { Eta = eta, Ready = tube.ready, Land = tube.land, Falls = float.NaN, Held = x.Held, Most = look.Most, Out = gone, NoWait = noWait }, x.Shells < 0f ? gun.ready < 0f : now >= x.Down, clear);
                    bool may = SmokeRounds(bus, tube.gun) > Tune.SmokeKeep.For((tube.bot ?? a).Uid);
                    if (s.order && may && !UnderCloud(a.Side, foe.At, now))
                    {
                        Vector3 from = foe.At; Vector3? to = null; int salvo = AiFacts.SmokeSalvo(unitIdOf.GetValueOrDefault(tube.gun)); // as a wall only when the whole salvo is in the tube and both ends are in reach
                        if (Tune.PushWall.For(a.Uid) >= 0.5f && x.CouldWall) x.NoWall = salvo is < 2 or > 5 ? $"the gun fires {salvo} shells a salvo" : SmokeRounds(bus, tube.gun) < salvo ? "fewer shells than a salvo" : "an end is out of reach or he forbade it";
                        if (Tune.PushWall.For(a.Uid) >= 0.5f && salvo is >= 2 and <= 5 && SmokeRounds(bus, tube.gun) >= salvo && AiAdvance.Wall(seen, 3) is { } line && !AsideBot("push_wall", a, "laid a smoke wall before an attack"))
                        {
                            var p1 = new Vector3(line.from.x, foe.At.y, line.from.z); var p2 = new Vector3(line.to.x, foe.At.y, line.to.z); var (min, max) = SmokeReach(tube.bot, tube.gun); var gp = PosOf(tube.gun); bool In(Vector3 p) => Flat(gp, p) is var d && d > min && d < 0.97f * max;
                            if (In(p1) && In(p2)) { from = p1; to = p2; x.NoWall = ""; }
                        }
                        if (SmokeShells(bus, tube.bot, tube.gun, from, now, to)) { x.Smoke = now; x.Stands = now + tube.land; x.Walled = to != null; S(a, to == null ? "push_cloud" : "push_wall"); clouds.Add((from, x.Stands, a.Side, a.Uid)); if (to is Vector3 e2) { clouds.Add(((from + e2) / 2f, x.Stands, a.Side, a.Uid)); clouds.Add((e2, x.Stands, a.Side, a.Uid)); } smokeTimes.Add((now, a.Uid, "wave", 0f)); }
                    }
                    hold |= s.hold && may && (x.Shells >= 0f || gun.ready < 0f);
                }
                else if (x.Smoke >= 0f && !gone && !noWait && x.Held < look.Most && x.Stands - now > eta) hold = true;
                if (hold && g.Ready > 0f) { if (x.Held == 0f) S(a, "advance_waited"); x.Held += 3f; S(a, "advance_wait_s", 3); } if (hold) g.WaitFire = true;
            }
        }
        catch (Exception e) { advancesOff = true; Log("attacks do not go by the shells in this match: " + (e.InnerException ?? e).Message); }
    }
    // the first unit of a wave is in sight of the enemy or hit: what came before it
    static void Contact(Bot a, BattleGroup g, Advance x, string zone, float front, float now, bool on)
    {
        x.Over = true; bool shells = x.Shells >= 0f && x.Down <= now, smoke = x.Smoke >= 0f && x.Stands <= now; S(a, "advance"); if (x.Places > 1) S(a, "push_two_places"); if (x.CouldWall) S(a, "push_wall_could"); if (shells) S(a, "advance_shells_first"); if (smoke) S(a, "advance_smoke_first"); string why = x.Shells >= 0f ? "" : x.Why == "" ? "not looked at" : x.Why;
        if (why != "") S(a, "advance_no_fire_" + (why.StartsWith("out of range") ? "range" : why.StartsWith("reloading") ? "reloading" : why.StartsWith("no gun") ? "no_gun" : why == "still far" ? "late" : "other"));
        if (Few(advanceLogs++, 120)) Log($"t={now - a.BattleAt:0}: attack of {g.Id} on {zone}, {g.WaveValue:0} points, first contact at {front:0}: {(x.Shells < 0f ? "no shells before it, " + why : $"shells {(x.Ordered ? "by the clock" : "of another order")}, {now - x.Down:0} s after the first came down")}{(x.Smoke < 0f ? "" : $", {(x.Walled ? "smoke wall" : "smoke")} stands {now - x.Stands:0} s{(x.NoWall != "" ? ", no wall: " + x.NoWall : "")}")}{(x.Mortar < 0f ? ", no smoke mortar" : $", nearest smoke mortar {2f * x.Mortar:0} m from the nearest of them at the order, {(x.MortarReach ? "in" : "out of")} reach")}, {x.Front}, waited {x.Held:0} s{(on ? "" : " (advance_fire 0: only counted)")}");
    }
    // the gun of the team that can fire at this place first: seconds until it is loaded, and until its first shells are down. ready below 0: none, and why. smoke: mortars that have smoke shells only
    static (float ready, float land, string why, Bot bot, int gun) GunFor(EcsEventBus bus, Bot a, Vector3 at, float now, bool smoke, float beat = -1f, int not = 0)
    {
        (float ready, float land, string why, Bot bot, int gun) best = (-1f, 0f, gunsBroken ? "fire missions do not work" : "no gun", null, 0); if (gunsBroken) return best; float gap = 99999f; bool empty = false;
        foreach (var o in bots.Where(o => o.TeamUid == a.TeamUid && AiRules.Artillery.On(o.Group.Plus))) foreach (var u in o.Units.Where(k => k.Value == Role.Arty).Select(k => k.Key))
        {
            bool mortar = o.Mortars.Contains(u); if (u == not || beat >= 0f && GunRole(u) is AiUnit.MLRS or AiUnit.LAM || o.Retreating.ContainsKey(u) || Locked(u) || smoke && !mortar) continue; var (min, max) = smoke ? SmokeReach(o, u) : GunRange(o, u); var p = PosOf(u); if (max < 500f || p == Vector3.zero) continue; float d = Flat(p, at); if (d < min) continue; if (d > 0.97f * max) { gap = Math.Min(gap, d - 0.97f * max); continue; }
            if (smoke ? SmokeRounds(bus, u) <= 0 : GunAmmo(bus, u) is >= 0f and < 1f) { empty = true; continue; }
            float ready = Math.Max(GunLeaves(u, p, now) ? gunLeaves[u] - now : 0f, (smoke ? 12f : beat >= 0f ? beat : Tune.GunEvery.For(o.Uid)) - (now - gunFired.GetValueOrDefault(u, -999f))), land = AiAdvance.Land(smoke ? AiFacts.SmokeAim(unitIdOf.GetValueOrDefault(u)) : AiFacts.GunAim(unitIdOf.GetValueOrDefault(u))); if (best.ready < 0f || ready + land < best.ready + best.land) best = (ready, land, "", o, u);
        }
        if (best.ready < 0f && gap < 99999f) best.why = FormattableString.Invariant($"out of range by {2f * gap:0} m"); if (best.ready < 0f && smoke && empty) best.why += ", one in reach has no smoke shells"; return best;
    }
    static int SmokeRounds(EcsEventBus bus, int u) { try { var q = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.Smoke, SpecificAmmoNameFilter = "" }); return q.AmmoCount; } catch { return 0; } }
    // one salvo of smoke, the game's shortest mission (Osama 31 Dec 21:24: "the smallest salvo is usually enough"). end: the same shells at even steps from the one place to the other
    static bool SmokeShells(EcsEventBus bus, Bot b, int u, Vector3 at, float now, Vector3? end = null)
    {
        Smoke(bus, b, u, at, end ?? at, DurationEnum.Short, now); S(b, "smoke_mission"); if (Few(shotLogs++, 90)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: mortar {u} lays smoke at ({at.x:0}, {at.z:0}){(end is Vector3 to ? $" to ({to.x:0}, {to.z:0}), a wall of {Flat(at, to):0}" : "")}, {Flat(PosOf(u), at):0} away"); return true;
    }
    // The game's line order throws every shell at a random place of the line, its creeping order puts them at even steps from one end to the other (GroundTargetComponent.MakeShot, 27569374): for a wall it is the creeping one
    static void Smoke(EcsEventBus bus, Bot b, int u, Vector3 from, Vector3 to, DurationEnum salvo, float now)
    {
        int had = SmokeRounds(bus, u); var one = Ints(new List<int> { u }).Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(); GunOrdered(bus, u, now); smokeShots[u] = (now, had, b.Uid, salvo != DurationEnum.Short || Flat(from, to) >= 1f);
        if (Flat(from, to) < 1f) CmdFire(bus, new FireMissionPointData { UnitsList = one, GroupName = "", TargetGroupName = "", TargetVector = to, AmmoType = AmmoTypeEnum.Smoke, Duration = salvo, Dispersion = 30f, ErrorRadius = 0f, Blocking = false, Queue = false });
        else CmdWall(bus, new FireMissionCreepingData { UnitsList = one, GroupName = "", TargetStartVector = from, TargetEndVector = to, AmmoType = AmmoTypeEnum.Smoke, Duration = salvo, StartErrorRadius = 0f, EndErrorRadius = 0f, Blocking = false, Queue = false });
    }
}
