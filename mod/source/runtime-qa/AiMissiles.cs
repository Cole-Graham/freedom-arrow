// What an enemy missile squad is worth to our guns and mortars (Osama 1 Jan 2027, 21:05: "He should always try to smoke or counter battery or both atgm teams"; Virgil V1077, V1088, part D). One such squad costs 65, a gun fires at 150 points and more,
// so a single squad never got a shell of a howitzer or a rocket, and for a mortar it was one squad among the others. Match 41506fde: one kind of squad, 65 points, took 2,120 of his 4,250. missile_worth 0 (today): nothing changes, it is only counted
// where the choice would have been another one. Pure, tested in tools/ai-sim ("missiles")
using System.Collections.Generic;
namespace FreedomArrow;

internal static class AiMissiles
{
    internal const float Would = 3f;   // the factor that is counted with while the number is 0
    internal struct Foe { public float X, Z, Cost, Reach; public bool Squad, Missiles; }   // Reach: of its missile, 0 = not read
    internal struct Spot { public float X, Z, Worth; public bool First; }                // First: a missile squad that has a vehicle of ours in its reach
    internal static float Worth(Foe e, float factor) => e.Missiles && factor > 1f ? e.Cost * factor : e.Cost;
    static float D(float ax, float az, float bx, float bz) => System.MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    // the places for a mortar, the best first: every known squad with what stands within 80 of it
    internal static List<Spot> Mortar(List<Foe> foot, List<(float x, float z)> cars, float factor)
    {
        var l = new List<(Spot s, int n)>();
        foreach (var e in foot)
        {
            var s = new Spot { X = e.X, Z = e.Z }; foreach (var o in foot) if (D(o.X, o.Z, e.X, e.Z) < 80f) s.Worth += Worth(o, factor);
            if (factor > 1f && e.Missiles) { float reach = e.Reach < 300f ? 750f : e.Reach; s.First = cars.Exists(c => D(c.x, c.z, e.X, e.Z) < reach); }
            l.Add((s, l.Count));
        }
        l.Sort((a, b) => a.s.First != b.s.First ? (a.s.First ? -1 : 1) : a.s.Worth != b.s.Worth ? b.s.Worth.CompareTo(a.s.Worth) : a.n.CompareTo(b.n)); return l.ConvertAll(x => x.s);
    }
    // the places for the guns and rockets: what stands within 200 is worth 150 or more, the dearest first, six at most
    internal static List<Spot> Guns(List<Foe> all, float factor)
    {
        var l = new List<(Spot s, int n)>(); foreach (var e in all) { var s = new Spot { X = e.X, Z = e.Z }; foreach (var o in all) if (D(o.X, o.Z, e.X, e.Z) < 200f) s.Worth += Worth(o, factor); if (s.Worth >= 150f) l.Add((s, l.Count)); }
        l.Sort((a, b) => a.s.Worth != b.s.Worth ? b.s.Worth.CompareTo(a.s.Worth) : a.n.CompareTo(b.n)); var r = l.ConvertAll(x => x.s); if (r.Count > 6) r.RemoveRange(6, r.Count - 6); return r;
    }

    // ---- the answer to a missile squad (atgm_answer; Osama: smoke or counter battery or both, always; Virgil V1085) ----
    // one squad, one look. Why: "" = a tube is loaded and in reach, else what is missing. SameTube: one tube is the best for both and no second one is loaded. A cloud that stands needs no second one; shells only where none of ours is near.
    // With one tube: smoke while a vehicle of ours stands in the squad's reach, else shells
    internal struct Look { public bool Cloud, CarInReach, OursNear, SameTube; public float SinceSmoke, SinceShells, Every; public string SmokeWhy, ShellsWhy; }
    internal static (bool smoke, bool shells, string noSmoke, string noShells) Answer(Look l)
    {
        string s = l.Cloud ? "cloud" : l.SinceSmoke < l.Every ? "done" : l.SmokeWhy, h = l.SinceShells < l.Every ? "done" : l.OursNear ? "ours_near" : l.ShellsWhy;
        if (s == "" && h == "" && l.SameTube) { if (l.CarInReach) h = "one_tube"; else s = "one_tube"; }
        return (s == "", h == "", s, h);
    }
    internal const float GuessEvery = 90f, Beat = 12f;   // Beat: so long after its last order a tube is free again for an answer
}

// Enemy missile squads that have fired at us, seen or not (launch_seen, guess_for; Osama: "the AI gets to see the ATGM team for 10 seconds after an enemy atgm fires"; Virgil V1083, V1085). From the missile in the air, hit or miss, never from the aiming.
//  - launch_seen seconds after its last missile the squad counts as seen, at its true place; then this last place ages like every other sighting
//  - until guess_for seconds after that missile it is a guess: the place rounded to a grid of 100 m. 6,244 missiles in 50 matches: without a new missile 79 % were still within 100 m after 40 s, 56 % after 120 s, 35 % after 300 s
//  - gone when it is dead and we know it, or when one of ours has stood there for 6 s and sees nobody
internal sealed class LaunchBook
{
    internal sealed class Entry { public long Key; public float X, Z, First, Last, Seen = -1f, Empty = -1f, Reach, Cost; public int Missiles, Kills, Uid, Card; }
    readonly Dictionary<long, Entry> l = new(); internal int Count => l.Count; internal IEnumerable<Entry> All => l.Values; internal Entry Of(long k) => l.TryGetValue(k, out var e) ? e : null;
    static float D(float ax, float az, float bx, float bz) => System.MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    internal Entry Fired(long k, float x, float z, float reach, float cost, int uid, int card, float now)
    {
        if (!l.TryGetValue(k, out var e) || D(e.X, e.Z, x, z) > 50f) { int kills = 0; if (e != null && now - e.Last < 20f) kills = e.Kills; l[k] = e = new Entry { Key = k, First = now, Kills = kills }; }   // another place: another entry
        e.X = x; e.Z = z; e.Last = e.Seen = now; e.Empty = -1f; e.Reach = reach; e.Cost = cost; e.Uid = uid; e.Card = card; e.Missiles++; return e;
    }
    internal void Killed(long k) { if (l.TryGetValue(k, out var e)) e.Kills++; }
    internal void Gone(long k) => l.Remove(k);
    // at: where it is now, null: it does not exist any more. Only asked while it counts as seen
    internal void Pass(float now, float seenFor, float guessFor, System.Func<Entry, (float x, float z)?> at, List<(float x, float z)> ours)
    {
        foreach (var e in new List<Entry>(l.Values))
        {
            float age = now - e.Last; if (age <= seenFor) { if (at(e) is { } p) { e.X = p.x; e.Z = p.z; e.Seen = now; } else l.Remove(e.Key); continue; }
            if (age > System.Math.Max(guessFor, seenFor + 75f)) { l.Remove(e.Key); continue; }
            if (!ours.Exists(p => D(p.x, p.z, e.X, e.Z) < EnemyMemory.Close)) e.Empty = -1f; else if (e.Empty < 0f) e.Empty = now; else if (now - e.Empty > 6f) l.Remove(e.Key);
        }
    }
    internal static bool Sight(Entry e, float seenFor, float now) => seenFor > 0f && now - e.Seen < 75f;
    internal static bool Guess(Entry e, float seenFor, float guessFor, float now) => guessFor > 0f && now - e.Last > seenFor && now - e.Last <= guessFor;
    internal static (float x, float z) Round(Entry e) => (System.MathF.Round(e.X / 50f) * 50f, System.MathF.Round(e.Z / 50f) * 50f);
}
