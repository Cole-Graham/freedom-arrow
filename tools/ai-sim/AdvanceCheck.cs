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
        Console.WriteLine($"advance: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
}
