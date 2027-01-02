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
    internal const float Mission = 25f, Settle = 60f, Beside = 200f, Foe = 700f, HotNear = 500f, HotFor = 30f, Inside = 60f, Spread = 40f, Least = 100f, DumpWait = 90f; internal const int DryAt = 15; internal const string Stays = "stays";   // a mission runs; no second move; the new place so far from the one it fired from; from a known enemy; a hit gun calls those around it; seconds; a new place so far outside the shortest range; it stops so near to the place it is sent to; never nearer to another gun; seconds a gun waits for a free dump; % of ammunition at which it does not wait at all
    internal sealed class Look
    {
        internal int Unit; internal float Now, X, Z, GoalX, GoalZ, HomeX, HomeZ, Min, Max, Fired = -99f, Moved = -99f;   // Goal: the zone, Home: our spawn, Min and Max: its range. Fired, Moved: when, -99 never
        internal bool Busy, Launcher, Mortar, Shown, Hot, Fresh; internal int Missions;                                     // Busy: something to shoot at from here. Shown: he has artillery. Hot: a gun near it was hit since it came here. Missions: fired since it was last sent, only orders after which its ammunition was lower. Fresh: nobody has sent it to a place yet since it was bought or came back from a dump
        internal List<(float x, float z)> Foes = new(), Targets = new(), Others = new(), Leaving = new(); internal float Apart; internal int Salvos, Howitzer; internal Func<float, float, bool> Ground; internal bool HasFired => Shown && Missions > 0 && (Launcher ? Salvos : Howitzer) is > 0 and var every && Missions >= every;   // HasFired: its number from here, so it has to get away, also when its zone is another one by now: no fire order on the way. Targets: known enemy positions worth shells. Others: the other guns, where they stand or go to. Leaving: where those that go somewhere are now. Ground: can it stand there
    }
    static float D(float x, float z, float x2, float z2) => MathF.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));
    static bool Reaches(Look l, float x, float z, (float x, float z) t) => D(x, z, t.x, t.z) is var d && d >= l.Min && d < 0.95f * l.Max;
    static bool Free(Look l, float x, float z, float apart) => !l.Others.Any(o => D(o.x, o.z, x, z) < apart) && !l.Leaving.Any(o => D(o.x, o.z, x, z) < apart);
    static float Room(Look l, float x, float z) => l.Others.Count == 0 ? 99999f : l.Others.Min(o => D(o.x, o.z, x, z));
    /// <summary>where it goes now, and why; null: it stays</summary>
    internal static (float x, float z, string why)? Move(Look l)
    {
        int every = l.Launcher ? l.Salvos : l.Howitzer; if (l.Mortar || l.Apart <= 0f && every <= 0) return Line(l);
        bool hunted = l.Foes.Any(f => D(f.x, f.z, l.X, l.Z) < Foe), place = Reaches(l, l.X, l.Z, (l.GoalX, l.GoalZ)) && D(l.X, l.Z, l.GoalX, l.GoalZ) > 600f || l.Targets.Any(t => Reaches(l, l.X, l.Z, t));
        if (hunted) return l.Now - l.Moved < 40f ? null : (Best(l, 0f) ?? Best(l, 0f, false) ?? Best(l, 0f, false, true)) is { } h ? (h.x, h.z, "an enemy is near") : Before(l) is { } o ? (o.x, o.z, "an enemy is near") : null;   // also the old place: a gun that runs from an enemy gets no fire order on the way (GunLeaves)
        if (l.Now - l.Fired < Mission || l.Now - l.Moved < Settle) return null;
        if (!place) return (Best(l, 0f) ?? Best(l, 0f, true, true)) is { } g ? (g.x, g.z, "to its zone") : Before(l);
        if (l.Missions > 0)
        {
            string why = l.Hot && l.Apart > 0f ? "a gun near it was hit" : l.Shown && every > 0 && l.Missions >= every ? "it has fired" : ""; if (why != "") return Best(l, Beside) is { } q ? (q.x, q.z, why) : null;
        }
        else if (!l.Fresh) return null;   // match g66: a gun drove after every new target and had not fired after 90 s. It fires first
        return l.Apart > 0f && Room(l, l.X, l.Z) < l.Apart && Best(l, 0f) is { } p && Room(l, p.x, p.z) >= Room(l, l.X, l.Z) + Inside ? (p.x, p.z, "another gun is near") : null;   // only for more room than it has
    }
    /// <summary>the nearest free place, one that reaches a known target before one that reaches none: 60 to 90 % of its range from the zone and never inside its shortest range, up to 60 degrees to the left and right of the way to our spawn, away from every known enemy, so far from every other gun; none: two thirds of that, then 200 m.
    /// The circle goes at least 120 beyond its shortest range, also when our spawn is nearer to the zone than that (TARS #923: a launcher of 850 to 2,900 at 525 from its zone found no place and never fired). keep: a gun that has a target here gets no place where it has none. far: every distance up to 90 % of its range</summary>
    internal static (float x, float z)? Best(Look l, float beside, bool keep = true, bool far = false)
    {
        float bx = l.HomeX - l.GoalX, bz = l.HomeZ - l.GoalZ, len = MathF.Sqrt(bx * bx + bz * bz); if (len < 1f) return null; bx /= len; bz /= len; float near = Math.Max(600f, l.Min + Inside), end = far ? 0.9f * l.Max : Math.Min(0.9f * l.Max, Math.Max(Math.Max(len, 700f), l.Min + 2f * Inside)), start = far ? near : end * 2f / 3f, step = far ? 60f : end / 18f; var c = new List<(float x, float z, float d)>();
        keep &= l.Targets.Any(t => Reaches(l, l.X, l.Z, t));
        for (float r = start; r <= end + 0.5f; r += step) for (int a = -60; a <= 60; a += 5)
        {
            float s = MathF.Sin(a * MathF.PI / 180f), k = MathF.Cos(a * MathF.PI / 180f), x = l.GoalX + r * (bx * k - bz * s), z = l.GoalZ + r * (bx * s + bz * k), way = D(x, z, l.X, l.Z);
            if (r <= 600f || r < near || way < beside || l.Foes.Any(o => D(o.x, o.z, x, z) < Foe) || keep && !l.Targets.Any(t => Reaches(l, x, z, t))) continue; c.Add((x, z, way + (l.Targets.Count > 0 && !l.Targets.Any(t => Reaches(l, x, z, t)) ? 40000f : 0f)));
        }
        c.Sort((p, q) => p.d.CompareTo(q.d)); if (l.Ground != null) c = c.Where(p => l.Ground(p.x, p.z)).ToList();
        foreach (float apart in l.Apart > 0f ? new[] { l.Apart, l.Apart * 2f / 3f, Least } : new[] { Least }) foreach (var p in c) if (Free(l, p.x, p.z, Math.Max(apart, Least))) return (p.x, p.z);
        return null;
    }
    /// <summary>no free place: the one of before, but only where it can fire at its zone from, on good ground and with no other gun at it; else it stays</summary>
    static (float x, float z, string why)? Before(Look l)
    {
        if (Line(l) is not { } p || p.why == Stays) return null; float r = D(p.x, p.z, l.GoalX, l.GoalZ);
        return D(p.x, p.z, l.X, l.Z) >= Inside && r >= l.Min + Spread && r + Spread < 0.95f * l.Max && Free(l, p.x, p.z, Least) && (l.Ground == null || l.Ground(p.x, p.z)) ? p : null;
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
    /// <summary>does a gun that is short of shells set out now: not while every dump has a gun, but it waits 90 s at most, and not at all when it is nearly empty. ammo: the lower of all its ammunition and its shells alone; a launcher with a full machine gun and no rocket has 20 % of all (TARS #920)</summary>
    internal static bool Leaves(float ammo, bool taken, float waited) => !taken || ammo <= DryAt || waited >= DumpWait;
    internal static float Lower(float all, float shells) => shells >= 0f ? Math.Min(all, shells) : all;
}

