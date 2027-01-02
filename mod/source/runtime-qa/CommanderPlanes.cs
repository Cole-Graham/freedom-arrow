// FA Commander, the LLM's team only (BattleGroup.Plus, test branch): a plane is on its way to a target or on its way home, never circling (Osama 23 Dec 2026: "The AI suicides planes, it needs to leave the
// moment its done with its bombing run or whatever and get out", "it can not loiter, it either needs to be moving to engaging or rtb", "plane survivability is more important than anything else, because you
// get the full value back nearly", "diving for helos using planes is never a good idea"). Match g30: a 355 point F-16 flew at 115 points; two bombers turned round only after the missile had hit (40 and 15 %
// health); SEAD planes circled for up to two minutes until the fuel was low. Every second, for each plane:
//  - Bomber, CAS plane: one run at one target, worth 150 or more and without known short-range AA beside it; behind a SEAD plane only; home once its rounds are away (missiles: 4 s after the last one), when there is no target, or after 75 s.
//  - SEAD plane: escorts a strike, else 2,500 short of a known SAM; never past our front line or the middle of the map; home the moment its anti-radar missiles are gone, with the strike, or when neither is there.
//  - Fighter: one per bot at the start (AiBuy), later one for the team, at most every 4 min, after an enemy plane was seen; holds 3 km behind the front line and fires from there; home when its long-range missiles are gone. No plane is sent at a helicopter after the first 150 s (BotPlaneGuns.BeforeHeli refuses the attack too).
//  - Fighters do not run from enemy planes while they have missiles.
//  - Any plane an enemy aims at, while its target is more than 1,200 away: home at once. Not for a long-range SAM while a SEAD plane with missiles is up, else no strike would ever arrive.
//  - The afterburner is on all the way, out and home, until 25 % fuel.
//  - Low (100) on the way in and on the way home, high (400) only to fire (Heights).
// Damage, empty air-to-air missiles and fuel: PlanesHome, PlaneFuel as before. Not here: patrols, counter-battery flights (the vanilla-style orders of the normal AI).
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
    const float LeastDrop = 150f;   // points within one bombing run; a bomber is bought for 250 (AiBuy)
    sealed class Sortie { public int First = -1, Rounds; public float FiredAt = -1f, IdleSince = -1f, OrderedAt = -99f, Start = -1f; public float SeenAt, BackAt = -99f; public float WaitAt = -1f; public float OutAt = -1f; public float MetAt = -1f, Reach; public bool Fights, Opens, Left, Strike, Go, AtPost, Main, Hurt, Told; public Vector3 Aim; }   // Hurt: hit on its run, before the last round was away; Told: counted as released although hit, or its first round was away before the hit
    static readonly Dictionary<int, Sortie> sorties = new(); static readonly Dictionary<int, (float at, int role, string by)> planeAimed = new(); static readonly Dictionary<string, Dictionary<long, Seen>> jets = new(); static int planeLogs;
    // The opening hunt for helicopters. Osama 23 Dec 2026: "during the opener, it can hunt for helos because AA isn't really set up", and "diving for helos using planes is never a good idea". Off from 25 Dec (he had left it to Virgil), since 26 of the 62 fighters
    // sent died without a hit. Osama 28 Dec 2026, 15:37: "it can helo hunt, he's just not supposed to fly over the enemy spawn because of AA": back as open_heli_hunt (Virgil, NOTE195), 0 until the server says so. Counted again for it, 66 hunters: the 18 that were
    // gone without a hit or an order home had nothing that locks a helicopter (AMRAAM and AIM-7 lock planes only), were sent all the same, and lay on the ground in the middle of the map, 3,300 and more from the enemy's spawn. Of the 10 with AIM-9 none crashed, 6
    // fired; two were shot down by an S-350, 2,700 and 3,800 from his spawn. So: only with a missile that locks helicopters, and never near his spawn
    const float HeliHunt = 150f; internal static bool Opener => bots.Count > 0 && bots[0].BattleAt >= 0f && Time.unscaledTime - bots[0].BattleAt < HeliHunt;
    // Osama 27 Dec 2026, in fight 10337446 (0 of 12 planes with guided bombs had dropped one): "I think the AI should drop bombs if he's about to drop them anyways, I think priority is munitions drop then after he tries to survive". A strike plane on its
    // run that has lased its target, or has 2,500 (5 km) or less to go, finishes the release whatever hits it or aims at it, and goes home when its rounds are away. The release is about 1,030 before the target (42 drops, quartiles 785 and 1,430)
    static float Commits => Tune.StrikeCommit;
    static bool Lased(int u) => bombRuns.TryGetValue(u, out var run) && run.Lit != 0;
    // every guided bomb of the run is away (counted by Lase; a plane without a laser is not, its run ends by time)
    static bool Dropped(int u) => bombRuns.TryGetValue(u, out var run) && run.Points != null && run.Drops.Count >= run.Points.Count;
    static bool Finishes(int u, Vector3 p)
    {
        if (!sorties.TryGetValue(u, out var s) || !s.Strike || s.Start < 0f || s.Aim == Vector3.zero || p == Vector3.zero) return false;
        return s.FiredAt >= 0f ? !Dropped(u) : Lased(u) || Flat(p, s.Aim) <= Commits;   // the first one is away: the others too, then home
    }
    // the first round of a run is away: how far from the target, and how far the weapon reaches (Virgil, NOTE142: which distance strike_commit needs)
    static void Away(Bot b, int u, Sortie s, Vector3 p, float reach, float now)
    {
        S(b, "strike_released"); if (Few(planeLogs++, 160)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: strike plane {u} releases {(s.Aim == Vector3.zero ? -1f : Flat(p, s.Aim)):0} from its target, its weapon reaches {Math.Max(reach, s.Reach):0}, {(s.Hurt ? "hit before" : "not hit")}");
    }
    // distance to the nearest known enemy at a release, for the counters: strike_released_near_<500|1000|1500|far>
    static void LetGo(Bot b, int u, Vector3 p, float now, bool first)
    {
        float d = Known2(b).Where(e => e.Type is 2 or 4).Select(e => Flat(e.At, p)).DefaultIfEmpty(-1f).Min(); letGo[u] = (now, d); if (first) S(b, d < 0f ? "strike_released_near_none" : d < 500f ? "strike_released_near_500" : d < 1000f ? "strike_released_near_1000" : d < 1500f ? "strike_released_near_1500" : "strike_released_near_far");
    }
    static void Released(Bot b, int u, Sortie s, float now)
    {
        if (!s.Hurt || s.Told) return; s.Told = true; S(b, "strike_released_damaged"); if (Few(planeLogs++, 160)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: strike plane {u} released although it was hit");
    }
    internal static bool PlusBot(int uid) => bots.Any(b => b.Uid == uid && AiRules.PlaneRuns.On(b.Group.Plus));

    // the points one run can hit at this target: enemies seen in the last 12 s within 130 of it. 0 with known short-range AA within 800 or one of ours within 230
    // missile: a plane with guided missiles fires from 1,000 and more, so AA beside the target and our own squads near it matter less, and one vehicle worth 150 is a target ("I still don't see artillery or bombers", Osama 24 Dec 2026,
    // match g68: from 180 s on bombers were allowed and none was bought, since no target passed: seen in the last 12 s, 180 points within 130, none of ours within 230, no AA within 800; the counters strike_* say how often one does)
    // Bombs also go to a place where the enemy was out of sight for a short while (Osama 24 Dec 2026, 03:32: "planes should still try to drop bombs on targets even if it lost vision just shortly before"): 45 s for one that stood, 20 s for one
    // that drove. fresh: for buying a plane, which needs a minute to get there, still 12 s. Missiles need a target in sight when they are fired: 25 s as before
    static List<(Seen e, Vector3 at, int worth)> DropTargets(Bot b, Vector3 from, float speed, float now, bool missile = false, bool fresh = false, bool last = false)   // last: PlaneRules.LastKnown
    {
        float aaFar = missile ? 350f : 800f, oursFar = missile ? 90f : 230f; float Memory(Seen e) => PlaneRules.Memory(missile, fresh, e.Vel.magnitude < 3f, last);
        var all = Known2(b).Where(e => e.Type is 2 or 4 && e.Uid > 0).ToList(); var aa = all.Where(e => e.Role is AiUnit.SRSAM or AiUnit.AAInf).Select(e => e.At).ToList(); var ours = Ours(b);
        var there = all.Where(e => now - e.T < Memory(e)).Select(e => (e, at: last && PlaneRules.Stale(e.Vel.magnitude < 3f, now - e.T) ? e.At : Ahead(e, from, speed, now))).ToList();
        if (missile) there = there.Where(x => x.e.Type == 4).ToList();   // a missile hits one vehicle, squads do not count
        there = there.Where(x => !SamHolds(b, from, x.at, x.e.Cost, now)).ToList();
        return there.Where(x => !aa.Any(p => Flat(p, x.at) < aaFar) && !ours.Any(p => Flat(p, x.at) < oursFar)).Select(x => (x.e, x.at, there.Where(y => Flat(y.at, x.at) < 130f).Sum(y => y.e.Cost))).ToList();
    }
    // Virgil, NOTE144 (Osama 27 Dec 2026: "none of the planes dropped their bombs this game"; 14 of 17 hits were HQ-9C): with strike_needs_sam_down no strike goes where a long-range SAM that is known alive reaches the target or the way there.
    // Such a target does not exist for buying a strike plane, sending it or giving it a new one; a run that is under way goes on. samHeld: the SAM that held the last one back, SEAD planes go for it first
    static readonly Dictionary<string, (Vector3 sam, float at, float said)> samHeld = new();
    static bool SamHolds(Bot b, Vector3 from, Vector3 to, float worth, float now)
    {
        if (!AiRules.PlaneRuns.On(b.Group.Plus) || Tune.StrikeNeedsSamDown.For(b.Uid) < 0.5f || samsKnown.Count == 0 || AsideBot("strike_sam", b, null)) return false; var s = EnemyPicture.InTheWay(samsKnown, from.x, from.z, to.x, to.z, Tune.SamReach.For(b.Uid), out float d); if (s == null) return false;
        if (!samHeld.TryGetValue(b.Side, out var had)) had = (Vector3.zero, -99f, -99f); bool say = now - had.said > 30f || Flat(had.sam, new Vector3(s.X, 0f, s.Z)) > 200f; samHeld[b.Side] = (new Vector3(s.X, to.y, s.Z), now, say ? now : had.said);
        if (say) { S(b, "strike_held_sam"); if (Few(planeLogs++, 160)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: strike on {worth:0} points at {to.x:0},{to.z:0} held back: a long-range SAM at {s.X:0},{s.Z:0}, last seen {s.Age:0} s ago, stands {d:0} from the way (reach {Tune.SamReach.For(b.Uid):0})"); }
        return true;
    }
    // the long-range SAMs we know: the general's picture keeps those that are out of sight, and what was spotted in the last 60 s
    static List<(float x, float z)> LrSams(Bot b, float now) { var l = samsKnown.Select(q => (q.X, q.Z)).ToList(); l.AddRange(Known2(b).Where(e => e.Role == AiUnit.LRSAM && now - e.T < 60f).Select(e => (e.At.x, e.At.z))); return l; }
    // where a plane with bombs will drop, by the same choice as its run (Precise, Bomb); null: nothing known, the run itself says so
    static Vector3? StrikePlace(Bot b, int u, Vector3 p, BotPlaneGuns.Load load, float speed, float now)
    {
        if (load.guidedBombs && !noPrecision.Contains(u)) { var l = Spread(b, p, speed, Math.Clamp(load.bombCount, 1, 12), !load.bigBombs, now, null); if (l.Count == 0) l = Spread(b, p, speed, Math.Clamp(load.bombCount, 1, 12), !load.bigBombs, now, null, true); return l.Count > 0 ? Middle(l) : null; }
        foreach (bool last in new[] { false, true }) { var t = DropTargets(b, p, speed, now, false, false, last).Where(x => x.worth >= LeastDrop).OrderByDescending(x => x.worth).FirstOrDefault(); if (t.e != null) return t.at; } return null;
    }
    static int BestDrop(Bot b, float now, bool missile = false) => DropTargets(b, b.PlaneSpawns.Count > 0 ? b.PlaneSpawns[0].pos : b.Spawn, 150f, now, missile, true).Select(x => x.worth).DefaultIfEmpty(0).Max();
    // enemy planes on our side of the front, seen in the last 4 s
    static List<Seen> Jets(Bot b, float now) => !jets.TryGetValue(b.Side, out var d) ? new() : d.Values.Where(e => now - e.T < 4f && Flat(e.At, b.Spawn) < Flat(b.Goal, b.Spawn) + 800f).ToList();

    // Virgil V468-2 and V486-3, 30 Dec 2026, for Osama. Eight public matches: of 18 planes shot down after their job 12 died within 6 s of their last round and 4 more had not turned round; the order home came 4 s after that round, 1,200 further on, over the enemy.
    // home_after_round: so many seconds after a round without another one the plane goes home, at once when none is left; 0: as until then (4 s for missiles, 8 for guided bombs, 1.2 else). A salvo's missiles leave 0.7 to 2 s apart. A guided bomb still gets its 3 s
    // of laser. With it on, the order home is the clean one (PlaneHomeClean, V486: "they are the same order, make it one"), and it begins with a turn to the side where less AA is known (home_turn), then home
    static bool CleanHome(Bot b) => AiRules.PlaneHomeClean.On(b.Group.Plus) && Tune.HomeAfterRound.For(b.Uid) > 0f;
    static readonly Dictionary<int, float> homeTurn = new();   // uid: until when it flies its turn
    static readonly Dictionary<int, (float at, float near)> letGo = new();   // uid: its last round, and how near the nearest known enemy was then
    static bool HomeTurn(EcsEventBus bus, Bot b, TaskForce tf, int u, float now)
    {
        float secs = Tune.HomeTurn.For(b.Uid); var p = PosOf(u); float far = HomeFar(b, p, out var home); if (secs <= 0f || far < 1500f || p == Vector3.zero || tf.LastPos == Vector3.zero) return false;
        var v = p - tf.LastPos; if (v.x * v.x + v.z * v.z < 400f) return false; var aa = Known2(b).Where(e => e.Role is AiUnit.SRSAM or AiUnit.LRSAM or AiUnit.AAInf && Flat(e.At, p) < 5000f).Select(e => (e.At.x, e.At.z)).ToList();
        var (x, z, side) = PlaneRules.TurnAway(p.x, p.z, v.x, v.z, home.x, home.z, aa); if (side == 0) return false; if (!Locked(u)) { ClearOrders(u); Quiet(bus, b, u, true); } homeSeen[u] = (now, far); homeTurn[u] = now + secs; S(b, "plane_home_turn");
        CmdDrive(bus, new MoveComplexData { TargetVector = new Vector3(x, p.y, z), PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 25f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9107 });
        if (Few(homeTripLogs++, 80)) Log($"FA_PLANE_HOME bot {b.Uid} t={now - b.BattleAt:0}: plane {u} turns {(side < 0 ? "left" : "right")} away from {aa.Count} known AA for {secs:0.#} s, then home"); return true;
    }
    static void GoHome(EcsEventBus bus, Bot b, TaskForce tf, int u, string why, float now)
    {
        if (AiRules.PlaneRuns.On(b.Group.Plus) && sorties.TryGetValue(u, out var run) && run.Strike && run.Start >= 0f && run.FiredAt < 0f && run.Aim != Vector3.zero)
        {
            float left = Flat(PosOf(u), run.Aim); S(b, "strike_home_before_release"); S(b, left <= 2500f ? "strike_home_before_release_under_2500" : left <= 5000f ? "strike_home_before_release_under_5000" : "strike_home_before_release_farther"); why += $", {left:0} to go, nothing released";
        }
        // the price of going home early (Virgil V488): what a plane that had fired took home again, by kind of weapon. Counted with home_after_round 0 too, for the comparison
        if (sorties.TryGetValue(u, out var spent) && spent.Strike && spent.FiredAt >= 0f && spent.First > 0)
        {
            int kept = RoundsOf(u) is >= 0 and var r ? Math.Min(r, spent.First) : spent.Rounds; string kind = bombRuns.ContainsKey(u) ? "bombs" : spent.Reach > 3000f ? "far_missiles" : "missiles"; S(b, "strike_passes_" + kind); S(b, "strike_rounds_fired_" + kind, spent.First - kept); if (kept > 0) S(b, "strike_rounds_kept_" + kind, kept);
            if (kept > 0 && Few(homeTripLogs++, 80)) Log($"FA_PLANE_HOME bot {b.Uid} t={now - b.BattleAt:0}: plane {u} takes {kept} of {spent.First} {kind} home, its weapon reaches {spent.Reach:0}");
        }
        if (sorties.TryGetValue(u, out var ends)) PlaneOut(u, ends);
        var go = tf; if (tf.Units.Count > 1) { tf.Units.Remove(u); go = new TaskForce { Kind = Role.Air, StageAt = now, AbOff = tf.AbOff, LastPos = tf.LastPos, LastPosAt = tf.LastPosAt }; go.Units.Add(u); b.Forces.Add(go); }
        go.Home = true; go.Hurt = false; go.Stage = 0; go.OrderedAt = now; bombRuns.Remove(u); sorties.Remove(u); burnAt.Remove(u); climb.Remove(u); heightAt.Remove(u);
        if (!AiRules.PlaneRuns.On(b.Group.Plus) || CleanHome(b)) { bool turns = false; if (CleanHome(b) && letGo.TryGetValue(u, out var lg) && now - lg.at < 12f) { S(b, "plane_home_after_round"); S(b, "plane_home_after_round_s", (int)Math.Round(now - lg.at)); turns = HomeTurn(bus, b, go, u, now); } if (!turns) HomeOrder(bus, b, new List<int> { u }, now); }   // the ground guard sends the normal AI's planes home this way too
        else { homeSeen[u] = (now, HomeFar(b, PosOf(u), out _)); CmdRefund(bus, new NodeRefundData { UnitList = Ints(new List<int> { u }), GroupName = "", BackToBase = true, Blocking = false, Queue = false }); }
        HomeBurner(bus, b, u, now); Note(b, u, "PlaneHome"); S(b, "plane_home"); if (Few(planeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: plane {u} goes home: {why}");
    }
    // Osama 29 Dec 2026, 00:05: "I never see planes afterburner when they are rtb". Every order home of the general's planes switches it on in the same second; Burners looks at it every second from then on
    static void HomeBurner(EcsEventBus bus, Bot b, int u, float now)
    {
        if (AiRules.PlaneRuns.On(b.Group.Plus) && !Locked(u) && BurnerState(u) == 0 && fuelRatio.TryGetValue(u, out float tank) && PlaneRules.Burns(tank, FuelHome(u, Math.Max(0f, HomeFar(b, PosOf(u), out _))), false))
        { burnAt[u] = (now, true); S(b, "plane_burner_on_at_home_order"); try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Afterburner, true, true); } catch (Exception e) { Err("afterburner", e); } }
    }
    // The order home of the normal AI's planes. The game's return order (BackToBase) cancels what the plane does, but not the radius of its last move order (AggressiveRadiusSystem, read in GameAssembly 27085931): it goes on giving attacks, and an
    // attack that ends sends the plane to its own position. So first a move home with radius 0, then the return. The general's planes did without until 30 Dec 2026: 114 orders, all obeyed (g101 to g119). homeSeen: when and how far from its plane spawn
    // Osama 30 Dec 2026, fight 10362721: "I also just watched him circle planes over the enemy after it was done striking instead of returning to base". Ordered home at 649 s a Su-30SM fired again at 658 and was lost at 662; a MiG-35 circled 19 s
    // over the enemy with its last missile gone. 13 of that match's 17 lost planes died after they were done. So the general's planes too: first every order is taken from them, then the move, then the return, and they hold their fire on the way
    // (PlaneHomeClean; a second order home, HomeCheck, the same). An enemy plane on them (plane_turns_to_fight) frees the fire again. Flares do not wait for it: CounterMeasuresSystem asks for no HoldFireComponent, in its query or behind it (read in
    // GameAssembly 27569374). Whether hold fire stops the attacks the game hands out is not proven: HomeLook counts the shots after the order
    sealed class HomeTrip { public float At, Out = -1f, Far = -1f; public int Rounds = -1, Shots, Again; public string Did = ""; }
    static readonly Dictionary<int, HomeTrip> homeTrips = new(); static int homeTripLogs;
    static int RoundsOf(int u) { try { return entByUid.TryGetValue(u, out var e) && e.IsAlive && BotPlaneGuns.Read(e) is { known: true } l ? l.rounds : -1; } catch { return -1; } }
    // every pass on the way home: shots since the order, on our side of the front or not. true: 5 s after the last order it is no nearer to its spawn, or it fired: the whole order again, three times at most
    static bool HomeLook(Bot b, int u, float far, float now)
    {
        if (!homeTrips.TryGetValue(u, out var h)) return false; h.Far = far; int r = RoundsOf(u), fired = h.Rounds >= 0 && r >= 0 && r < h.Rounds ? h.Rounds - r : 0; if (r >= 0) h.Rounds = r; if (fired > 0) { h.Shots += fired; S(b, "plane_home_shots", fired); }
        var p = PosOf(u); if (h.Out < 0f && p != Vector3.zero && Flat(p, b.Spawn) < Flat(b.Goal, b.Spawn)) h.Out = now;
        if (!homeSeen.TryGetValue(u, out var l) || now - l.at < 5f || h.Again >= 3 || far < PlaneRules.AtHome || far < l.far - 1f && fired == 0) return false;
        h.Again++; S(b, "plane_home_repeat"); if (Few(homeTripLogs++, 80)) Log($"FA_PLANE_HOME bot {b.Uid} t={now - b.BattleAt:0}: plane {u}, {now - h.At:0} s after the order home, {(fired > 0 ? $"fired {fired}" : "is no nearer")} ({l.far:0} -> {far:0}), it is carrying out {OrderOf(u)}: ordered again, {h.Again} of 3"); return true;
    }
    // it is gone: came home or was lost
    static void HomeEnd(Bot b, int u, float now)
    {
        if (!homeTrips.Remove(u, out var h)) return; bool home = h.Far >= 0f && h.Far < PlaneRules.AtHome + 1500f; S(b, home ? "plane_home_arrived" : "plane_home_lost");
        if (Few(homeTripLogs++, 80)) Log($"FA_PLANE_HOME bot {b.Uid} t={now - b.BattleAt:0}: plane {u} {(home ? "came home" : "LOST on its way home")} {now - h.At:0} s after the order, {h.Shots} shots after it, {(h.Out < 0f ? "never on our side of the front" : $"on our side after {h.Out - h.At:0} s")}, ordered again {h.Again} times; at the order it was carrying out {h.Did}");
    }
    static readonly Dictionary<int, (float at, float far)> homeSeen = new(); static readonly HashSet<int> homeQuiet = new();
    static float HomeFar(Bot b, Vector3 p, out Vector3 spawn) { spawn = b.PlaneSpawns.Count == 0 ? Vector3.zero : b.PlaneSpawns.OrderBy(s => Flat(s.pos, p)).First().pos; return spawn == Vector3.zero || p == Vector3.zero ? -1f : Flat(spawn, p); }
    static int homeCleanLogs; static void Quiet(EcsEventBus bus, Bot b, int u, bool on) { if (on ? !homeQuiet.Add(u) : !homeQuiet.Remove(u)) return; try { bus.Commands.HoldFireCommand.Invoke(Ints(new List<int> { u }), on); } catch (Exception e) { Err("plane hold fire", e); } }
    static void HomeOrder(EcsEventBus bus, Bot b, List<int> units, float now)
    {
        foreach (var u in units)
        {
            if (CleanHome(b) && !Locked(u)) { string did = OrderOf(u); ClearOrders(u); Quiet(bus, b, u, true); S(b, "plane_home_clean"); if (!homeTrips.ContainsKey(u)) { homeTrips[u] = new() { At = now, Did = did, Rounds = RoundsOf(u) }; if (Few(homeCleanLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: plane {u} home, it was carrying out {did}"); } }
            var one = Ints(new List<int> { u }); float far = HomeFar(b, PosOf(u), out var to); homeSeen[u] = (now, far);
            if (far >= 0f) CmdDrive(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing,
                DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 25f, LimitSpeed = false, UnitList = one, AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9106 });
            CmdRefund(bus, new NodeRefundData { UnitList = one, GroupName = "", BackToBase = true, Blocking = false, Queue = false });
        }
    }
    // each order pass, for a group on its way home, the general's too: a plane that did not come nearer to its spawn is ordered again (PlaneRules.Again)
    static int againLogs;
    static void HomeCheck(EcsEventBus bus, Bot b, TaskForce tf, float now)
    {
        if (CleanHome(b)) { bool hunted = Hunted(tf, now); foreach (var u in tf.Units) if (homeQuiet.Contains(u) || !hunted && homeSeen.ContainsKey(u)) Quiet(bus, b, u, !hunted); }   // an enemy plane aims at it: it may fire
        foreach (var u in tf.Units.ToList())
        {
            if (homeTurn.TryGetValue(u, out float till)) { if (now < till) continue; homeTurn.Remove(u); HomeOrder(bus, b, new List<int> { u }, now); continue; }
            float far = HomeFar(b, PosOf(u), out _); if (far < 0f) continue; if (CleanHome(b) && HomeLook(b, u, far, now)) { HomeOrder(bus, b, new List<int> { u }, now); continue; } if (!homeSeen.TryGetValue(u, out var l) || l.far < 0f) { homeSeen[u] = (now, far); continue; }
            if (now - l.at < PlaneRules.LookAgain) continue; if (!PlaneRules.Again(l.far, far)) { homeSeen[u] = (now, far); continue; }
            S(b, "plane_home_again"); if (Few(againLogs++, 40)) Log($"FA_PLANE_HOME_AGAIN bot {b.Uid} t={now - b.BattleAt:0}: {unitIdOf.GetValueOrDefault(u)} uid {u} is {far:0} from its plane spawn, {l.far:0} {now - l.at:0} s ago (closed {l.far - far:0}): ordered home again");
            HomeOrder(bus, b, new List<int> { u }, now);
        }
    }
    static void Fly(EcsEventBus bus, TaskForce tf, int u, Vector3 to, int ground, int air, int helis = 0) { CmdDrive(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, TransportBehavior = TransportBehaviorEnum.Nothing,
        DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 25f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(ground, helis, air), NodeID = -9105 }); tf.OrderedAt = Time.unscaledTime; }

    // "planes should have afterburners on unless they are running low on fuel, there's never a reason for them not to have it on" (Osama 23 Dec 2026): out and home, off under 25 %. Asked again every 10 s, an order may
    // have switched it off. fighter_cruise, 0 until he says so: fighters only for a fight and home
    static readonly Dictionary<int, (float at, bool on)> burnAt = new(); static bool burnerUnread;
    // is it on: the game switches AfterburnerComponent on and off (AfterburnerAbilitySystem.TurnAfterburner, called by the player's button, the ability order and a bombing order, by nothing else). 1 on, 0 off, -1 none: the X-47B, F-117, XQ-58A and
    // Su-25 have no afterburner at all; -1 too when it cannot be read
    static int BurnerState(int u)
    {
        if (burnerUnread || !entByUid.TryGetValue(u, out var e) || !e.IsAlive) return -1;
        try { if (!e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.AfterburnerComponent>()) return -1; return e.IsEnabled<Il2CppBrokenArrow.Shared.Ecs.Components.AfterburnerComponent>() ? 1 : 0; }
        catch (Exception x) { burnerUnread = true; Log("afterburner state not readable: " + (x.InnerException ?? x).Message); return -1; }
    }
    static void Burners(EcsEventBus bus, Bot b, float now)
    {
        foreach (var (u, r) in b.Units)
        {
            if (r != Role.Air || Locked(u) || !fuelRatio.TryGetValue(u, out float fuel)) continue; var at = PosOf(u); float way = at == Vector3.zero || b.PlaneSpawns.Count == 0 ? 0f : b.PlaneSpawns.Min(s => Flat(s.pos, at)); bool fires = climb.Contains(u); int state = BurnerState(u); string leg = b.Forces.Any(f => f.Kind == Role.Air && f.Home && f.Units.Contains(u)) ? "home" : sorties.TryGetValue(u, out var so) && (so.AtPost || so.Strike && !so.Go || !so.Strike && !b.SeadPlanes.Contains(u)) ? "post" : "in"; S(b, state < 0 ? "plane_burner_none_seconds" : (state > 0 ? "plane_burner_on_seconds_" : "plane_burner_off_seconds_") + leg);
            // fighter_cruise: without the burner out and at its post; on when it is within 2,000 of its reach to an enemy plane (climb), when somebody aims at it, and home as far as the tank goes
            bool cruise = AiRules.FighterCruise.On(b.Group.Plus) && Tune.FighterCruise.For(b.Uid) >= 0.5f && b.CoverPlanes.Contains(u) && !b.StrikePlanes.Contains(u) && !b.SeadPlanes.Contains(u); if (cruise) cruisers.Add(u); else cruisers.Remove(u);
            if (cruise && (planeAimed.TryGetValue(u, out var aim) && now - aim.at < 3f || shotBy.TryGetValue(u, out var by) && now - by.T < 3f || duels.TryGetValue(u, out var duel) && now - duel.FoeAt < 3f)) fires = true;
            float need = FuelHome(u, way); bool on = cruise && leg != "home" ? PlaneRules.Cruise(fuel, need, fires) : PlaneRules.Burns(fuel, need, fires); if (cruise && !on && leg != "home") S(b, "fighter_cruise_seconds");   // the rest is for the way home
            // while it fires and on its way home it is looked at every second and ordered again when it is off; else every 10 s as before
            bool looks = fires || leg == "home";
            if (burnAt.TryGetValue(u, out var l) && l.on == on && (looks && on && !burnerUnread ? state != 0 : now - l.at < 10f)) continue; if (looks && on && state == 0 && l.on) S(b, leg == "home" ? "plane_burner_lost_home" : "plane_burner_lost_in_run"); burnAt[u] = (now, on);
            try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Afterburner, on, true); } catch (Exception e) { Err("afterburner", e); }
            if (!on) S(b, cruise && fuel > need + 0.08f ? "afterburner_off_cruise" : "afterburner_off_low_fuel");
        }
    }
    // "planes should be coming in at low altitude and only high whenever they're dropping bombs or firing munitions", "when the planes are leaving and they have missiles behind them, they should be dropping to low altitude and
    // afterburner home" (Osama 24 Dec 2026). Low = 100 above the ground, high = 400 (docs/engine/low-altitude-and-air-sight.md). Planes() puts a plane that is about to fire in climb; every other plane, and every one on its way
    // home, is ordered low. Asked again every 3 s while it is not there: an order given while it still is in its old band changes nothing, and attack runs move it by themselves
    static readonly HashSet<int> climb = new(); static readonly Dictionary<int, (float at, bool high)> heightAt = new();
    static string HeightKind(Bot b, int u) => b.Forces.Any(f => f.Kind == Role.Air && f.Home && f.Units.Contains(u)) ? "home" : b.SeadPlanes.Contains(u) ? "sead" : !b.StrikePlanes.Contains(u) && !b.GunPlanes.Contains(u) ? "fighter" : bombRuns.ContainsKey(u) ? "bombing" : "strike";
    static void Heights(EcsEventBus bus, Bot b, float now)
    {
        foreach (var (u, r) in b.Units)
        {
            if (r != Role.Air || Locked(u) || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || guardHigh.GetValueOrDefault(u) <= now && Aside("plane_height", b, u, null)) continue; bool high = guardHigh.GetValueOrDefault(u) > now || climb.Contains(u) && !b.Forces.Any(f => f.Kind == Role.Air && f.Home && f.Units.Contains(u)); int level; try { level = NativeEcs.Field<Il2CppBrokenArrow.Shared.Ecs.AltitudeComponent, byte>(e, "GlobalAltitudeLevel"); } catch (Exception x) { Err("plane height", x); return; }
            S(b, level == 2 ? "plane_high_seconds" : "plane_low_seconds"); S(b, (level == 2 ? "plane_high_seconds_" : "plane_low_seconds_") + HeightKind(b, u)); if (heightAt.TryGetValue(u, out var l) && l.high == high && (level == (high ? 2 : 1) || now - l.at < 3f)) continue; bool same = l.at > 0f && l.high == high; heightAt[u] = (now, high); if (level == (high ? 2 : 1)) continue;
            try { CmdHeight(bus, new AltitudeChangeData { UnitsUIDs = Ints(new List<int> { u }), Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = false, PlanesToHigh = high }); } catch (Exception x) { Err("plane altitude", x); }
            if (!same && Few(planeLogs++, 160)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: plane {u} {(high ? "climbs to fire" : "goes low")}");
        }
    }
    // ---- the ground guard (Osama 25 Dec 2026: "Is there any way we can prevent the AI from suiciding it's planes?") ----
    // Every plane the commander flies, the normal AI's too: matches g113 to g118, 7 planes lay on the ground with fuel left and no hit. Each second its height over the ground. The map's height is the roof where a house stands (low flight at 100 over a
    // tower of 50 would read 50), so there the ground is the lowest open spot within 20 (Ground in Commander.cs); in the middle of a very wide house that is still the roof. The line has both. Under 60: home, if it was on a task, and high at once, for
    // 6 s against "goes low" of Heights. But so far it only WRITES (acts=0; would=1 where it would act): no log has heights yet, and a wrong reading sends good planes home. "plane_guard": true in the autorun.json of a test match lets it act.
    // Never acted on: a plane that comes down fast (PlaneRules.Look, Soon), and one that dives on purpose (unguided rockets, an anti-tank gun). Not for the first 5 s of a plane. No hook; one line each time, the first error switches it off
    static readonly Dictionary<int, float> guardHigh = new(); static readonly Dictionary<int, (float at, float above, float first)> guardSeen = new(); static readonly Dictionary<(int u, bool low), float> guardAt = new(); static bool guardOff, guardOn; static int guardLogs;
    static void PlaneGuard(EcsEventBus bus, Bot b, float now)
    {
        if (guardOff) return; bool may = testFlag.Contains(", plane guard"); var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return; if (!guardOn) { guardOn = true; Log($"FA_PLANE_GUARD on: every plane of the commander's bots, each second, {(may ? "acts" : "only writes")}"); }
        try
        {
            foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air).Concat(LockedPlanes(b)).ToList())   // also those under a direct order of the server
                foreach (var u in tf.Units.ToList())
                {
                    var p = PosOf(u); if (p == Vector3.zero || !entByUid.TryGetValue(u, out var e)) continue; var px = Pixel(map, p); float roof = px.Height, ground = (int)px.TerrainData == 3 ? Ground(map, p, roof) : roof, above = p.y - ground; bool known = guardSeen.TryGetValue(u, out var l); guardSeen[u] = (now, above, known ? l.first : now);
                    if (!known || now - l.first < 5f) continue; var look = PlaneRules.Look(above, l.above, now - l.at); bool low = look == PlaneRules.Ground.Low; if (look == PlaneRules.Ground.Fine || now - guardAt.GetValueOrDefault((u, low), -99f) < 4f) continue; guardAt[(u, low)] = now;
                    var load = BotPlaneGuns.Read(e); bool dives = load.rockets || AiFacts.StrongGun(unitIdOf.GetValueOrDefault(u)), home = tf.Home; string doing = home ? "on its way home" : sorties.TryGetValue(u, out var s) ? s.Strike ? $"strike, {(s.Aim == Vector3.zero ? "no aim" : $"{Flat(p, s.Aim):0} to its aim")}" : "SEAD or fighter" : "patrol or bombing run";
                    bool would = low && !dives, acts = would && may; S(b, acts ? "plane_guard" : would ? "plane_guard_would" : "plane_guard_seen"); if (Few(guardLogs++, 60)) Log($"FA_PLANE_GUARD bot {b.Uid} t={now - b.BattleAt:0}: {unitIdOf.GetValueOrDefault(u)} uid {u} height {p.y:0} ground {ground:0} roof {roof:0}, {(low ? "low" : "soon")}{(dives ? ", dives on purpose" : "")}, {(l.above - above) / Math.Max(0.1f, now - l.at):0} a second down, {doing}, would={(would ? 1 : 0)} acts={(acts ? 1 : 0)}");
                    if (!acts) continue; if (!home && !Locked(u)) GoHome(bus, b, tf, u, "about to hit the ground", now); guardHigh[u] = now + 6f;
                    CmdHeight(bus, new AltitudeChangeData { UnitsUIDs = Ints(new List<int> { u }), Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = false, PlanesToHigh = true });
                }
        }
        catch (Exception x) { guardOff = true; Err("FA_PLANE_GUARD, off from here on", x); }
    }
    // "fighters need to space, they are like literally stacked together" (Osama 24 Dec 2026, match g61): all three flew to the same two points. Each bot of the team has its own lane: the width of the zones, seen from the spawn, divided
    // by the bots. The answer is the middle of the lane, sideways from the spawn; half: how far from it a plane flies to each side, so two lanes stay at least a third of a lane apart
    static float Lane(Bot b, Vector3 dir, out float half)
    {
        var side = new Vector3(-dir.z, 0f, dir.x); var team = bots.Where(o => o.TeamUid == b.TeamUid).OrderBy(o => o.Uid).ToList(); int k = Math.Max(0, team.IndexOf(b)), n = Math.Max(1, team.Count);
        var at = new List<float>(); if (zones != null) foreach (var z in zones) if (z != null) at.Add(Vector3.Dot(z.transform.position - b.Spawn, side)); float lo = at.Count > 0 ? at.Min() : -1500f, hi = at.Count > 0 ? at.Max() : 1500f;
        if (hi - lo < 1000f * n) { float mid = (lo + hi) / 2f; lo = mid - 500f * n; hi = mid + 500f * n; } float width = (hi - lo) / n; half = Math.Min(700f, width / 3f); return lo + (k + 0.5f) * width;
    }
    static void Planes(EcsEventBus bus, Bot b, float now)
    {
        if (!AiRules.PlaneRuns.On(b.Group.Plus)) return; HomeFights(b, now); Burners(bus, b, now); Heights(bus, b, now);
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home).ToList())
            foreach (var u in tf.Units.ToList())
            {
                if (tf.Home || !entByUid.TryGetValue(u, out var e) || !e.IsAlive) continue; var p = PosOf(u); if (p == Vector3.zero) continue; if (!sorties.TryGetValue(u, out var s)) { sorties[u] = s = new(); }
                var load = BotPlaneGuns.Read(e); bool sead = b.SeadPlanes.Contains(u) && !(load.known && (load.bombs || load.rockets)), strike = !sead && BotPlaneGuns.Striker(e, unitIdOf.GetValueOrDefault(u)); float left = 0f; string idle = "";
                // Osama 24 Dec 2026, watching a Growler: "they're just circling because they have other munitions, once the PRIMARY munitions are used up, it should go home". SEAD plane: its anti-radar missiles, whatever else it has;
                // fighter: its long-range missiles, 6 s after the last one because some need the plane's radar until they hit; a strike plane goes after its first attack (below)
                // A strike plane whose last ground round is away is no strike plane any more: in match g60 one with air-to-air missiles left stayed as a fighter
                // the last guided bomb still falls: 3 s of laser for it first
                if (s.FiredAt >= 0f && Dropped(u)) climb.Remove(u);   // the last bomb is away: low at once, also while its laser still guides it
                if (!strike && s.Strike) { LetGo(b, u, p, now, s.FiredAt < 0f); if (s.FiredAt < 0f) { s.FiredAt = now; Away(b, u, s, p, load.reach, now); } Released(b, u, s, now); }   // the last round went in the same second as the first
                if (!strike && s.Strike && !s.Hurt && bombRuns.TryGetValue(u, out var last) && last.Points != null) { Lase(b, u, p, 0, now); if (last.Lit != 0 && last.Drops.Count > 0 && now - last.Drops[^1] < 3f) continue; }
                if (!strike && s.Strike) { S(b, "strike_home_empty"); GoHome(bus, b, tf, u, "its ground weapons are used up", now); continue; }
                if (!strike)
                {
                    bool main = sead ? !load.known || load.sead : BotPlaneGuns.AirMissilesLeft(e, 2000f); if (main) { s.Main = true; s.OutAt = -1f; } else if (s.Main && s.OutAt < 0f) s.OutAt = now;
                    if (s.OutAt >= 0f && now - s.OutAt >= (sead ? 1f : 6f) && !Aside("plane_empty_home", b, u, "sent it home, its long-range missiles are gone")) { S(b, sead ? "sead_home_empty" : "fighter_home_empty"); GoHome(bus, b, tf, u, sead ? "no anti-radar missile left" : "no long-range missile left", now); continue; }
                }
                // Osama 24 Dec 2026: "on plane strikes, it must always be escorted by SEAD, planes should be afterburner in, drop or fire munitions and leave". The strike waits behind the front until a SEAD plane of the team is up and
                // with it (40 s, else home). From then on it is committed (Osama 24 Dec 2026, 03:37, match g71: "for bombers they should just drop the bombs", "there needs to be a lot more leeway because the SEAD actually did clear the way for the bombers"):
                // it no longer turns back because the SEAD plane went home or the fuel gets red (PlaneFuel), only when it is hit, or aimed at with more than 2,500 to go. Until then the SEAD plane knew only planes with bombs: 22 times it went home 9 s after the start while the
                // plane with missiles flew in alone
                if (strike && s.FiredAt < 0f)
                {
                    s.Strike = true; bool atPost = false; int mate = 0; float ahead = 9999f; if (!s.Go || s.Aim == Vector3.zero) { var t = DropTargets(b, p, tf.Speed > 60f ? tf.Speed : 150f, now, load.missile && !load.bombs).OrderByDescending(x => x.worth).FirstOrDefault(); if (t.e != null) s.Aim = t.at; }
                    foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var f in o.Forces) if (f.Kind == Role.Air && !f.Home) foreach (var q in f.Units) if (q != u && o.SeadPlanes.Contains(q) && (!sorties.TryGetValue(q, out var qs) || !qs.Strike)) { var v = PosOf(q); if (v != Vector3.zero && Flat(v, s.Aim) < ahead) { mate = q; ahead = Flat(v, s.Aim); atPost = qs != null && qs.AtPost; } }
                    if (!s.Go && Aside("sead_escort", b, u, "held it back until a SEAD plane is with it")) { s.Go = true; s.OrderedAt = -99f; }
                    if (!s.Go)
                    {
                        if (s.WaitAt < 0f) s.WaitAt = now; if (s.Aim != Vector3.zero && mate != 0 && (ahead < Flat(p, s.Aim) + 600f || ahead < 2200f || atPost)) { s.Go = true; s.OrderedAt = -99f; S(b, "strike_with_sead"); if (Few(planeLogs++, 160)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: strike plane {u} goes in behind SEAD plane {mate}, {Flat(p, s.Aim):0} to go"); }
                        else if (now - s.WaitAt > Tune.SeadWait) { GoHome(bus, b, tf, u, mate == 0 ? "no SEAD plane came to escort it" : "no target worth a run", now); continue; }
                        else { if (now - s.OrderedAt > 8f) { s.OrderedAt = now; s.Left = !s.Left; var ax = b.EnemySpawn - b.Spawn; ax.y = 0f; ax = ax.normalized; float lane = Lane(b, ax, out float half); var post = b.Spawn + ax * 300f + new Vector3(-ax.z, 0f, ax.x) * (lane + (s.Left ? -half : half)); post.y = p.y; Fly(bus, tf, u, post, 0, 0); S(b, "strike_waits_for_sead"); } continue; }
                    }
                }
                if (strike)
                {
                    if (load.known) { if (s.First < 0) s.First = s.Rounds = load.rounds; if (load.rounds < s.Rounds) { s.Rounds = load.rounds; LetGo(b, u, p, now, s.FiredAt < 0f); if (s.FiredAt < 0f) Away(b, u, s, p, s.Reach, now); s.FiredAt = now; } s.Reach = Math.Max(s.Reach, load.reach); }
                    if (load.guidedBombs || bombRuns.ContainsKey(u)) Lase(b, u, p, load.bombCount, now);
                    if (s.FiredAt >= 0f) Released(b, u, s, now);
                    // every bomb it came to drop is away: home now, not 8 s after the last one; an unhurt plane gives the last one 3 s of laser first (Osama 27 Dec 2026: "priority is munitions drop then after he tries to survive"); 61 of 72 planes that had dropped were shot down, half of them within 7 s
                    if (s.FiredAt >= 0f && Dropped(u) && (s.Hurt || now - bombRuns[u].Drops[^1] >= 3f)) { GoHome(bus, b, tf, u, "its bombs are away", now); continue; }
                    if (s.FiredAt >= 0f && now - s.FiredAt > (Tune.HomeAfterRound.For(b.Uid) is > 0f and var after ? after : load.missile && !load.bombs ? 4f : load.guidedBombs ? s.Hurt ? 4f : 8f : 1.2f)) { GoHome(bus, b, tf, u, "its run is done", now); continue; }
                    float orderAt = Tune.BombOrderAt.For(b.Uid); if (load.bombs && orderAt > 0f && !bombRuns.ContainsKey(u) && s.FiredAt < 0f && StrikePlace(b, u, p, load, tf.Speed > 60f ? tf.Speed : 150f, now) is { } place && PlaneRules.Approach(Flat(p, place), orderAt, false, false))
                    {   // low to where it has to climb; the bombing order itself takes it high
                        s.Aim = place; if (s.Start < 0f) s.Start = now; if (now - s.OrderedAt > 4f) { s.OrderedAt = now; place.y = p.y; Fly(bus, tf, u, place, 0, 0); S(b, "strike_low_approach"); }
                    }
                    else if (load.bombs) { if (!bombRuns.ContainsKey(u) || s.FiredAt < 0f) Bomb(bus, b, tf, u, p, now); if (bombRuns.TryGetValue(u, out var run)) { s.Aim = run.Aim; if (s.Start < 0f) s.Start = now; } else idle = "no target worth a run"; }
                    else
                    {   // rockets, missiles, a tank gun: at the best target within its reach, one attack
                        var t = DropTargets(b, p, tf.Speed > 60f ? tf.Speed : 150f, now, load.missile).Where(x => x.worth >= LeastDrop).OrderByDescending(x => x.worth - Flat(x.at, p) / 50f).FirstOrDefault();
                        var next = PlaneRules.Next(s.Start >= 0f && s.Aim != Vector3.zero ? Flat(p, s.Aim) : -1f, t.e == null ? -1f : Flat(t.at, p), now - s.OrderedAt, load.reach, s.FiredAt >= 0f);
                        if (next == PlaneRules.Strike.Home) { S(b, "strike_too_close"); GoHome(bus, b, tf, u, $"too close to fire, {Flat(p, s.Aim):0} to its target, its weapon reaches {load.reach:0}", now); continue; }
                        if (t.e == null) { if (s.Start < 0f || now - s.OrderedAt > 15f) idle = "no target"; }
                        else if (next == PlaneRules.Strike.Order) { s.OrderedAt = now; s.Aim = t.at; if (s.Start < 0f) s.Start = now; Fly(bus, tf, u, t.at, (int)Math.Clamp(load.reach + 500f, 800f, 4000f), 0); S(b, "plane_attack");   // the radius it may engage in. With 800 none of 6 planes in g68, g71 and g73 fired a missile: it was over its target before it was allowed to
                            if (Few(planeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: plane {u} attacks {t.worth} points, {Flat(t.at, p):0} away{AimedAt(b, t.e.At, 130f, now)}"); }
                    }
                    left = Flat(p, s.Aim); if (s.Start >= 0f && s.Aim != Vector3.zero && !(s.FiredAt >= 0f && Dropped(u)) && (load.bombs ? PlaneRules.BombHigh(left, Tune.ClimbBombs.For(b.Uid), orderAt, bombRuns.ContainsKey(u)) : left < Math.Max(load.reach, 800f) + Tune.ClimbMissilesMargin.For(b.Uid))) climb.Add(u); else climb.Remove(u);   // the climb takes about 1,000
                    if (s.Start >= 0f && now - s.Start > (tf.Speed is > 1f and < 200f ? 120f : 75f)) { GoHome(bus, b, tf, u, "too long on one attack", now); continue; }   // an A-10 needs 72 s for 9,000
                }
                else if (sead)
                {
                    Sortie run = null; foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var f in o.Forces) if (f.Kind == Role.Air && !f.Home) foreach (var q in f.Units) if (q != u && sorties.TryGetValue(q, out var r2) && r2.Strike && r2.Aim != Vector3.zero && (run == null || o == b)) run = r2;
                    var sam = run != null ? null : Known2(b).Where(x => x.Role is AiUnit.LRSAM or AiUnit.SRSAM && now - x.T < 60f).OrderBy(x => x.Role == AiUnit.LRSAM ? 0 : 1).ThenBy(x => Flat(x.At, p)).FirstOrDefault();
                    if (run == null && samHeld.TryGetValue(b.Side, out var held) && now - held.at < 60f && (sam == null || Flat(sam.At, held.sam) > 300f)) sam = new Seen { At = held.sam, T = now, Role = AiUnit.LRSAM };   // first the one that holds the strikes back, all planes of a flight the same
                    // Osama 24 Dec 2026: "the escorting SEAD plane should never pass the median central frontline": at most 300 short of our front line and of the middle between the spawns, beside the strike's way. Its missiles reach 3,000 and more
                    var ax = b.EnemySpawn - b.Spawn; ax.y = 0f; float len = Math.Max(1f, ax.magnitude); ax /= len; float limit = Math.Max(300f, Math.Min(b.FrontShare > 0f ? b.FrontShare : 0.25f, 0.5f) * len - 300f), at = Vector3.Dot(p - b.Spawn, ax);
                    // sead_fire_far (Virgil, NOTE162): the median shot fell at 3,000, inside the reach of every long-range SAM (3,000 to 4,275 against a high plane); its missiles reach 3,850 to 4,400. It stays that far from every one we know, and turns back when it is nearer
                    float fireFar = Aside("sam_keep", b, u, null) ? 0f : Tune.SeadFireFar.For(b.Uid), stand = PlaneRules.SeadStand(run != null, fireFar, load.reach); var sams = fireFar > 0f ? LrSams(b, now) : null; bool deep = sams != null && sams.Any(q => Flat(new Vector3(q.x, 0f, q.z), p) < stand - 300f);
                    if (run == null && sam == null) idle = "no strike to escort and no SAM known";
                    else if (now - s.OrderedAt > 6f || (at > limit + 200f || deep) && now - s.OrderedAt > 2f)
                    {
                        s.OrderedAt = now; var goal = run?.Aim ?? sam.At; var way = b.Spawn - goal; way.y = 0f; var to = goal + way.normalized * (fireFar > 0f && run != null ? 1800f : stand); float over = Vector3.Dot(to - b.Spawn, ax) - (at > limit ? limit - 900f : limit); if (over > 0f) to -= ax * over; if (tf.Units.Count > 1) to += new Vector3(-ax.z, 0f, ax.x) * (200f * (tf.Units.IndexOf(u) - 0.5f * (tf.Units.Count - 1))); if (sams != null) { var (tx, tz) = PlaneRules.BackFrom(to.x, to.z, b.Spawn.x, b.Spawn.z, sams, stand); to = new Vector3(tx, p.y, tz); if (deep) S(b, "sead_too_near"); } to.y = p.y;   // a flight: beside each other, 200 apart
                        Fly(bus, tf, u, to, 0, 0); S(b, at > limit + 200f ? "sead_turned_back" : "sead_order"); if (s.Start < 0f) { s.Start = now; if (Few(planeLogs++, 160)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: SEAD plane {u} {(run != null ? "escorts a strike" : "goes for a SAM")}, {Flat(goal, p):0} away, stays {limit:0} from our spawn at most"); }
                    }
                    s.AtPost = at > limit - 700f; bool postLow = Tune.SeadPostLow.For(b.Uid) >= 0.5f; var nearest = sam ?? (postLow ? Known2(b).Where(x => x.Role is AiUnit.LRSAM or AiUnit.SRSAM && now - x.T < 60f).OrderBy(x => Flat(x.At, p)).FirstOrDefault() : null);   // behind a strike it has no SAM of its own
                    if (PlaneRules.SeadHigh(s.AtPost, postLow, nearest == null ? -1f : Flat(p, nearest.At), load.reach, Tune.ClimbSeadMargin.For(b.Uid))) climb.Add(u); else climb.Remove(u); S(b, "sead_seconds"); if (at > limit + 300f) S(b, "sead_past_front_seconds");
                    if (s.Start >= 0f && now - s.Start > Tune.SeadTime.For(b.Uid) && !Aside("plane_idle_home", b, u, "sent it home after its time")) { GoHome(bus, b, tf, u, $"{Tune.SeadTime.For(b.Uid):0} s of SEAD", now); continue; }
                }
                else
                {
                    // A fighter holds 1,500 (3 km) behind the front line, flying from side to side, and fires from there: it sees 7,250, its missiles reach 3,000-5,500. The engage radius is on only while an enemy plane is within
                    // 4,000 (in the opening a helicopter too); a chase that takes it within 700 of the front line is broken off. So it never comes near the enemy's spawn or his SAMs. Home after 75 s without an enemy plane
                    var axis = b.EnemySpawn - b.Spawn; axis.y = 0f; float len = Math.Max(1f, axis.magnitude); var dir = axis / len; var side = new Vector3(-dir.z, 0f, dir.x); float front = (b.FrontShare > 0f ? b.FrontShare : 0.25f) * len, at = Vector3.Dot(p - b.Spawn, dir);
                    // the fighter of the opening is bolder, by the numbers of the server, until an enemy long-range SAM is known. Today's: 1,500 behind the front, a chase ends 700 short of it
                    if (s.Start < 0f) s.Opens = now - b.BattleAt < 60f; bool open = s.Opens && AiRules.BoldOpening.On(b.Group.Plus) && now - b.BattleAt < PlaneRules.OpenFor && LrSams(b, now).Count == 0; bool dive = AiRules.FighterFights.On(b.Group.Plus) && PlaneRules.Dives(Tune.FighterDive.For(b.Uid), open); float chase = open || dive ? Tune.OpenFighterChase.For(b.Uid) : -700f;
                    float hold = Mathf.Clamp(front - (open ? Tune.OpenFighterHold.For(b.Uid) : 1500f), 300f, 0.35f * len), line = PlaneRules.Line(hold, front, len, chase, Tune.OpenHeliSpawnKeep.For(b.Uid));
                    if (Aside("fighter_line", b, u, null)) { line = 99999f; dive = true; }   // no line: at every enemy plane the team sees
                    bool held = KeepsLine(b, u, s, now, ref line, ref dive);   // a fight that has begun ends on the line it began with
                    // fighter_fight_keep: it began when an enemy plane came near (MetAt, set by the dive and the answer) or when one aims at it now; over as in KeepsLine. 0: as before, only counted
                    bool fights = (open || dive) && (s.MetAt >= 0f && now - s.MetAt <= Tune.FightOver.For(b.Uid) || shotBy.TryGetValue(u, out var aims) && now - aims.T < 3f); float fightKeep = Tune.FighterFightKeep.For(b.Uid), deep = line;
                    line = PlaneRules.FightLine(line, fights, front, len, Tune.OpenFighterChase.For(b.Uid), fightKeep); if (at > deep && fights) S(b, at <= line ? "fighter_fight_past_line_s" : fightKeep <= 0f && at <= PlaneRules.FightLine(deep, true, front, len, Tune.OpenFighterChase.For(b.Uid), 2500f) ? "fighter_fight_keep_would_s" : "fighter_fight_line_s");
                    if (s.Start < 0f) { s.Start = s.SeenAt = now; if (Few(planeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} holds {hold:0} from our spawn, {front - hold:0} behind the front line"); }
                    var prey = jets.TryGetValue(b.Side, out var sky) ? sky.Values.Where(x => now - x.T < 4f).OrderBy(x => Flat(x.At, p)).FirstOrDefault() : null; if (prey != null) s.SeenAt = now;
                    // "the ASF after engaging another aircraft did NOT return home, he decided to circle over the middle" (Osama 24 Dec 2026, match g72: it went for a helicopter next and stayed 25 s more, until its fuel was low). 8 s without an
                    // enemy plane within 5,000 after a fight, time for its missiles to arrive: home
                    float fires = Math.Max(4000f, airReach.GetValueOrDefault(u)); if (prey != null && Flat(prey.At, p) < (s.MetAt >= 0f ? fires + 1000f : 0f)) s.MetAt = now; if (s.MetAt >= 0f && now - s.MetAt > Tune.FightOver.For(b.Uid) && !Aside("fight_over_home", b, u, "sent it home, its fight is over")) { S(b, "fighter_home_fought"); GoHome(bus, b, tf, u, "its fight with an enemy plane is over", now); continue; }
                    float lane = Lane(b, dir, out float half); var post = b.Spawn + dir * hold + side * (lane + (s.Left ? -half : half)); post.y = p.y; float far = prey == null ? 9999f : Flat(prey.At, p);
                    // fighter_sam_keep (Virgil, NOTE162): 59 % of the later fighters were lost, 81 of 86 on record to long-range SAMs; 1,500 behind the front line is inside the reach of nearly every one
                    float samKeep = Aside("sam_keep", b, u, null) ? 0f : Tune.FighterSamKeep.For(b.Uid); var near = samKeep > 0f ? LrSams(b, now) : null; bool inReach = near != null && near.Any(q => Flat(new Vector3(q.x, 0f, q.z), p) < samKeep - 400f); Vector3 Off(Vector3 v) { if (near == null) return v; var (vx, vz) = PlaneRules.BackFrom(v.x, v.z, b.Spawn.x, b.Spawn.z, near, samKeep); return new Vector3(vx, v.y, vz); } post = Off(post); if (inReach) S(b, "fighter_sam_seconds");
                    if (far < Tune.ClimbFighter.For(b.Uid)) climb.Add(u); else climb.Remove(u);
                    HeliShots(b, u, e, now); if (Fights(bus, b, tf, u, e, s, p, dir, line, open, dive, held, at > line || inReach, Off, now)) { }
                    else if (!inReach && at <= line && HuntsHeli(bus, b, tf, u, e, s, p, post, prey != null, now)) { }
                    else if (at > line || inReach) { if (s.Fights || now - s.OrderedAt > 4f) { s.Fights = false; s.OrderedAt = now; s.BackAt = now; Fly(bus, tf, u, post, 0, 0); S(b, "fighter_turned_back"); if (Few(planeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} {front - at:0} from the front line: back behind it"); } }
                    else if (far < fires && now - s.BackAt > 5f)
                    {
                        if (!s.Fights || now - s.OrderedAt > 6f) { if (!s.Fights && Few(planeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} engages an enemy plane {far:0} away"); s.Fights = true; s.MetAt = now; s.OrderedAt = now; Fly(bus, tf, u, post, 0, (int)fires); if (fires > 4000f && far >= 4000f) S(b, "fighter_order_far"); S(b, "fighter_order"); }
                    }
                    else if (s.Fights || now - s.OrderedAt > 12f || Flat(p, post) < 300f) { if (Flat(p, post) < 300f) { s.Left = !s.Left; post = b.Spawn + dir * hold + side * (lane + (s.Left ? -half : half)); post.y = p.y; post = Off(post); } s.Fights = false; s.OrderedAt = now; Fly(bus, tf, u, post, 0, 0); S(b, "fighter_holds"); }
                    S(b, "fighter_seconds"); if (at > front) S(b, "fighter_past_front_seconds"); if (now - s.SeenAt > Tune.FighterIdle.For(b.Uid)) idle = $"no enemy plane for {Tune.FighterIdle.For(b.Uid):0} s";
                }
                if (planeAimed.TryGetValue(u, out var aim) && now - aim.at < 1.5f && (left > Commits && !Lased(u) || !strike) && !(aim.role == AiUnit.LRSAM && bots.Any(o => o.TeamUid == b.TeamUid && o.Forces.Any(f => f.Kind == Role.Air && !f.Home && f.Units.Any(o.SeadPlanes.Contains)))) && !(sead && load.sead) && !(!strike && !sead && aim.role >= AiUnit.AssaultPlane) && !Aside("plane_aimed_home", b, u, $"sent it home, {aim.by} aims at it")) { GoHome(bus, b, tf, u, $"{aim.by} aims at it", now); continue; }
                // new planes get 6 s (a SEAD plane is up before or after its bomber), others 3 s: one picture of the enemy is 2 s old
                if (idle == "") s.IdleSince = -1f; else if (s.IdleSince < 0f) s.IdleSince = now; else if (now - s.IdleSince > (s.Start < 0f ? Math.Max(6f, Tune.PlaneIdle.For(b.Uid)) : Tune.PlaneIdle.For(b.Uid)) && !Aside("plane_idle_home", b, u, $"sent it home: {idle}")) GoHome(bus, b, tf, u, idle, now);
            }
    }
}
