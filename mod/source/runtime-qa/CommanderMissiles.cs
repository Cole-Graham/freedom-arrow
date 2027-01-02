// FA Commander, the LLM's team only: the enemy's missile squads (AiMissiles.cs has the rules; Osama 1 Jan 2027, 21:00 to 21:05; Virgil V1083, V1085, V1088). Three numbers, all 0 today: nothing is ordered and nobody is told, it is only counted
//  - launch_seen: an enemy squad that fires a guided anti-tank missile at a unit of his counts as seen for so many seconds, at its true place, and after that like every sighting. Read by the mortars and guns, by the smoke and by his picture of the
//    enemy. NOT by the groups (they would hold or fall back for it), NOT by a direct "attack" and no plane: none of his units gets a target it does not see. The game's own fog is not touched
//  - guess_for: until so many seconds after its last missile the place, rounded to 100 m, is a guess. Only the answer below reads it
//  - atgm_answer: every missile squad that is known, by sight, by its missile or as a guess, gets smoke on it and explosive shells, from two tubes when two are loaded. Once a second, so a missile wakes it. The limits that only save shells (one cloud a minute, one for a
//    squad and match, the last three smoke shells, the beat of 25 and 45 s) do not hold here; rocket launchers are left out, a salvo is too dear for one squad; a guess gets one short salvo in 90 s and never the last third of a tube's shells
// The missile names the weapon it came from. That this is so on the host for a missile of another player is not proven yet: launch against launch_no_shooter in the report shows it
// Counters: launch, launch_unseen, launch_no_shooter; answer_tried, answer_smoke, answer_shells, answer_both, answer_no_smoke_<why>, answer_no_shells_<why> (with the number at 0 answer_could_smoke, answer_could_shells, answer_could_none). No hook. One fault turns it off for the match
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class Answered { public float Smoke = -999f, Shells = -999f, Said = -999f; }
    static LaunchBook launches = new(); static readonly HashSet<long> launchSeen = new(); static readonly Dictionary<long, Entity> launchers = new(); static readonly Dictionary<int, Answered> answered = new(); static readonly Dictionary<long, int> cardOf = new(); static bool launchOff; static int launchLogs, answerLogs;
    static void LaunchReset() { launches = new(); launchSeen.Clear(); launchers.Clear(); answered.Clear(); launchOff = false; launchLogs = answerLogs = 0; }
    // the card of an enemy squad: unitIdOf knows only the bots' own units
    static int CardOf(Entity e, long k) { if (cardOf.TryGetValue(k, out int id)) return id; if (cardOf.Count > 20000) cardOf.Clear(); id = NativeEcs.Read<UnitComponent>(e)?.UnitData?.Id ?? 0; if (id > 0) cardOf[k] = id; return id; }
    static bool MissileSquad(Seen e) => e.Type == 2 && AiFacts.AtRange(e.Unit) >= 450f;
    static float SeenFor(Bot b) => AiRules.LaunchSeen.On(b.Group.Plus) ? Tune.LaunchSeen.For(b.Uid) : 0f; static float GuessFor(Bot b) => AiRules.LaunchSeen.On(b.Group.Plus) ? Tune.GuessFor.For(b.Uid) : 0f;

    // from Inbounds (CommanderHitSmoke.cs), four times a second, for each missile whose target is a unit with a number
    static void Launched(Entity m, int uid, List<Bot> team, float now)
    {
        if (launchOff || launchSeen.Contains(KeyOf(m))) return;
        try
        {
            var b = team.FirstOrDefault(b => b.Units.ContainsKey(uid)); if (b == null) return; launchSeen.Add(KeyOf(m)); var w = NativeEcs.Read<WarheadComponent>(m); var a = w.AmmunitionInfo;
            if (a == null || !AiHitSmoke.AntiTank(a.ArmorTargeted.ToString().StartsWith("H", StringComparison.OrdinalIgnoreCase), a.PenetrationAtMinRange, a.GroundRange > 0f)) return;
            var gun = NativeEcs.Field<WarheadComponent, Entity>(m, "ShooterWeapon"); var s = gun.IsAlive && gun.Has<WeaponComponent>() ? NativeEcs.Read<WeaponComponent>(gun).GetUnitEntity() : default; if (!s.IsAlive || !s.Has<TransformComponent>()) { S(b, "launch_no_shooter"); return; }
            long k = KeyOf(s); var i = Info(s, k); if (i.type != 2 || i.side == "" || i.side == b.Side) return; var p = NativeEcs.Property<TransformComponent, Vector3>(s, "Position"); bool sees = seen.TryGetValue(b.Side, out var d) && d.TryGetValue(k, out var o) && now - o.T < 4.5f;
            var e = launches.Fired(k, p.x, p.z, a.GroundRange, i.cost, uidByEnt.GetValueOrDefault(k), CardOf(s, k), now); launchers[k] = s; S(b, "launch"); if (!sees) S(b, "launch_unseen");
            if (e.Missiles == 1 && Few(launchLogs++, 120)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: LAUNCH {(a.HUDName ?? a.Name ?? "?").Trim()} at {b.Units[uid]} {uid} from ({p.x:0}, {p.z:0}), {Flat(PosOf(uid), p):0} away of {a.GroundRange:0}, the squad is {(sees ? "seen" : "NOT seen")}");
        }
        catch (Exception x) { launchOff = true; launches = new(); Log("missile squads are not followed in this match: " + (x.InnerException ?? x).Message); }
    }
    static void LaunchPass(List<Bot> team, float now)
    {
        if (launchOff || launches.Count == 0) return; var b = team[0]; float seenFor = SeenFor(b);
        try
        {
            launches.Pass(now, seenFor, GuessFor(b), e => launchers.TryGetValue(e.Key, out var s) && s.IsAlive && s.Has<TransformComponent>() && NativeEcs.Property<TransformComponent, Vector3>(s, "Position") is var p ? (p.x, p.z) : null, ourEyes);
            if (seenFor > 0f && Spotting && b.Side == llmSide) foreach (var e in launches.All) if (now - e.Last <= seenFor && launchers.TryGetValue(e.Key, out var s)) memory.See(e.Key, 2, ClassOf(s, e.Key), (int)e.Cost, e.X, e.Z, now, true);
        }
        catch (Exception x) { launchOff = true; launches = new(); Log("missile squads are not followed any more in this match: " + (x.InnerException ?? x).Message); }
    }
    // squads known by their missile alone, for the tubes: none that his side has seen later than that
    static List<Seen> Sights(Bot b, float now)
    {
        float f = SeenFor(b); if (f <= 0f || launchOff || launches.Count == 0 || b.Side != llmSide) return new(); seen.TryGetValue(b.Side, out var d);
        return launches.All.Where(e => LaunchBook.Sight(e, f, now) && !(d != null && d.TryGetValue(e.Key, out var s) && s.T >= e.Seen)).Select(e => new Seen { At = new Vector3(e.X, b.Spawn.y, e.Z), T = e.Seen, Cost = (int)e.Cost, Role = AiUnit.ATGMInf, Type = 2, Uid = e.Uid, Unit = e.Card, By = "its missile" }).ToList();
    }
    static List<Seen> KnownAndSights(Bot b, float now) { var l = Known2(b).ToList(); var s = Sights(b, now); if (s.Count > 0) { l.RemoveAll(e => s.Any(x => x.Uid == e.Uid)); l.AddRange(s); } return l; }

    static void MissileAnswers(EcsEventBus bus, Bot b, float now)
    {
        if (launchOff || !AiRules.AtgmAnswer.On(b.Group.Plus)) return; bool on = Tune.AtgmAnswer.For(b.Uid) >= 0.5f; float seenFor = SeenFor(b), guessFor = GuessFor(b);
        var l = KnownAndSights(b, now).Where(e => now - e.T < 40f && MissileSquad(e)).Select(e => (e.At, e.Uid, e.Unit, e.Cost, guess: false)).ToList();
        foreach (var e in launches.All.Where(e => LaunchBook.Guess(e, seenFor, guessFor, now) && !l.Any(x => x.Uid == e.Uid))) { var (x, z) = LaunchBook.Round(e); l.Add((new Vector3(x, b.Spawn.y, z), e.Uid, e.Card, (int)e.Cost, true)); } if (l.Count == 0) return;
        var team = bots.Where(o => o.TeamUid == b.TeamUid && o.Group.Plus).ToList(); var cars = Cars(team); var ours = team.SelectMany(o => o.Units.Keys).Where(k => !Aboard(k)).Select(PosOf).Where(v => v != Vector3.zero).ToList(); bool own = on && AsideBot("staff_shells", b, null);
        foreach (var f in l.Select(f => (f, near: cars.Any(c => Flat(new Vector3(c.x, 0f, c.z), f.At) < AiFacts.AtRange(f.Unit)))).OrderBy(x => x.f.guess).ThenByDescending(x => x.near).ThenByDescending(x => x.f.Cost))
        {
            var at = f.f.At; if (!answered.TryGetValue(f.f.Uid, out var st)) answered[f.f.Uid] = st = new();
            float every = f.f.guess ? AiMissiles.GuessEvery : Tune.MortarEvery.For(b.Uid); bool cloud = UnderCloud(b.Side, at, now); if ((cloud || now - st.Smoke < every) && now - st.Shells < every || !on && now - st.Said < 60f) continue;
            var s = GunFor(bus, b, at, now, true); string sWhy = Why(s, true); if (sWhy == "" && f.f.guess && SmokeRounds(bus, s.gun) <= Tune.SmokeKeep.For(s.bot.Uid)) sWhy = "kept";
            var h = GunFor(bus, b, at, now, false, AiMissiles.Beat); bool same = false; if (sWhy == "" && Why(h, false) == "" && h.gun == s.gun) { var two = GunFor(bus, b, at, now, false, AiMissiles.Beat, s.gun); if (Why(two, false) == "") h = two; else same = true; }
            string hWhy = own ? "his_word" : mortared.Any(m => m.side == b.Side && Flat(m.at, at) < 80f) ? "done" : Why(h, false); if (hWhy == "" && f.f.guess && GunAmmo(bus, h.gun) is >= 0f and < 34f) hWhy = "kept";
            var (smoke, shells, noSmoke, noShells) = AiMissiles.Answer(new AiMissiles.Look { Cloud = cloud, CarInReach = f.near, OursNear = ours.Any(v => Flat(v, at) < 120f), SameTube = same, SinceSmoke = now - st.Smoke, SinceShells = now - st.Shells, Every = every, SmokeWhy = sWhy, ShellsWhy = hWhy });
            if (now - st.Said >= 60f) { st.Said = now; S(b, "answer_tried"); if (f.f.guess) S(b, "answer_tried_guess"); if (noSmoke is not ("" or "done")) S(b, "answer_no_smoke_" + noSmoke); if (noShells is not ("" or "done")) S(b, "answer_no_shells_" + noShells); if (!on) S(b, smoke ? "answer_could_smoke" : shells ? "answer_could_shells" : "answer_could_none"); }
            if (!smoke && !shells) continue; if (!on) { if (smoke) st.Smoke = now; if (shells) st.Shells = now; continue; }
            string what = $"a missile squad {(f.f.guess ? "is thought to be" : "is known")} there{(f.near ? ", a vehicle of ours in its reach" : "")}";
            if (smoke && Cloud(bus, b, s, at, now, "answer", 0f, "ANSWER smoke, " + what)) { st.Smoke = now; S(b, "answer_smoke"); } else smoke = false;
            if (shells && Shells(bus, b, h, at, now, what)) { st.Shells = now; S(b, "answer_shells"); if (smoke) S(b, "answer_both"); }
        }
    }
    static string Why((float ready, float land, string why, Bot bot, int gun) t, bool smoke) => t.ready < 0f ? t.why.Contains("no smoke shells") ? "shells" : t.why.StartsWith("out of range") ? "range" : "tube" : t.ready > 0f || !smoke && GunGoesNext(t.gun, Time.unscaledTime) ? "reloading" : "";
    static bool Shells(EcsEventBus bus, Bot b, (float ready, float land, string why, Bot bot, int gun) t, Vector3 at, float now, string what)
    {
        try
        {
            CmdFire(bus, new FireMissionPointData { UnitsList = Ints(new List<int> { t.gun }).Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(), GroupName = "", TargetGroupName = "", TargetVector = at, AmmoType = AmmoTypeEnum.Basic, Duration = DurationEnum.Short, Dispersion = 40f, ErrorRadius = 0f, Blocking = false, Queue = false });
            GunOrdered(bus, t.gun, now); mortared.Add((at, now, b.Side)); float pct = GunAmmo(bus, t.gun); gunChecks.Add((t.bot.Uid, t.gun, now, pct)); S(t.bot, "fire_mission"); if (Few(answerLogs++, 120)) Log($"bot {t.bot.Uid} t={now - b.BattleAt:0}: ANSWER shells, {what}; gun {t.gun} ({pct:0} % ammo), {Flat(PosOf(t.gun), at):0} away"); return true;
        }
        catch (Exception e) { gunsBroken = true; Err("answer", e); return false; }
    }
}
