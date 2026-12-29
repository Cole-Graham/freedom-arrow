// FA Commander: AA sets up when an enemy plane is seen (Osama 24 Dec 2026, match g54: "whenever there's an anym plane detected, the AA should set up, I just watched enemy planes fly over the
// entire coloumn"). Until now nothing looked at planes: Igla squads stayed in their rides, AA vehicles and long-range SAMs finished their drive first.
// An enemy plane our team sees within 2,500 (5 km) of an AA group: its rides stop and the squads get out, AA vehicles stop, squads on foot take cover, radars go on, static ones too. It stays so until no plane was seen near it for
// 8 s, 60 s at most (longer while one is in its range), then it gets in again and goes on. AA that already stands gets no new place meanwhile. Not within 100 of the spawn, not a unit on its way to the repair or to re-arm, and a squad with a ground enemy
// within 500 keeps to its cover rules. "it's mostly the opener that I see this issue with AA needing to stop at the very least and ideally also turn on radar".
using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.MissionEditor.Inspector;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<int, Vector3> airPos = new(); static readonly Dictionary<int, float> airHalt = new(); static int alertLogs; static bool airOff;
    static bool Cut(int u)
    {
        if (HeldOne(u)) return false;
        if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false;
        var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); if (cc == null) return false;
        var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null; return true;
    }
    // Match g55 (Osama: "the AA seem to aim but never fire?"): with only its command cancelled an S-400 rolled on for 30 s, because the group's drive (MoveComplex) starts again until it is at its point, and each start switches a static
    // radar off. An order to the spot it stands on ends that drive (as the radar keeper does)
    static void Halt(EcsEventBus bus, int u, Vector3 at)
    {
        if (LeaveWay(bus, u) && Cut(u)) return;   // it left the drive and has no order: it stands. Still moving 3 s later: the order below
        MoveC(bus, new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Defensive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded,
            ErrorRadius = 80f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9131 });
    }
    // every second
    static void AirAlert(EcsEventBus bus, Bot b, float now)
    {
        if (airOff || stateBroken || !AiRules.AirAlert.On(b.Group.Plus) || b.BattleAt < 0f) return;
        try
        {
            var sky = jets.TryGetValue(b.Side, out var d) ? d.Values.Where(e => now - e.T < 4f).ToList() : new List<Seen>();
            foreach (var tf in b.Forces.Where(f => f.Kind == Role.AA && f.Units.Count > 0))
            {
                if (tf.AirSince <= 0f && tf.Units.All(u => Aside("air_alert", b, u, null))) continue;
                // without FrontAa nobody takes MANPADS squads on again: there only the AA vehicles set up
                if (tf.AirSince <= 0f && !AiRules.FrontAa.On(b.Group.Plus) && !tf.Units.Any(u => b.Units.GetValueOrDefault(u) == Role.AA && !b.Infantry.Contains(u))) continue;
                Vector3 At(int u) => PosOf(aboard.TryGetValue(u, out int c) ? c : u); var p = At(tf.Units[0]); if (p == Vector3.zero) continue;
                float near = sky.Count == 0 ? 9999f : sky.Min(e => Flat(e.At, p)); if (near < Tune.AlertAt.For(b.Uid)) tf.AirSeen = now;
                if (tf.AirSince > 0f)
                {
                    float reach = tf.Units.Max(u => b.Range.GetValueOrDefault(u)); if (near < 1.15f * reach) tf.AirIn = now;
                    if (now - tf.AirSeen < 8f && (now - tf.AirSince < 60f || now - tf.AirIn < 8f)) { SetUp(bus, b, tf, now); continue; }
                    tf.AirPause = now - tf.AirSeen < 8f ? 20f : 0f; tf.AirSince = -99f; tf.AirEnd = now; if (tf.Front) tf.OrderedAt = -99f; else if (!tf.Home) { if (AiRules.SamBehindArmy.On(b.Group.Plus) && tf.Units.Any(b.LrSam.Contains)) { tf.Home = true; tf.OrderedAt = now - 60f; } else tf.OrderedAt = -99f; } foreach (var u in tf.Units) { airPos.Remove(u); } S(b, "air_alert_over"); continue;
                }
                if (near >= Tune.AlertAt.For(b.Uid) || now - tf.AirEnd < tf.AirPause || Flat(p, b.Spawn) < 100f) continue;
                tf.AirSince = now; S(b, "air_alert"); if (Few(alertLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: enemy plane {near:0} away: AA {string.Join(",", tf.Units)} sets up{(tf.Units.Any(Aboard) ? ", squads get out" : "")}"); SetUp(bus, b, tf, now);
            }
        }
        catch (Exception e) { airOff = true; foreach (var tf in b.Forces) tf.AirSince = -99f; Log("AA does not set up for planes any more: " + (e.InnerException ?? e)); }
    }
    static void SetUp(EcsEventBus bus, Bot b, TaskForce tf, float now)
    {
        var radar = new List<int>();
        foreach (var u in tf.Units)
        {
            if (!b.Units.TryGetValue(u, out var role) || b.Retreating.ContainsKey(u) || role is Role.Heli or Role.Air || !AiRules.FrontAa.On(b.Group.Plus) && (role != Role.AA || b.Infantry.Contains(u))) continue;
            if (aboard.TryGetValue(u, out int car))
            {
                if (b.Retreating.ContainsKey(car) || b.UnloadAt.TryGetValue(car, out float last) && now - last < 10f) continue; b.UnloadAt[car] = now; b.DropAt.Remove(car);
                CmdUnload(bus, new UnloadCommandData { UnitsList = Ints(new List<int> { car }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
                S(b, "air_alert_get_out"); continue;
            }
            var p = PosOf(u); if (p == Vector3.zero) continue; bool foot = b.Infantry.Contains(u); if (foot && (role != Role.AA || HopEnemy(b, p, now) < 500f)) continue;
            if (foot) continue;   // a squad on foot fires from the nearest cover (AiSquad.cs, R7)
            bool moves = !airPos.TryGetValue(u, out var was) || Flat(was, p) > 3f; airPos[u] = p; if (moves && !(tf.Home && !tf.Front)) { if (now - airHalt.GetValueOrDefault(u, -99f) > 3f) { airHalt[u] = now; Halt(bus, u, p); S(b, "air_alert_halt"); } }
            if (!foot && radars.TryGetValue(u, out var r) && !r.on && !r.asked && !moves && !b.RadarDry.Contains(u) && now - tf.AirAsk > 8f) radar.Add(u);
            if (!foot && role == Role.AA) { S(b, "air_alert_vehicle_seconds"); if (!radars.TryGetValue(u, out var q) || q.on) S(b, "air_alert_vehicle_ready"); }
        }
        if (radar.Count > 0) { tf.AirAsk = now; Radar(bus, b, radar, true); }
    }
}
