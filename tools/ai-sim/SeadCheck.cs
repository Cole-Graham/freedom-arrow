// sead-test: the money for what the general and the server ask for by name. Osama 27 Dec 2026: "the AI should buy as many SEAD planes as he can whatever he's floating"; "I want you to be able to override and control everything".
// S1 a SEAD plane asked for by name is paid from all the money, also right after losses; S2 it does not move the army's money into the plane fund; S3 the deck text marks SEAD planes; S4 strike planes as before; S5 "force". usage: ai-sim TABLES SPAAG sead-test [-v]
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;

internal static class SeadCheck
{
    static int passed, failed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; Console.WriteLine($"FAIL {test}: {what}"); } }
    static AiBuy.In In(float money, float t, float paid = 0f, bool lost = false) => new() { Money = money, Age = t, PlanePaid = paid, NoPlanes = lost, RearNeed = 3000f, OnHand = 3000f, LrSams = 3, Spaags = 3, Scouts = 2, AaHelis = 1, FrontAas = 5, Mortars = 1, Tanks = 4, Squads = 13, Fighting = 20, Enemies = 3,
        Value = new() { [AiRole.Armor] = 700f, [AiRole.Inf] = 600f, [AiRole.AT] = 400f, [AiRole.Ifv] = 300f } };
    static AiBuy New(List<AiCard> d, int seed = 1) => new(d.ToList(), new Random(seed)) { Plus = true, Free = true };
    static AiBuy.Request Ask(string name, float t, int n = 1) => new() { Name = name, Count = n, At = t };
    internal static int Run(List<(int id, int country, string name)> specs, Func<int, int, List<AiCard>> build, bool v)
    {
        verbose = v; passed = failed = 0; int decks = 0; Tune.Reset();
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); var sead = deck.Where(AiBuy.Escorts).ToList(); string d = $"spec {s.id} {s.name}", text = AiGeneral.DeckText(deck, true); if (sead.Count == 0) { Check("S3 deck text", !text.Contains("SEAD plane"), $"{d}: no SEAD plane, none marked"); continue; } decks++;
            var names = sead.Select(c => c.U.Name.Trim()).Distinct().ToList(); string name = names[0]; int cost = sead.Where(c => c.U.Name.Trim() == name).Max(c => c.Cost);
            Check("S3 deck text", names.All(n => text.Contains(n + " ")) && System.Text.RegularExpressions.Regex.Matches(text, "SEAD plane, ").Count == names.Count, $"{d}: {string.Join(", ", names)} marked");
            foreach (bool lost in new[] { false, true })
            {   // 400 s, all the money the plane costs and 10 more, an empty plane fund
                var b = New(deck); b.Decide(In(0f, 400f)); b.Ask(new[] { Ask(name, 401f) }); var q = b.Decide(In(cost + 10f, 403f, 0f, lost));
                Check("S1 bought at once", q != null && AiBuy.Escorts(q.Card) && q.Card.U.Name.Trim() == name && q.Cost <= cost + 10 && b.Requests.Count == 0, $"{d}{(lost ? ", after losses" : "")}: {name} for {q?.Cost}, answer: {string.Join(" / ", b.Answers.Select(a => a.what))}");
            }
            {   // as many as the money covers, and no other answer while it does not
                var b = New(deck); b.Decide(In(0f, 400f)); b.Ask(new[] { Ask(name, 401f, 4) }); int n = 0; float money = 2.5f * cost, t = 403f; for (int k = 0; k < 8; k++, t += 3f) { var q = b.Decide(In(money, t)); if (q == null) continue; money -= q.Cost; if (AiBuy.Escorts(q.Card)) n++; else break; }
                Check("S1 as many as the money covers", n >= 2, $"{d}: {n} for {2.5f * cost:0}"); Check("S1 no refusal", !b.Answers.Any(a => a.what.Contains("own budget")), $"{d}: {string.Join(" / ", b.Answers.Select(a => a.what))}");
            }
            {   // sold again: the plane fund gets back what it had paid (a quarter of what came in), the army the rest
                var b = New(deck); b.Decide(In(0f, 400f)); b.Ask(new[] { Ask(name, 401f) }); var q = b.Decide(In(cost + 10f, 403f)); float left = cost + 10f - (q?.Cost ?? 0); b.Decide(In(left, 406f)); float before = b.PlaneFund; b.Decide(In(left + (q?.Cost ?? 0), 409f, q?.Cost ?? 0));
                float share = 0.25f * (cost + 10f); Check("S2 paid back to where it came from", q != null && Math.Abs(b.PlaneFund - before - share) < 2f, $"{d}: plane fund {before:0} -> {b.PlaneFund:0} after {q?.Cost} came back, it had paid {share:0}");
            }
            var strike = deck.FirstOrDefault(c => c.R == AiRole.Air && c.Strike && !c.Sead && !c.U.Name.Contains("A-10") && !names.Contains(c.U.Name.Trim()));
            if (strike != null) { var b = New(deck); b.Decide(In(0f, 400f)); b.Ask(new[] { Ask(strike.U.Name.Trim(), 401f) }); b.Decide(In(3000f, 403f)); b.Decide(In(3000f, 406f)); Check("S4 a strike plane as before", b.Answers.Any(a => a.what.Contains("planes are bought from their own budget")), $"{d}: {strike.U.Name.Trim()}: {string.Join(" / ", b.Answers.Select(a => a.what))}"); }
            // S5: an order goes past all of it
            var any = strike ?? deck.First(c => c.R == AiRole.Armor); { var b = New(deck); b.Decide(In(0f, 100f)); b.Orders.Add(new AiBuy.Order { Id = "o1", Name = any.U.Name.Trim(), Count = 2 }); var q = b.Decide(In(5000f, 103f, 0f, true)); var q2 = b.Decide(In(5000f, 106f, 0f, true)); Check("S5 force", q?.Card.U.Name.Trim() == any.U.Name.Trim() && q2?.Card.U.Name.Trim() == any.U.Name.Trim() && b.Orders.Count == 0 && b.Outcomes.Count == 1 && b.Outcomes[0].state == "done", $"{d}: 2 {any.U.Name.Trim()} in the third minute after losses: {string.Join(" / ", b.Outcomes)}"); }
            { var b = New(deck); b.Decide(In(0f, 100f)); b.Orders.Add(new AiBuy.Order { Id = "o2", Name = any.U.Name.Trim() }); b.Orders.Add(new AiBuy.Order { Id = "o3", Name = "Death Star" }); b.Orders.Add(new AiBuy.Order { Id = "o4", Name = any.U.Name.Trim(), Loadout = "no such thing" }); b.Decide(In(5f, 103f)); Check("S5 force refused", b.Orders.Count == 0 && b.Outcomes.Count == 3 && b.Outcomes.All(o => o.state == "refused") && b.Outcomes[0].why.Contains("not enough money") && b.Outcomes[1].why.Contains("not in the deck") && b.Outcomes[2].why.Contains("no loadout"), $"{d}: {string.Join(" / ", b.Outcomes)}"); }
        }
        Check("S0 decks", decks >= 5, $"{decks} specs with a SEAD plane"); Console.WriteLine($"sead-test: {passed} of {passed + failed} passed"); return failed > 0 ? 1 : 0;
    }
}
