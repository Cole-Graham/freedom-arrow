// "advance": the clock of an attack by the shells (AiAdvance.cs; Osama 31 Dec 2026, 20:50, Virgil V782 2). It checks that the clock does what it says, not that attacks are won by it: only a match shows that.
using FreedomArrow;
static class AdvanceCheck
{
    internal static int Run()
    {
        int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
        AiAdvance.Look L(float eta, float ready, float land = 15f, float falls = float.NaN, float held = 0f, bool gone = false, bool now = false, float most = 90f) => new() { Eta = eta, Ready = ready, Land = land, Falls = falls, Held = held, Most = most, Out = gone, NoWait = now };
        Check("950 from the enemy: about a minute to go", AiAdvance.Eta(950f, 500f) is > 55f and < 62f); Check("in sight: no time left", AiAdvance.Eta(400f, 500f) == 0f);
        Check("far away: no shells yet, nobody waits", AiAdvance.Decide(L(120f, 0f)) == (false, false)); Check("25 s to go, loaded: fire, nobody waits", AiAdvance.Decide(L(25f, 0f)) == (true, false));
        Check("5 s to go, loaded: fire and wait for the impact", AiAdvance.Decide(L(5f, 0f)) == (true, true)); Check("the shells are in the air for longer than the way takes: wait", AiAdvance.Decide(L(5f, 30f, falls: 9f)) == (false, true));
        Check("they come down before it is in sight: go", AiAdvance.Decide(L(20f, 30f, falls: 9f)) == (false, false)); Check("they are down: go", AiAdvance.Decide(L(0f, 30f, falls: -1f)) == (false, false));
        Check("no gun that reaches: nobody waits", AiAdvance.Decide(L(5f, -1f)) == (false, false)); Check("a gun that loads and can do it in 90 s: wait", AiAdvance.Decide(L(5f, 40f)) == (false, true));
        Check("a gun that cannot do it in 90 s: nobody waits", AiAdvance.Decide(L(5f, 80f)) == (false, false)); Check("what is left of the 90 s counts", AiAdvance.Decide(L(5f, 40f, held: 60f)) == (false, false)); Check("90 s are over: go", AiAdvance.Decide(L(5f, 0f, held: 90f)) == (true, false));
        Check("the wave is out: fire, hold nobody", AiAdvance.Decide(L(5f, 0f, gone: true)) == (true, false)); Check("his word \"now\": fire, hold nobody", AiAdvance.Decide(L(5f, 0f, now: true)) == (true, false));
        float held = 0f; for (int i = 0; i < 100; i++) if (AiAdvance.Decide(L(5f, 20f, held: held)).hold) held += 3f; Check("a gun that never gets ready holds a wave 90 s at most", held <= 90f);
        Check("smoke after the shells only", !AiAdvance.Smoke(L(10f, 0f), false, true).order && AiAdvance.Smoke(L(10f, 0f), true, true).order); Check("no smoke where one of ours fights", AiAdvance.Smoke(L(10f, 0f), true, false) == (false, false));
        Check("smoke stands before the wave is in sight", AiAdvance.Smoke(L(5f, 0f), true, true) == (true, true) && AiAdvance.Smoke(L(5f, 0f, falls: 10f), true, true) == (false, true) && AiAdvance.Smoke(L(5f, 0f, falls: -1f), true, true) == (false, false));
        Check("a wave that is out and nearly there gets no smoke in its face", !AiAdvance.Smoke(L(5f, 0f, gone: true), true, true).order && AiAdvance.Smoke(L(20f, 0f, gone: true), true, true).order); Check("no mortar with smoke: nobody waits", AiAdvance.Smoke(L(5f, -1f), true, true) == (false, false));
        // the wall of a push (Virgil V794): on the known positions, three clouds 80 apart at most, never where one cloud covers as much
        List<(float, float, float)> F(params (float, float, float)[] l) => l.ToList(); static float Len(((float x, float z) from, (float x, float z) to, float worth, int covered)? w) => w is { } v ? MathF.Sqrt((v.to.x - v.from.x) * (v.to.x - v.from.x) + (v.to.z - v.from.z) * (v.to.z - v.from.z)) : -1f;
        Check("one position: a cloud", AiAdvance.Wall(F((0, 0, 100)), 3) == null); Check("two within one cloud: a cloud", AiAdvance.Wall(F((0, 0, 100), (40, 0, 100)), 3) == null);
        Check("two 120 apart: from the one to the other", AiAdvance.Wall(F((0, 0, 100), (120, 0, 80)), 3) is { covered: 2 } w1 && Math.Abs(Len(w1) - 120f) < 1f); Check("two 400 apart: no wall reaches both, a cloud", AiAdvance.Wall(F((0, 0, 100), (400, 0, 80)), 3) == null);
        var w2 = AiAdvance.Wall(F((0, 0, 50), (90, 10, 300), (180, 0, 200), (500, 0, 60)), 3); Check("a wide front: the dearest part, 160 at most", w2 is { covered: >= 2, worth: >= 500 } && Len(w2) <= 160.5f);
        Check("a gun that fires one shell: no wall", AiAdvance.Wall(F((0, 0, 100), (120, 0, 80)), 1) == null);
        // the small guard (Virgil V792 4)
        OpsZone Q(int looked = 30, int owner = 1, float share = 0.5f, bool foe = false) => new() { Id = 1, Owner = owner, Share = share, Looked = looked, EnemyIn = foe }; List<OpsEnemy> E(float x, float v) => new() { new() { X = x, Value = v, Age = 5f } };
        Check("ours, nobody near, looked at: quiet", AiGuard.Calm(Q(), new())); Check("never or long not looked at: not quiet", !AiGuard.Calm(Q(-1), new()) && !AiGuard.Calm(Q(121), new())); Check("one squad known within 750: not quiet, further away: quiet", !AiGuard.Calm(Q(), E(700, 60)) && AiGuard.Calm(Q(), E(800, 600)));
        Check("not ours, at home or with the enemy in it: never", !AiGuard.Calm(Q(owner: 0), new()) && !AiGuard.Calm(Q(share: 0.2f), new()) && !AiGuard.Calm(Q(foe: true), new()));
        Check("anti-tank team first, then who fits", AiGuard.Stay(new() { (1, false, true, 90f), (2, true, false, 80f), (3, false, false, 60f) }, 150f).SequenceEqual(new[] { 2, 3 })); Check("one squad stays although it is worth more", AiGuard.Stay(new() { (1, false, false, 220f) }, 150f).SequenceEqual(new[] { 1 })); Check("no squad: nobody", AiGuard.Stay(new(), 150f).Count == 0);
        Check("a mortar: first shell down after 15 s, a PLL-09 after 43, a 155 mm after 48 (Virgil V805)", AiAdvance.Land(5f) == 15f && AiAdvance.Land(13.5f) == 43.5f && AiAdvance.Land(18f) == 48f); Check("quick: mortars only, no Tulpan (9 s) and no PLL-09", AiAdvance.Quick(5f) && !AiAdvance.Quick(9f) && !AiAdvance.Quick(13.5f));
        Console.WriteLine($"advance: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
}
