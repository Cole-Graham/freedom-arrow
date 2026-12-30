// FA Commander, the LLM's team only: laser-guided bombs are dropped with the game's precision strike, one bomb for each target (Osama 24 Dec 2026, 03:40: "the AI needs to use precision strike for the lgb's",
// "right now its just bombing run with the LGB's, LGB's should be split so 1 is fired at each target, for example 4 lgb's are split among 4 targets"). Until then AirstrikeCommand dropped all of them on one point.
//  - Targets: as many as the plane has guided bombs, the most value within 700 of one another, under the rules of DropTargets (no short-range AA within 800, none of ours within 230) and Aims. Fewer targets than bombs: the bombs left over stay on the plane (SplitBombs; the old way, where the best got a second one, only in a test match with ", stacked bombs").
//  - The order holds a list of points (NodePrecisionStrikeData). Whether the game took it is read from the plane's current command one second later: first the places, then the units themselves, then the old bombing run.
//  - While the plane is more than 2,600 away the places are corrected every 6 s for targets that drive; a target out of sight keeps its last place.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly HashSet<int> noPrecision = new(); static int preciseLogs;
    // one guided bomb for each target; a tank may get a second one under 1,000 lb, after every target has its first (PlaneRules.Shares, Most, Corrected). On in every match: it is Osama's order, twice (24 Dec 2026 "LGB's should be split so 1 is fired at each target", 26 Dec "THE AI SHOULD BE
    // SPLITTING JDAMS NOT STACKING IT ALL ONTO 1 TARGET"), not a trial of ours (Virgil, 26 Dec 23:5x). A test match can still play the old way for a comparison: ", stacked bombs" in its flag file
    static bool SplitBombs => !testFlag.Contains(", stacked bombs");
    // true: this plane drops by precision strike, nothing else to order
    static bool Precise(EcsEventBus bus, Bot b, TaskForce tf, int u, Vector3 p, float speed, int bombs, bool small, float now)
    {
        if (noPrecision.Contains(u)) return false; bombRuns.TryGetValue(u, out var run); if (run != null && run.Points == null) return false; int n = Math.Clamp(bombs, 1, 12);
        if (run != null)
        {
            if (!run.Taken)
            {
                if (now - run.At < 1f) return true;
                if (Striking(u)) { run.Taken = true; S(b, "precision_strike"); if (Few(preciseLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} taken by the game ({(run.Form == 0 ? "places" : "units")})"); return true; }
                if (run.Form == 0) { run.Form = 1; if (Strike(bus, b, tf, u, run)) { run.At = now; return true; } }
                noPrecision.Add(u); bombRuns.Remove(u); S(b, "precision_not_taken"); if (Few(preciseLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} not taken by the game, a bombing run instead"); return false;
            }
            if (Flat(p, run.Aim) < 2600f || now - run.At < 6f) return true;
            var next = Spread(b, p, speed, n, small, now, run.Aim); if (SplitBombs && next.Count > 0) { var ours = Ours(b); var roles = new Dictionary<int, int>(); foreach (var e in Known2(b)) roles[e.Uid] = e.Role; next = PlaneRules.Corrected(run.Points, next, n, x => roles.ContainsKey(x.uid) && !ours.Any(o => Flat(o, x.at) < 230f), Flat); next = PlaneRules.Shares(next.Count, n, true, next.Select(x => PlaneRules.Most(roles.GetValueOrDefault(x.uid) == AiUnit.Tank, small)).ToArray()).Select(k => next[k]).ToList(); }
            if (next.Count == 0 || next.Count == run.Points.Count && next.All(x => run.Points.Any(y => y.uid == x.uid && Flat(x.at, y.at) < 60f))) return true;
            run.Points = next; run.Aim = Middle(next); run.At = now; run.Taken = false; Strike(bus, b, tf, u, run); S(b, "precision_corrected"); if (Few(preciseLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} corrected, {n} guided bomb(s) on {next.Select(x => x.uid).Distinct().Count()} target(s)"); return true;
        }
        var points = Spread(b, p, speed, n, small, now, null); bool known = false; if (points.Count == 0) { points = Spread(b, p, speed, n, small, now, null, true); known = true; }   // out and nothing in sight: where good targets were last known (PlaneRules.LastKnown)
        if (points.Count == 0) return true;   // no good target known at all: no run, and Planes() sends it home. Never the plain run from here: it would put every bomb on one point (split and cap live in Aims)
        run = new BombRun { Points = points, Aim = Middle(points), At = now, Guided = true }; if (!Strike(bus, b, tf, u, run)) { run.Form = 1; if (!Strike(bus, b, tf, u, run)) { noPrecision.Add(u); S(b, "precision_not_taken"); return false; } }
        bombRuns[u] = run; S(b, "bomb_run"); if (known) S(b, "bomb_run_last_known"); if (Few(preciseLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} with {bombs} guided bomb(s) on {points.Select(x => x.uid).Distinct().Count()} target(s), {Flat(p, run.Aim):0} away{(known ? ", their last known places" : "")}{AimedAt(b, Known2(b).FirstOrDefault(e => e.Uid == points[0].uid)?.At ?? points[0].at, 130f, now)}"); return true;
    }
    // "calling in a bomber for one infantry squad is just not allowed, lgb planes are meant to take out blobs or high value targets, I just watched him use it for a 30 point spg squad" (Osama 24 Dec 2026, match g74: an X-47B bought for two
    // targets worth 155 together, one a BMP-3F for 50). "nothing under 150 gets a bomb" (04:28): a bomb is only for a point where 150 points or more stand within its blast (75): a tank, a SAM, a gun, or a cluster. The plane comes for 250 points in all, or for one unit worth 150
    const float BombWorth = 150f, RunWorth = 250f, HighValue = 150f;
    static (List<(int uid, Vector3 at)> points, float worth) Aims(List<(Seen e, Vector3 at, int worth)> all, int n, bool under, bool small = false)
    {
        var none = (new List<(int uid, Vector3 at)>(), 0f); var spots = all.Select(x => (x.e, x.at, v: (float)all.Where(y => Flat(y.at, x.at) < 75f).Sum(y => y.e.Cost))).Where(x => x.v >= BombWorth).OrderByDescending(x => x.v * (x.e.Vel.magnitude < 3f ? 1.4f : 1f)).ToList();
        var best = none; foreach (var x in spots)
        {
            var set = new List<(Seen e, Vector3 at, float v)>(); foreach (var y in spots) if (set.Count < n && Flat(y.at, x.at) < 700f && !set.Any(z => Flat(z.at, y.at) < 75f)) set.Add(y);
            float worth = set.Sum(y => y.v); if (worth > best.Item2 && (under || worth >= RunWorth || set.Any(y => y.e.Cost >= HighValue))) best = (PlaneRules.Shares(set.Count, n, SplitBombs, set.Select(y => PlaneRules.Most(y.e.Role == AiUnit.Tank, small)).ToArray()).Select(k => set[k]).Select(y => (y.e.Uid, y.at)).ToList(), worth);
        }
        return best;
    }
    // what four guided bombs would hit now, for buying the plane; 0 when it is not worth one
    static int GuidedWorth(Bot b, float now) => (int)Aims(DropTargets(b, b.PlaneSpawns.Count > 0 ? b.PlaneSpawns[0].pos : b.Spawn, 150f, now, false, true), 4, false).worth;
    // "it should laser to guide the lgb if the plane has a laser" (Osama 24 Dec 2026). A guided bomb falls within 25 of its point; it homes on a laser spot of its side up to 300 ahead of it (Ammunitions: SeekerAngle 90, MaxSeekerDistance 300).
    // A plane has one laser, so it lights the target of the bomb that lands next: the oldest one still falling (5 s each), before the first drop the first target. Every second
    static bool laserOff;
    static void Lase(Bot b, int u, Vector3 p, int rounds, float now)
    {
        if (laserOff || !bombRuns.TryGetValue(u, out var run) || run.Points == null || !run.Taken || !entByUid.TryGetValue(u, out var e) || !e.IsAlive) return;
        try
        {
            if (!e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.LaserAbilityComponent>()) return;
            if (run.Rounds < 0) run.Rounds = rounds; for (; rounds < run.Rounds && run.Drops.Count < run.Points.Count; run.Rounds--) run.Drops.Add(now);
            // the game takes the points in the order of their distance from the plane: the same order here, fixed at the first drop
            if (run.Drops.Count == 0) run.Points = run.Points.OrderBy(x => Flat(x.at, p)).ToList();
            int k = run.Drops.FindIndex(t => now - t < 5f); if (k < 0) k = run.Drops.Count; if (k >= run.Points.Count || Flat(p, run.Points[k].at) > 2000f) return; int uid = run.Points[k].uid; if (run.Lit == uid || !entByUid.TryGetValue(uid, out var target) || !target.IsAlive) return;
            Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Systems.LaserDesignatorSystem.StartDesignating(ref e, ref target, false); run.Lit = uid; S(b, "bomb_lased"); if (Few(preciseLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: plane {u} lases unit {uid} for bomb {k + 1}, {Flat(p, run.Points[k].at):0} away");
        }
        catch (Exception x) { laserOff = true; Log("laser for guided bombs off: " + (x.InnerException ?? x).Message); }
    }
    // where our own ground units stand, the whole team
    static List<Vector3> Ours(Bot b)
    {
        var l = new List<Vector3>(); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (u, r) in o.Units) if (r != AiRole.Air && !Aboard(u)) { var v = PosOf(u); if (v != Vector3.zero) l.Add(v); }
        return l;
    }
    static Vector3 Middle(List<(int uid, Vector3 at)> l) { var m = Vector3.zero; foreach (var x in l) m += x.at; return m / l.Count; }
    // one target for each bomb; near: only round the place the plane already flies to (when nothing there is worth 150 any more it keeps its last places)
    static List<(int uid, Vector3 at)> Spread(Bot b, Vector3 p, float speed, int n, bool small, float now, Vector3? near, bool last = false)
    {
        var all = DropTargets(b, p, speed, now, false, false, last); if (near is { } c) all = all.Where(x => Flat(x.at, c) < 900f).ToList(); return Aims(all, n, near != null || last, small).points;
    }
    static bool Strike(EcsEventBus bus, Bot b, TaskForce tf, int u, BombRun run)
    {
        try
        {
            var l = new Il2CppSystem.Collections.Generic.List<NodePrecisionStrikeData>();
            foreach (var (uid, at) in run.Points) l.Add(new NodePrecisionStrikeData { TargetPosition = at, TargetUnitsUIDs = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(run.Form == 1 ? new[] { uid } : new int[0]), TargetTagUID = 0, TargetGroup = "", ErrorRadius = 0 });
            CmdPrecise(bus, new NodePrecisionStrikeCommandData { UnitList = Ints(new List<int> { u }), UnitUID = 0, GroupName = "", Blocking = false, CommandData = l, GroupPositionType = GroupPositionType.Nearest,
                RandomSpreadPositions = new Il2CppSystem.Collections.Generic.HashSet<Vector3>(), Queue = false, IsSaveRestore = false });
            tf.BombAt = tf.OrderedAt = Time.unscaledTime; return true;
        }
        catch (Exception e) { S(b, "precision_order_failed"); if (Few(preciseLogs++, 80)) Log($"bot {b.Uid}: precision strike order ({(run.Form == 0 ? "places" : "units")}) failed: {(e.InnerException ?? e).Message.Split('\n')[0]}"); return false; }
    }
    // is a precision strike what this plane does now, or next
    static bool Striking(int u)
    {
        if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) return false; if (e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.PrecisionStrikeComponent>()) return true;
        if (!e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false; var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); return cc?._currentCommand != null && cc._currentCommand.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.PrecisionStrikeCommand>() != null;
    }
}
