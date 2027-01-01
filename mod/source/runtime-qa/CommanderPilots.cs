// FA Commander, both AIs: ejected pilots are brought home (Lateralus 23 Dec 2026, thread Osama: "the bots are never trying to save pilots, they should be trying to retreat pilots to a friendly transport and then
// selling the transport to get the bonus money for saving the pilot"; "don't make the bots overzealous about trying to save pilots, they shouldn't risk a transport driving into enemy lines ... Try to have them run the
// pilot back into friendly/safe territory and then pick them up with a transport"). A pilot pays 100, a bomber crew 120 (PilotRescue.cs); it lands on the enemy's half of the map.
//  1. It runs towards our spawn, 250 at a time, round known enemies and enemy zones, from cover to cover, and only shoots back.
//  2. Safe = no known enemy within 900 and one of our ground units within 700, a zone of ours within 500 or our half of the map. Only then the nearest empty transport without an autocannon within 2,000 drives to it, if its
//     way keeps 700 from known enemies; one without a squad first. Without one the pilot walks home by the game's own back-to-base order.
//  3. Aboard: the transport goes back to base and is sold with the pilot. An enemy within 700 of the pilot before that: the transport turns round and the pilot runs on.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    internal static bool IsPilot(int unitId) => unitId is >= 322 and <= 327;
    internal static int BotCountry(int uid) => bots.FirstOrDefault(b => b.Uid == uid)?.Country ?? 0;   // 0: no bot of ours (ChinaVoice)
    sealed class Pilot { public int Ride; public float Since, OrderedAt = -99f, RideAt = -99f; public bool Walks, Sold; public Vector3 To; }
    static readonly Dictionary<int, Pilot> pilots = new(); static int pilotLogs; static bool pilotsOff;
    static int UnitIdNow(int u) { try { return entByUid.TryGetValue(u, out var e) && e.IsAlive ? NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e)?.UnitData?.Id ?? 0 : 0; } catch { return 0; } }

    static void Pilots(EcsEventBus bus, Bot b, float now)
    {
        if (pilotsOff || now < b.NextPilots) return; b.NextPilots = now + 3f;
        try
        {
            foreach (var u in b.Live) if (!b.Units.ContainsKey(u) && !pilots.ContainsKey(u) && !b.NoPilot.Contains(u)) { int id = UnitIdNow(u); if (id == 0) continue; if (!IsPilot(id)) { b.NoPilot.Add(u); continue; } pilots[u] = new Pilot { Since = now }; b.PilotIds.Add(u); S(b, "pilot_down"); PLog(b, now, $"pilot {u} is down {Flat(PosOf(u), b.Spawn):0} from our spawn, nearest known enemy {Enemy(PosOf(u)):0}"); }
            float Enemy(Vector3 p) { float d = 9999f; foreach (var e in Known2(b)) if (now - e.T < 75f) d = Math.Min(d, Flat(e.At, p)); return d; }
            foreach (var u in b.PilotIds.ToList())
            {
                var s = pilots[u];
                if (!b.Live.Contains(u))
                {
                    b.PilotIds.Remove(u); pilots.Remove(u); bool home = s.Sold || s.Walks && s.To == b.Spawn && Flat(b.LastPos.GetValueOrDefault(u, b.EnemySpawn), b.Spawn) < 700f; S(b, home ? "pilot_saved" : "pilot_lost"); PLog(b, now, $"pilot {u} {(home ? "is home" : "is lost")} after {now - s.Since:0} s"); if (s.Ride != 0 && !s.Sold) Release(s); continue;
                }
                if (s.Sold) { if (now - s.OrderedAt > 60f && b.Live.Contains(s.Ride)) { s.OrderedAt = now; Sell(s.Ride); } continue; }
                if (Aboard(u)) { s.Sold = true; s.OrderedAt = now; int car = aboard[u]; s.Ride = car; Sell(car); S(b, "pilot_picked_up"); PLog(b, now, $"pilot {u} is aboard {car}, back to base and sold"); continue; }
                var p = PosOf(u); if (p == Vector3.zero) continue; b.LastPos[u] = p; float enemy = Enemy(p); if (s.Ride != 0 && !b.Live.Contains(s.Ride)) s.Ride = 0;
                if (s.Ride != 0)
                {
                    if (enemy < 700f || now - s.RideAt > 150f) { S(b, "pilot_pickup_off"); PLog(b, now, $"pick-up of pilot {u} called off: {(enemy < 700f ? $"an enemy is {enemy:0} away" : "150 s")}"); Release(s); s.Ride = 0; s.OrderedAt = -99f; }
                    else
                    {
                        float far = Flat(PosOf(s.Ride), p); if (now - s.OrderedAt < 8f) continue; s.OrderedAt = now;
                        if (far > 120f) Drive(bus, new List<int> { s.Ride }, new(), p, 15f, -9160);
                        else MoveC(bus, new MoveComplexData { TargetVector = b.Spawn, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 90f, LimitSpeed = false, UnitList = Ints(new List<int> { u, s.Ride }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9161 });
                        continue;
                    }
                }
                bool ours = bots.Any(o => o.TeamUid == b.TeamUid && o.Units.Any(k => k.Value is not (Role.Air or Role.Heli or Role.Other) && !Aboard(k.Key) && Flat(PosOf(k.Key), p) < 700f)), zone = zones != null && zones.Any(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(z.transform.position, p) < 500f);
                if (enemy > 900f && (ours || zone || Flat(p, b.Spawn) < Flat(p, b.EnemySpawn)))
                {
                    int car = 0; float best = 2000f; bool Clear(Vector3 a) { for (int k = 1; k < 8; k++) if (Enemy(Vector3.Lerp(a, p, k / 8f)) < 700f) return false; return true; }
                    foreach (var (t, r) in b.Units)
                    {
                        if (r != Role.Transport || aboard.ContainsValue(t) || b.CargoTrucks.Contains(t) || b.Retreating.ContainsKey(t) || saving.ContainsKey(t) || b.DropAt.ContainsKey(t) || Posted(b, t) || b.Pickup.Values.Any(v => v.t == t) || b.Cappers.Values.Any(c => c.u == t) || b.Raid?.Car == t || seatsOf.GetValueOrDefault(t) < 1) continue;
                        var mine = b.HomeT.Where(h => h.Value == t && b.Units.ContainsKey(h.Key)).Select(h => h.Key).ToList(); if (mine.Any(q => Aboard(q) || !b.OutAt.TryGetValue(q, out float o) || now - o < 20f)) continue;
                        var at = PosOf(t); float d = Flat(at, p) + (mine.Count > 0 ? 600f : 0f); if (at == Vector3.zero || d >= best || !Clear(at)) continue; best = d; car = t;
                    }
                    if (car != 0)
                    {   // taken out of the bot's army: nobody else orders it
                        s.Ride = car; s.RideAt = s.OrderedAt = now; s.Walks = false; b.Units[car] = Role.Other; foreach (var f in b.Forces) f.Units.Remove(car); Leave(b, car); Note(b, car, "PilotRide"); Drive(bus, new List<int> { car }, new(), p, 15f, -9160); MoveTo(p); S(b, "pilot_ride_sent"); PLog(b, now, $"pilot {u} is safe (nearest known enemy {enemy:0}): transport {car} fetches it, {Flat(PosOf(car), p):0} away"); continue;
                    }
                    if (!s.Walks || now - s.OrderedAt > 90f) { bool first = !s.Walks; s.Walks = true; s.To = b.Spawn; s.OrderedAt = now; Sell(u); if (first) { S(b, "pilot_walks_home"); PLog(b, now, $"pilot {u} is safe, no transport free near it: walks back to base"); } }
                    continue;
                }
                // run: the direction that brings it home and away from known enemies and zones of the enemy
                if (!s.Walks && now - s.OrderedAt < 30f && Flat(p, s.To) > 40f) continue; s.Walks = false; s.OrderedAt = now; var want = b.Spawn; float score = float.MinValue; float left = Flat(p, b.Spawn);
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f; var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Math.Min(250f, left); if (Terrain(q) == 5 || CrossesWater(p, q)) continue; float v = left - Flat(q, b.Spawn); foreach (var e in Known2(b)) if (now - e.T < 75f) { float d = Flat(e.At, q); if (d < 900f) v -= (900f - d) * 0.6f; }
                    if (zones != null) foreach (var z in zones) if (z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID != b.TeamUid) { float d = Flat(z.transform.position, q); if (d < 600f) v -= (600f - d) * 0.4f; }
                    if (v > score) { score = v; want = q; }
                }
                MoveTo(FindCover(want, 80f, new HashSet<long>(), out var spot, out _) ? spot : want); S(b, "pilot_runs");
                void MoveTo(Vector3 to) { s.To = to; MoveS(bus, new MoveSimpleData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = NodeAtDestinationAction.Nothing }); }
            }
            void Sell(int x) => CmdRefund(bus, new NodeRefundData { UnitList = Ints(new List<int> { x }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
            void Release(Pilot s) { if (!b.Live.Contains(s.Ride)) return; b.Units[s.Ride] = Role.Transport; var f = new TaskForce { Kind = Role.Inf, StageAt = now }; f.Units.Add(s.Ride); b.Forces.Add(f); Drive(bus, new List<int> { s.Ride }, new(), PosOf(s.Ride) + (b.Spawn - PosOf(s.Ride)).normalized * 400f, 40f, -9162); }
        }
        catch (Exception e) { pilotsOff = true; Log("pilots are left alone from here: " + (e.InnerException ?? e)); }
    }
    static void PLog(Bot b, float now, string s) { if (Few(pilotLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {s}"); }
}
