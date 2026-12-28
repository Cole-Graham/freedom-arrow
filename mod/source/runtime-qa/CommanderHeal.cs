// FA Commander, the LLM's team: squads that hold a zone heal there (hold_heal; Virgil, NOTE192, 28 Dec 2026). Two orders of Osama meet: of 27 December "they need to smoke and run to reapir" (every squad at 60 % health) and of 28 December, after
// a zone was lost empty, "him running is causing him to lose his units". In 107 matches 1.9 squads a match left a zone their group held to heal. With the number on they stay; a loaded truck comes to the zone and they go to its dump there.
// He decides whether it is switched on. No hook. Counters: hold_heal_asked, hold_heal_truck_sent, hold_heal_truck_arrived, hold_heal_no_truck, hold_heal_truck_lost
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace FreedomArrow;

static partial class Commander
{
    const float HealNear = 400f;   // a dump this near to the zone is "in" it
    // the zone of ours this squad holds by his order: its post, or the zone of its group when it is there
    static Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone.ObjectiveZoneScript HeldZone(Bot b, int u, float now)
    {
        var g = b.Army.G[b.Army.Of(u)]; int id = b.Army.G.Where(x => x.Post.ContainsKey(u)).Select(x => x.Post[u]).DefaultIfEmpty(HoldsOurs(b, g, now) ? g.Command.Zone : -1).First(); if (id < 0) return null;
        var z = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id); return z != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid && Flat(PosOf(u), z.transform.position) < 700f ? z : null;
    }
    // true: it stays where it is, a truck is asked for. False: not such a squad, or there is a dump at its zone (it goes to the nearest one, that is this)
    static bool HealsInZone(Bot b, int u, float now)
    {
        if (!AiRules.HoldersHealThere.On(b.Group.Plus) || Tune.HoldHeal.For(b.Uid) < 0.5f || HeldZone(b, u, now) is not { } z) return false; var at = z.transform.position;
        if (Dumps(b).Any(c => c.kg >= 100f && Flat(c.at, at) < HealNear)) return false; int id = z.Data.UID; if (now - b.HealAsk.GetValueOrDefault(id, -999f) > 60f) S(b, "hold_heal_asked"); b.HealAsk[id] = now; return true;
    }
    // one loaded truck for each zone that asked in the last 30 s, the nearest one. The way there has the rules of every truck: known enemies within 800 of it, and it waits further back
    static void HealTrucks(Bot b, List<int> trucks, bool known, float now)
    {
        foreach (int t in b.HealTruck.Keys.Where(t => !trucks.Contains(t) || now - b.HealAsk.GetValueOrDefault(b.HealTruck[t].zone, -999f) > 90f).ToList()) { if (!trucks.Contains(t)) S(b, "hold_heal_truck_lost"); b.HealTruck.Remove(t); }
        foreach (var (id, asked) in b.HealAsk.ToList())
        {
            if (now - asked > 30f || b.HealTruck.Values.Any(q => q.zone == id)) continue; var z = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id); if (z == null) continue; var p = z.transform.position;
            int t = trucks.Where(t => !b.HealTruck.ContainsKey(t) && !b.DroppedAt.ContainsKey(t) && (!known || cargoKg.GetValueOrDefault(t) >= MinCargo)).OrderBy(t => Flat(PosOf(t), p)).FirstOrDefault();
            if (t == 0) { if (now - b.HealTold.GetValueOrDefault(id, -999f) > 90f) { b.HealTold[id] = now; S(b, "hold_heal_no_truck"); llm?.Tell($"hurt squads hold {z.Data.HUDText} and stay; bot {b.Uid} has no loaded supply truck to send them"); } continue; }
            var way = b.Spawn - p; way.y = 0f; var to = DepotSpot(p + way.normalized * 80f, b.Spawn, out string where); b.HealTruck[t] = (id, to); S(b, "hold_heal_truck_sent");
            if (Few(supDropLogs++, 40)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: supply truck {t} goes to {z.Data.HUDText} for the hurt squads there, {where}, {Flat(PosOf(t), to):0} away");
        }
    }
}
