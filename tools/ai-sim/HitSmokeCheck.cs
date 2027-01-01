// "hit-smoke": smoke on a vehicle that an anti-tank missile has just hit (AiHitSmoke.cs; Virgil V927, 1 Jan 2027). It checks the choice, not that the smoke saves the vehicle: only a match shows that, with the lines "HIT" of matches with smoke_hit 1 and 0.
using FreedomArrow;
static class HitSmokeCheck
{
    internal static int Run()
    {
        int bad = 0, n = 0; void Check(string what, string got, string want) { n++; if (got != want) { bad++; Console.WriteLine($"FAIL {what}: \"{got}\", not \"{want}\""); } } void Is(string what, bool ok) => Check(what, ok ? "yes" : "no", "yes");
        AiHitSmoke.Case C(bool lives = true, int near = 0, float squad = 9999f, bool cloud = false, float ready = 0f, string why = "", bool most = false) => new() { Lives = lives, Near = near, Squad = squad, Cloud = cloud, Ready = ready, Why = why, Most = most }; string D(AiHitSmoke.Case c, float since = 0f) => AiHitSmoke.Decide(c, since);
        // 2: when
        Check("hit and alive, no enemy known: a cloud", D(C()), ""); Check("alive, others near: the same", D(C(near: 3)), ""); Check("dead, another of ours within 150 m: a cloud on the place", D(C(lives: false, near: 1)), ""); Check("dead and nobody near: none", D(C(lives: false)), "alone");
        // 3: who, and how much
        Check("a mortar that loads for 6 s: wait", D(C(ready: 6f)), "wait"); Check("loaded 5 s later: a cloud", D(C(), 5f), ""); Check("12 s: too long", D(C(ready: 12f)), "reloading"); Check("6 s more after 5 s: too long", D(C(ready: 6f), 5f), "reloading");
        Check("every mortar too far", D(C(ready: -1f, why: "out of range by 300 m")), "range"); Check("no mortar", D(C(ready: -1f, why: "no gun")), "mortar"); Check("the one in reach has no smoke shells", D(C(ready: -1f, why: "out of range by 300 m, one in reach has no smoke shells")), "shells"); Check("the only one has none", D(C(ready: -1f, why: "no gun, one in reach has no smoke shells")), "shells");
        Check("a cloud stands there", D(C(cloud: true)), "cloud"); Check("the bot had its clouds of this minute", D(C(most: true)), "most"); Check("one that stands comes before the minute", D(C(cloud: true, most: true)), "cloud"); Check("looked at too late: none", D(C(), 11f), "late");
        // 4: not beside an enemy squad
        Check("a known enemy squad at 298 m: none", D(C(squad: 149f)), "close"); Check("at 300 m: a cloud", D(C(squad: 150f)), ""); Check("close, and every mortar too far: close is counted", D(C(squad: 50f, ready: -1f, why: "out of range by 300 m")), "close"); Check("dead beside a squad, others near: none", D(C(lives: false, near: 2, squad: 60f)), "close");
        // the hit
        Is("HJ-12 (through the roof, 140): an anti-tank missile", AiHitSmoke.AntiTank(true, 140f, true)); Is("Kornet", AiHitSmoke.AntiTank(true, 700f, true)); Is("QN-202, 70 mm, against men: not", !AiHitSmoke.AntiTank(true, 70f, true)); Is("a guided shell that is no shaped charge: not", !AiHitSmoke.AntiTank(false, 500f, true)); Is("a missile for the air: not", !AiHitSmoke.AntiTank(true, 200f, false));
        Is("health fell: hit", AiHitSmoke.Struck(20f, 9f)); Is("dead: hit", AiHitSmoke.Struck(20f, 0f)); Is("the same health: a miss, or stopped", !AiHitSmoke.Struck(20f, 20f)); Is("repaired a little: no hit", !AiHitSmoke.Struck(20f, 20.5f)); Is("health not read: no hit", !AiHitSmoke.Struck(0f, 0f));
        // off is off
        Is("smoke_hit is 0 when nobody sends it", Tune.SmokeHit.Today == 0f && Tune.SmokeHit.Value == 0f); Is("only the general's team", AiRules.HitSmoke.On(true) && !AiRules.HitSmoke.On(false));
        Console.WriteLine($"hit-smoke: {n - bad} of {n} passed"); return bad == 0 ? 0 : 1;
    }
}
