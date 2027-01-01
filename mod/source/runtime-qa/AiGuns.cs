// Where the guns of the general's team stand, and when one changes its place (Virgil V950 and V956, 1 Jan 2027: in match game-6b80804a 14 of 21 guns were lost in three moments). Until then a gun went to one of four places on a line behind its zone, whoever
// stood there, and stayed. Measured in 46 matches: a rocket salvo that hits one of our vehicles hits another one 200 m beside it in 76 of 100 cases, at 600 m in 6, further away in 1; half of his answers came within 68 s of our first shot from that place.
// Four numbers of the server, each 0 = as before: gun_apart (units between two guns of the team, all bots together), gun_salvos and gun_missions (a launcher, a howitzer changes its place after so many), gun_dump (one gun at a supply dump).
// Here is the choice; CommanderBarrage.cs and CommanderGuns.cs drive. No game types, so that ai-sim "guns" can check it. Units: 1 = 2 m
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal static class AiGuns
{
    internal const float Mission = 25f, Settle = 60f, Beside = 200f, Foe = 700f, HotNear = 500f, HotFor = 30f; internal const int DryAt = 15; internal const string Stays = "stays";   // a mission runs; no second move; the new place so far from the one it fired from; from a known enemy; a hit gun calls those around it; seconds; % of ammunition at which a gun no longer waits for a dump
    internal sealed class Look
    {
        internal int Unit; internal float Now, X, Z, GoalX, GoalZ, HomeX, HomeZ, Max, Fired = -99f, Moved = -99f;   // Goal: the zone, Home: our spawn, Max: its range. Fired, Moved: when, -99 never
        internal bool Busy, Launcher, Mortar, Shown, Hot, Fresh; internal int Missions;                                     // Busy: something to shoot at from here. Shown: he has artillery. Hot: a gun near it was hit since it came here. Missions: fired from this place. Fresh: nobody has sent it to a place yet since it was bought or came back from a dump
        internal List<(float x, float z)> Foes = new(), Others = new(); internal float Apart; internal int Salvos, Howitzer; internal Func<float, float, bool> Ground;   // Others: the other guns, where they stand or go to. Ground: can it stand there
    }
    static float D(float x, float z, float x2, float z2) => MathF.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));
    /// <summary>where it goes now, and why; null: it stays</summary>
    internal static (float x, float z, string why)? Move(Look l)
    {
        int every = l.Launcher ? l.Salvos : l.Howitzer; if (l.Mortar || l.Apart <= 0f && every <= 0) return Line(l);
        bool hunted = l.Foes.Any(f => D(f.x, f.z, l.X, l.Z) < Foe); float d = D(l.X, l.Z, l.GoalX, l.GoalZ); bool place = d < 0.95f * l.Max && d > 600f || l.Busy;
        if (hunted) return l.Now - l.Moved < 40f ? null : Best(l, 0f) is { } h ? (h.x, h.z, "an enemy is near") : Line(l);
        if (l.Now - l.Fired < Mission || l.Now - l.Moved < Settle) return null;
        if (!place) return Best(l, 0f) is { } g ? (g.x, g.z, "to its zone") : Line(l);   // none free: as before, a gun out of reach is of no use
        if (l.Missions > 0)
        {
            string why = l.Hot && l.Apart > 0f ? "a gun near it was hit" : l.Shown && every > 0 && l.Missions >= every ? "it has fired" : ""; if (why != "") return Best(l, Beside) is { } q ? (q.x, q.z, why) : null;
        }
        else if (!l.Fresh) return null;   // match g66: a gun drove after every new target and had not fired after 90 s. It fires first
        return l.Apart > 0f && l.Others.Any(o => D(o.x, o.z, l.X, l.Z) < l.Apart) && Best(l, 0f) is { } p ? (p.x, p.z, "another gun is near") : null;
    }
    /// <summary>the nearest free place: 60 to 90 % of its range from the zone, up to 60 degrees to the left and right of the way to our spawn, away from every known enemy, so far from every other gun; none: two thirds of that</summary>
    internal static (float x, float z)? Best(Look l, float beside)
    {
        float bx = l.HomeX - l.GoalX, bz = l.HomeZ - l.GoalZ, len = MathF.Sqrt(bx * bx + bz * bz); if (len < 1f) return null; bx /= len; bz /= len; float reach = Math.Min(l.Max, Math.Max(len, 700f) / 0.9f); var c = new List<(float x, float z, float d)>();
        for (int f = 60; f <= 90; f += 5) for (int a = -60; a <= 60; a += 5)
        {
            float r = reach * f / 100f, s = MathF.Sin(a * MathF.PI / 180f), k = MathF.Cos(a * MathF.PI / 180f), x = l.GoalX + r * (bx * k - bz * s), z = l.GoalZ + r * (bx * s + bz * k), way = D(x, z, l.X, l.Z);
            if (r <= 600f || way < beside || l.Foes.Any(o => D(o.x, o.z, x, z) < Foe)) continue; c.Add((x, z, way));
        }
        c.Sort((p, q) => p.d.CompareTo(q.d)); if (l.Ground != null) c = c.Where(p => l.Ground(p.x, p.z)).ToList();
        foreach (float apart in l.Apart > 0f ? new[] { l.Apart, l.Apart * 2f / 3f } : new[] { 0f }) foreach (var p in c) if (!l.Others.Any(o => D(o.x, o.z, p.x, p.z) < apart)) return (p.x, p.z);
        return null;
    }
    /// <summary>as it was until 1 Jan 2027: four places on a line behind the zone, by the number of the unit</summary>
    internal static (float x, float z, string why)? Line(Look l)
    {
        float bx = l.HomeX - l.GoalX, bz = l.HomeZ - l.GoalZ, len = MathF.Sqrt(bx * bx + bz * bz); if (len > 1e-5f) { bx /= len; bz /= len; } else bx = bz = 0f; float max = l.Max;
        bool hunted = l.Foes.Any(f => D(f.x, f.z, l.X, l.Z) < Foe); float d = D(l.X, l.Z, l.GoalX, l.GoalZ); if (!hunted && (d < 0.95f * max && d > 600f || l.Busy)) return null;   // busy: it has something to shoot at from here. Match g66: a Paladin with 2,025 range drove after every new target of the general and had not fired after 90 s
        if (l.Now - l.Fired < 25f && !hunted || l.Now - l.Moved < 40f) return null;
        float r = Math.Min(len, Math.Max(0.65f * max, Math.Min(900f, 0.8f * max))), side = (l.Unit % 2 == 0 ? 1 : -1) * (120f + l.Unit % 4 * 80f), x = l.GoalX + bx * r - bz * side, z = l.GoalZ + bz * r + bx * side; if (hunted) { x += bx * 300f; z += bz * 300f; }
        for (int k = 0; k < 6 && D(x, z, l.GoalX, l.GoalZ) < 0.8f * max && l.Foes.Any(f => D(f.x, f.z, x, z) < Foe); k++) { x += bx * 100f; z += bz * 100f; }   // away from the enemy, but never out of range (match g12: 1,400 from the zone with a range of 1,275, and a new order every 42 s)
        return !hunted && D(l.X, l.Z, x, z) < 220f ? (l.X, l.Z, Stays) : (x, z, "");   // Stays: no order, but the next look is 40 s later
    }
    /// <summary>the dumps without a gun of ours at them or on its way there (gun_dump); all of them when it is off</summary>
    internal static List<T> Free<T>(List<T> dumps, Func<T, (float x, float z)> at, List<(float x, float z)> guns, float apart = 300f) => dumps.Where(d => { var p = at(d); return !guns.Any(g => D(g.x, g.z, p.x, p.z) < apart); }).ToList();
    /// <summary>gun_back: within how many units an enemy must be for a gun to set out in reverse. 0: 1,200 as every vehicle; below 0: never. 46 matches: 44 % of the launchers' trips began with a minute in reverse, the nearest enemy was about 2 km away (Virgil V970)</summary>
    internal static float BackWithin(float number) => number == 0f ? 1200f : Math.Max(0f, number);
    /// <summary>watch_stands: has a vehicle or squad on its way to the repair arrived. moved: units since the last look, below 0 not known. 0: within 150 of the dump, also while it still reverses, drives or walks</summary>
    internal static bool Arrived(bool stands, float dist, float moved) => dist < 150f && (!stands || moved >= 0f && moved < Still); internal const float Still = 2.5f;
    /// <summary>does a gun that is short of shells set out now: with a free dump yes, without one only when it is nearly empty</summary>
    internal static bool Leaves(float ammo, bool free) => free || ammo <= DryAt;
}

