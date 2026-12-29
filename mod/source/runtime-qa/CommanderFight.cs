// FA Commander, the general's team only: its fighters fight back. Osama 28 Dec 2026: "if they get engaged by enemy planes they turn to engage?", "they just get shot at and don't react from before", "honestly it should be a bit more aggressive on the opener
// planes", "it can helo hunt, he's just not supposed to fly over the enemy spawn because of AA" (Virgil, NOTE193 to NOTE195). Called once a second by Planes (CommanderPlanes.cs) for every fighter on a task. Off with fighter_fights_back, open_fighter_attack, fighter_dive and
// open_heli_hunt at 0; then it only counts. The rules themselves: PlaneRules.Fight and PlaneRules.Hunts. No hook
// The order is a flight at the enemy plane with a radius as wide as the fighter's own missiles reach: within it the game attacks by itself, as in all orders of fighters so far. Whom it attacks when two are in there the game decides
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
    sealed class Shooter { public long Key; public Vector3 At; public float T; public int Side; public string Name = ""; }
    sealed class Duelist { public int Left = -1; public float Line, Reach, AimedAt = -99f, ShotAt = -99f, FoeAt = -99f, OrderAt = -99f, TurnAt = -99f, HeliT = -99f, HeliFired = -99f; public long Foe, Heli; public bool Told, None, Hunts, Dives, Dove, Kept; }
    static readonly Dictionary<int, Shooter> shotBy = new(); static readonly Dictionary<int, Duelist> duels = new(); static int fightLogs;   // shotBy: by our plane, the enemy plane that aims at it
    static void FightReset() { shotBy.Clear(); duels.Clear(); hurtHome.Clear(); heliRounds.Clear(); Tune.Led = uid => bots.Any(b => b.Uid == uid && AiRules.PlaneRuns.On(b.Group.Plus)); }   // and with every match: whose numbers the server sets (AiTune.cs)
    static Duelist DuelOf(int u) { if (!duels.TryGetValue(u, out var d)) duels[u] = d = new(); return d; }
    // from the look at who aims at whom (ReadState): an enemy plane, within the range of its round
    static void AimedByPlane(int u, long key, Vector3 at, string name, float now) { int side = bots.FirstOrDefault(b => b.Units.ContainsKey(u))?.TeamUid ?? -1; shotBy[u] = new Shooter { Key = key, At = at, T = now, Side = side, Name = name }; }
    // in a fight, with missiles left or one in the air: not sent home for its health
    static bool InFight(Bot b, int u, float now) => AiRules.FighterFights.On(b.Group.Plus) && duels.TryGetValue(u, out var d) && ((Tune.FighterFightsBack.For(b.Uid) >= 0.5f || d.Dives) && d.Left > 0 && now - d.FoeAt < 4f || Tune.FighterHomeHealth.For(b.Uid) < Tune.FighterHomeHealth.Today && now - d.ShotAt < PlaneRules.MissileFlies);
    internal static bool HuntsHelis(int uid) => Opener && bots.Any(b => b.Uid == uid && AiRules.OpeningHeliHunt.On(b.Group.Plus)) && Tune.OpenHeliHunt.For(uid) >= 0.5f;

    // on its way home for its health, with missiles, and an enemy plane aims at it: it turns and fights (Virgil, V199: 15 of 18 died on the way home with a plane behind them). Not when it flies home for fuel or without missiles: then it stays low
    static readonly HashSet<int> hurtHome = new();
    static void HomeFights(Bot b, float now)
    {
        if (hurtHome.Count == 0 || !AiRules.FighterFights.On(b.Group.Plus) || Tune.FighterFightsBack.For(b.Uid) < 0.5f) return;
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && f.Home).ToList()) foreach (var u in tf.Units.ToList())
        {
            if (!hurtHome.Contains(u) || !shotBy.TryGetValue(u, out var m) || now - m.T > 3f || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || BotPlaneGuns.AgainstPlanes(e).left <= 0) continue;
            var p = PosOf(u); if (p == Vector3.zero || fuelRatio.GetValueOrDefault(u, 1f) < FuelHome(u, HomeFar(b, p, out _)) + 0.1f) { S(b, "fighter_home_no_fuel_to_turn"); continue; }
            var go = tf; if (tf.Units.Count > 1) { tf.Units.Remove(u); go = new TaskForce { Kind = Role.Air, StageAt = now, AbOff = tf.AbOff }; go.Units.Add(u); b.Forces.Add(go); }
            go.Home = false; go.Hurt = false; go.OrderedAt = -99f; hurtHome.Remove(u); homeSeen.Remove(u); sorties[u] = new Sortie { Start = now, SeenAt = now }; S(b, "fighter_turned_from_home");
            if (Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} was flying home damaged, {m.Name} {Flat(m.At, p):0} away aims at it: it turns and fights");
        }
    }
    // Virgil, V286: the opening ends at 240 s or with the first long-range SAM we know, and its line falls back at once: a fighter in a fight far forward would turn its back. With fighter_dive on it keeps the line, and the dive, of the second before the
    // fight until that is over (8 s without an enemy plane near it, then it flies home). A known SAM still moves it away (fighter_sam_keep). true: it dives only because of this
    static bool KeepsLine(Bot b, int u, Sortie s, float now, ref float line, ref bool dive)
    {
        if (!AiRules.FighterFights.On(b.Group.Plus) || Tune.FighterDive.For(b.Uid) < 0.5f) return false; var d = DuelOf(u); if (s.MetAt < 0f || now - s.MetAt > Tune.FightOver.For(b.Uid)) { d.Line = line; d.Dove = dive; d.Kept = false; return false; }
        bool held = d.Dove && !dive; if (held && !d.Kept) { d.Kept = true; S(b, "fighter_kept_line"); if (Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} is in a fight and keeps its line {d.Line:0} from our spawn, the new one is {line:0}"); }
        line = Math.Max(line, d.Line); dive |= held; return held;
    }
    // true: it has its order for this second
    static bool Fights(EcsEventBus bus, Bot b, TaskForce tf, int u, Il2CppDefaultEcs.Entity e, Sortie s, Vector3 p, Vector3 dir, float line, bool open, bool dive, bool held, bool stop, Func<Vector3, Vector3> off, float now)
    {
        var d = DuelOf(u); (int left, float reach) = BotPlaneGuns.AgainstPlanes(e); if (d.Left >= 0 && left < d.Left) d.ShotAt = now; d.Left = left; d.Reach = reach; d.Dives = dive;
        var mine = shotBy.TryGetValue(u, out var m) && now - m.T < 3f ? m : null; if (mine != null) { if (now - d.AimedAt > 8f) { S(b, "fighter_shot_at"); d.Told = d.None = false; } d.AimedAt = now; }
        if (!AiRules.FighterFights.On(b.Group.Plus)) return false; bool back = Tune.FighterFightsBack.For(b.Uid) >= 0.5f, sight = open && Tune.OpenFighterAttack.For(b.Uid) >= 0.5f; if (!back && !sight && !dive || stop) { if (stop && mine != null && (back || dive)) None("past the line it may not cross, or too near to a long-range SAM"); return false; }
        // whom: the one that aims at it; one that aims at another fighter of the team and is within its reach; the nearest it sees that reaches it (or, in the opening, that it nearly reaches)
        var sky = jets.TryGetValue(b.Side, out var js) ? js : new Dictionary<long, Seen>(); long key = 0; Vector3 at = Vector3.zero; string name = "enemy plane"; bool aimed = false;
        if ((back || dive) && mine != null) { key = mine.Key; name = mine.Name; aimed = true; at = sky.TryGetValue(key, out var x) && x.T >= mine.T ? x.At : mine.At; }
        if (key == 0 && back) { var o = shotBy.Values.Where(q => q.Side == b.TeamUid && now - q.T < 3f && Flat(q.At, p) <= reach).OrderBy(q => Flat(q.At, p)).FirstOrDefault(); if (o != null) { key = o.Key; at = o.At; name = o.Name; } }
        if (key == 0) foreach (var (k, x) in sky.Where(x => now - x.Value.T < 4f).OrderBy(x => Flat(x.Value.At, p))) { float w = Flat(x.At, p); if (back && w <= Theirs(x) || sight && w <= reach + 500f) { key = k; at = x.At; break; } }
        // the dive: the nearest one the team sees, at any distance; before it those that the line or a SAM does not keep out of its reach
        if (key == 0 && dive) foreach (var (k, x) in sky.Where(x => x.Value.Type == 16 && now - x.Value.T < 4f).OrderBy(x => Flat(Goal(x.Value.At), x.Value.At) > 0.95f * reach && Flat(x.Value.At, p) > reach).ThenBy(x => Flat(x.Value.At, p))) { key = k; at = x.At; if (x.Name != "") name = x.Name; break; }
        if (key == 0) return false;
        // as near to it as it may go: short of the line, away from the SAMs we know
        float far = Flat(at, p); var to = Goal(at); var act = dive ? PlaneRules.Dive(left > 0, aimed, far, reach, Flat(to, at), Flat(to, p), now - d.TurnAt < PlaneRules.TurnsFor) : PlaneRules.Fight(left > 0, aimed, far, reach, Flat(to, at));
        Vector3 Goal(Vector3 v) { float a = Vector3.Dot(v - b.Spawn, dir); if (a > line - 100f) v -= dir * (a - (line - 100f)); v = off(v); v.y = p.y; return v; }
        if (act == PlaneRules.Duel.None) { if (aimed) None("no missile left"); return false; }
        if (act == PlaneRules.Duel.Away)
        {   // it cannot get near enough: low and back towards our spawn, where the missile has the ground between them; it holds its post again 3 s after nobody aims at it any more
            bool turns = dive && now - d.TurnAt >= PlaneRules.TurnsFor; if (turns) { d.TurnAt = now; S(b, "fighter_dive_stopped"); if (!aimed && Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} ends its dive at {name} {far:0} away, it may not go nearer than {Flat(to, at):0}: low and back"); }
            if (aimed) None($"{name} {far:0} away, its own missiles reach {reach:0} and it may not go nearer than {Flat(to, at):0}: low and back"); climb.Remove(u); s.Fights = false; if (turns || now - d.OrderAt > 6f) { d.OrderAt = now; s.OrderedAt = now; var home = b.Spawn - p; home.y = 0f; Fly(bus, tf, u, p + home.normalized * Math.Min(2500f, home.magnitude * 0.8f), 0, 0); } return true;
        }
        // far away in a dive the fight has not begun: it does not go home 8 s after it lost sight of that plane, and it goes home when a SAM hits it on the way. It climbs when it is nearly in its reach
        bool near = !dive || aimed || far <= reach + 1000f; if (near || far <= reach + 2000f) climb.Add(u); s.SeenAt = now; if (near) d.FoeAt = now; if (near || s.MetAt >= 0f && !held) s.MetAt = now; bool other = key != d.Foe; if (other) d.Told = false; d.Foe = key;
        if (!s.Fights || now - s.OrderedAt > (dive && far > reach ? 2.5f : 6f) || other && now - s.OrderedAt > 2f) { s.Fights = true; s.OrderedAt = d.OrderAt = now; Fly(bus, tf, u, to, 0, (int)Math.Max(reach, 1000f)); S(b, "fighter_order"); if (dive) S(b, "fighter_dive_order"); if (reach > 4000f && far >= 4000f) S(b, "fighter_order_far"); }
        if (!d.Told)
        {
            d.Told = true; S(b, mine != null ? "fighter_fought_back" : "fighter_attacks"); if (sight && !back) S(b, "open_fighter_attack"); llm?.Tell($"fighter {u} turned on {name} {far:0} away");
            if (Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} {(mine != null ? "is aimed at and turns on" : dive ? "dives at" : "goes for")} {name} {far:0} away ({(act == PlaneRules.Duel.Close ? "closes in, " : "")}own reach {reach:0}, {left} missiles left)");
        }
        return true;
        void None(string why) { if (d.None) return; d.None = true; S(b, "fighter_shot_no_answer"); if (Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} is aimed at and does not answer: {why}"); }
        static float Theirs(Seen x) { float r = AiFacts.HighRange(x.Unit); return r > 0f ? r : 4000f; }   // from the card of the plane, as a player reads it; which loadout it has nobody knows
    }

    // the hunt for a helicopter in the opening. true: it has its order for this second
    static bool HuntsHeli(EcsEventBus bus, Bot b, TaskForce tf, int u, Il2CppDefaultEcs.Entity e, Sortie s, Vector3 p, Vector3 post, bool plane, float now)
    {
        var d = DuelOf(u); var sky = helos.TryGetValue(b.Side, out var hs) ? hs : new Dictionary<long, Seen>(); if (d.Heli != 0 && sky.TryGetValue(d.Heli, out var h0)) d.HeliT = h0.T;
        if (d.HeliFired > 0f && d.Heli != 0 && now - d.HeliFired < 15f && !sky.ContainsKey(d.Heli) && now - d.HeliT < 18f) { d.HeliFired = -99f; S(b, "heli_hunt_kill"); }   // gone from the list before its 20 s are over: it is dead
        if (!d.Hunts && (!HuntsHelis(b.Uid) || plane || s.MetAt >= 0f || now - s.BackAt <= 5f)) return false; float keep = Tune.OpenHeliSpawnKeep.For(b.Uid);
        if (d.Hunts)
        {
            bool has = sky.TryGetValue(d.Heli, out var h) && now - h.T < 6f; var go = has ? PlaneRules.Hunts(Flat(h.At, b.EnemySpawn), Flat(p, b.EnemySpawn), Flat(h.At, p), keep) : PlaneRules.Hunt.Go;
            string end = plane ? "plane" : go == PlaneRules.Hunt.Spawn ? "spawn" : go == PlaneRules.Hunt.Near ? "near" : !has ? "gone" : !HuntsHelis(b.Uid) ? "time" : !BotPlaneGuns.HitsHelis(e) ? "empty" : "";
            if (end == "") { if (now - s.OrderedAt > 6f) { s.OrderedAt = now; Fly(bus, tf, u, post, 0, 4000, (int)Math.Min(4000f, Flat(h.At, p) + 200f)); } climb.Add(u); s.SeenAt = now; return true; }
            d.Hunts = false; s.Fights = false; S(b, "heli_hunt_broken_off_" + end); if (Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} ends its hunt for a helicopter ({end}), {Flat(p, b.EnemySpawn):0} from the enemy's spawn"); if (plane) return false;
            s.OrderedAt = s.BackAt = now; Fly(bus, tf, u, post, 0, 0); return true;
        }
        if (Flat(p, b.EnemySpawn) < keep + 300f || !BotPlaneGuns.HitsHelis(e)) return false; var pick = sky.Where(x => now - x.Value.T < 6f && Flat(x.Value.At, p) < 4000f && PlaneRules.Hunts(Flat(x.Value.At, b.EnemySpawn), 99999f, Flat(x.Value.At, p), keep) == PlaneRules.Hunt.Go).OrderBy(x => Flat(x.Value.At, p)).FirstOrDefault(); if (pick.Value == null || Aside("heli_hunt", b, u, "sent it after a helicopter")) return false;
        float far = Flat(pick.Value.At, p); d.Hunts = true; d.Heli = pick.Key; d.HeliT = pick.Value.T; s.Fights = true; s.OrderedAt = s.SeenAt = now; climb.Add(u); Fly(bus, tf, u, post, 0, 4000, (int)Math.Min(4000f, far + 200f)); S(b, "heli_hunt_order");
        if (Few(fightLogs++, 80)) Log($"FA_FIGHTER bot {b.Uid} t={now - b.BattleAt:0}: fighter {u} hunts a helicopter {far:0} away, {Flat(pick.Value.At, b.EnemySpawn):0} from the enemy's spawn"); return true;
    }
    // called with the number of its missiles that lock helicopters, before the hunt looks at it
    static readonly Dictionary<int, int> heliRounds = new();
    static void HeliShots(Bot b, int u, Il2CppDefaultEcs.Entity e, float now) { var d = DuelOf(u); if (!d.Hunts) { heliRounds.Remove(u); return; } int n = BotPlaneGuns.AgainstHelis(e); if (heliRounds.TryGetValue(u, out int had) && n < had) { if (d.HeliFired < 0f) S(b, "heli_hunt_fired"); d.HeliFired = now; } heliRounds[u] = n; }
    static void FighterLost(Bot b, int u) { if (duels.Remove(u, out var d) && d.Hunts) S(b, "heli_hunt_lost"); shotBy.Remove(u); hurtHome.Remove(u); }
}
