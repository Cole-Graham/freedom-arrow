// FA Commander: vehicles keep out of the reach of weapons that have shown themselves. OFFLINE TESTS ONLY, off unless the flag file says "keep_tanks=Alpha" (or Bravo, both). Osama 27 Dec 2026 after fight 10326369: "it kept on
// driving tanks into anti-tank Infantry", "I need you to figure out how the general and/or the AI can micro and preserve tanks better". Virgil's measures of that match (NOTE117): 72 of 85 tanks lost; of 60 logged saves 48 were aimed at
// from over 80 % of the weapon's range; of 19 tanks that lived through a save 13 were back within 50 of the same place inside 90 s.
// One rule: a vehicle does not go where an anti-armour weapon that has aimed at our vehicles can see it and reach it.
//  - Threats: every ground weapon that aimed at a vehicle of the team in range with a round that goes through its armour (Danger, CommanderSave.cs), kept until its unit is dead, a squad of ours stands within 50 of its place, or 240 s after it last
//    aimed at anything of ours. Its place is where it was at its last aim, or where our side has seen it since.
//  - Exposed: such a weapon has the place within its range + 50 and in its sight, and its round goes through this vehicle.
//  - Stand: a place to stand that is Exposed is moved, to cover beside it or back along the line to the gathering point. GoIn: vehicles stay out of a zone that is Exposed, the squads go. Save: a hidden vehicle does not come out to a place that is.
// "keep_tanks=Alpha foot": only infantry weapons count as threats. Without "foot" an enemy tank that has aimed at us keeps ours away as well.
// The memory runs for both sides while the switch is there, so armourLostExposed in the match report can be compared; only the side named acts, and only the general's team (Group.Plus), as Save does. Stats keepMs: what it cost.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppDefaultEcs;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class Threat { public Entity E; public Vector3 At; public float Range, Aimed; public string Name; public bool Foot; public Ammunitions Am; public int Team; public string Side; }
    static string keepSide = ""; static bool keepFoot, keepOff; static float keepAt; static long keepTicks; static readonly Dictionary<string, int> keptLogs = new();
    static readonly Dictionary<(int team, long shooter, int round), Threat> threats = new(); static readonly Dictionary<int, Vector3> lastTo = new(), keepPos = new();
    static bool Keeping => keepSide != "" && !keepOff;
    static bool Keeps(Bot b) => Keeping && AiRules.KeepTanks.On(b.Group.Plus) && (keepSide == "both" || keepSide == b.Side);
    static bool Counts(Threat t) => t.Foot || !keepFoot;

    static void KeepReset(string flag)
    {
        threats.Clear(); lastTo.Clear(); keepPos.Clear(); keptLogs.Clear(); keepOff = false; keepTicks = 0; var m = System.Text.RegularExpressions.Regex.Match(flag ?? "", @"keep_tanks=(Alpha|Bravo|both)( foot)?");
        keepSide = offlineTest && m.Success ? m.Groups[1].Value : ""; keepFoot = m.Groups[2].Success;
        if (keepSide != "") Log($"keep_tanks on for {keepSide}: vehicles keep out of the reach of {(keepFoot ? "infantry" : "all ground")} anti-armour weapons that have aimed at them");
    }
    static void KeepLog(Bot b, string stat, string text, int n = 1)
    {
        S(b, stat, n); int l = keptLogs[stat] = keptLogs.GetValueOrDefault(stat) + 1; if (l <= 40) Log($"bot {b.Uid} t={Time.unscaledTime - b.BattleAt:0}: {stat}: {text}");
    }
    static void KeepError(string what, Exception e) { keepOff = true; Log($"keep_tanks off for this match, {what}: {(e.InnerException ?? e).Message}"); }
    static long KeyOf(Entity e) => System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref e);

    // ReadState, for each weapon that aims at one of our ground units in range. armour: Danger said that its round goes through the vehicle
    static void Aims(int uid, Entity shooter, Ammunitions am, Vector3 from, float dist, float range, bool foot, bool armour)
    {
        if (!Keeping) return;
        try
        {
            var b = bots.FirstOrDefault(o => o.Units.ContainsKey(uid)); if (b == null) return; float now = Time.unscaledTime; long k = KeyOf(shooter);
            foreach (var (key, t) in threats) if (key.shooter == k && key.team == b.TeamUid) { t.At = from; t.Aimed = now; }
            if (!armour || threats.ContainsKey((b.TeamUid, k, am.Id))) return;
            threats[(b.TeamUid, k, am.Id)] = new Threat { E = shooter, At = from, Range = range, Aimed = now, Name = am.Name, Foot = foot, Am = am, Team = b.TeamUid, Side = b.Side };
            S(b, foot ? "threat_known_foot" : "threat_known_vehicle"); KeepLog(b, "threat_known", $"{am.Name} ({(foot ? "infantry" : "vehicle")}) aims at {b.Units[uid]} {uid} from {dist:0} of {range:0}");
        }
        catch (Exception e) { KeepError("aims", e); }
    }

    // once a second: forget the dead, the overrun and the old ones; where our tanks and IFVs are (their place is gone when they are)
    static void KeepPass(float now)
    {
        if (!Keeping || now - keepAt < 1f) return; keepAt = now;
        try
        {
            foreach (var (key, t) in threats.ToList())
            {
                if (seen.TryGetValue(t.Side, out var known) && known.TryGetValue(key.shooter, out var s) && s.T > t.Aimed) t.At = s.At;
                string why = !t.E.IsAlive || t.E.Has<DeathComponent>() ? "dead" : now - t.Aimed > 240f ? "old" : bots.Any(o => o.TeamUid == t.Team && o.Infantry.Any(u => !Aboard(u) && PosOf(u) is var p && p != Vector3.zero && Flat(p, t.At) <= 50f)) ? "taken" : null;
                if (why == null) continue; threats.Remove(key); var b = bots.FirstOrDefault(o => o.TeamUid == t.Team); if (b != null) KeepLog(b, "threat_forgotten_" + why, $"{t.Name}, range {t.Range:0}, last aimed {now - t.Aimed:0} s ago");
            }
            foreach (var b in bots) foreach (var (u, r) in b.Units) if (r is Role.Armor or Role.Ifv && PosOf(u) is var p && p != Vector3.zero) keepPos[u] = p;
        }
        catch (Exception e) { KeepError("pass", e); }
    }

    // the nearest remembered weapon that reaches and sees the place and goes through this vehicle, null when there is none
    static Threat Exposed(Bot b, int u, Vector3 place, bool all = false)
    {
        if (!Keeping || !armourOf.ContainsKey(u)) return null; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return null;
            foreach (var t in threats.Values.Where(t => t.Team == b.TeamUid && (all || Counts(t)) && Flat(t.At, place) <= t.Range + 50f).OrderBy(t => Flat(t.At, place)))
                if (Pierces(u, t.Am, Flat(t.At, place), t.Range) && Sees(map, t.At, place)) return t;
        }
        catch (Exception e) { KeepError("exposed", e); }
        finally { keepTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; }
        return null;
    }

    // a vehicle's place in an attack. Off: the plain drive, as before
    static void Stand(EcsEventBus bus, Bot b, int u, Dictionary<int, List<int>> riders, Vector3 to, float spread, int node)
    {
        if (Keeps(b)) { if (!KeepPlace(b, u, ref to)) return; lastTo[u] = to; }
        Drive(bus, new List<int> { u }, riders, to, spread, node);
    }
    // false: it stays where it is, or hides
    static bool KeepPlace(Bot b, int u, ref Vector3 to)
    {
        var t = Exposed(b, u, to); if (t == null) return true; var want = to; string by = $"{t.Name} {Flat(t.At, want):0} from there, range {t.Range:0}"; bool Good(Vector3 q) => Terrain(q) is not (3 or 5) && Exposed(b, u, q) == null;
        if (FindCover(want, 150f, new HashSet<long>(), out var c, out _, true, forestFirst: true) && Good(c)) { to = c; KeepLog(b, "place_moved", $"{b.Units[u]} {u} to cover {Flat(want, c):0} beside it: {by}"); return true; }
        var g = b.Group; var back = g.MusterX != 0f || g.MusterZ != 0f ? new Vector3(g.MusterX, want.y, g.MusterZ) : b.Spawn; if (Flat(back, want) < 60f) back = b.Spawn; back.y = want.y; var dir = (back - want).normalized; float len = Flat(back, want); var q = want;
        for (int k = 1; k <= 10 && k * 60f <= len + 60f; k++) { q = want + dir * (k * 60f); if (!Good(q)) continue; to = q; KeepLog(b, "place_moved", $"{b.Units[u]} {u} back by {k * 60}: {by}"); return true; }
        var p = PosOf(u); if (p == Vector3.zero) return true; var here = Exposed(b, u, p); Note(b, u, "Keep"); if (here == null) { S(b, "keeps_its_place"); return false; }
        var aims = threats.Values.Where(x => x.Team == b.TeamUid && Counts(x) && Flat(x.At, p) <= x.Range + 50f).OrderBy(x => Flat(x.At, p)).Select(x => new Aim { From = x.At, Dist = Flat(x.At, p), Range = x.Range, Damage = x.Am.Damage, Name = x.Name, Foot = x.Foot }).ToList();
        if (Hide(p, aims, out var spot) && Reverse(u, spot)) { S(b, "keep_hides"); return false; }
        S(b, "keep_no_cover"); to = q; return true;   // nothing hides it: the furthest place back
    }

    // the vehicles of a wave that do not go into the zone now; they keep a support place, looked at again in 15 s
    static void GoIn(EcsEventBus bus, Bot b, List<int> fight, Dictionary<int, List<int>> riders, Vector3 goal, Vector3 muster, float now)
    {
        if (!Keeps(b) || fight.Count == 0) return; var g = b.Group; var stay = new List<(int u, Threat t)>(); foreach (var u in fight) if (Exposed(b, u, goal) is { } t) stay.Add((u, t)); if (stay.Count == 0) return;
        var face = Facing(b, goal, now); if (Flat(face, goal) > 700f) face = goal; var dir = muster - face; dir.y = 0f; dir = dir.normalized; var side = new Vector3(-dir.z, 0f, dir.x); int n = 0; if (!g.Wave.Any(b.Infantry.Contains)) S(b, "go_in_held_no_squads");
        foreach (var (u, t) in stay)
        {
            KeepLog(b, "go_in_held", $"{b.Units[u]} {u} stays out: {t.Name} {Flat(t.At, goal):0} from the zone, range {t.Range:0}"); Note(b, u, "Keep"); g.Last[u] = (OpsKind.Assault, g.Zone, now - 45f); float off = Beside(n++) * 100f;
            var p = PosOf(u); if (p != Vector3.zero && lastTo.TryGetValue(u, out var at) && Flat(p, at) < 60f && Exposed(b, u, p) == null) continue;   // it stands well
            var q = face + dir * Mathf.Clamp(0.8f * AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u)), 350f, 640f) + side * off; Stand(bus, b, u, riders, FindCover(q, 90f, new HashSet<long>(), out var s, out _, true, forestFirst: true) && Terrain(s) != 3 ? s : q, 12f, -9127); Note(b, u, "Keep");
        }
        fight.RemoveAll(u => stay.Any(x => x.u == u));
    }

    // the end of a save: true while the place it would go back to is Exposed. Aimed at again, or its group goes elsewhere or falls back: it comes out (and may save itself again at once)
    static bool StaysHidden(Bot b, int u, Saving s, float now)
    {
        if (!Keeps(b) || b.Retreating.ContainsKey(u) || dangers.ContainsKey(u)) return false; var g = b.Army.G[b.Army.Of(u)]; if (g.Zone != s.Zone || g.State.StartsWith("falls")) return false;
        var next = lastTo.TryGetValue(u, out var to) ? to : s.Was; var t = Exposed(b, u, next); if (t == null) return false;
        if (!s.Held) { s.Held = true; KeepLog(b, "stays_hidden", $"{b.Units[u]} {u}: {t.Name} {Flat(t.At, next):0} from the place it left, range {t.Range:0}"); } Note(b, u, "Keep"); S(b, "hidden_seconds"); return true;
    }

    // Commander.Census: a tank or IFV of ours is gone
    static void LostExposed(Bot b, int u)
    {
        if (!Keeping || !keepPos.TryGetValue(u, out var p)) return; keepPos.Remove(u); lastTo.Remove(u); var t = Exposed(b, u, p, true); if (t == null) return;
        KeepLog(b, "armour_lost_exposed", $"{u}: {t.Name} ({(t.Foot ? "infantry" : "vehicle")}) {Flat(t.At, p):0} away, range {t.Range:0}"); if (t.Foot) S(b, "armour_lost_exposed_foot");
    }
}
