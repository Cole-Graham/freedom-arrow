// The enemy as the LLM general knows him (Osama 25 Dec 2026: "He should have a more accurate picture of what he's seen from the Enemy"). Only what units of his side have spotted, at the place and the age they spotted it, and what a player
// learns from the game: which kind of unit killed one of ours, the points on the scoreboard, the income rules. Never the enemy's purchases, money, deck or a unit nobody has seen.
// Until then he got the squads and vehicles of the last 75 s as a number for each zone: a median 24 % of the enemy that was there (match g111), and no helicopters or planes.
//  - a unit stays until we know that it was destroyed. Its place counts for a while: squads, scouts, AA and artillery 5 min, other vehicles 2 min (four matches: after 5 min 70 % of the squads were alive and within 700 of the place, 24 % of
//    the tanks and IFVs); then it is still in the list of the enemy army, for 10 and 5 min. A place one of ours stands at without seeing him any more does not count
//  - places are zones, no distances and directions (Osama: "Keeping it high level like this is probably good to not over load the AI right"); "coming" is who was seen moving toward a zone from outside of it
// Short on purpose: a state is paid again with every later question of the match. No game types: CommanderSpotted.cs fills it.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class EnemyUnit { public string Class = ""; public float X, Z, Vx, Vz, Value, Age; public int From = -1; public bool Placed = true, Air; }   // From: the zone it was last seen at
internal sealed class EnemyPicture
{
    internal const float Fresh = 15f, Moves = 2.5f;   // Moves: units a second; a squad on foot walks 5
    public List<EnemyUnit> Units = new(); public Dictionary<string, int> Destroyed = new(); public List<string> Killers = new();
    public int Players; public float Comeback;   // the players on the enemy's side who play; the K/D bonus one of them has got so far (KdIncome.cs: the rule and the K/D are on everybody's screen)
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    static OpsEnemy Of(EnemyUnit u) => new() { X = u.X, Z = u.Z, Value = u.Value, Age = u.Age, Kind = u.Class };
    // for the counts of the general's own code (enemy at a zone, near a group): every unit on the ground with a place, at its full price
    internal List<OpsEnemy> Known() => Units.Where(u => u.Placed && !u.Air).Select(Of).ToList();
    static Dictionary<string, int> Kinds(IEnumerable<EnemyUnit> l) { var d = l.GroupBy(u => u.Class).OrderByDescending(g => g.Sum(u => u.Value)).ToDictionary(g => g.Key, g => g.Count()); return d.Count > 0 ? d : null; }
    IEnumerable<EnemyUnit> At(OpsZone z, List<OpsZone> zones) => Units.Where(u => u.Placed && !u.Air && AiOps.StandsAt(Of(u), z, zones));
    internal Dictionary<string, int> SeenNow(OpsZone z, List<OpsZone> zones) => Kinds(At(z, zones).Where(u => u.Age <= Fresh));
    internal object Remembered(OpsZone z, List<OpsZone> zones) { var l = At(z, zones).Where(u => u.Age > Fresh).ToList(); return l.Count == 0 ? null : new { points = (int)l.Sum(u => u.Value), seconds_ago = (int)l.Min(u => u.Age), units = Kinds(l) }; }
    // the zone a unit goes for: the nearest within 25 degrees of its way, when it is outside of it
    static OpsZone Goal(EnemyUnit u, List<OpsZone> zones)
    {
        float v = MathF.Sqrt(u.Vx * u.Vx + u.Vz * u.Vz); if (u.Air || !u.Placed || u.Age > Fresh || v < Moves) return null;
        return zones.Select(z => (z, d: D(u.X, u.Z, z.X, z.Z))).Where(q => q.d > q.z.Radius && q.d < 2500f && ((q.z.X - u.X) * u.Vx + (q.z.Z - u.Z) * u.Vz) / (v * q.d) > 0.906f).OrderBy(q => q.d).Select(q => q.z).FirstOrDefault();
    }
    // "437 from Charlie": points seen on their way to this zone, 100 or more; the zone most of them were last seen at, when there is one
    internal string Coming(OpsZone z, List<OpsZone> zones, Func<int, string> name)
    {
        var l = Units.Where(u => Goal(u, zones) == z).ToList(); if (l.Sum(u => u.Value) < 100f) return null;   // one squad on a walk is no attack
        var from = l.Where(u => u.From >= 0 && u.From != z.Id).GroupBy(u => u.From).OrderByDescending(g => g.Sum(u => u.Value)).FirstOrDefault(); return $"{l.Sum(u => u.Value):0}{(from == null ? "" : $" from {name(from.Key)}")}";
    }
    // the enemy army as seen: class -> [believed alive, destroyed by us, seconds since one was last seen]
    internal Dictionary<string, int[]> Army()
    {
        int Dead(string k) => Destroyed.GetValueOrDefault(k); var d = Units.GroupBy(u => u.Class).OrderByDescending(g => g.Sum(u => u.Value)).ToDictionary(g => g.Key, g => new[] { g.Count(), Dead(g.Key), (int)g.Min(u => u.Age) });
        foreach (var k in Destroyed.Keys) if (!d.ContainsKey(k)) d[k] = new[] { 0, Dead(k), -1 }; return d.Count > 0 ? d : null;
    }
    internal Dictionary<string, int> Unseen() { var d = Killers.GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count()); return d.Count > 0 ? d : null; }
    internal float Believed => Units.Sum(u => u.Value);
    // What the enemy can have: the start and the income of everybody who plays there, less what he has lost. A sold plane gives its price back, so it changes nothing. It counts his unspent money too: an upper bound
    internal int Total(float age, float income, float destroyed) => (int)Math.Max(Believed, Players * (1500f + 200f * income * Math.Max(0f, age) / 60f + Comeback) - destroyed);
}
