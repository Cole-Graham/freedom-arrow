// FA Commander: a vehicle on its way to the repair that drives at the enemy instead. Osama 30 Dec 2026, watching fight 10362721: "I just watched deepseek charge a half health tank into the enemy just drove up to them", "and died". The tank
// (T-80BVM, 43 %) had its order: 350 backwards, then to the dump behind it. It stood 9 s and drove 328 forward, at full speed, at the anti-tank teams in front of it. In six matches 7 of 225 tanks did that, 6 were lost. What moved them is not
// known: nothing in the log says it. So this looks at the way and not at the cause (Virgil V429, V431): every 2 s, is it nearer to a known enemy than when it left, and not nearer to its dump? Then everything it holds is taken from it and it gets
// a plain drive to the dump. The line says the order it was really carrying out, which is what we want to know. No hook. Counters: repair_wrong_way, repair_wrong_way_halt, repair_back_water, repair_back_turned
// It touches only a vehicle on its own way to the repair (the fixed code's trip), never one that is not, and no order of the general's to a group. Three times within 60 s and it stops: the vehicle halts where it is, with smoke, for 60 s (V438)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    const float WrongBy = 60f, WrongEvery = 6f, HaltFor = 60f; const int WrongMost = 3;
    static readonly Dictionary<int, (Vector3 at, float foe, float dump, float asked)> tripFrom = new(); static int tripLogs;
    static readonly Dictionary<int, List<float>> wrongs = new(); static readonly Dictionary<int, float> tripHalt = new();   // when it was turned round; halted until
    // the last drive one of our own rules gave a vehicle on such a trip: which rule, when, where to. None: the game itself or an order from before
    static readonly Dictionary<int, (string by, float at, Vector3 to)> tripDrive = new();
    static void TripDriven(Il2CppSystem.Collections.Generic.IReadOnlyList<int> list, Vector3 to, string by)
    {
        if (tripFrom.Count == 0) return; var l = list?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null) for (int i = 0; i < l.Count; i++) if (tripFrom.ContainsKey(l[i])) tripDrive[l[i]] = (by, Time.unscaledTime, to);
    }
    // how far a unit on such a trip has come since the last look (Retreats, every 2 s); -1: the first look, or a place that is not known
    static readonly Dictionary<int, (Vector3 at, float t)> tripSeen = new(); static int nothingLogs;
    static float TripMoved(int u, Vector3 pos, float now)
    {
        if (pos == Vector3.zero) return -1f; float d = tripSeen.TryGetValue(u, out var w) && now - w.t < 6f ? Flat(w.at, pos) : -1f; tripSeen[u] = (pos, now); return d;
    }
    static bool WatchStands(Bot b) => AiRules.WatchStands.On(b.Group.Plus) && Tune.WatchStands.For(b.Uid) >= 0.5f;
    static float GunBack(Bot b, int u) => AiRules.GunsApart.On(b.Group.Plus) && Tune.GunBack.For(b.Uid) != 0f && BigGun(b, u) ? AiGuns.BackWithin(Tune.GunBack.For(b.Uid)) : 1200f;
    // log only: a minute at a dump that has supply, and nothing came. The game gives nothing to a unit that aims, drives or is under stress (SupplySystem.InternalUpdate). In match 10378966 two M270 stood at one dump for 20 minutes and more that way,
    // with 33 % of their rockets; the log could not say why (Virgil V970 d)
    // Only for the general's team: the ordinary bots run nothing of this. What the game itself says of the dump it was sent to (is it still there, its supply, its reach), not our list of dumps, and the order the unit carries
    static readonly Dictionary<int, Il2CppDefaultEcs.Entity> tripDump = new();
    static void NothingLoaded(Bot b, int u, Role role, Vector3 pos, Vector3 rat, float moved, float ammo, float health, float now)
    {
        if (!AiRules.WatchStands.On(b.Group.Plus)) return; S(b, "nothing_loaded_" + role.ToString().ToLowerInvariant()); if (!Few(nothingLogs++, 60)) return;
        static string Try(Func<string> f) { try { return f(); } catch (Exception x) { return "not readable (" + (x.InnerException ?? x).Message + ")"; } }
        string state = Try(() => entByUid.TryGetValue(u, out var e) && e.IsAlive ? $"aims {(Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem.IsAiming(ref e) ? "yes" : "no")}, under stress {(Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem.IsStressed(ref e) ? "yes" : "no")}" : "the unit is not found");
        string dump = Try(() =>
        {
            if (!tripDump.TryGetValue(u, out var d)) return "it was sent to no dump, only to a place"; if (!d.IsAlive) return "the dump it was sent to is GONE"; if (!d.Has<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent>()) return "the dump it was sent to has no supply any more";
            float R(string n) => NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent, float>(d, n); bool Y(string n) => NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent, bool>(d, n); var at = NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(d, "Position");
            return $"its dump in the game: {R("_currentPoints"):0} kg, {2f * Flat(at, pos):0} m away, reach {2f * R("SupplyRadius"):0} m, {(Y("CanResupply") ? "gives ammunition" : "gives NO ammunition")}, helps allies {(Y("CanHelpAllies") ? "yes" : "no")}";
        });
        var near = caches.Where(c => Flat(c.at, pos) < 300f).OrderBy(c => Flat(c.at, pos)).Take(3).Select(c => $"{c.kg:0} kg {2f * Flat(c.at, pos):0} m away");
        Log($"NOTHING LOADED bot {b.Uid} t={now - b.BattleAt:0}: {role} {u} ({health:P0} health{(ammo is >= 0f and < 100f ? $", {ammo:0} % ammunition" : "")}), {2f * Flat(pos, rat):0} m from the place it was sent to, {(moved < 0f ? "movement not known" : moved < AiGuns.Still ? "stands" : "on the move")}, {state}; {dump}; it carries out {OrderOf(u)}; on our list near it: {string.Join(", ", near.DefaultIfEmpty("none"))}");
    }
    static void TripOver(int u) { tripSeen.Remove(u); tripDump.Remove(u); tripFrom.Remove(u); wrongs.Remove(u); tripHalt.Remove(u); tripDrive.Remove(u); }
    // living ground enemies the side saw in the last 45 s
    static float NearestFoe(Bot b, Vector3 p, float now) => Known2(b).Where(e => now - e.T < 45f && e.Type is not (8 or 16)).Select(e => Flat(e.At, p)).DefaultIfEmpty(9999f).Min();
    // true: it was going wrong and has a new order. pos: where it is, rat: its dump
    static bool WrongWay(EcsEventBus bus, Bot b, int u, Role role, Vector3 pos, Vector3 rat, float since, bool rearm, float health, float now)
    {
        if (!AiRules.RepairWatch.On(b.Group.Plus) || role == Role.Heli || pos == Vector3.zero || Locked(u)) return false;
        bool again = false; if (tripHalt.TryGetValue(u, out float until)) { if (now < until) return true; tripHalt.Remove(u); wrongs.Remove(u); again = true; }
        float foe = NearestFoe(b, pos, now), dump = Flat(pos, rat); if (!tripFrom.TryGetValue(u, out var t)) { tripFrom[u] = (pos, foe, dump, -99f); return false; }
        // measured against the enemies known now, from where it left and from where it is: a new enemy in front is not a wrong way
        float then = NearestFoe(b, t.at, now); if (!again && (foe > 1200f || then - foe < WrongBy || dump < t.dump - 20f || Flat(pos, t.at) < WrongBy || now - t.asked < WrongEvery)) return false;
        string doing = OrderOf(u), who = tripDrive.TryGetValue(u, out var o) && o.at >= since ? $"our last drive: {o.by}, {now - o.at:0} s ago, to {Flat(o.to, pos):0} from here" : "no drive of ours since the order", to = "", head = $"bot {b.Uid} t={now - b.BattleAt:0}: {role} {u} ({health:P0} health) on its way to the repair ";
        var w = wrongs.TryGetValue(u, out var l) ? l : wrongs[u] = new(); w.RemoveAll(x => now - x > 60f); ClearOrders(u);
        if (!again && w.Count >= WrongMost)
        {   // turned round again and again it does not drive either
            tripHalt[u] = now + HaltFor; b.RetreatSmoke.Remove(u); string smoke = RetreatSmoke(bus, b, u, role, now); S(b, "repair_wrong_way_halt"); if (Few(tripLogs++, 80)) Log(head + $"was turned round {w.Count} times in 60 s and still drives at the enemy, {foe:0} from one; it was carrying out {doing}; {who}: it halts here for {HaltFor:0} s{smoke}"); return true;
        }
        if (!again) w.Add(now); depotGo.Add(u); depotPlain.Add(u); try { to = SendToDepot(bus, b, u, since, rearm); } finally { depotGo.Remove(u); depotPlain.Remove(u); }
        tripFrom[u] = (again ? pos : t.at, foe, again ? dump : t.dump, now);   // SendToDepot took it off: the way is measured from the first order on
        S(b, again ? "repair_after_halt" : "repair_wrong_way"); if (Few(tripLogs++, 80)) Log(head + (again ? $"halted for {HaltFor:0} s, {foe:0} from an enemy: drives on to {to}" : $"drives at the enemy: {then:0} from one when it left, {foe:0} now, dump {t.dump:0} -> {dump:0}, {now - since:0} s after the order, it was carrying out {doing}; {who}: all orders taken ({w.Count} of {WrongMost} in 60 s), plain drive to {to}")); return true;
    }
    // the way back, not into water nor through it: straight first, then up to 60 degrees to either side; zero = none
    static Vector3 BackOut(Bot b, Vector3 at, Vector3 way)
    {
        if (!AiRules.RepairWatch.On(b.Group.Plus)) return at + way;
        foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f }) { var to = at + Quaternion.Euler(0f, turn, 0f) * way; if (CrossesWater(at, to)) continue; if (turn != 0f) S(b, "repair_back_turned"); return to; }
        S(b, "repair_back_water"); return Vector3.zero;
    }
    // how far a vehicle backs away before it turns (Virgil V471, 30 Dec 2026). Ten matches: of the tanks with 15 to 20 km/h in reverse 45 % were lost within 2 min of the order, at 25 km/h 24 %, at 30 to 40 km/h 17 %: 350 takes a T-72B3 almost
    // 3 min. So a slow one backs only till its smoke is out (back_leg_seconds of its own reverse speed; 1 unit = 2 m), then it turns and drives forward to the dump. Counters: back_leg_full / back_leg_short, and ..._lost within 2 min
    static readonly Dictionary<int, (float at, string kind)> legs = new();
    static bool ShortLeg(Bot b, int u, out float kmh) { kmh = AiFacts.Reverse(unitIdOf.GetValueOrDefault(u)); return AiRules.BackLeg.On(b.Group.Plus) && Tune.BackLegSeconds.For(b.Uid) > 0f && kmh > 0f && kmh < Tune.BackLegFast.For(b.Uid); }
    static float BackLeg(Bot b, int u) => ShortLeg(b, u, out float kmh) ? Mathf.Clamp(kmh / 3.6f * Tune.BackLegSeconds.For(b.Uid) / 2f, 8f, 350f) : 350f;
    static void LegTaken(Bot b, int u, float now) { string kind = ShortLeg(b, u, out _) ? "back_leg_short" : "back_leg_full"; legs[u] = (now, kind); S(b, kind); }
    static void LegGone(Bot b, int u, float now) { if (legs.Remove(u, out var l) && now - l.at < 120f) S(b, l.kind + "_lost"); }
    static bool ordersUnread;
    static Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent OrdersOf(int u) => ordersUnread || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>() ? null : NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e);
    // the order a unit is carrying out by the game's own name, and how many wait behind it
    static string OrderOf(int u)
    {
        try { var cc = OrdersOf(u); if (cc == null) return "an order that cannot be read"; var cur = cc._currentCommand; if (cur == null) return $"nothing (+{cc.Commands.Count})"; var mv = cur.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.BaseMoveCommand>(); return $"{cur.Cast<Il2CppSystem.Object>().GetIl2CppType().Name}{(mv == null ? "" : $" to ({mv.TargetPosition.x:0}, {mv.TargetPosition.z:0}), {Flat(mv.TargetPosition, PosOf(u)):0} from here")}{(cur.MoveComplexInterruption ? ", of a group drive" : "")}{(cur.IsRemoteCommand ? ", from another PC" : "")} (+{cc.Commands.Count})"; }
        catch (Exception x) { ordersUnread = true; Log("orders of a unit not readable: " + (x.InnerException ?? x).Message); return "an order that cannot be read"; }
    }
    // everything a unit was told, as in Resupply(); the next order starts from nothing
    static void ClearOrders(int u)
    {
        if (HeldOne(u)) return;
        try { var cc = OrdersOf(u); if (cc == null) return; if (AiRules.LeaveGroupDrive.On(plusNow)) LeaveWay(theBus, u); var e = entByUid[u]; var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null; }
        catch (Exception x) { ordersUnread = true; Log("orders of a unit cannot be taken from it: " + (x.InnerException ?? x).Message); }
    }
}