/// <summary>what one gun did, for the match report: where it was lost, how long after its first shot from there, with another one or alone, and how it spends its time. It counts with every number at 0</summary>
internal sealed class GunBook
{
    internal const float Together = 20f, Near = 300f; internal sealed class Entry { internal bool Launcher; internal float X, Z, At = -1f, First = -1f, Fired = -99f; internal string Where = "spawn"; internal int Missions; }
    internal readonly Dictionary<int, Entry> Guns = new(); readonly List<(float t, float x, float z, int unit, bool counted)> lost = new();
    internal Entry Of(int u, bool launcher) => Guns.TryGetValue(u, out var e) ? e : Guns[u] = new Entry { Launcher = launcher };
    /// <summary>a look: away = on a trip for shells or repair, atDump = it has arrived there, home = how far our spawn is. The seconds since the last look, or 0</summary>
    internal float Seen(Entry e, float now, float x, float z, bool away, bool atDump, float home, float fired)
    {
        float dt = e.At < 0f ? 0f : Math.Min(now - e.At, 20f); bool moves = e.At >= 0f && dt > 0f && MathF.Sqrt((x - e.X) * (x - e.X) + (z - e.Z) * (z - e.Z)) > 2.4f * dt;
        if (moves || away) { e.Missions = 0; e.First = -1f; e.Fired = fired; } else if (fired > e.Fired) { e.Fired = fired; if (e.Missions++ == 0) e.First = fired; }
        e.Where = away ? atDump ? "dump" : "road" : moves ? "road" : home < 400f && e.Missions == 0 ? "spawn" : "place"; e.X = x; e.Z = z; e.At = now; return dt;
    }
    /// <summary>a gun is lost: how many are lost together by it, 0, 1 or 2 (the first one counts when the second one goes)</summary>
    internal int Lost(int u, float now)
    {
        if (!Guns.Remove(u, out var e)) return 0; int n = 0; bool with = false;
        for (int i = 0; i < lost.Count; i++) { var q = lost[i]; if (now - q.t > Together || MathF.Sqrt((q.x - e.X) * (q.x - e.X) + (q.z - e.Z) * (q.z - e.Z)) > Near) continue; with = true; if (!q.counted) { n++; lost[i] = (q.t, q.x, q.z, q.unit, true); } }
        lost.Add((now, e.X, e.Z, u, with)); return with ? n + 1 : 0;
    }
}
