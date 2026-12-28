// FA Commander: the drive of the general's long-range SAMs (sam_turn), what a SAM met at its first damage, and one line for each plane that is lost. Virgil, NOTE157 and NOTE162 (28 Dec 2026), from the counts of NOTE156 and NOTE160: 83 of 141
// lost long-range SAMs were on the road, and 364 of 370 lost planes were within 5,000 of one of the enemy's. No hook. The lines and counters for planes are in dev builds only; they read where the enemy's SAMs really are, no order ever does.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static int samLogs, planeEndLogs; static bool planeEndOff, samLookOff;
    static readonly HashSet<int> samHurt = new(); static readonly Dictionary<int, Vector3> samSeenAt = new();
    static List<(float x, float z)> Flats(IEnumerable<Vector3> l) => l.Select(v => (v.x, v.z)).ToList();
    // want: its place by today's rule, moved back when a known enemy is near it or the way there. turns: it drives, 10 s at least, and the way it is on is bad: a new order now. stays: it stands and there is no place without an enemy
    static bool SamTurn(Bot b, TaskForce tf, Vector3 here, ref Vector3 want, float keep, float now, out bool stays)
    {
        stays = false; if (keep <= 0f || here == Vector3.zero) return false; var foes = Flats(GroundFoes(b, now)); if (foes.Count == 0) return false; bool drives = tf.OrderedAt > 0f && !tf.Home;
        float x = want.x, z = want.z; bool clear = PlaneRules.SamPlace(here.x, here.z, ref x, ref z, b.Spawn.x, b.Spawn.z, foes, keep); want = new Vector3(x, want.y, z); stays = !clear && !drives;
        if (!drives || now - tf.OrderedAt < 10f || !PlaneRules.WayBad(here.x, here.z, tf.Spot.x, tf.Spot.z, foes, keep) || Flat(want, tf.Spot) < 150f || Flat(want, tf.Aim) < 150f) return false;
        S(b, "sam_turned"); if (Few(samLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: long-range SAM {string.Join(",", tf.Units)} turns round, a known enemy {foes.Min(f => Flat(new Vector3(f.x, 0f, f.z), here)):0} from it and {foes.Min(f => Flat(new Vector3(f.x, 0f, f.z), tf.Spot)):0} from its place, new place {Flat(want, tf.Spot):0} from the old one{(clear ? "" : ", none is free of enemies")}");
        return true;
    }
    static void SamStays(Bot b, TaskForce tf, float now)
    {
        if (now - tf.StaysAt > 30f) { S(b, "sam_stays"); if (Few(samLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: long-range SAM {string.Join(",", tf.Units)} does not set out, a known enemy is near every place for it"); } tf.StaysAt = now;
    }
    // the first damage of each long-range SAM: on the road or standing, and was a ground enemy KNOWN within the distance (sam_turn, 900 while that is 0)
    static void SamLook(Bot b, int u, float health, float now, bool gone = false) { if (samLookOff) return; try { SamLooks(b, u, health, now, gone); } catch (Exception e) { samLookOff = true; Err("first hit of a SAM, off from here on", e); } }
    static void SamLooks(Bot b, int u, float health, float now, bool gone)
    {
        if (!AiRules.SamBehindArmy.On(b.Group.Plus) || samHurt.Contains(u)) return; var p = gone ? samSeenAt.GetValueOrDefault(u) : PosOf(u); if (p != Vector3.zero) samSeenAt[u] = p; if (!gone && health > 0.99f || p == Vector3.zero) return; samHurt.Add(u);
        float keep = Tune.SamTurn.For(b.Uid); if (keep <= 0f) keep = 900f; var tf = b.Forces.FirstOrDefault(f => f.Units.Contains(u)); bool drives = tf != null && tf.OrderedAt > 0f && !tf.Home; float near = GroundFoes(b, now).Select(e => Flat(e, p)).DefaultIfEmpty(99999f).Min();
        S(b, $"sam_first_hit_{(drives ? "driving" : "standing")}_{(near < keep ? "known" : "unknown")}"); if (Few(samLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: long-range SAM {u} {(gone ? "lost at its first damage" : $"hit for the first time, health {health:P0}")}, {(drives ? $"on the road for {now - tf.OrderedAt:0} s" : "standing")}, nearest known ground enemy {(near > 90000f ? "none" : $"{near:0}")}");
    }

    // ---- planes, dev builds: height, the nearest long-range SAM we know and the nearest that is really there, once a second; written when the plane is gone
    sealed class PlaneEnd { public float At, Above = -1f, Known = -1f, True = -1f, Home = -1f; public bool High, Out, Back; public string Kind = ""; public Vector3 P; }
    static readonly Dictionary<int, PlaneEnd> planeEnds = new(); static readonly HashSet<int> trueSams = new(), trueRead = new(); static float trueAt;
    static void PlaneLook(Bot b, float now)
    {
        if (!Runtime.DevBuild || planeEndOff || !AiRules.PlaneRuns.On(b.Group.Plus) || !b.Units.ContainsValue(Role.Air)) return;
        try
        {
            if (now - trueAt > 3f && unitSet != null)
            {   // each unit is read once, only the uids of the enemy's long-range SAMs are kept
                trueAt = now; foreach (var (uid, e) in entByUid) { if (trueRead.Contains(uid) || !e.IsAlive || !e.Has<UnitComponent>()) continue; var c = NativeEcs.Read<UnitComponent>(e); if (c?.UnitData == null || c.Owner == null) continue; trueRead.Add(uid); if ((int)c.UnitData.Role == AiUnit.LRSAM && c.Owner.TeamSide.ToString() != b.Side) trueSams.Add(uid); }
            }
            foreach (var (u, r) in b.Units)
            {
                if (r != Role.Air) continue; var p = PosOf(u); if (p == Vector3.zero) continue; if (!planeEnds.TryGetValue(u, out var x)) planeEnds[u] = x = new(); x.At = now; x.P = p; x.Above = guardSeen.TryGetValue(u, out var h) ? h.above : -1f; x.Home = HomeFar(b, p, out _);
                x.Back = b.Forces.Any(f => f.Kind == Role.Air && f.Home && f.Units.Contains(u)); if (!x.Back) x.Kind = HeightKind(b, u); if (sorties.TryGetValue(u, out var s)) PlaneOut(u, s);
                x.Known = samsKnown.Select(q => Flat(new Vector3(q.X, 0f, q.Z), p)).DefaultIfEmpty(-1f).Min(); float t = -1f; foreach (int q in trueSams) { var at = PosOf(q); if (at != Vector3.zero && (t < 0f || Flat(at, p) < t)) t = Flat(at, p); } x.True = t;
                if (entByUid.TryGetValue(u, out var pe) && pe.IsAlive) x.High = NativeEcs.Field<Il2CppBrokenArrow.Shared.Ecs.AltitudeComponent, byte>(pe, "GlobalAltitudeLevel") == 2;
            }
        }
        catch (Exception e) { planeEndOff = true; Err("FA_PLANE_END, off from here on", e); }
    }
    // released: a strike plane has let go its first round, a SEAD plane or a fighter has none of its main missiles left. Also called when it is sent home, which drops its sortie
    static void PlaneOut(int u, Sortie s) { if (planeEnds.TryGetValue(u, out var x) && (s.Strike ? s.FiredAt >= 0f : s.OutAt >= 0f)) x.Out = true; }
    static void PlaneGone(Bot b, int u, float now) { if (planeEndOff) return; try { PlaneGoes(b, u, now); } catch (Exception e) { planeEndOff = true; Err("FA_PLANE_END, off from here on", e); } }
    static void PlaneGoes(Bot b, int u, float now)
    {
        if (!planeEnds.Remove(u, out var x)) return; if (x.Back && x.Home >= 0f && x.Home < PlaneRules.AtHome) { S(b, "plane_came_home"); return; }
        string sam = x.True < 0f ? "none" : x.True >= 5000f ? "far" : x.Known >= 0f && x.Known < 5000f ? "known" : "unknown"; S(b, "plane_end"); S(b, "plane_end_sam_" + sam); S(b, x.Out ? "plane_end_released" : "plane_end_not_released");
        if (Few(planeEndLogs++, 200)) Log($"FA_PLANE_END bot {b.Uid} t={now - b.BattleAt:0}: {unitIdOf.GetValueOrDefault(u)} uid {u} {x.Kind}{(x.Back ? ", on its way home" : "")}, released {(x.Out ? "yes" : "no")}, height {x.Above:0} ({(x.High ? "high" : "low")}), nearest long-range SAM known {x.Known:0}, true {x.True:0}, {x.Home:0} from its plane spawn, last seen {now - x.At:0} s ago");
    }
    static void SamPlaneReset() { samHurt.Clear(); samSeenAt.Clear(); planeEnds.Clear(); trueSams.Clear(); trueRead.Clear(); trueAt = 0f; samLogs = planeEndLogs = 0; planeEndOff = samLookOff = false; if (Runtime.DevBuild) Log("FA_PLANE_END on: one line for each lost plane of the general's team"); }
}
