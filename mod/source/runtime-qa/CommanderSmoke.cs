// FA Commander, the LLM's team only: the two smoke jobs of the mortars (Osama 31 Dec 2026, 21:11: "the mortar should try to smoke retreating vehicles and enemy atgm positions"; 21:17: "you smoke the enemy not in between"; 21:18: "Or you can smoke ON
// the retreating vehicle"; Virgil V785, V787, V789). A cloud lies ON a known enemy or ON the vehicle that goes back, never in between. Every second:
//  - retreat_mortar_smoke: a tank or IFV of ours has been sent back (to the repair, or it saves itself) with a known enemy within 1,200. One or two known enemies can hurt it: smoke on the dearest of them. More than two, or the shooter is not known, or no
//    mortar reaches it: smoke on the vehicle, where it will be when the cloud stands. Vehicles without smoke of their own first. Its way back is not touched (Osama 20:57)
//  - atgm_smoke: a known anti-tank team, seen in the last 40 s, that has a vehicle of ours within its reach: smoke on it, at any time, also in a fight
//  - little smoke (Osama 21:21: "He doesn't need much smoke, just a little. Because he needs mind his ammo count"; Virgil V790): one cloud for one cause, never a second one for the same way back or the same team, none where one stands, smoke_most clouds a
//    minute for a bot, both jobs together; the smoke before a wave has its own limit, one for a push (V799). The dearest of the vehicles that go back at the same time comes first; those under smoke_back_worth points get none. One job is one short salvo of the game (21:24: "the smallest salvo is usually enough"), 3 shells, 4 from the CS-SM8; every shell makes a whole cloud,
//    radius 50 units = 100 m, so 200 m wide, for 60 s. smoke_rounds cuts it after so many shells (V792: 3). The last smoke_keep shells of a mortar are for vehicles that go back
//  - the mortar's jobs in this order: a vehicle that an anti-tank missile has just hit (smoke_hit, CommanderHitSmoke.cs), a vehicle going back, an anti-tank team, smoke before an attack (CommanderAdvance.cs), explosive shells on infantry (MortarInfantry). Out of smoke shells: it goes for ammunition at once, whatever else it has left
//  - both numbers 0 (today): nothing is ordered, it is only counted what would have been done and what stood in the way
// His own word beats it: he sets the rule "mortar_smoke" aside (AiWord.cs). None of our rules orders a vehicle to fire at a place under smoke, only his own "attack" does; what the game's fire control does by itself is not ours.
// Log: FA_COMMANDER "... smoke on ...". Counters: back_smoke, back_smoke_enemy / _self, back_smoke_lives, back_smoke_lost, back_smoke_no_<why>; atgm_smoke, atgm_smoke_no_<why>, _most_back (the minute went to a vehicle going back); smoke_behind_fire; smoke_rearm; smoke_shells (shells that left a tube), smoke_not_fired. No hook. One fault turns it off for the match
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
    static readonly List<(Vector3 at, float stands, string side, int bot)> clouds = new();                    // every smoke mission of ours: where, when it stands
    static readonly Dictionary<int, (float since, bool done)> backSmoke = new();                                         // vehicle -> the way back it was looked at for
    static readonly Dictionary<int, (float at, int bot)> backWatch = new(); static readonly Dictionary<int, float> atgmSaid = new(), smokeDry = new(); static readonly List<(float at, int bot, string job, float cost)> smokeTimes = new(); /* every salvo ordered, or that would have been ordered while it is only counted */ static readonly HashSet<int> atgmDone = new(); static readonly Dictionary<int, (float at, int left, int bot, bool stopped)> smokeShots = new(); static int smokeLogs; static bool smokeOff; static float smokeBattle = -1f;
    static bool UnderCloud(string side, Vector3 at, float now) => clouds.Any(c => c.side == side && now < c.stands + AiAdvance.SmokeStands && Flat(c.at, at) < AiAdvance.CloudRadius);
    static void SmokeJobs(EcsEventBus bus, Bot b, float now)
    {
        if (smokeOff || !AiRules.MortarSmoke.On(b.Group.Plus)) return; if (smokeBattle != b.BattleAt) { smokeBattle = b.BattleAt; clouds.Clear(); backSmoke.Clear(); backWatch.Clear(); atgmSaid.Clear(); smokeDry.Clear(); atgmDone.Clear(); smokeShots.Clear(); smokeTimes.Clear(); smokeClock.Clear(); smokeGone.Clear(); }
        try
        {
            clouds.RemoveAll(c => now > c.stands + AiAdvance.SmokeStands); smokeTimes.RemoveAll(c => now - c.at >= 60f); foreach (var k in backWatch.Where(k => k.Value.bot == b.Uid && now - k.Value.at >= 60f).Select(k => k.Key).ToList()) { backWatch.Remove(k); S(b, b.Units.ContainsKey(k) ? "back_smoke_lives" : "back_smoke_lost"); }
            SmokeShots(bus, b, now); SmokeMinutes(bus, b, now);
            if ((Tune.RetreatMortarSmoke.For(b.Uid) >= 0.5f || Tune.AtgmSmoke.For(b.Uid) >= 0.5f || Tune.SmokeHit.For(b.Uid) >= 0.5f || Tune.AtgmAnswer.For(b.Uid) >= 0.5f) && AsideBot("mortar_smoke", b, "laid smoke with a mortar")) return; HitSmoke(bus, b, now); BackSmoke(bus, b, now); if (b == bots.FirstOrDefault(o => o.TeamUid == b.TeamUid && AiRules.AtgmAnswer.On(o.Group.Plus))) MissileAnswers(bus, b, now); if (Tune.AtgmAnswer.For(b.Uid) < 0.5f) AtgmSmoke(bus, b, now); SmokeSupply(bus, b, now);
        }
        catch (Exception e) { smokeOff = true; Log("mortars lay no smoke in this match: " + (e.InnerException ?? e).Message); }
    }
    static void BackSmoke(EcsEventBus bus, Bot b, float now)
    {
        bool on = Tune.RetreatMortarSmoke.For(b.Uid) >= 0.5f; foreach (var k in backSmoke.Keys.Where(k => b.Units.ContainsKey(k) && !b.Retreating.ContainsKey(k) && !saving.ContainsKey(k)).ToList()) backSmoke.Remove(k);
        var l = b.Units.Where(k => k.Value is Role.Armor or Role.Ifv).Select(k => (u: k.Key, since: b.Retreating.TryGetValue(k.Key, out float r) && !(b.Rearming.Contains(k.Key) && b.Hp.GetValueOrDefault(k.Key, 1f) > 0.6f) ? r : saving.TryGetValue(k.Key, out var s) ? s.At : -1f)).Where(x => x.since >= 0f && now - x.since < 15f && !(backSmoke.TryGetValue(x.u, out var d) && (d.done || d.since == x.since && !on))).ToList();
        float worth = Tune.SmokeBackWorth.For(b.Uid); foreach (var (u, since) in l.OrderByDescending(x => b.Value.GetValueOrDefault(x.u)).ThenBy(x => b.RetreatSmoke.TryGetValue(x.u, out var s) && !s.how.Contains("no charge") ? 1 : 0))
        {
            var p = PosOf(u); if (p == Vector3.zero) continue; var known = Known2(b).Where(e => now - e.T < 45f && e.Type is not (8 or 16) && Flat(e.At, p) < 1200f).ToList(); bool first = !backSmoke.ContainsKey(u); if (known.Count == 0) continue; if (first) { S(b, "back_smoke"); backSmoke[u] = (since, false); } if (b.Value.GetValueOrDefault(u) < worth) { if (first) S(b, "back_smoke_no_cheap"); backSmoke[u] = (since, true); continue; }
            // who can hurt it: the weapons that aim at it and go through its armour; none read: tanks, IFVs and anti-tank teams that are near
            var aims = dangers.TryGetValue(u, out var aim) ? aim.Select(x => known.OrderBy(e => Flat(e.At, x.From)).First()).Distinct().ToList() : new List<Seen>(); var hurts = aims.Count > 0 ? aims : known.Where(e => e.Role is AiUnit.Tank or AiUnit.ATGMInf or AiUnit.IFV && Flat(e.At, p) < 900f).ToList();
            bool self = aims.Count == 0 || hurts.Count > 2; var foe = hurts.OrderByDescending(e => e.Cost).FirstOrDefault(); var tube = self ? default : GunFor(bus, b, foe.At, now, true); if (!self && (tube.ready < 0f || tube.ready > 5f)) self = true;
            Vector3 at = self ? p : foe.At; if (self)
            {   // where it will be when the cloud stands: it reverses away from the nearest one
                tube = GunFor(bus, b, p, now, true); var away = p - known.OrderBy(e => Flat(e.At, p)).First().At; away.y = 0f; float way = Math.Min(AiFacts.Reverse(unitIdOf.GetValueOrDefault(u)) / 3.6f / 2f * Math.Max(0f, tube.land), 350f); at = p + away.normalized * way;
            }
            string no = tube.ready < 0f ? tube.why.StartsWith("out of range") ? "range" : "mortar" : tube.ready > 5f ? "reloading" : UnderCloud(b.Side, at, now) ? "cloud" : SmokeMany(b, now) ? "most" : ""; if (no != "") { if (first) { S(b, "back_smoke_no_" + no); if (no == "most") { float took = smokeTimes.Where(c => c.bot == b.Uid && c.job == "back").Select(c => c.cost).DefaultIfEmpty(-1f).Min(); S(b, took < 0f ? "back_smoke_no_most_team" : took < b.Value.GetValueOrDefault(u) ? "back_smoke_no_most_cheaper_took" : "back_smoke_no_most_dearer_took"); } if (no == "mortar" && smokeGone.GetValueOrDefault(b.Uid)) S(b, "smoke_job_mortar_away"); } if (no == "cloud" || !on) backSmoke[u] = (since, true); continue; }
            if (!on) { backSmoke[u] = (since, true); S(b, self ? "back_smoke_could_self" : "back_smoke_could_enemy"); smokeTimes.Add((now, b.Uid, "back", b.Value.GetValueOrDefault(u))); continue; } if (tube.ready > 0f) continue;
            Cloud(bus, b, tube, at, now, "back", b.Value.GetValueOrDefault(u), $"{b.Units[u]} {u} ({b.Hp.GetValueOrDefault(u, 1f):P0} health) goes back: smoke on {(self ? "itself" : $"the {KindName(foe)} that can hurt it")}, {now - since:0} s after the order"); backSmoke[u] = (since, true); backWatch[u] = (now, b.Uid); S(b, self ? "back_smoke_self" : "back_smoke_enemy");
        }
    }
    static void AtgmSmoke(EcsEventBus bus, Bot b, float now)
    {
        bool on = Tune.AtgmSmoke.For(b.Uid) >= 0.5f; var cars = b.Units.Where(k => k.Value is Role.Armor or Role.Ifv).Select(k => PosOf(k.Key)).Where(p => p != Vector3.zero).ToList(); if (cars.Count == 0) return;
        foreach (var e in KnownAndSights(b, now).Where(e => now - e.T < 40f && e.Role == AiUnit.ATGMInf).OrderByDescending(e => e.Cost))
        {
            float reach = AiFacts.AtRange(e.Unit); if (reach < 300f) reach = 750f; if (!cars.Any(p => Flat(p, e.At) < reach) || UnderCloud(b.Side, e.At, now) || atgmDone.Contains(e.Uid)) continue; bool said = now - atgmSaid.GetValueOrDefault(e.Uid, -99f) < 60f;
            var tube = GunFor(bus, b, e.At, now, true); string no = tube.ready < 0f ? tube.why.StartsWith("out of range") ? "range" : "mortar" : tube.ready > 0f ? "reloading" : SmokeRounds(bus, tube.gun) <= Tune.SmokeKeep.For(tube.bot.Uid) ? "kept" : SmokeMany(b, now) ? "most" : "";
            if (!said) { S(b, "atgm_smoke"); atgmSaid[e.Uid] = now; if (no != "") S(b, "atgm_smoke_no_" + no); if (no == "mortar" && smokeGone.GetValueOrDefault(b.Uid)) S(b, "smoke_job_mortar_away"); if (no == "most" && smokeTimes.Any(c => c.bot == b.Uid && c.job == "back")) S(b, "atgm_smoke_no_most_back"); if (no == "" && !on) { S(b, "atgm_smoke_could"); smokeTimes.Add((now, b.Uid, "atgm", 0f)); atgmDone.Add(e.Uid); } } if (!on || no != "") continue;
            Cloud(bus, b, tube, e.At, now, "atgm", 0f, $"smoke on a known anti-tank team, seen {now - e.T:0} s ago, {cars.Min(p => Flat(p, e.At)):0} from the nearest vehicle"); S(b, "atgm_smoke_laid"); atgmDone.Add(e.Uid);
        }
    }
    // what the smoke costs (Virgil V796 4), in seconds of every mortar that has smoke shells: smoke_mortar_s all of them, _away_s on its way to or at the dump, _low_s with fewer than 3 smoke shells. A job that finds no mortar in such a time: smoke_job_mortar_away
    static readonly Dictionary<int, float> smokeClock = new(); static readonly Dictionary<int, bool> smokeGone = new();
    static void SmokeMinutes(EcsEventBus bus, Bot b, float now)
    {
        if (now - smokeClock.GetValueOrDefault(b.Uid, -99f) < 10f) return; smokeClock[b.Uid] = now; bool gone = false;
        foreach (int u in b.Mortars.Where(u => b.Units.ContainsKey(u) && AiFacts.SmokeSalvo(unitIdOf.GetValueOrDefault(u)) > 0)) { S(b, "smoke_mortar_s", 10); if (b.Retreating.ContainsKey(u)) { S(b, "smoke_mortar_away_s", 10); gone = true; } else if (SmokeRounds(bus, u) < 3) { S(b, "smoke_mortar_low_s", 10); gone = true; } } smokeGone[b.Uid] = gone;
    }
    static bool SmokeMany(Bot b, float now) => smokeTimes.Count(c => c.bot == b.Uid && c.job is not ("wave" or "answer")) >= Tune.SmokeMost.For(b.Uid);
    // the mortars of this bot that were told to lay smoke: enough shells are out, the rest of the mission is taken from them. Looked at every second; a tube loads for 4 to 7 s, the CS-SM8 (4 in the magazine, one a second) may get 2 off
    static void SmokeShots(EcsEventBus bus, Bot b, float now)
    {
        foreach (var (u, s) in smokeShots.Where(k => k.Value.bot == b.Uid).ToList())
        {
            int left = SmokeRounds(bus, u), out_ = s.left - left; if (!b.Units.ContainsKey(u)) { smokeShots.Remove(u); continue; }
            if (!s.stopped && Tune.SmokeRoundsEach.For(b.Uid) >= 1f && out_ >= Tune.SmokeRoundsEach.For(b.Uid)) { if (OrderOf(u).Contains("Fire")) ClearOrders(u); smokeShots[u] = (s.at, s.left, s.bot, true); }
            if (now - s.at < 45f) continue; smokeShots.Remove(u); if (out_ <= 0) S(b, "smoke_not_fired"); else S(b, "smoke_shells", out_); if (Few(smokeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: mortar {u} fired {out_} smoke shells for one job, {left} left{(out_ <= 0 ? ", it is carrying out " + OrderOf(u) : "")}");
        }
    }
    static bool Cloud(EcsEventBus bus, Bot b, (float ready, float land, string why, Bot bot, int gun) tube, Vector3 at, float now, string job, float cost, string what)
    {
        if (!SmokeShells(bus, tube.bot, tube.gun, at, now)) return false; clouds.Add((at, now + tube.land, b.Side, b.Uid)); smokeTimes.Add((now, b.Uid, job, cost));
        // the price: vehicles of ours that see a target there right now lose it
        if (b.Units.Any(k => k.Value is Role.Armor or Role.Ifv && PosOf(k.Key) is var p && p != Vector3.zero && !b.Retreating.ContainsKey(k.Key) && Flat(p, at) < AiFacts.GroundRange(unitIdOf.GetValueOrDefault(k.Key)))) S(b, "smoke_behind_fire");
        if (Few(smokeLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {what}; mortar {tube.gun} of bot {tube.bot.Uid}, {Flat(PosOf(tube.gun), at):0} away, {SmokeRounds(bus, tube.gun)} smoke shells left, {SmokeRounds(bus, tube.gun) / Math.Max(1, (int)Tune.SmokeRoundsEach.For(b.Uid))} more jobs"); return true;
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
