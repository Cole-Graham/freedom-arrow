// "missiles": what an enemy missile squad is worth to guns and mortars (AiMissiles.cs; Virgil V1088 D). The first part is the proof that 0 changes nothing: 200,000 random fields against the old lines, written down here as they were
using FreedomArrow;
static class MissilesCheck
{
    static float D(AiMissiles.Foe a, AiMissiles.Foe b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    internal static int Run()
    {
        int bad = 0, n = 0; void Is(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } } var rng = new Random(1088);
        int off = 0, more = 0; for (int k = 0; k < 200000; k++)
        {
            var l = new List<AiMissiles.Foe>(); int c = rng.Next(0, 14); for (int i = 0; i < c; i++) { bool sq = rng.Next(3) > 0; l.Add(new AiMissiles.Foe { X = rng.Next(0, 900), Z = rng.Next(0, 900), Cost = rng.Next(2, 30) * 5, Squad = sq, Missiles = sq && rng.Next(3) == 0, Reach = rng.Next(0, 3) * 450f }); }
            var cars = Enumerable.Range(0, rng.Next(0, 4)).Select(_ => ((float)rng.Next(0, 1800), (float)rng.Next(0, 1800))).ToList(); var foot = l.Where(e => e.Squad).ToList(); float f = rng.Next(2);   // 0 and 1 are both off
            var oldM = foot.Select(e => (e.X, e.Z, w: (int)foot.Where(o => D(o, e) < 80f).Sum(o => o.Cost))).OrderByDescending(x => x.w).ToList(); var newM = AiMissiles.Mortar(foot, cars, f).Select(s => (s.X, s.Z, w: (int)s.Worth)).ToList();
            var oldG = l.Select(e => (e.X, e.Z, w: (int)l.Where(o => D(o, e) < 200f).Sum(o => o.Cost))).Where(x => x.w >= 150).OrderByDescending(x => x.w).Take(6).ToList(); var newG = AiMissiles.Guns(l, f).Select(s => (s.X, s.Z, w: (int)s.Worth)).ToList();
            if (!oldM.SequenceEqual(newM) || !oldG.SequenceEqual(newG)) off++; if (AiMissiles.Guns(l, 3f).Count < oldG.Count) more++;
        }
        Is("0 and 1: the same places in the same order as before, 200,000 fields", off == 0); Is("3: never fewer places for the guns", more == 0);
        AiMissiles.Foe F(float x, float z, float cost, bool missiles = false, float reach = 0f) => new() { X = x, Z = z, Cost = cost, Squad = true, Missiles = missiles, Reach = reach }; var car = new List<(float, float)> { (800f, 0f) };
        // match 41506fde: one squad of 65 with a reach of 900 (1,800 m), a dearer line squad elsewhere
        var two = new List<AiMissiles.Foe> { F(2000f, 0f, 120f), F(0f, 0f, 65f, true, 900f) };
        Is("today the dearer squad comes first", AiMissiles.Mortar(two, car, 0f)[0].X == 2000f); var m = AiMissiles.Mortar(two, car, 3f); Is("with 3 the missile squad that reaches our vehicle comes first", m[0].X == 0f && m[0].First && m[0].Worth == 195f);
        Is("its missile does not reach a vehicle of ours: by its worth only", !AiMissiles.Mortar(two, new() { (901f, 0f) }, 1.5f)[0].First && AiMissiles.Mortar(two, new() { (901f, 0f) }, 1.5f)[0].X == 2000f);
        Is("a reach that is not read counts as 750", AiMissiles.Mortar(new() { F(0f, 0f, 65f, true) }, new() { (749f, 0f) }, 3f)[0].First && !AiMissiles.Mortar(new() { F(0f, 0f, 65f, true) }, new() { (750f, 0f) }, 3f)[0].First);
        Is("no vehicle of ours at all: none first", !AiMissiles.Mortar(two, new(), 3f).Exists(s => s.First));
        Is("the guns take no single squad today", AiMissiles.Guns(new() { F(0f, 0f, 65f, true, 900f) }, 0f).Count == 0); Is("with 3 they do", AiMissiles.Guns(new() { F(0f, 0f, 65f, true, 900f) }, 3f) is { Count: 1 } g && g[0].Worth == 195f); Is("not with 2 (130)", AiMissiles.Guns(new() { F(0f, 0f, 65f, true, 900f) }, 2f).Count == 0);
        Is("a squad with rockets only counts once", AiMissiles.Guns(new() { F(0f, 0f, 65f) }, 3f).Count == 0);
        Is("missile_worth is 0 when nobody sends it", Tune.MissileWorth.Today == 0f && Tune.MissileWorth.Value == 0f); Is("only the general's team", AiRules.MissileWorth.On(true) && !AiRules.MissileWorth.On(false));
        Console.WriteLine($"missiles: {n - bad} of {n} passed"); return bad == 0 ? 0 : 1;
    }
}