/// <summary>what one gun did, for the match report: where it was lost, how long after its first shot from there, with another one or alone, and how it spends its time. It counts with every number at 0</summary>
internal sealed class GunBook
{
    internal const float Together = 20f, Near = 300f; internal sealed class Entry { internal bool Launcher; internal float X, Z, At = -1f, First = -1f; internal string Where = "spawn"; internal int Unit, Missions; }
    internal readonly Dictionary<int, Entry> Guns = new(); readonly List<(float t, float x, float z, int unit, bool counted)> lost = new();
    internal Entry Of(int u, bool launcher) => Guns.TryGetValue(u, out var e) ? e : Guns[u] = new Entry { Unit = u, Launcher = launcher };
    /// <summary>missions since it was last sent: every shell of an order given after the last order to go, whatever its movement says. 0 only when it is sent, on a trip or lost. Missions, First and Where of the entry are for the report: there a gun that still rolls is on the road (TARS #931: a stopped gun rolls on for a second,
    /// one look was missing, and its first shot from the new place was taken for one from the road)</summary>
    internal int Since(int u) => since.GetValueOrDefault(u); readonly Dictionary<int, int> since = new();
    // By the ORDER of what happened, never by comparing times (TARS #927): in one frame a gun can get its fire order and then an order to go (Fires, then Artillery), and as well first the order to go and then a fire order (Artillery, then Press): 4 and 23 times in 123 logs.
    // open: the last fire order, its ammunition then, ordered before it was last sent; fell: when the orders were given that lowered the ammunition since the last look
    readonly Dictionary<int, (float at, float pct, bool old)> open = new(); readonly Dictionary<int, List<float>> fell = new();
    /// <summary>a fire order; the one before it is settled with the same reading first, its shell may have fallen since the last look</summary>
    internal void Ordered(int u, float now, float pct) { Read(u, pct); open[u] = (now, pct, false); }
    /// <summary>its ammunition now, below 0 not readable. Less than at the order: one mission, and the order is over. More (it was loaded in between): measured from there</summary>
    internal void Read(int u, float pct)
    {
        if (pct < 0f || !open.TryGetValue(u, out var o) || pct == o.pct) return; if (pct > o.pct) { open[u] = (o.at, pct, o.old); return; }
        open.Remove(u); if (!o.old) since[u] = Since(u) + 1; if (!fell.TryGetValue(u, out var l)) fell[u] = l = new(); if (!Guns.ContainsKey(u)) l.Clear(); l.Add(o.at);   // a mortar is never looked at: its last one only
    }
    internal float? Open(int u) => open.TryGetValue(u, out var o) ? o.at : null; internal void Over(int u) => open.Remove(u);
    /// <summary>it is sent to another place: everything ordered until now belongs to the old one, also what falls later</summary>
    internal void Sent(int u) { since.Remove(u); if (open.TryGetValue(u, out var o)) open[u] = (o.at, o.pct, true); }
    /// <summary>units that are ours no more: nothing of them is kept. Their entry stays for Lost</summary>
    internal void Forget(Func<int, bool> ours) { foreach (int u in open.Keys.Concat(fell.Keys).Concat(since.Keys).Where(u => !ours(u)).ToList()) { open.Remove(u); fell.Remove(u); since.Remove(u); } }
    /// <summary>a look: away = on a trip for shells or repair, atDump = it has arrived there, home = how far our spawn is. The seconds since the last look, or 0</summary>
    internal float Seen(Entry e, float now, float x, float z, bool away, bool atDump, float home)
    {
        float dt = e.At < 0f ? 0f : Math.Min(now - e.At, 20f); bool moves = e.At >= 0f && dt > 0f && MathF.Sqrt((x - e.X) * (x - e.X) + (z - e.Z) * (z - e.Z)) > 2.4f * dt;
        if (away) since.Remove(e.Unit); if (moves || away) { e.Missions = 0; e.First = -1f; } else if (fell.TryGetValue(e.Unit, out var l)) foreach (float at in l) if (e.Missions++ == 0) e.First = at; fell.Remove(e.Unit);
        e.Where = away ? atDump ? "dump" : "road" : moves ? "road" : home < 400f && e.Missions == 0 ? "spawn" : "place"; e.X = x; e.Z = z; e.At = now; return dt;
    }
    /// <summary>a gun is lost: how many are lost together by it, 0, 1 or 2 (the first one counts when the second one goes)</summary>
    internal int Lost(int u, float now)
    {
        open.Remove(u); fell.Remove(u); since.Remove(u); if (!Guns.Remove(u, out var e)) return 0; int n = 0; bool with = false;
        for (int i = 0; i < lost.Count; i++) { var q = lost[i]; if (now - q.t > Together || MathF.Sqrt((q.x - e.X) * (q.x - e.X) + (q.z - e.Z) * (q.z - e.Z)) > Near) continue; with = true; if (!q.counted) { n++; lost[i] = (q.t, q.x, q.z, q.unit, true); } }
        lost.Add((now, e.X, e.Z, u, with)); return with ? n + 1 : 0;
    }
}
