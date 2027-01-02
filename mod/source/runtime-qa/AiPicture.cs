// The enemy as the LLM general knows him (Osama 25 Dec 2026: "He should have a more accurate picture of what he's seen from the Enemy"). Only what units of his side have spotted, at the place and the age they spotted it, and what a player
// learns from the game: which kind of unit killed one of ours, the points on the scoreboard, the income rules. Never the enemy's purchases, money, deck or a unit nobody has seen.
// Until then he got the squads and vehicles of the last 75 s as a number for each zone: a median 24 % of the enemy that was there (match g111), and no helicopters or planes.
//  - a unit stays until we know that it was destroyed. Its place counts for a while: squads, scouts, AA and artillery 5 min, other vehicles 2 min (four matches: after 5 min 70 % of the squads were alive and within 700 of the place, 24 % of
//    the tanks and IFVs); then it is still in the list of the enemy army, for 10 and 5 min. A place one of ours stands at without seeing him any more does not count
//  - a plane is no unit on the field: it is in the list for 60 s after it was last seen and never in a sum of points. It flies home and is sold without a trace, and the next sortie is a new unit (match g113: he was told five fighters, 1,270
//    points, and none was there); how many were seen in the last 5 min is a number of its own
//  - places are zones, no distances and directions (Osama: "Keeping it high level like this is probably good to not over load the AI right"); "coming" is who was seen moving toward a zone from outside of it
// Short on purpose: a state is paid again with every later question of the match. No game types: every rule is here, CommanderSpotted.cs only feeds it; "ai-sim ... picture-test" checks them.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class EnemyUnit { public string Class = ""; public float X, Z, Vx, Vz, Value, Age; public int From = -1; public bool Placed = true, Air, Plane; }   // From: the zone it was last seen at

