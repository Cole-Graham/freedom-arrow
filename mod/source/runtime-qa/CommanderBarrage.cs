// FA Commander, the LLM's team only (BattleGroup.Plus, test branch): artillery that prepares a push (Osama 22 Dec 2026: "I noticed the AI never uses artillery to
// soften up enemy positions before pushing"). In matches g8, g9 and g11 the artillery of all eight bots stood at 100 % ammunition from the first minute to the last:
// the vanilla artillery AI that Autofire switches on never fired for a bot, and the guns got a new place to drive to every 30 s.
//  - Guns: each stands at 65 % of its range from the zone its group attacks, 700 or more behind the group, and stays there while the zone is in range.
//  - Barrage: before squads go in on an enemy position (CommanderPress.cs) every gun of the team in range fires a short mission at it with the game's own fire
//    mission order (CommandsBus.FireMissionPointTarget, what the scenario scripts use); the squads wait 15 s for the shells. A position that is too strong is shelled
//    as well, that is what makes it weak enough. Never with one of ours within 150 of the point.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static float ShellWait => AiGeneral.ShellWait;
    static readonly Dictionary<int, float> gunFired = new(), gunMoved = new(); static readonly List<(Vector3 at, float t, string side, float aim)> barrages = new(); static readonly List<(int bot, int gun, float t, float pct)> gunChecks = new(); static int gunLogs; static bool gunsBroken;
    static (float min, float max) GunRange(Bot b, int u)
    {
        try
        {
            if (entByUid.TryGetValue(u, out var e) && e.IsAlive && NativeEcs.Compiled<Il2CppBrokenArrow.Client.Ecs.AI.Components.AiArtilleryComponent>() && e.Has<Il2CppBrokenArrow.Client.Ecs.AI.Components.AiArtilleryComponent>())
            { float lo = NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.AI.Components.AiArtilleryComponent, float>(e, "MinArtyRange"), hi = NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.AI.Components.AiArtilleryComponent, float>(e, "MaxArtyRange"); if (hi > 100f) return (lo, hi); }
        }
        catch { }
        return (200f, Math.Max(b.Range.GetValueOrDefault(u), AiFacts.GroundRange(unitIdOf.GetValueOrDefault(u))));
    }
    // the same for its smoke shells (Virgil V926): what the game says is the range of its standard shell; for Vena, Floks and the MT-LB mortar the smoke shell falls short of it
    static (float min, float max) SmokeReach(Bot b, int u) { var (min, max) = GunRange(b, u); return (min, AiAdvance.SmokeMax(max, AiFacts.SmokeRange(unitIdOf.GetValueOrDefault(u)))); }
    // true = the group's own placement was used (rocket line chargers and flame launchers with under 900 of range keep the common rule)
    static bool Guns(EcsEventBus bus, Bot b, TaskForce tf, float now)
    {
        var zone = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == GunZone(b)); if (zone == null) return false; var goal = zone.transform.position; var back = b.Spawn - goal; back.y = 0f; float len = back.magnitude; back = back.normalized; var side = new Vector3(-back.z, 0f, back.x); bool all = true;
        foreach (var u in tf.Units)
        {
            if (Aside("gun_place", b, u, "moved it")) continue; var (_, max) = GunRange(b, u); if (max < 900f) { all = false; continue; } var p = PosOf(u); if (p == Vector3.zero) continue;
            bool busy = Masses(b, now).Any(m => Flat(m.at, p) < 0.95f * max && Flat(m.at, p) > 300f) || b.Mortars.Contains(u) && Known2(b).Any(e => now - e.T < 40f && e.Type == 2 && Flat(e.At, p) < 0.95f * max && Flat(e.At, p) > 200f); bool hunted = Threats(b).Any(g => Flat(g, p) < 700f); float d = Flat(p, goal); if (!hunted && (d < 0.95f * max && d > 600f || busy)) continue;   // busy: it has something to shoot at from here. Match g66: a Paladin with 2,025 range drove after every new target of the general and had not fired after 90 s
            if (now - gunFired.GetValueOrDefault(u, -99f) < 25f && !hunted || now - gunMoved.GetValueOrDefault(u, -99f) < 40f) continue; gunMoved[u] = now;
            var q = goal + back * Math.Min(len, Math.Max(0.65f * max, Math.Min(900f, 0.8f * max))) + side * ((u % 2 == 0 ? 1 : -1) * (120f + u % 4 * 80f)); if (hunted) q += back * 300f;
            for (int k = 0; k < 6 && Flat(q, goal) < 0.8f * max && Threats(b).Any(g => Flat(g, q) < 700f); k++) q += back * 100f;   // away from the enemy, but never out of range (match g12: 1,400 from the zone with a range of 1,275, and a new order every 42 s)
            if (!hunted && Flat(p, q) < 220f) continue;
            Go(bus, new List<int> { u }, q, 40f, -9101); Note(b, u, "Guns"); S(b, "guns_placed"); if (Few(gunLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: gun {u} (range {max:0}) goes to {Flat(q, goal):0} from {zone.Data.HUDText}");
        }
        return all;
    }
    // Mortars on infantry (Osama 24 Dec 2026, 02:56: "mortars are good, the AI should be using them whenever they see infantry or spot an infantry position and mortar it, this should be always happening"). Every mortar that is loaded
    // shells, every 25 s, the infantry position seen in the last 40 s that is worth most and in its range, a single squad too; not within 120 of ours, and two mortars on one place only when 150 points or more stand there
    static readonly List<(Vector3 at, float t, string side)> mortared = new();
    static void MortarInfantry(EcsEventBus bus, List<Bot> team, float now)
    {
        if (gunsBroken || team.Count == 0) return; mortared.RemoveAll(m => now - m.t > 20f); var foot = Known2(team[0]).Where(e => now - e.T < 40f && e.Type == 2).ToList(); if (foot.Count == 0) return;
        var spots = foot.Select(e => (at: e.At, worth: foot.Where(o => Flat(o.At, e.At) < 80f).Sum(o => o.Cost))).OrderByDescending(x => x.worth).ToList(); List<Vector3> ours = null;
        foreach (var b in team) foreach (var u in b.Mortars.Where(b.Units.ContainsKey).ToList())
        {
            S(b, "mortar_looks"); if (b.Retreating.ContainsKey(u) || Locked(u) || now - gunFired.GetValueOrDefault(u, -99f) < Tune.MortarEvery.For(b.Uid)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; var (min, max) = GunRange(b, u);
            ours ??= team.SelectMany(o => o.Units.Keys).Where(k => !Aboard(k)).Select(PosOf).Where(v => v != Vector3.zero).ToList();
            var t = spots.FirstOrDefault(x => Flat(x.at, p) > min + 20f && Flat(x.at, p) < 0.97f * max && !ours.Any(v => Flat(v, x.at) < 120f) && (x.worth >= 150 || !mortared.Any(m => m.side == b.Side && Flat(m.at, x.at) < 80f))); if (t.worth <= 0) continue;
            try
            {
                CmdFire(bus, new FireMissionPointData { UnitsList = Ints(new List<int> { u }).Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(), GroupName = "", TargetGroupName = "", TargetVector = t.at, AmmoType = AmmoTypeEnum.Basic, Duration = DurationEnum.Short, Dispersion = 40f, ErrorRadius = 0f, Blocking = false, Queue = false });
                gunFired[u] = now; mortared.Add((t.at, now, b.Side)); float pct = GunAmmo(bus, u); gunChecks.Add((b.Uid, u, now, pct)); S(b, "fire_mission"); S(b, "mortar_on_infantry"); if (Few(shotLogs++, 90)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: mortar {u} ({pct:0} % ammo) shells infantry worth {t.worth}, {Flat(p, t.at):0} away (range {min:0}-{max:0}){AimedAt(b, t.at, 80f, now)}");
            }
            catch (Exception e) { gunsBroken = true; Err("mortar", e); return; }
        }
    }
    // enemy positions worth 150 or more within 200 of a unit seen in the last 40 s, the dearest first
    static List<(Vector3 at, int worth)> Masses(Bot b, float now) { var l = Known2(b).Where(e => now - e.T < 40f && e.Type is not (8 or 16)).ToList(); return l.Select(e => (at: e.At, worth: l.Where(o => Flat(o.At, e.At) < 200f).Sum(o => o.Cost))).Where(x => x.worth >= 150).OrderByDescending(x => x.worth).Take(6).ToList(); }
    // shells on an enemy position; true = the squads should wait, shells are on the way
    static bool Barrage(EcsEventBus bus, Bot b, Vector3 at, float worth, float now)
    {
        CheckGuns(bus, now); if (gunsBroken) return false; barrages.RemoveAll(x => now - x.t > 60f); foreach (var x in barrages) if (x.side == b.Side && Flat(x.at, at) < 200f) return now - x.t < ShellWait;
        if (worth < 80f || bots.Any(o => o.TeamUid == b.TeamUid && o.Units.Keys.Any(u => !Aboard(u) && Flat(PosOf(u), at) < 150f))) return false; int n = 0; float quickest = 99f;
        foreach (var o in bots.Where(o => o.TeamUid == b.TeamUid && AiRules.Artillery.On(o.Group.Plus)))
            foreach (var u in o.Units.Where(k => k.Value == Role.Arty).Select(k => k.Key).ToList())
            {
                if (n >= (worth >= 400f ? 6 : 3) || o.Retreating.ContainsKey(u) || Locked(u) || now - gunFired.GetValueOrDefault(u, -99f) < Tune.GunEvery.For(o.Uid)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; var (min, max) = GunRange(o, u); float d = Flat(p, at); if (d < min || d > 0.97f * max || max < 500f) continue; float pct = GunAmmo(bus, u); if (pct is >= 0f and < 1f) { S(o, "gun_empty"); continue; }   // no shells: it would count as fired and hold the attack back for nothing
                try
                {
                    CmdFire(bus, new FireMissionPointData { UnitsList = Ints(new List<int> { u }).Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(), GroupName = "", TargetGroupName = "", TargetVector = at, AmmoType = AmmoTypeEnum.Basic, Duration = DurationEnum.Short, Dispersion = 60f, ErrorRadius = 0f, Blocking = false, Queue = false });
                    gunFired[u] = now; n++; quickest = Math.Min(quickest, AiFacts.GunAim(unitIdOf.GetValueOrDefault(u))); gunChecks.Add((o.Uid, u, now, pct)); S(o, "fire_mission"); if (Few(shotLogs++, 90)) Log($"bot {o.Uid} t={now - o.BattleAt:0}: gun {u} ({pct:0} % ammo) fires at an enemy position worth {worth:0}, {d:0} away (range {min:0}-{max:0}){AimedAt(b, at, 200f, now)}");
                }
                catch (Exception e) { gunsBroken = true; Err("fire mission", e); return false; }
            }
        if (n == 0) return false; barrages.Add((at, now, b.Side, quickest)); return true;
    }
    // Why no gun of the team fires at this place now, for the general ("fires" in the state) and the log. At most 60 characters: the bridge refuses the whole state when it is longer. Distances in km of the map, as every place he reads
    static string WhyNoShells(EcsEventBus bus, Bot b, Vector3 at, float now)
    {
        if (gunsBroken) return "fire missions do not work in this match";
        float left = 999f, gap = 99999f; bool empty = false, close = false, repair = false, moves = false, any = false, ready = false;
        foreach (var o in bots.Where(o => o.TeamUid == b.TeamUid && AiRules.Artillery.On(o.Group.Plus))) foreach (var u in o.Units.Where(k => k.Value == Role.Arty).Select(k => k.Key))
        {
            var (min, max) = GunRange(o, u); if (max < 500f) continue; any = true; if (o.Retreating.ContainsKey(u)) { repair = true; continue; } var p = PosOf(u); if (p == Vector3.zero) continue; float d = Flat(p, at);
            if (d < min) { close = true; continue; } if (d > 0.97f * max) { if (d - 0.97f * max < gap) { gap = d - 0.97f * max; moves = now - gunMoved.GetValueOrDefault(u, -999f) < 90f; } continue; }
            float l = Tune.GunEvery.For(b.Uid) - (now - gunFired.GetValueOrDefault(u, -999f)); if (l > 0f) { left = Math.Min(left, l); continue; } if (GunAmmo(bus, u) is >= 0f and < 1f) empty = true; else ready = true;
        }
        if (!any) return "no guns"; if (ready) return bots.Any(o => o.TeamUid == b.TeamUid && o.Units.Keys.Any(u => !Aboard(u) && Flat(PosOf(u), at) < 150f)) ? "not fired: our own units are too close to the target" : "not fired: the same place was shelled a moment ago";
        if (left < 999f) return FormattableString.Invariant($"reloading, ready in {left:0} s"); if (empty) return "the gun in range has no shells left";
        if (gap < 99999f) return FormattableString.Invariant($"out of range by {Math.Max(0.1f, gap / 1000f):0.0} km{(moves ? ", the gun is moving up" : "")}"); return close ? "the target is too close for the guns" : repair ? "the guns are away for repair or shells" : "no gun in range";
    }
    static float GunAmmo(EcsEventBus bus, int u) { try { return bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.AnyArtilleryAmmo, SpecificAmmoNameFilter = "" }).AmmoCostPercents; } catch { return -1f; } }
    // did it really fire: the ammunition 30 s after the order
    static void CheckGuns(EcsEventBus bus, float now)
    {
        foreach (var c in gunChecks.Where(c => now - c.t > 30f).ToList()) { gunChecks.Remove(c); var b = bots.FirstOrDefault(o => o.Uid == c.bot); if (b == null || !b.Units.ContainsKey(c.gun)) continue; float pct = GunAmmo(bus, c.gun); S(b, pct < c.pct ? "fire_mission_fired" : "fire_mission_silent"); if (Few(gunLogs++, 90)) Log($"bot {c.bot}: gun {c.gun} {(pct < c.pct ? "fired" : "DID NOT FIRE")}: {c.pct:0} -> {pct:0} % ammo"); }
    }
}
