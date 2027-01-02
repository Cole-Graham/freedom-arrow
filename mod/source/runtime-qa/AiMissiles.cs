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
}