// Who killed what of ours (Osama 2 Jan 2027, 00:57: "so we should probably log like we lost (tank) to (helo) like we lost unit name to unit name"; Virgil V1106). In his match 665b16d2 the general asked for a tank seven answers in a row while four helicopters
// shot every one of them from 1,800 m and more: he had a count of helicopters and a count of losses, and nothing that joins them. The losses of the last 90 s, newest first, one line for each group and killer. Of a killer nobody saw only its name and class, as the
// game tells a player, no distance. The server makes the sentences (bridge.py); losses_told 0: nothing is sent
internal sealed class LossLine { public string group { get; set; } public Dictionary<string, int> lost { get; set; } public string to { get; set; } public string kind { get; set; } public int? from_m { get; set; } public int seconds_ago { get; set; } public bool? unseen { get; set; } }
internal sealed class LossBook
{
    internal const float Tells = 90f; internal const int Most = 8; readonly List<(float t, string group, string unit, string by, string kind, int from, bool seen, float cost)> all = new();
    internal void Clear() => all.Clear();
    // from: metres as on the unit card, 0 when not known
    internal void Add(float now, string group, string unit, string by, string kind, int from, bool seen, float cost) { all.RemoveAll(q => now - q.t > Tells || q.t > now); all.Add((now, group ?? "", unit.Trim(), by.Trim(), kind ?? "", seen ? from : 0, seen, cost)); }
    internal List<LossLine> Told(float now)
    {
        var l = all.Where(q => now - q.t is >= 0f and <= Tells).GroupBy(q => (q.group, q.by, q.seen)).OrderByDescending(g => g.Max(q => q.t)).Take(Most).Select(g => new LossLine { group = g.Key.group == "" ? null : g.Key.group, to = g.Key.by, kind = g.First().kind == "" ? null : g.First().kind,
            lost = g.GroupBy(q => q.unit).OrderByDescending(u => u.Sum(q => q.cost)).Take(6).ToDictionary(u => u.Key, u => u.Count()), from_m = g.Max(q => q.from) is > 0 and var m ? (int)Math.Round(m / 100f) * 100 : null, seconds_ago = (int)(now - g.Max(q => q.t)), unseen = g.Key.seen ? null : true }).ToList(); return l.Count > 0 ? l : null;
    }
}
// what was spotted, and what became of it. A unit is known by its key; the time is in seconds and only runs forward
internal sealed class EnemyMemory
{
    internal const float Fresh = 15f, PlaneStays = 60f, AirPlace = 30f, Sorties = 300f, Close = 120f; const int Foot = 2, Heli = 8, Plane = 16;
    sealed class Spot { public float X, Z, Vx, Vz, T = -1f, Empty = -1f, Eyes = -1f; public int Cost, Type, From = -1; public bool Placed = true; public string Class = ""; }
    readonly Dictionary<long, Spot> spots = new(); readonly HashSet<long> ever = new(), dead = new(); readonly Dictionary<string, int> destroyed = new(); readonly List<(string kind, float t)> killers = new(); readonly Dictionary<long, (string kind, float t)> planes = new();
    internal bool Dead(long k) => dead.Contains(k); internal bool Ever(long k) => ever.Contains(k); internal int Count => spots.Count;
    // squads, scouts, AA and artillery stay where they are longer than tanks and carriers
    static bool Stays(Spot s) => s.Type == Foot || s.Class is "long-range SAM" or "short-range SAM" or "AA gun" or "tube artillery" or "rocket artillery" or "recon vehicle";
    static float Listed(Spot s) => s.Type == Plane ? PlaneStays : Stays(s) ? 600f : 300f; static float Here(Spot s) => s.Type >= Heli ? AirPlace : Stays(s) ? 300f : 120f;
    // our side sees it now; byMissile: nobody does, it has just fired at us (launch_seen), so a unit it kills is still one that was killed by somebody nobody sees
    internal void See(long k, int type, string kind, int cost, float x, float z, float now, bool byMissile = false)
    {
        if (dead.Contains(k)) return; if (!spots.TryGetValue(k, out var s)) spots[k] = s = new Spot { Class = kind, Type = type }; ever.Add(k); if (type == Plane) planes[k] = (kind, now);
        float dt = now - s.T; bool track = s.T >= 0f && dt is > 0.5f and < 7f; if (s.T < 0f || dt > 0.5f) { s.Vx = track ? (x - s.X) / dt * 0.6f + s.Vx * 0.4f : 0f; s.Vz = track ? (z - s.Z) / dt * 0.6f + s.Vz * 0.4f : 0f; }
        s.X = x; s.Z = z; s.T = now; if (!byMissile) s.Eyes = now; s.Cost = cost; s.Placed = true; s.Empty = -1f;
    }
    // the game's record of a dead unit of the enemy. We know of it when one of ours did it, or when we were looking; else it stays in the list until it is too old. Destroyed by us: only what we had spotted, once
    internal void Died(long k, string kind, bool byUs, float now)
    {
        if (!dead.Add(k)) return; bool seen = spots.TryGetValue(k, out var s) && now - s.T < Fresh; if (byUs && ever.Contains(k)) destroyed[kind] = destroyed.GetValueOrDefault(kind) + 1; if (byUs || seen) spots.Remove(k);
    }
    // one of ours was killed by this kind of unit; k: the killer, only told when nobody sees it
    internal void KilledUs(long k, string kind, float now) { if (!InSight(k, now)) killers.Add((kind, now)); }
    internal bool InSight(long k, float now) => spots.TryGetValue(k, out var s) && now - s.Eyes < Fresh && s.Eyes >= 0f;
    // every pass. there: does the unit still exist; records: the game's death records come (Died), without them a unit that is gone while we look at it was destroyed; ours: where our units are, planes left out
    internal void Pass(float now, Func<long, bool> there, bool records, List<(float x, float z)> ours)
    {
        foreach (var (k, s) in spots.ToList())
        {
            float age = now - s.T; if (age > Listed(s)) { spots.Remove(k); continue; }
            if (!records && age < Fresh && !there(k)) { spots.Remove(k); dead.Add(k); destroyed[s.Class] = destroyed.GetValueOrDefault(s.Class) + 1; continue; }
            if (age > Here(s)) s.Placed = false; if (!s.Placed || age < 8f) continue;
            // one of ours stands at that place for 6 s and does not see it: it has gone
            if (!ours.Any(p => EnemyPicture.D(p.x, p.z, s.X, s.Z) < Close)) s.Empty = -1f; else if (s.Empty < 0f) s.Empty = now; else if (now - s.Empty > 6f) s.Placed = false;
        }
        killers.RemoveAll(q => now - q.t > 180f); foreach (var k in planes.Where(q => now - q.Value.t > Sorties).Select(q => q.Key).ToList()) planes.Remove(k);
    }
    // seen_stays (Virgil V839, d5): squads on foot seen near a place in the last "most" seconds that the push has forgotten (it keeps an enemy for Forgets seconds) and that are, as far as we know, still there. Over 22 matches, 2,938 pushes, 1.9 times as much
    // stood in the zone as was counted (Osama 31 Dec 2026, Bravo: 30 counted, 1,235 there)
    internal const float Forgets = 75f;
    internal List<(float x, float z, int cost)> Hidden(float x, float z, float within, float most, float now) => spots.Values.Where(s => s.Type == Foot && s.Placed && now - s.T > Forgets && now - s.T <= most && EnemyPicture.D(s.X, s.Z, x, z) < within).Select(s => (s.X, s.Z, s.Cost)).ToList();
    // missile squads somebody has seen and nobody sees any more, where they were last seen, from 75 s on until LastSeen (Virgil V1080 a: after 180 s 57 % were still within 100 m); not one that one of ours has found gone
    internal const float LastSeen = 180f;
    internal List<(long key, float x, float z, int cost, float age)> MissileSquads(float now) => spots.Where(q => q.Value is { Type: Foot, Placed: true, Class: "AT infantry", Eyes: >= 0f } s && now - s.Eyes > Forgets && now - s.Eyes <= LastSeen).Select(q => (q.Key, q.Value.X, q.Value.Z, q.Value.Cost, now - q.Value.Eyes)).ToList();   // by eyes: one known by its missile alone has the shorter guess of LaunchBook
    internal EnemyPicture Picture(List<OpsZone> zones, float now, int players, float comeback)
    {
        foreach (var s in spots.Values) if (s.Type < Heli && now - s.T < Fresh && zones.OrderBy(z => EnemyPicture.D(z.X, z.Z, s.X, s.Z)).FirstOrDefault() is { } z && EnemyPicture.D(z.X, z.Z, s.X, s.Z) < Math.Max(450f, z.Radius)) s.From = z.Id;
        return new EnemyPicture { Players = players, Comeback = comeback, Destroyed = new(destroyed), Killers = killers.Select(q => q.kind).ToList(), Sorties = planes.Values.GroupBy(q => q.kind).ToDictionary(g => g.Key, g => g.Count()),
            Units = spots.Values.Select(s => new EnemyUnit { Class = s.Class, X = s.X, Z = s.Z, Vx = s.Vx, Vz = s.Vz, Value = s.Cost, Age = now - s.T, From = s.From, Placed = s.Placed, Air = s.Type >= Heli, Plane = s.Type == Plane }).ToList() };
    }
}
internal sealed class EnemyPicture
{
    const float Fresh = EnemyMemory.Fresh, Moves = 2.5f;   // Moves: units a second; a squad on foot walks 5
    public List<EnemyUnit> Units = new(); public Dictionary<string, int> Destroyed = new(); public Dictionary<string, int> Sorties = new(); public List<string> Killers = new(); public List<LossLine> Losses;
    public int Players; public float Comeback;   // the players on the enemy's side who play; the K/D bonus one of them has got so far (KdIncome.cs: the rule and the K/D are on everybody's screen)
    internal static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    static OpsEnemy Of(EnemyUnit u) => new() { X = u.X, Z = u.Z, Value = u.Value, Age = u.Age, Kind = u.Class };
    // for the counts of the general's own code (enemy at a zone, near a group): every unit on the ground with a place, at its full price
    internal List<OpsEnemy> Known() => Units.Where(u => u.Placed && !u.Air).Select(Of).ToList();
    static Dictionary<string, int> Kinds(IEnumerable<EnemyUnit> l) { var d = l.GroupBy(u => u.Class).OrderByDescending(g => g.Sum(u => u.Value)).ToDictionary(g => g.Key, g => g.Count()); return d.Count > 0 ? d : null; }
    // a unit stands at one zone, the nearest within 1,000. (AiOps.StandsAt, for the groups, takes every zone within 450 as well: the zones of Bay of Winds are 700 to 900 apart, so one squad was told at two, match g113)
    internal static bool Stands(float x, float z, OpsZone zone, List<OpsZone> zones) => D(x, z, zone.X, zone.Z) < AiOps.Fight && zones.OrderBy(q => D(x, z, q.X, q.Z)).First() == zone;
    IEnumerable<EnemyUnit> At(OpsZone z, List<OpsZone> zones) => Units.Where(u => u.Placed && !u.Air && Stands(u.X, u.Z, z, zones));
    internal Dictionary<string, int> SeenNow(OpsZone z, List<OpsZone> zones) => Kinds(At(z, zones).Where(u => u.Age <= Fresh));
    internal object Remembered(OpsZone z, List<OpsZone> zones) { var l = At(z, zones).Where(u => u.Age > Fresh).ToList(); return l.Count == 0 ? null : new { points = (int)l.Sum(u => u.Value), seconds_ago = (int)l.Min(u => u.Age), units = Kinds(l) }; }
    // the zone a unit goes for: the nearest within 25 degrees of its way, when it is outside of it
    static OpsZone Goal(EnemyUnit u, List<OpsZone> zones)
    {
        float v = MathF.Sqrt(u.Vx * u.Vx + u.Vz * u.Vz); if (u.Air || !u.Placed || u.Age > Fresh || v < Moves) return null;
        return zones.Select(z => (z, d: D(u.X, u.Z, z.X, z.Z))).Where(q => q.d > q.z.Radius && q.d < 2500f && ((q.z.X - u.X) * u.Vx + (q.z.Z - u.Z) * u.Vz) / (v * q.d) > 0.906f).OrderBy(q => q.d).Select(q => q.z).FirstOrDefault();
    }
    // "437 from Charlie": points seen on their way to this zone, 100 or more; the zone most of them were last seen at, when there is one. Who stands at this zone already (Stands: it is the nearest) is in its known_enemy and not coming to it:
    // match g113, Delta "known_enemy 985, coming 145", and the 145 were three of the 985 (Virgil, 25 Dec 2026)
    internal string Coming(OpsZone z, List<OpsZone> zones, Func<int, string> name)
    {
        var l = Units.Where(u => Goal(u, zones) == z && !Stands(u.X, u.Z, z, zones)).ToList(); if (l.Sum(u => u.Value) < 100f) return null;   // one squad on a walk is no attack
        var from = l.Where(u => u.From >= 0 && u.From != z.Id).GroupBy(u => u.From).OrderByDescending(g => g.Sum(u => u.Value)).FirstOrDefault(); return $"{l.Sum(u => u.Value):0}{(from == null ? "" : $" from {name(from.Key)}")}";
    }
    // the enemy army as seen: class -> [believed alive, destroyed by us, seconds since one was last seen]
    internal Dictionary<string, int[]> Army()
    {
        int Dead(string k) => Destroyed.GetValueOrDefault(k); var d = Units.GroupBy(u => u.Class).OrderByDescending(g => g.Sum(u => u.Value)).ToDictionary(g => g.Key, g => new[] { g.Count(), Dead(g.Key), (int)g.Min(u => u.Age) });
        foreach (var k in Destroyed.Keys) if (!d.ContainsKey(k)) d[k] = new[] { 0, Dead(k), -1 }; return d.Count > 0 ? d : null;
    }
    internal Dictionary<string, int> Unseen() { var d = Killers.GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count()); return d.Count > 0 ? d : null; }
    internal Dictionary<string, int> PlanesSeen() => Sorties.Count > 0 ? Sorties : null;
    // the long-range SAMs with a place: what stands in the way of a strike (tune: strike_needs_sam_down)
    internal List<EnemyUnit> Sams() => Units.Where(u => u.Class == "long-range SAM" && u.Placed).ToList();
    // the one nearest to the straight way from a to b, when it is nearer than reach; d: how near
    internal static EnemyUnit InTheWay(List<EnemyUnit> sams, float ax, float az, float bx, float bz, float reach, out float d)
    {
        EnemyUnit best = null; d = reach; float vx = bx - ax, vz = bz - az, len = vx * vx + vz * vz;
        foreach (var s in sams) { float k = len < 1f ? 0f : Math.Clamp(((s.X - ax) * vx + (s.Z - az) * vz) / len, 0f, 1f), q = D(s.X, s.Z, ax + k * vx, az + k * vz); if (q < d) { d = q; best = s; } }
        return best;
    }
    internal float Believed => Units.Where(u => !u.Plane).Sum(u => u.Value);
    // What the enemy can have: the start and the income of everybody who plays there, less what he has lost. A sold plane gives its price back, so it changes nothing. It counts his unspent money too: an upper bound
    internal int Total(float age, float income, float destroyed) => (int)Math.Max(Believed, Players * (1500f + 200f * income * Math.Max(0f, age) / 60f + Comeback) - destroyed);
}
