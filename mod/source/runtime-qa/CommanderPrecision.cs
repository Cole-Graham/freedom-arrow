// FA Commander, the LLM's team only: laser-guided bombs are dropped with the game's precision strike, one bomb for each target (Osama 24 Dec 2026, 03:40: "the AI needs to use precision strike for the lgb's",
// "right now its just bombing run with the LGB's, LGB's should be split so 1 is fired at each target, for example 4 lgb's are split among 4 targets"). Until then AirstrikeCommand dropped all of them on one point.
//  - Targets: as many as the plane has guided bombs, the most value within 700 of one another, under the rules of DropTargets (no short-range AA within 800, none of ours within 230). Fewer targets than bombs: the best get a second one.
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
    // true: this plane drops by precision strike, nothing else to order
    static bool Precise(EcsEventBus bus, Bot b, TaskForce tf, int u, Vector3 p, float speed, int bombs, float now)
    {
        if (noPrecision.Contains(u)) return false; bombRuns.TryGetValue(u, out var run); if (run != null && run.Points == null) return false; int n = Math.Clamp(bombs, 1, 12);
        if (run != null)
        {
            if (!run.Taken)
            {
                if (now - run.At < 1f) return true;
                if (Striking(u)) { run.Taken = true; S(b, "precision_strike"); if (preciseLogs++ < 80) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} taken by the game ({(run.Form == 0 ? "places" : "units")})"); return true; }
                if (run.Form == 0) { run.Form = 1; if (Strike(bus, b, tf, u, run)) { run.At = now; return true; } }
                noPrecision.Add(u); bombRuns.Remove(u); S(b, "precision_not_taken"); if (preciseLogs++ < 80) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} not taken by the game, a bombing run instead"); return false;
            }
            if (Flat(p, run.Aim) < 2600f || now - run.At < 6f) return true;
            var next = Spread(b, p, speed, n, now, run.Aim); if (next.Count == 0 || next.Count == run.Points.Count && next.All(x => run.Points.Any(y => y.uid == x.uid && Flat(x.at, y.at) < 60f))) return true;
            run.Points = next; run.Aim = Middle(next); run.At = now; run.Taken = false; Strike(bus, b, tf, u, run); S(b, "precision_corrected"); return true;
        }
        var points = Spread(b, p, speed, n, now, null); if (points.Count == 0) return true;   // nothing worth it: Planes() sends it home after a while, as with a bombing run
        run = new BombRun { Points = points, Aim = Middle(points), At = now, Guided = true }; if (!Strike(bus, b, tf, u, run)) { run.Form = 1; if (!Strike(bus, b, tf, u, run)) { noPrecision.Add(u); S(b, "precision_not_taken"); return false; } }
        bombRuns[u] = run; S(b, "bomb_run"); if (preciseLogs++ < 80) Log($"bot {b.Uid} t={now - b.BattleAt:0}: precision strike of {u} with {bombs} guided bomb(s) on {points.Select(x => x.uid).Distinct().Count()} target(s), {Flat(p, run.Aim):0} away"); return true;
    }
    // what four guided bombs would hit now, for buying the plane
    static int GuidedWorth(Bot b, float now)
    {
        var all = DropTargets(b, b.PlaneSpawns.Count > 0 ? b.PlaneSpawns[0].pos : b.Spawn, 150f, now, false, true); return all.Select(x => all.Where(y => Flat(y.at, x.at) < 700f).OrderByDescending(y => y.e.Cost).Take(4).Sum(y => y.e.Cost)).DefaultIfEmpty(0).Max();
    }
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
            Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Systems.LaserDesignatorSystem.StartDesignating(ref e, ref target, false); run.Lit = uid; S(b, "bomb_lased"); if (preciseLogs++ < 80) Log($"bot {b.Uid} t={now - b.BattleAt:0}: plane {u} lases unit {uid} for bomb {k + 1}, {Flat(p, run.Points[k].at):0} away");
        }
        catch (Exception x) { laserOff = true; Log("laser for guided bombs off: " + (x.InnerException ?? x).Message); }
    }
    static Vector3 Middle(List<(int uid, Vector3 at)> l) { var m = Vector3.zero; foreach (var x in l) m += x.at; return m / l.Count; }
    // one target for each bomb; near: only round the place the plane already flies to
    static List<(int uid, Vector3 at)> Spread(Bot b, Vector3 p, float speed, int n, float now, Vector3? near)
    {
        var all = DropTargets(b, p, speed, now); if (near is { } c) all = all.Where(x => Flat(x.at, c) < 900f).ToList(); var best = new List<(Seen e, Vector3 at, int worth)>(); float most = near == null ? 120f : 1f;
        foreach (var x in all)
        {
            var set = all.Where(y => Flat(y.at, x.at) < 700f).OrderByDescending(y => y.e.Cost * (y.e.Vel.magnitude < 3f ? 1.4f : 1f)).Take(n).ToList(); float worth = set.Sum(y => y.e.Cost); if (worth >= most && (best.Count == 0 || worth > most)) { most = worth; best = set; }
        }
        return best.Count == 0 ? new() : Enumerable.Range(0, n).Select(i => best[i % best.Count]).Select(x => (x.e.Uid, x.at)).ToList();
    }
    static bool Strike(EcsEventBus bus, Bot b, TaskForce tf, int u, BombRun run)
    {
        try
        {
            var l = new Il2CppSystem.Collections.Generic.List<NodePrecisionStrikeData>();
            foreach (var (uid, at) in run.Points) l.Add(new NodePrecisionStrikeData { TargetPosition = at, TargetUnitsUIDs = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(run.Form == 1 ? new[] { uid } : new int[0]), TargetTagUID = 0, TargetGroup = "", ErrorRadius = 0 });
            bus.Commands.PrecisionStrikeCommand.Invoke(new NodePrecisionStrikeCommandData { UnitList = Ints(new List<int> { u }), UnitUID = 0, GroupName = "", Blocking = false, CommandData = l, GroupPositionType = GroupPositionType.Nearest,
                RandomSpreadPositions = new Il2CppSystem.Collections.Generic.HashSet<Vector3>(), Queue = false, IsSaveRestore = false });
            tf.BombAt = tf.OrderedAt = Time.unscaledTime; return true;
        }
        catch (Exception e) { S(b, "precision_order_failed"); if (preciseLogs++ < 80) Log($"bot {b.Uid}: precision strike order ({(run.Form == 0 ? "places" : "units")}) failed: {(e.InnerException ?? e).Message.Split('\n')[0]}"); return false; }
    }
    // is a precision strike what this plane does now, or next
    static bool Striking(int u)
    {
        if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) return false; if (e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.PrecisionStrikeComponent>()) return true;
        if (!e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false; var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); return cc?._currentCommand != null && cc._currentCommand.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.PrecisionStrikeCommand>() != null;
    }
}
