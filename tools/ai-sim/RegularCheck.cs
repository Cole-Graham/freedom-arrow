// "regular": rules of the ordinary bots (Lateralus 28 Dec 2026, match 10346180): supply vehicles, the push of two bots to a deeper zone, what is bought in attack and defence.
// It checks that the rules do what they say. It does not show that the bots play better: only a match in the game does.
using FreedomArrow;
static class RegularCheck
{
    internal static int Run()
    {
        int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
        // supply
        AiSupply.Squad Sq(int id, float x, int need, bool missile = false) => new() { Id = id, X = x, Need = need, Missile = missile }; AiSupply.Ride Rd(int id, float x, bool ifv = false) => new() { Id = id, X = x, Ifv = ifv };
        var none = new Dictionary<int, int>();
        var r = AiSupply.Assign(new() { Rd(1, 0) }, new() { Sq(10, 50, 1), Sq(11, 200, 2), Sq(12, 400, 3, true) }, none); Check("one ride: the anti-tank team without missiles first", r.Count == 1 && r[1] == 12);
        r = AiSupply.Assign(new() { Rd(1, 0) }, new() { Sq(10, 50, 1), Sq(11, 200, 2) }, none); Check("then the damaged squad", r[1] == 11);
        r = AiSupply.Assign(new() { Rd(1, 0) }, new() { Sq(10, 50, 1) }, none); Check("then any other", r[1] == 10);
        r = AiSupply.Assign(new() { Rd(1, 0), Rd(2, 380) }, new() { Sq(10, 50, 1), Sq(12, 400, 3, true) }, none); Check("the nearest ride goes", r[2] == 12 && r[1] == 10);
        r = AiSupply.Assign(new() { Rd(1, 0, true) }, new() { Sq(10, 50, 1) }, none); Check("an IFV does not leave its group for a squad that needs nothing", r.Count == 0);
        r = AiSupply.Assign(new() { Rd(1, 0, true) }, new() { Sq(10, 50, 2) }, none); Check("an IFV comes for a damaged squad", r[1] == 10);
        r = AiSupply.Assign(new() { Rd(1, 0) }, new() { Sq(10, 5000, 3, true) }, none); Check("not across the map", r.Count == 0);
        r = AiSupply.Assign(new() { Rd(1, 0), Rd(2, 10) }, new() { Sq(10, 50, 1), Sq(11, 55, 1) }, none); Check("one ride for two squads in one building", r.Count == 1);
        r = AiSupply.Assign(new() { Rd(1, 100), Rd(2, 0) }, new() { Sq(10, 90, 1) }, new() { [2] = 10 }); Check("a ride stays with its squad", r.Count == 1 && r.GetValueOrDefault(2) == 10);
        Check("needs", AiSupply.Need(true, 10, 1, false) == 3 && AiSupply.Need(true, 60, 1, false) == 1 && AiSupply.Need(true, 60, 1, true) == 3 && AiSupply.Need(false, 5, 0.5f, false) == 2 && AiSupply.Need(false, 5, 1, false) == 1 && AiSupply.Need(true, -1, 1, false) == 1 && AiSupply.Need(false, 50, 0.9f, true) == 2);
        // two bots on Charlie, Hotel 1,500 behind it with an enemy worth 500 (match 10346180). b's units are 700 further back than a's
        (float a, float b, int falls) Push(bool pair, float foe)
        {
            var zones = new List<OpsZone> { new() { Id = 3, X = 0, Z = 0, Owner = 1, Points = 2, Share = 0.5f }, new() { Id = 8, X = 0, Z = 1500, Owner = -1, Points = 4, Share = 0.8f } };
            var es = new List<OpsEnemy> { new() { X = 0, Z = 1500, Value = foe } }; var gs = new List<BattleGroup>(); var us = new List<List<OpsUnit>>(); var go = new float[] { -1f, -1f }; var to = new Dictionary<int, (float x, float z)>();
            for (int k = 0; k < 2; k++) { gs.Add(new BattleGroup { Bot = 4 + k, Zone = 3, Deeper = pair || k == 0 ? 8 : -1 }); us.Add(Enumerable.Range(0, 5).Select(i => new OpsUnit { Id = k * 10 + i, X = i * 40 + k * 300, Z = -100 - k * 700, Value = 120 }).ToList()); }
            for (float t = 0; t < 400f; t += 6f)
                for (int k = 0; k < 2; k++)
                {
                    foreach (var o in AiOps.Plan(gs[k], us[k], es, zones, new() { gs[1 - k] }, 0, -3000, t, 200 + t, (x, z) => (x, z))) to[o.Unit] = (o.X, o.Z);
                    if (gs[k].Zone == 8 && gs[k].WaveValue > 0f && go[k] < 0f) go[k] = t;
                    foreach (var u in us[k]) if (to.TryGetValue(u.Id, out var p) && !gs[k].Wave.Contains(u.Id)) { float dx = p.x - u.X, dz = p.z - u.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > 1f) { float s = Math.Min(d, 60f); u.X += dx / d * s; u.Z += dz / d * s; } }
                }
            return (go[0], go[1], gs[0].FallBacks + gs[1].FallBacks);
        }
        foreach (float foe in new[] { 0f, 300f, 500f, 700f }) { var p = Push(true, foe); Console.WriteLine($"push to the deeper zone against {foe:0}: first bot attacks at {p.a:0} s, second at {p.b:0} s"); Check($"both push within 40 s of each other against {foe:0}", p.a >= 0f && p.b >= 0f && MathF.Abs(p.a - p.b) <= 40f); }
        { var p = Push(true, 5000f); Check("no push into five times their strength", p.a < 0f && p.b < 0f); }
        // anti-air and buildings: a hall from x 0 to 60
        var hall = new List<(float x, float z)>(); for (float x = 0; x <= 60; x += 20) for (float z = 0; z <= 200; z += 20) hall.Add((x, z)); var line = Enumerable.Range(0, 30).Select(i => (60f + i * 10f, 100f)).ToList();
        AiPark.Pick(hall, line, (x, z) => x, out float px, out _, out float free); Check("the nearest spot that is 75 from every building", px == 150f && free >= 75f);
        AiPark.Pick(hall, line.Take(5), (x, z) => x, out px, out _, out free); Check("no such spot: the one furthest from the buildings", px == 100f);
        Check("no building: the cheapest spot", AiPark.Pick(new(), line, (x, z) => x, out px, out _, out _) && px == 60f); Check("no ground at all", !AiPark.Pick(hall, line, (x, z) => float.MaxValue, out _, out _, out _));
        // a strike plane without a target (Commander.NoTargetHome)
        bool T(bool guided, bool dumb, bool direct, float spot, float patrol) => PlaneRules.HasTarget(guided, dumb, direct, spot, patrol);
        Check("no enemy known: no target for any load", !T(true, true, true, -1f, -1f)); Check("guided bombs up to 8,000", T(true, false, false, 7900f, -1f) && !T(true, false, false, 8100f, 100f));
        Check("other bombs up to 2,500", T(false, true, false, 2400f, -1f) && !T(false, true, false, 2600f, 100f)); Check("missiles and rockets within the patrol radius", T(false, false, true, -1f, 5900f) && !T(false, false, true, 100f, 6100f)); Check("nothing aboard: no target", !T(false, false, false, 10f, 10f));
        Check("a run goes on without a target in sight, however long", PlaneRules.Busy(true, 200f, 999f)); Check("an order just given counts", PlaneRules.Busy(false, 5f, 999f) && PlaneRules.Busy(false, 999f, 80f)); Check("then it is free", !PlaneRules.Busy(false, 11f, 91f));
        // after its last round a plane turns away from the AA it knows (PlaneRules.TurnAway): flying north (z up), home in the south
        var noAa = new List<(float x, float z)>(); var right = PlaneRules.TurnAway(0f, 0f, 0f, 100f, 0f, -8000f, new List<(float x, float z)> { (-900f, 300f) }); Check("AA on the left: it turns right", right.side == 1 && right.x > 700f && right.z < 0f);
        var left = PlaneRules.TurnAway(0f, 0f, 0f, 100f, 0f, -8000f, new List<(float x, float z)> { (900f, 300f), (1200f, -200f) }); Check("AA on the right: it turns left", left.side == -1 && left.x < -700f && left.z < 0f);
        Check("no AA known: the shorter way home", PlaneRules.TurnAway(0f, 0f, 0f, 100f, 6000f, -3000f, noAa).side == 1 && PlaneRules.TurnAway(0f, 0f, 0f, 100f, -6000f, -3000f, noAa).side == -1); Check("no course known: no turn", PlaneRules.TurnAway(0f, 0f, 0f, 0f, 0f, -8000f, noAa).side == 0);
        // buying
        var buy = new AiBuy(new(), new System.Random(1)); buy.Leans(1, 0f); Check("starts even", buy.Stance == 0f); buy.Leans(1, 30f); Check("moves slowly", buy.Stance is > 0.3f and < 0.5f); buy.Leans(1, 200f); Check("full attack", buy.Stance == 1f); buy.Leans(-1, 400f); Check("full defence", buy.Stance == -1f);
        Console.WriteLine($"regular: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
}
