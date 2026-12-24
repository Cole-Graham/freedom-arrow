// FA Commander, the LLM's team only: AA sets up when an enemy plane is seen (Osama 24 Dec 2026, match g54: "whenever there's an anym plane detected, the AA should set up, I just watched enemy planes fly over the
// entire coloumn"). Until now nothing looked at planes: Igla squads stayed in their rides, AA vehicles and long-range SAMs finished their drive first.
// An enemy plane our team sees within 2,500 (5 km) of an AA group: its rides stop and the squads get out, squads on foot and AA vehicles stop, radars go on, static ones too. It stays so until no plane was seen near it for
// 8 s, 60 s at most, then it gets in again and goes on. AA that already stands gets no new place meanwhile. Not within 100 of the spawn, not a unit on its way to the repair or to re-arm, and a squad with a ground enemy
// within 500 keeps to its cover rules. "it's mostly the opener that I see this issue with AA needing to stop at the very least and ideally also turn on radar".
using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums.Common;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    const float PlaneNear = 2500f; static readonly HashSet<int> airUp = new(); static readonly Dictionary<int, Vector3> airPos = new(); static int alertLogs; static bool airOff;
    static bool Halt(int u)
    {
        if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false;
        var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); if (cc == null) return false;
        var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null; return true;
    }
    // every second
    static void AirAlert(EcsEventBus bus, Bot b, float now)
    {
        if (airOff || stateBroken || !b.Group.Plus || b.BattleAt < 0f) return;
        try
        {
            var sky = jets.TryGetValue(b.Side, out var d) ? d.Values.Where(e => now - e.T < 4f).ToList() : new List<Seen>();
            foreach (var tf in b.Forces.Where(f => f.Kind == Role.AA && f.Units.Count > 0))
            {
                Vector3 At(int u) => PosOf(aboard.TryGetValue(u, out int c) ? c : u); var p = At(tf.Units[0]); if (p == Vector3.zero) continue;
                float near = sky.Count == 0 ? 9999f : sky.Min(e => Flat(e.At, p)); if (near < PlaneNear) tf.AirSeen = now;
                if (tf.AirSince > 0f)
                {
                    if (now - tf.AirSeen < 8f && now - tf.AirSince < 60f) { SetUp(bus, b, tf, now); continue; }
                    tf.AirPause = now - tf.AirSeen < 8f ? 20f : 0f; tf.AirSince = -99f; tf.AirEnd = now; if (!tf.Home || tf.Front) tf.OrderedAt = -99f; foreach (var u in tf.Units) { airUp.Remove(u); airPos.Remove(u); } S(b, "air_alert_over"); continue;
                }
                if (near >= PlaneNear || now - tf.AirEnd < tf.AirPause || Flat(p, b.Spawn) < 100f) continue;
                tf.AirSince = now; S(b, "air_alert"); if (alertLogs++ < 80) Log($"bot {b.Uid} t={now - b.BattleAt:0}: enemy plane {near:0} away: AA {string.Join(",", tf.Units)} sets up{(tf.Units.Any(Aboard) ? ", squads get out" : "")}"); SetUp(bus, b, tf, now);
            }
        }
        catch (Exception e) { airOff = true; airUp.Clear(); foreach (var tf in b.Forces) tf.AirSince = -99f; Log("AA does not set up for planes any more: " + (e.InnerException ?? e)); }
    }
    static void SetUp(EcsEventBus bus, Bot b, TaskForce tf, float now)
    {
        var radar = new List<int>();
        foreach (var u in tf.Units)
        {
            if (!b.Units.TryGetValue(u, out var role) || b.Retreating.ContainsKey(u) || role is Role.Heli or Role.Air) continue;
            if (aboard.TryGetValue(u, out int car))
            {
                if (b.Retreating.ContainsKey(car) || b.UnloadAt.TryGetValue(car, out float last) && now - last < 10f) continue; b.UnloadAt[car] = now; b.DropAt.Remove(car); Halt(car);
                bus.Commands.UnloadCommand.Invoke(new UnloadCommandData { UnitsList = Ints(new List<int> { car }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
                S(b, "air_alert_get_out"); continue;
            }
            var p = PosOf(u); if (p == Vector3.zero) continue; bool foot = b.Infantry.Contains(u); if (foot && (role != Role.AA || HopEnemy(b, p, now) < 500f)) { airUp.Remove(u); continue; }
            if (foot) { airUp.Add(u); hops.Remove(u); } bool moves = !airPos.TryGetValue(u, out var was) || Flat(was, p) > 3f; airPos[u] = p; if (moves && !(tf.Home && !foot && !tf.Front) && !garrisoned.Contains(u)) { Halt(u); S(b, "air_alert_halt"); }
            if (!foot && radars.TryGetValue(u, out var r) && !r.on && !r.asked && !moves && !b.RadarDry.Contains(u) && now - tf.AirAsk > 4f) radar.Add(u);
            if (!foot && role == Role.AA) { S(b, "air_alert_vehicle_seconds"); if (!radars.TryGetValue(u, out var q) || q.on) S(b, "air_alert_vehicle_ready"); }
        }
        if (radar.Count > 0) { tf.AirAsk = now; Radar(bus, b, radar, true); }
    }
}
