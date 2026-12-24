// FA Commander, the LLM's team only (BattleGroup.Plus, test branch): bombing runs that hit (Osama 22 Dec 2026: "bombing runs seem to be really late and hit behind
// where enemies are"). Match g12: an X-47B was up at 8:34, its attack order failed twice ("Sequence contains no elements": the unit was no valid target any more) and
// each failure cost 60 s, so it circled over our spawn until 10:40; then it flew 46 s to a point fixed at the order.
//  - Target: enemies seen in the last 12 s, the most value within 130 of where they will be when the plane arrives; standing ones and those at the zones we fight for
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
    sealed class BombRun { public int Target; public Vector3 Aim; public float Start, At; public bool Guided; }
    static readonly Dictionary<int, BombRun> bombRuns = new(); static int runLogs;
    static Vector3 Ahead(Seen e, Vector3 from, float speed, float now) { float t = Flat(from, e.At) / Math.Max(120f, speed) + (now - e.T); var d = e.Vel * Math.Min(t, 45f); d.y = 0f; return e.At + (d.magnitude > 450f ? d.normalized * 450f : d); }
    static void Bombs(EcsEventBus bus, Bot b, float now)
    {
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home && f.Units.Count > 0 && !f.Units.Any(InFuelRed)).ToList())
        {
            var planes = tf.Units.Where(HasBombs).ToList(); if (planes.Count == 0) continue; int lead = planes[0]; var p = PosOf(lead); if (p == Vector3.zero) continue; float speed = tf.Speed > 60f ? tf.Speed : 150f;
            var all = Known2(b).Where(e => e.Type is 2 or 4 && e.Uid > 0).ToList(); bombRuns.TryGetValue(lead, out var run);
            if (run != null && now - run.Start < 70f)
            {
                var t = all.FirstOrDefault(e => e.Uid == run.Target); float far = Flat(p, run.Aim); if (far < 1300f || now - run.At < 6f) continue;
                if (t != null && now - t.T < 20f) { var aim = Ahead(t, p, speed, now); if (Flat(aim, run.Aim) < 90f) continue; if (Drop(bus, b, tf, planes, run.Guided ? t.Uid : 0, aim)) { if (runLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: bombing run of {lead} corrected by {Flat(aim, run.Aim):0}, {far:0} to go"); run.Aim = aim; run.At = now; } continue; }
                bombRuns.Remove(lead);   // lost on the way: another target
            }
            else if (run != null && now - run.Start < 90f) continue;
            var fight = TeamGroups(b).Select(o => zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == o.Zone)).Where(z => z != null).Select(z => z.transform.position).ToList();
            var ours = new List<Vector3>(); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (u, r) in o.Units) if (r != Role.Air && !Aboard(u)) { var v = PosOf(u); if (v != Vector3.zero) ours.Add(v); }
            var there = all.Where(e => now - e.T < 12f).Select(e => (e, at: Ahead(e, p, speed, now))).ToList();
            var picks = there.Select(x => (x.e, x.at, worth: there.Where(y => Flat(y.at, x.at) < 130f).Sum(y => y.e.Cost), score: there.Where(y => Flat(y.at, x.at) < 130f).Sum(y => (float)y.e.Cost) * (x.e.Vel.magnitude < 3f ? 1.4f : 1f) * (x.e.Role is AiUnit.LRSAM or AiUnit.MLRS or AiUnit.Artillery ? 1.8f : 1f) * (fight.Any(z => Flat(z, x.at) < 600f) ? 1.5f : 1f)))
                .Where(x => x.worth >= 100 && !ours.Any(o => Flat(o, x.at) < 230f)).OrderByDescending(x => x.score).Take(5).ToList(); if (picks.Count == 0) continue;
            bool guided = entByUid.TryGetValue(lead, out var pe) && pe.IsAlive && BotPlaneGuns.Bombs(pe).guidedBombs; bool sent = false;
            foreach (var x in picks) if (Drop(bus, b, tf, planes, guided ? x.e.Uid : 0, x.at)) { Begin(x.e, x.at, x.worth); sent = true; break; }
            if (!sent && guided && Drop(bus, b, tf, planes, 0, picks[0].at)) Begin(picks[0].e, picks[0].at, picks[0].worth);
            void Begin(Seen e, Vector3 at, int worth) { bombRuns[lead] = new BombRun { Target = e.Uid, Aim = at, Start = now, At = now, Guided = guided }; S(b, "bomb_run"); if (runLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: bombing run of [{string.Join(",", planes)}] on {worth} points, {Flat(p, at):0} away, aimed {Flat(at, e.At):0} ahead{(guided ? ", guided" : "")}"); }
        }
    }
    // Planes that come home alive (Osama 23 Dec 2026: "The AI needs to be more cagey with its aircraft, it needs more self preservation, planes that are out of AAM should
    // evac, the only exception are CAS planes but once they take any bit of damage, they should prioritize returning to base to preserve the income"). Every second, plane by
    // plane: a fighter or SEAD plane that came with air-to-air missiles goes home when the last one is gone; any plane goes home at the first damage and does not turn round
    // again. Until now 70 % health was the limit and in match g16 ours were sold at 20 and 11 %. CAS planes without damage stay until their ground weapons are used up.
    static readonly HashSet<int> hadAam = new(); static readonly Dictionary<int, float> planeHp = new(); static int homeLogs;
    static void PlanesHome(EcsEventBus bus, Bot b, float now)
    {
        if (!b.Group.Plus) return;
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home).ToList())
            foreach (var u in tf.Units.ToList())
            {
                if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) continue; float hp = 0f; try { hp = bus.Gameplay.GetAverageUnitsHP.Invoke(Ints(new List<int> { u })); } catch { } if (hp > planeHp.GetValueOrDefault(u)) planeHp[u] = hp; float share = hp > 0f ? hp / planeHp[u] : 1f;
                bool cas = b.StrikePlanes.Contains(u) || b.GunPlanes.Contains(u) || (b.SeadPlanes.Contains(u) && Striker(u)), aam = true; try { aam = BotPlaneGuns.AirMissilesLeft(e); } catch { } if (aam) hadAam.Add(u);
                string why = share < 0.985f ? $"{share:P0} health" : !cas && !aam && hadAam.Contains(u) ? "no air-to-air missile left" : ""; if (why == "") continue;
                var go = tf; if (tf.Units.Count > 1) { tf.Units.Remove(u); go = new TaskForce { Kind = Role.Air, StageAt = now, AbOff = tf.AbOff }; go.Units.Add(u); b.Forces.Add(go); }
                go.Home = true; go.Hurt = false; go.Stage = 0; go.OrderedAt = now; bombRuns.Remove(u); Afterburner(bus, go, fuelRatio.GetValueOrDefault(u, 0f) > 0.45f);   // away quickly while there is fuel for it
                bus.Commands.RefundCommand.Invoke(new NodeRefundData { UnitList = Ints(new List<int> { u }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
                S(b, "plane_evac"); if (homeLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {(cas ? "CAS " : "")}plane {u} goes home: {why}");
            }
    }
    static bool Drop(EcsEventBus bus, Bot b, TaskForce tf, List<int> planes, int target, Vector3 at)
    {
        try
        {
            bus.Commands.AirstrikeCommand.Invoke(new NodeAirstrikeData { UnitList = Ints(planes), UnitUID = 0, GroupName = "", Blocking = false, TargetVector = at, StartTargetTagUID = 0, EndTargetTagUID = 0, AttackType = AirAttackType.Bombing, GroupPositionType = GroupPositionType.Nearest,
                IgnoreFOW = false, Afterburner = !tf.AbOff, Queue = false, IsSaveRestore = false, TargetUnitList = Ints(target > 0 ? new List<int> { target } : new List<int>()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
            tf.BombAt = tf.OrderedAt = Time.unscaledTime; return true;
        }
        catch (Exception e) { S(b, "bomb_order_failed"); if (runLogs++ < 60) Log($"bot {b.Uid}: bombing order on {(target > 0 ? "unit " + target : "a point")} not taken: {(e.InnerException ?? e).Message.Split('\n')[0]}"); return false; }
    }
}
