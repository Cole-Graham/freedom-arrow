// FA Commander, the LLM's team only (BattleGroup.Plus, test branch): bombing runs that hit (Osama 22 Dec 2026: "bombing runs seem to be really late and hit behind
// where enemies are"). Match g12: an X-47B was up at 8:34, its attack order failed twice ("Sequence contains no elements": the unit was no valid target any more) and
// each failure cost 60 s, so it circled over our spawn until 10:40; then it flew 46 s to a point fixed at the order.
//  - Target: enemies seen a short while ago (DropTargets), the most value within 130 of where they will be when the plane arrives; standing ones and those at the zones we fight for
//    count more; none of ours within 230.
//  - A failed order goes to the next target at once; the last try is the point itself.
//  - On the way the aim is corrected every 6 s while the plane is more than 1,300 away and the target has moved 90 or more.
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
    sealed class BombRun { public int Target; public Vector3 Aim; public float At; public bool Guided, Blind, Taken; public int Form, Rounds = -1, Lit; public readonly List<float> Drops = new(); public List<(int uid, Vector3 at)> Points; }   // Points: a precision strike (CommanderPrecision.cs)
    static readonly Dictionary<int, BombRun> bombRuns = new(); static int runLogs;
    static Vector3 Ahead(Seen e, Vector3 from, float speed, float now) { float t = Flat(from, e.At) / Math.Max(120f, speed) + (now - e.T); var d = e.Vel * Math.Min(t, 45f); d.y = 0f; return e.At + (d.magnitude > 450f ? d.normalized * 450f : d); }
    static void Bomb(EcsEventBus bus, Bot b, TaskForce tf, int u, Vector3 p, float now)
    {
        float speed = tf.Speed > 60f ? tf.Speed : 150f; var planes = new List<int> { u };
        if (entByUid.TryGetValue(u, out var me) && me.IsAlive && BotPlaneGuns.Bombs(me) is { guidedBombs: true } load && Precise(bus, b, tf, u, p, speed, load.bombCount, !load.bigBombs, now)) return;
        bombRuns.TryGetValue(u, out var run);
        if (run != null)
        {
            var t = Known2(b).FirstOrDefault(e => e.Uid == run.Target); float far = Flat(p, run.Aim); if (far < 1300f || now - run.At < 6f) return;
            if (t != null && now - t.T < 20f) { var aim = Ahead(t, p, speed, now); if (Flat(aim, run.Aim) < 90f) return; if (Drop(bus, b, tf, planes, run.Guided ? t.Uid : 0, aim)) { if (Few(runLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: bombing run of {u} corrected by {Flat(aim, run.Aim):0}, {far:0} to go"); run.Aim = aim; run.At = now; } return; }
            // out of sight, not destroyed: the bombs go to where it should be (its place at the last correction). A guided bomb gets the place instead of the unit, once. Until 24 Dec 2026 the run was given up after 20 s without sight
            if (t != null)
            {
                if (!run.Blind) { run.Blind = true; S(b, "bomb_run_blind"); if (Few(runLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: bombing run of {u} goes on, its target was last seen {now - t.T:0} s ago, {far:0} to go"); if (run.Guided && Drop(bus, b, tf, planes, 0, run.Aim)) { run.Guided = false; run.At = now; } }
                return;
            }
            // destroyed, or not seen for 75 s: go on while enough of the others are known there
            if (Known2(b).Where(e => e.Type is 2 or 4 && Flat(e.At, run.Aim) < 130f).Sum(e => e.Cost) >= 80) return;
            bombRuns.Remove(u);   // nothing left there: another target, or home
        }
        var fight = TeamGroups(b).Select(o => zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == o.Zone)).Where(z => z != null).Select(z => z.transform.position).ToList();
        List<(Seen e, Vector3 at, int worth)> Rank(bool last, float least) => DropTargets(b, p, speed, now, false, false, last).Where(x => x.worth >= least).OrderByDescending(x => x.worth * (x.e.Vel.magnitude < 3f ? 1.4f : 1f) * (x.e.Role is AiUnit.LRSAM or AiUnit.MLRS or AiUnit.Artillery ? 1.8f : 1f) * (fight.Any(z => Flat(z, x.at) < 600f) ? 1.5f : 1f)).Take(5).ToList();
        // out and nothing in sight: the last known place of a good target (PlaneRules.LastKnown), by the same worth. No good target known: Planes() sends it home
        string how = ""; var picks = Rank(false, LeastDrop); if (picks.Count == 0) { picks = Rank(true, LeastDrop); how = ", its last known place"; } if (picks.Count == 0) return;
        if (how != "") S(b, "bomb_run_last_known");
        bool guided = entByUid.TryGetValue(u, out var pe) && pe.IsAlive && BotPlaneGuns.Bombs(pe).guidedBombs;
        foreach (var x in picks) if (Drop(bus, b, tf, planes, guided ? x.e.Uid : 0, x.at)) { Begin(x); return; }
        if (guided && Drop(bus, b, tf, planes, 0, picks[0].at)) Begin(picks[0]);
        void Begin((Seen e, Vector3 at, int worth) x) { bombRuns[u] = new BombRun { Target = x.e.Uid, Aim = x.at, At = now, Guided = guided }; S(b, "bomb_run"); if (Few(runLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: bombing run of {u} on {x.worth} points, {Flat(p, x.at):0} away, aimed {Flat(x.at, x.e.At):0} ahead{(guided ? ", guided" : "")}{how}{AimedAt(b, x.e.At, 130f, now)}"); }
    }
    // Planes that come home alive (Osama 23 Dec 2026: "The AI needs to be more cagey with its aircraft, it needs more self preservation, planes that are out of AAM should
    // evac, the only exception are CAS planes but once they take any bit of damage, they should prioritize returning to base to preserve the income"). Every second, plane by
    // plane: a fighter or SEAD plane that came with air-to-air missiles goes home when the last one is gone; any plane goes home at the first damage and does not turn round
    // again. Until now 70 % health was the limit and in match g16 ours were sold at 20 and 11 %. A strike plane that is about to release goes on (Finishes, CommanderPlanes.cs). CAS planes without damage stay until their ground weapons are used up (since 23 Dec evening: until their one attack is over, CommanderPlanes.cs).
    static readonly HashSet<int> hadAam = new(); static readonly Dictionary<int, float> planeHp = new();
    static void PlanesHome(EcsEventBus bus, Bot b, float now)
    {
        if (!AiRules.PlaneRuns.On(b.Group.Plus)) return;
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home).ToList())
            foreach (var u in tf.Units.ToList())
            {
                if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) continue; float hp = 0f; try { hp = bus.Gameplay.GetAverageUnitsHP.Invoke(Ints(new List<int> { u })); } catch { } if (hp > planeHp.GetValueOrDefault(u)) planeHp[u] = hp; float share = hp > 0f ? hp / planeHp[u] : 1f;
                bool cas = b.StrikePlanes.Contains(u) || b.GunPlanes.Contains(u) || (b.SeadPlanes.Contains(u) && Striker(u)), aam = true; try { aam = BotPlaneGuns.AirMissilesLeft(e); } catch { } if (aam) hadAam.Add(u);
                bool fighter = !cas && !b.SeadPlanes.Contains(u), fights = fighter && InFight(b, u, now); float least = fighter ? Math.Min(Tune.PlaneHomeHealth, Tune.FighterHomeHealth.For(b.Uid)) : Tune.PlaneHomeHealth; if (fights && share < least) S(b, "fighter_hurt_fights_seconds");
                string why = share < least && !fights ? $"{share:P0} health" : !cas && !aam && hadAam.Contains(u) ? "no air-to-air missile left" : ""; if (why == "" || why.EndsWith("health") && Aside("plane_hit_home", b, u, $"sent it home at {share:P0} health") || why.StartsWith("no air") && Aside("plane_empty_home", b, u, "sent it home without missiles")) continue;
                if (share < Tune.PlaneHomeHealth && Finishes(u, PosOf(u))) { var run = sorties[u]; if (!run.Hurt) { run.Hurt = true; if (run.FiredAt >= 0f) run.Told = true; S(b, "strike_hurt_goes_on"); if (Few(runLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: strike plane {u} hit ({share:P0} health), {Flat(PosOf(u), run.Aim):0} to go: it finishes its run first"); } continue; }
                GoHome(bus, b, tf, u, (cas ? "CAS plane, " : "") + why, now); if (fighter && why.EndsWith("health")) hurtHome.Add(u);
            }
    }
    static bool Drop(EcsEventBus bus, Bot b, TaskForce tf, List<int> planes, int target, Vector3 at)
    {
        try
        {
            CmdAir(bus, new NodeAirstrikeData { UnitList = Ints(planes), UnitUID = 0, GroupName = "", Blocking = false, TargetVector = at, StartTargetTagUID = 0, EndTargetTagUID = 0, AttackType = AirAttackType.Bombing, GroupPositionType = GroupPositionType.Nearest,
                IgnoreFOW = false, Afterburner = true, Queue = false, IsSaveRestore = false, TargetUnitList = Ints(target > 0 ? new List<int> { target } : new List<int>()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
            tf.BombAt = tf.OrderedAt = Time.unscaledTime; return true;
        }
        catch (Exception e) { S(b, "bomb_order_failed"); if (Few(runLogs++, 60)) Log($"bot {b.Uid}: bombing order on {(target > 0 ? "unit " + target : "a point")} not taken: {(e.InnerException ?? e).Message.Split('\n')[0]}"); return false; }
    }
}
