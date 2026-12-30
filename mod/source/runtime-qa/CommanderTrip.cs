// FA Commander: a vehicle on its way to the repair that drives at the enemy instead. Osama 30 Dec 2026, watching fight 10362721: "I just watched deepseek charge a half health tank into the enemy just drove up to them", "and died". The tank
// (T-80BVM, 43 %) had its order: 350 backwards, then to the dump behind it. It stood 9 s and drove 328 forward, at full speed, at the anti-tank teams in front of it. In six matches 7 of 225 tanks did that, 6 were lost. What moved them is not
// known: nothing in the log says it. So this looks at the way and not at the cause (Virgil V429, V431): every 2 s, is it nearer to a known enemy than when it left, and not nearer to its dump? Then everything it holds is taken from it and it gets
// a plain drive to the dump. The line says the order it was really carrying out, which is what we want to know. No hook. Counters: repair_wrong_way, repair_back_water, repair_back_turned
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
    const float WrongBy = 60f, WrongEvery = 6f;
    static readonly Dictionary<int, (Vector3 at, float foe, float dump, float asked)> tripFrom = new(); static int tripLogs;
    // living ground enemies the side saw in the last 45 s
    static float NearestFoe(Bot b, Vector3 p, float now) => Known2(b).Where(e => now - e.T < 45f && e.Type is not (8 or 16)).Select(e => Flat(e.At, p)).DefaultIfEmpty(9999f).Min();
    // true: it was going wrong and has a new order. pos: where it is, rat: its dump
    static bool WrongWay(EcsEventBus bus, Bot b, int u, Role role, Vector3 pos, Vector3 rat, float since, bool rearm, float health, float now)
    {
        if (!AiRules.RepairWatch.On(b.Group.Plus) || role == Role.Heli || pos == Vector3.zero || Locked(u)) return false;
        float foe = NearestFoe(b, pos, now), dump = Flat(pos, rat); if (!tripFrom.TryGetValue(u, out var t)) { tripFrom[u] = (pos, foe, dump, -99f); return false; }
        // measured against the enemies known now, from where it left and from where it is: a new enemy in front is not a wrong way
        float then = NearestFoe(b, t.at, now); if (foe > 1200f || then - foe < WrongBy || dump < t.dump - 20f || Flat(pos, t.at) < WrongBy || now - t.asked < WrongEvery) return false;
        string doing = OrderOf(u), to; ClearOrders(u); depotGo.Add(u); depotPlain.Add(u); try { to = SendToDepot(bus, b, u, since, rearm); } finally { depotGo.Remove(u); depotPlain.Remove(u); }
        tripFrom[u] = (t.at, t.foe, t.dump, now);   // SendToDepot took it off: the way is measured from the first order on
        S(b, "repair_wrong_way"); if (Few(tripLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {role} {u} ({health:P0} health) on its way to the repair drives at the enemy: {then:0} from one when it left, {foe:0} now, dump {t.dump:0} -> {dump:0}, {now - since:0} s after the order, it was carrying out {doing}: all orders taken, plain drive to {to}"); return true;
    }
    // the way back, not into water nor through it: straight first, then up to 60 degrees to either side; zero = none
    static Vector3 BackOut(Bot b, Vector3 at, Vector3 way)
    {
        if (!AiRules.RepairWatch.On(b.Group.Plus)) return at + way;
        foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f }) { var to = at + Quaternion.Euler(0f, turn, 0f) * way; if (CrossesWater(at, to)) continue; if (turn != 0f) S(b, "repair_back_turned"); return to; }
        S(b, "repair_back_water"); return Vector3.zero;
    }
    static bool ordersUnread;
    static Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent OrdersOf(int u) => ordersUnread || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>() ? null : NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e);
    // the order a unit is carrying out by the game's own name, and how many wait behind it
    static string OrderOf(int u)
    {
        try { var cc = OrdersOf(u); if (cc == null) return "an order that cannot be read"; var cur = cc._currentCommand; return $"{(cur == null ? "nothing" : cur.Cast<Il2CppSystem.Object>().GetIl2CppType().Name)} (+{cc.Commands.Count})"; }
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
