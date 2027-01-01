// FA Commander, the LLM's team only: the two smoke jobs of the mortars (Osama 31 Dec 2026, 21:11: "the mortar should try to smoke retreating vehicles and enemy atgm positions"; 21:17: "you smoke the enemy not in between"; 21:18: "Or you can smoke ON
// the retreating vehicle"; Virgil V785, V787, V789). A cloud lies ON a known enemy or ON the vehicle that goes back, never in between. Every second:
//  - retreat_mortar_smoke: a tank or IFV of ours has been sent back (to the repair, or it saves itself) with a known enemy within 1,200. One or two known enemies can hurt it: smoke on the dearest of them. More than two, or the shooter is not known, or no
//    mortar reaches it: smoke on the vehicle, where it will be when the cloud stands. Vehicles without smoke of their own first. Its way back is not touched (Osama 20:57)
//  - atgm_smoke: a known anti-tank team, seen in the last 40 s, that has a vehicle of ours within its reach: smoke on it, at any time, also in a fight; smoke_most missions a minute for a bot, and no second cloud on a place where one stands
//  - the mortar's jobs in this order: a vehicle going back, an anti-tank team, smoke before an attack (CommanderAdvance.cs), explosive shells on infantry (MortarInfantry). Out of smoke shells: it goes for ammunition at once, whatever else it has left
//  - both numbers 0 (today): nothing is ordered, it is only counted what would have been done and what stood in the way
// His own word beats it: he sets the rule "mortar_smoke" aside (AiWord.cs). None of our rules orders a vehicle to fire at a place under smoke, only his own "attack" does; what the game's fire control does by itself is not ours.
// Log: FA_COMMANDER "... smoke on ...". Counters: back_smoke, back_smoke_enemy / _self, back_smoke_lives, back_smoke_lost, back_smoke_no_<why>; atgm_smoke, atgm_smoke_no_<why>; smoke_behind_fire; smoke_rearm. No hook. One fault turns it off for the match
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
    static readonly List<(Vector3 at, float stands, string side, int bot, bool back)> clouds = new();                    // every smoke mission of ours: where, when it stands
    static readonly Dictionary<int, (float since, bool done)> backSmoke = new();                                         // vehicle -> the way back it was looked at for
    static readonly Dictionary<int, (float at, int bot)> backWatch = new(); static readonly Dictionary<int, float> atgmSaid = new(), smokeDry = new(); static int smokeLogs; static bool smokeOff; static float smokeBattle = -1f;
    static bool UnderCloud(string side, Vector3 at, float now) => clouds.Any(c => c.side == side && now < c.stands + AiAdvance.SmokeStands && Flat(c.at, at) < 50f);
    static void SmokeJobs(EcsEventBus bus, Bot b, float now)
    {
        if (smokeOff || !AiRules.MortarSmoke.On(b.Group.Plus)) return; if (smokeBattle != b.BattleAt) { smokeBattle = b.BattleAt; clouds.Clear(); backSmoke.Clear(); backWatch.Clear(); atgmSaid.Clear(); smokeDry.Clear(); }
        try
        {
            clouds.RemoveAll(c => now > c.stands + AiAdvance.SmokeStands); foreach (var k in backWatch.Where(k => k.Value.bot == b.Uid && now - k.Value.at >= 60f).Select(k => k.Key).ToList()) { backWatch.Remove(k); S(b, b.Units.ContainsKey(k) ? "back_smoke_lives" : "back_smoke_lost"); }
            if ((Tune.RetreatMortarSmoke.For(b.Uid) >= 0.5f || Tune.AtgmSmoke.For(b.Uid) >= 0.5f) && AsideBot("mortar_smoke", b, "laid smoke with a mortar")) return; BackSmoke(bus, b, now); AtgmSmoke(bus, b, now); SmokeSupply(bus, b, now);
        }
        catch (Exception e) { smokeOff = true; Log("mortars lay no smoke in this match: " + (e.InnerException ?? e).Message); }
    }
    static void BackSmoke(EcsEventBus bus, Bot b, float now)
    {
        bool on = Tune.RetreatMortarSmoke.For(b.Uid) >= 0.5f; foreach (var k in backSmoke.Keys.Where(k => b.Units.ContainsKey(k) && !b.Retreating.ContainsKey(k) && !saving.ContainsKey(k)).ToList()) backSmoke.Remove(k);
        var l = b.Units.Where(k => k.Value is Role.Armor or Role.Ifv).Select(k => (u: k.Key, since: b.Retreating.TryGetValue(k.Key, out float r) && !(b.Rearming.Contains(k.Key) && b.Hp.GetValueOrDefault(k.Key, 1f) > 0.6f) ? r : saving.TryGetValue(k.Key, out var s) ? s.At : -1f)).Where(x => x.since >= 0f && now - x.since < 15f && !(backSmoke.TryGetValue(x.u, out var d) && (d.done || d.since == x.since && !on))).ToList();
        foreach (var (u, since) in l.OrderBy(x => b.RetreatSmoke.TryGetValue(x.u, out var s) && !s.how.Contains("no charge") ? 1 : 0))
        {
            var p = PosOf(u); if (p == Vector3.zero) continue; var known = Known2(b).Where(e => now - e.T < 45f && e.Type is not (8 or 16) && Flat(e.At, p) < 1200f).ToList(); bool first = !backSmoke.ContainsKey(u); if (known.Count == 0) continue; if (first) { S(b, "back_smoke"); backSmoke[u] = (since, false); }
            // who can hurt it: the weapons that aim at it and go through its armour; none read: tanks, IFVs and anti-tank teams that are near
            var aims = dangers.TryGetValue(u, out var aim) ? aim.Select(x => known.OrderBy(e => Flat(e.At, x.From)).First()).Distinct().ToList() : new List<Seen>(); var hurts = aims.Count > 0 ? aims : known.Where(e => e.Role is AiUnit.Tank or AiUnit.ATGMInf or AiUnit.IFV && Flat(e.At, p) < 900f).ToList();
            bool self = aims.Count == 0 || hurts.Count > 2; var foe = hurts.OrderByDescending(e => e.Cost).FirstOrDefault(); var tube = self ? default : GunFor(bus, b, foe.At, now, true); if (!self && (tube.ready < 0f || tube.ready > 5f)) self = true;
            Vector3 at = self ? p : foe.At; if (self)
            {   // where it will be when the cloud stands: it reverses away from the nearest one
                tube = GunFor(bus, b, p, now, true); var away = p - known.OrderBy(e => Flat(e.At, p)).First().At; away.y = 0f; float way = Math.Min(AiFacts.Reverse(unitIdOf.GetValueOrDefault(u)) / 3.6f / 2f * Math.Max(0f, tube.land), 350f); at = p + away.normalized * way;
            }
            string no = tube.ready < 0f ? tube.why.StartsWith("out of range") ? "range" : "mortar" : tube.ready > 5f ? "reloading" : UnderCloud(b.Side, at, now) ? "cloud" : ""; if (no != "") { if (first) S(b, "back_smoke_no_" + no); if (no == "cloud" || !on) backSmoke[u] = (since, true); continue; }
            if (!on) { backSmoke[u] = (since, true); S(b, self ? "back_smoke_could_self" : "back_smoke_could_enemy"); continue; } if (tube.ready > 0f) continue;
            Cloud(bus, b, tube, at, now, true, $"{b.Units[u]} {u} ({b.Hp.GetValueOrDefault(u, 1f):P0} health) goes back: smoke on {(self ? "itself" : $"the {KindName(foe)} that can hurt it")}, {now - since:0} s after the order"); backSmoke[u] = (since, true); backWatch[u] = (now, b.Uid); S(b, self ? "back_smoke_self" : "back_smoke_enemy");
        }
    }
    static void AtgmSmoke(EcsEventBus bus, Bot b, float now)
    {
        bool on = Tune.AtgmSmoke.For(b.Uid) >= 0.5f; var cars = b.Units.Where(k => k.Value is Role.Armor or Role.Ifv).Select(k => PosOf(k.Key)).Where(p => p != Vector3.zero).ToList(); if (cars.Count == 0) return;
        foreach (var e in Known2(b).Where(e => now - e.T < 40f && e.Role == AiUnit.ATGMInf).OrderByDescending(e => e.Cost))
        {
            float reach = AiFacts.AtRange(unitIdOf.GetValueOrDefault(e.Uid)); if (reach < 300f) reach = 750f; if (!cars.Any(p => Flat(p, e.At) < reach) || UnderCloud(b.Side, e.At, now)) continue; bool said = now - atgmSaid.GetValueOrDefault(e.Uid, -99f) < 60f;
            var tube = GunFor(bus, b, e.At, now, true); string no = tube.ready < 0f ? tube.why.StartsWith("out of range") ? "range" : "mortar" : tube.ready > 0f ? "reloading" : clouds.Count(c => c.bot == b.Uid && !c.back && now - (c.stands - 20f) < 60f) >= Tune.SmokeMost.For(b.Uid) ? "most" : "";
            if (!said) { S(b, "atgm_smoke"); atgmSaid[e.Uid] = now; if (no != "") S(b, "atgm_smoke_no_" + no); else if (!on) S(b, "atgm_smoke_could"); } if (!on || no != "") continue;
            Cloud(bus, b, tube, e.At, now, false, $"smoke on a known anti-tank team, seen {now - e.T:0} s ago, {cars.Min(p => Flat(p, e.At)):0} from the nearest vehicle"); S(b, "atgm_smoke_laid");
        }
    }
    static void Cloud(EcsEventBus bus, Bot b, (float ready, float land, string why, Bot bot, int gun) tube, Vector3 at, float now, bool back, string what)
    {
        if (!SmokeShells(bus, tube.bot, tube.gun, at, now)) return; clouds.Add((at, now + tube.land, b.Side, b.Uid, back));
        // the price: vehicles of ours that see a target there right now lose it
        if (b.Units.Any(k => k.Value is Role.Armor or Role.Ifv && PosOf(k.Key) is var p && p != Vector3.zero && !b.Retreating.ContainsKey(k.Key) && Flat(p, at) < AiFacts.GroundRange(unitIdOf.GetValueOrDefault(k.Key)))) S(b, "smoke_behind_fire");
        if (Few(smokeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {what}; mortar {tube.gun} of bot {tube.bot.Uid}, {Flat(PosOf(tube.gun), at):0} away, {SmokeRounds(bus, tube.gun)} smoke shells left");
    }
    // the last smoke shell is gone: for ammunition at once. Only mortars that had some; looked at every 10 s
    static readonly HashSet<int> hadSmoke = new();
    static void SmokeSupply(EcsEventBus bus, Bot b, float now)
    {
        if (Tune.RetreatMortarSmoke.For(b.Uid) < 0.5f && Tune.AtgmSmoke.For(b.Uid) < 0.5f && Tune.AdvanceSmoke.For(b.Uid) < 0.5f) return;
        foreach (var u in b.Mortars.Where(b.Units.ContainsKey).ToList())
        {
            if (b.Retreating.ContainsKey(u) || Locked(u) || now - smokeDry.GetValueOrDefault(u, -99f) < 10f) continue; smokeDry[u] = now; int n = SmokeRounds(bus, u); if (n > 0) { hadSmoke.Add(u); continue; } if (!hadSmoke.Contains(u) || !CachesKnown || Dumps(b).Sum(c => c.kg) < 300f || now - gunFired.GetValueOrDefault(u, -99f) < 30f) continue;
            string to = SendToDepot(bus, b, u, now, true); S(b, "smoke_rearm"); if (Few(smokeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: mortar {u} has no smoke shells left: re-arms at {to}");
        }
    }
}
