// FA Commander: recon in front, short-range AA with the group, squads that do not sit still. From what Osama saw in the first two LLM test matches, 22 Dec 2026:
//  - "you need to be buying recon at the start of the game to lead the columns right now both AI just send transports and go to zones basically blind, I'm talking
//    recon helo or vehicles" -> Scouts: a recon-tab vehicle or helicopter goes ahead of the group, sees, and keeps its distance.
//  - "AA is placed too far behind" (measured: 1,900 behind its group), "there are no anti-helo AA, no manpads or SHORAD" -> FrontAa: 250 behind the group's vehicles.
//  - "there's a huge mass of forces here just idling. infantry need to push up if they're healthy and armed ... pushing to contact ... not suicidal but pushing to
//    contact to get information" -> PushUp: a squad left behind for a minute goes for the nearest zone or enemy; against a strong one it stops at 450.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static int scoutLogs;
    static void Go(EcsEventBus bus, List<int> units, Vector3 to, float spread, int node) => bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
        TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = spread, LimitSpeed = false, UnitList = Ints(units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = node });

    static void Scouts(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        foreach (var u in b.Scouts.Keys.ToList()) if (!b.Units.ContainsKey(u)) b.Scouts.Remove(u);
        var zone = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == b.Group.Zone); if (zone == null || b.Scouts.Count == 0) return;
        var goal = zone.transform.position; bool ours = zone.CapturedBy != null && zone.CapturedBy.UID == b.TeamUid; var ahead = b.EnemySpawn - goal; ahead.y = 0f; ahead = ahead.normalized; var side = new Vector3(-ahead.z, 0f, ahead.x);
        var es = Known2(b).Where(e => now - e.T < 40f).ToList(); int n = 0;
        foreach (var u in b.Scouts.Keys.ToList())
        {
            var (last, at) = b.Scouts[u]; bool heli = b.Units[u] == Role.Heli; float keep = heli ? 950f : 750f; n++; if (b.Retreating.ContainsKey(u)) continue;
            // past an open zone, further past one of ours; back along the way to our spawn until no known enemy is near
            var want = goal + ahead * (ours ? 800f : 300f) + side * ((n % 2 == 0 ? -1 : 1) * 200f); var back = (b.Spawn - want); back.y = 0f; float len = back.magnitude; back = back.normalized;
            for (float d = 0f; d < len - 200f && es.Any(e => Flat(e.At, want) < keep); d += 100f) want += back * 100f;
            var p = PosOf(u); bool tooNear = p != Vector3.zero && es.Any(e => Flat(e.At, p) < keep * 0.75f); if (now - last < (tooNear ? 5f : 18f) || (!tooNear && Flat(want, at) < 200f && now - last < 90f)) continue;
            b.Scouts[u] = (now, want); if (!heli && FindCover(want, 120f, new HashSet<long>(), out var c, out _, true, forestFirst: true) && Terrain(c) != 3) want = c;
            Go(bus, new List<int> { u }, want, 20f, -9140); Note(b, u, "Scout"); S(b, "scout_order"); if (scoutLogs++ < 24) Log($"bot {b.Uid}: scout {u} t={now - b.BattleAt:0} to {Flat(want, goal):0} from {zone.Data.HUDText}{(tooNear ? ", enemy near" : "")}");
        }
    }

    static void FrontAa(EcsEventBus bus, Bot b, TaskForce tf, Vector3 front, float now)
    {
        tf.Units.RemoveAll(u => !b.Units.ContainsKey(u)); if (tf.Units.Count == 0) return; var g = b.Group; var c = g.WaveValue > 0f ? new Vector3(g.WaveX, front.y, g.WaveZ) : g.MusterX != 0f ? new Vector3(g.MusterX, front.y, g.MusterZ) : front;
        if (tf.Side == 0) tf.Side = rng.Next(60, 160) * (rng.Next(2) == 0 ? 1 : -1); var dir = b.Spawn - c; dir.y = 0f; float len = dir.magnitude; dir = dir.normalized; var want = c + dir * Math.Min(250f, len * 0.5f) + new Vector3(-dir.z, 0f, dir.x) * tf.Side;
        if (tf.OrderedAt > 0f && (now - tf.OrderedAt < 12f || Flat(tf.Aim, want) < 200f)) return; tf.Aim = want; tf.OrderedAt = now; tf.Home = true;
        var squads = tf.Units.Where(b.Infantry.Contains).ToList(); var cars = tf.Units.Where(u => !b.Infantry.Contains(u)).ToList();
        if (FindCover(want, 100f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3) want = s;
        if (squads.Count > 0 && cars.Count > 0 && squads.Any(u => Aboard(u) || Flat(PosOf(u), want) > 500f)) Ride(bus, b, cars, want, 120f, squads);
        else if (squads.Count > 0) foreach (var u in squads) { b.Cover.Remove(u); CoverRoute(bus, b, u, -600, want, now); }
        else Go(bus, cars, want, 25f, -9141);
        foreach (var u in tf.Units) Note(b, u, "FrontAA"); S(b, "front_aa");
    }

    static void PushUp(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        var es = Known(b, now).Where(e => e.Age < 60f).ToList();
        foreach (var u in b.Garrison.Keys.ToList())
        {
            if (now - b.Garrison[u] < 60f || Aboard(u) || b.Retreating.ContainsKey(u) || aimedAt.ContainsKey(u)) continue; var p = PosOf(u); if (p == Vector3.zero) continue;
            // one squad stays in each zone of ours
            var home = zones.FirstOrDefault(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(z.transform.position, p) < 300f);
            if (home != null && !bots.Any(o => o.TeamUid == b.TeamUid && o.Infantry.Any(q => q != u && !Aboard(q) && Flat(PosOf(q), home.transform.position) < 300f))) continue;
            Vector3 to = Vector3.zero; float best = 1800f; int id = 0;
            foreach (var z in zones) if (z != null && z.Data != null && (z.CapturedBy == null || z.CapturedBy.UID != b.TeamUid) && Flat(z.transform.position, p) < best) { best = Flat(z.transform.position, p); to = z.transform.position; id = z.Data.UID; }
            foreach (var e in es) { var q = new Vector3(e.X, p.y, e.Z); if (Flat(q, p) < Math.Min(best, 1500f)) { best = Flat(q, p); to = q; id = 900; } }
            if (id == 0) continue; float there = AiOps.EnemyAt(es, to.x, to.z, 500f), mine = b.Garrison.Keys.Where(q => Flat(PosOf(q), p) < 400f).Sum(q => b.Value.GetValueOrDefault(q)) + (Flat(new Vector3(b.Group.WaveX, p.y, b.Group.WaveZ), to) < 900f ? b.Group.WaveValue : 0f);
            float stop = there > 1.2f * mine ? 450f : id == 900 ? 250f : 0f; if (best <= stop + 60f) continue; var goal = to + (p - to).normalized * stop;
            // beside the others, not on the same spot (match g7: 28 apart)
            var way = (p - to).normalized; goal += new Vector3(-way.z, 0f, way.x) * ((u % 2 == 0 ? 1 : -1) * (40f + u % 5 * 45f));
            b.Garrison[u] = now; b.Cover.Remove(u); CoverRoute(bus, b, u, -700 - id, goal, now); Note(b, u, "PushUp"); S(b, "push_up");
            if (scoutLogs++ < 60) Log($"bot {b.Uid}: squad {u} idle, pushes {best - stop:0} towards {(id == 900 ? "a known enemy" : zones.First(z => z != null && z.Data != null && z.Data.UID == id).Data.HUDText)} ({there:0} known there, {mine:0} with it)");
        }
        // an anti-tank team in a building with nothing to shoot at for 90 s goes on with its group
        foreach (var (u, w) in b.Watch.ToList())
        {
            if (w.Recon || w.HidAt >= 0f || MissileTeam(u)) continue; float r = 1.3f * AiFacts.AtRange(unitIdOf.GetValueOrDefault(u)); if (es.Any(e => Flat(new Vector3(e.X, 0f, e.Z), w.At) < r)) { w.QuietSince = now; continue; }
            if (w.QuietSince < 0f) w.QuietSince = now; if (now - w.QuietSince < 45f) continue; b.Watch.Remove(u); b.NoWatch[u] = now + 120f; S(b, "watch_quiet_moves_on");
        }
    }
}
