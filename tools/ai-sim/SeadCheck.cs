// sead-test: the money for what the general and the server ask for by name. Osama 27 Dec 2026: "the AI should buy as many SEAD planes as he can whatever he's floating"; "I want you to be able to override and control everything".
// S1 a SEAD plane asked for by name is paid from all the money, also right after losses; S2 it does not move the army's money into the plane fund; S3 the deck text marks SEAD planes; S4 strike planes as before; S5 "force"; S6 a flight of SEAD planes; S7 a strike plane behind it; S8 float_cap. usage: ai-sim TABLES SPAAG sead-test [-v]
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
    // V493: a deck without a SEAD plane buys a strike plane only with strike_behind_mate and while a mate's SEAD plane is up
    static void NoSead(List<AiCard> deck, string d)
    {
        if (!deck.Any(c => c.R == AiRole.Air && c.Strike && !c.Sead && !c.U.Name.Contains("A-10") && (AiDeck.Heavy(c) || AiDeck.Missiles(c) || c.Lgb >= 2))) return;
        int asked = 0; int Strikes(float number, int mates, int fresh = -1)
        {
            Tune.StrikeBehindMate.Value = number; var b = New(deck); int n = 0;
            for (float t = 400f; t < 1300f; t += 3f) { var i = In(3000f, t); i.DropTarget = i.MissileTarget = i.GuidedTarget = i.BigTarget = 500; i.Enemies = 12; i.MateSeads = mates; i.MateFresh = fresh < 0 ? mates : fresh; i.MateSead = mates > 0; var q = b.Decide(i); if (q != null && q.Card.Strike && !q.Card.Sead && q.Card.R == AiRole.Air) { n++; if (b.SeadAsk) asked++; } }
            Tune.StrikeBehindMate.Value = 0f; return n;
        }
        int off = Strikes(0f, 1), alone = Strikes(1f, 0), with = Strikes(1f, 1); Check("S9 strike plane behind a mate", off == 0 && alone == 0, $"{d}: number 0: {off}, no SEAD plane of the team up: {alone}, one up: {with}"); if (with > 0) behind++;
        Check("S10 it asks no mate for another SEAD plane", asked == 0, $"{d}: {asked} of {with}"); int old = Strikes(1f, 2, 0); Check("S11 not behind planes that are low on fuel", old == 0, $"{d}: {old} behind two that go home soon");
    }
    static int behind;
    internal static int Run(List<(int id, int country, string name)> specs, Func<int, int, List<AiCard>> build, bool v)
    {
        verbose = v; passed = failed = 0; int decks = 0; Tune.Reset();
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); var sead = deck.Where(AiBuy.Escorts).ToList(); string d = $"spec {s.id} {s.name}", text = AiGeneral.DeckText(deck, true); if (sead.Count == 0) { Check("S3 deck text", !text.Contains("SEAD plane"), $"{d}: no SEAD plane, none marked"); NoSead(deck, d); continue; } decks++;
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
            // S6 a flight: saved for, then all at once; S7 the package; S8 no more than the cap in the bank
            AiBuy.Request Flight(float t, int n, string with = "") => new() { Name = name, Count = n, At = t, Flight = true, With = with, WithCount = 1 };
            {
                var b = New(deck); int one = b.SeadPlanes().First(p => p.name == name).price; b.Decide(In(0f, 700f)); b.Ask(new[] { Flight(701f, 3) }); var early = b.Decide(In(3f * one - 5f, 703f)); string says = b.Saving ?? ""; b.Ask(new[] { Flight(715f, 3) }); var q = b.Decide(In(3f * one + 5f, 718f, 0f, true));
                Check("S6 saves for the whole flight", early == null && says.StartsWith("SEAD flight 3 x ") && says.Contains($"({3 * one}), {3 * one - 5} in hand") && says.Length <= 80, $"{d}: {says}"); Check("S6 three at once, also after losses", q != null && q.Cost == 3 * one && q.Extra.Count == 2 && q.Extra.All(c => c == q.Card) && b.Requests.Count == 0 && b.Saving?.StartsWith("SEAD flight") != true, $"{d}: {1 + (q?.Extra.Count ?? 0)} x {q?.Card.U.Name.Trim()} for {q?.Cost}");
                b = New(deck); b.Decide(In(0f, 700f)); AiBuy.Buy late = null; for (float t = 701f; t < 860f && late == null; t += 3f) { b.Ask(new[] { Flight(t, 3) }); late = b.Decide(In(2.2f * one, t)); if (late != null) Check("S6 not longer than 120 s", t >= 820f && late.Cost == 2 * one && late.Extra.Count == 1, $"{d}: at {t - 701:0} s {1 + late.Extra.Count} planes for {late.Cost}"); } Check("S6 it does not save for ever", late != null, $"{d}: bought");
            }
            if (strike != null && name.IndexOf(strike.U.Name.Trim()) < 0)
            {
                var b = New(deck); int one = b.SeadPlanes().First(p => p.name == name).price; string with = strike.U.Name.Trim(); int st = deck.Where(c => c.U.Name.Trim() == with && c.R == AiRole.Air && c.Strike && !c.Sead).Min(c => c.Cost); b.Decide(In(0f, 700f)); b.Ask(new[] { Flight(701f, 2, with) }); var none = b.Decide(In(2f * one + st - 5f, 703f)); string says = b.Saving ?? ""; var a1 = b.Decide(In(2f * one + st + 5f, 706f)); var a2 = b.Decide(In(st + 5f, 709f));
                Check("S7 the package", none == null && says.StartsWith("strike package 2 x ") && says.EndsWith($"({2 * one + st}), {2 * one + st - 5} in hand") && says.Length <= 80 && a1?.Extra.Count == 1 && AiBuy.Escorts(a1.Card) && a2?.Card.U.Name.Trim() == with && !AiBuy.Escorts(a2.Card), $"{d}: {says}; {a1?.Cost} then {a2?.Card.U.Name.Trim()} {a2?.Cost}");
            }
            {
                float Bank(float cap) { Tune.Reset(); Tune.FloatCap.Value = cap; var b = New(deck, 3); float m = 1500f, sum = 0f; int n = 0, planes = 0; for (float t = 700f; t < 1000f; t += 3f) { m += 15f; var q = b.Decide(In(m, t)); if (q != null) { m -= q.Cost; if (q.Card.R == AiRole.Air) planes++; } if (t > 760f) { sum += m; n++; } } Tune.Reset(); if (planes > 0) return 9999f; return sum / n; }
                float free = Bank(0f), held = Bank(400f); Check("S8 the bank with a cap of 400", held <= 400f && held <= free, $"{d}: {free:0} on average without, {held:0} with it, no plane bought for it");
            }
            // S5: an order goes past all of it
            var any = strike ?? deck.First(c => c.R == AiRole.Armor); { var b = New(deck); b.Decide(In(0f, 100f)); b.Orders.Add(new AiBuy.Order { Id = "o1", Name = any.U.Name.Trim(), Count = 2 }); var q = b.Decide(In(5000f, 103f, 0f, true)); var q2 = b.Decide(In(5000f, 106f, 0f, true)); Check("S5 force", q?.Card.U.Name.Trim() == any.U.Name.Trim() && q2?.Card.U.Name.Trim() == any.U.Name.Trim() && b.Orders.Count == 0 && b.Outcomes.Count == 1 && b.Outcomes[0].state == "done", $"{d}: 2 {any.U.Name.Trim()} in the third minute after losses: {string.Join(" / ", b.Outcomes)}"); }
            { var b = New(deck); b.Decide(In(0f, 100f)); b.Orders.Add(new AiBuy.Order { Id = "o2", Name = any.U.Name.Trim() }); b.Orders.Add(new AiBuy.Order { Id = "o3", Name = "Death Star" }); b.Orders.Add(new AiBuy.Order { Id = "o4", Name = any.U.Name.Trim(), Loadout = "no such thing" }); b.Decide(In(5f, 103f)); Check("S5 force refused", b.Orders.Count == 0 && b.Outcomes.Count == 3 && b.Outcomes.All(o => o.state == "refused") && b.Outcomes[0].why.Contains("not enough money") && b.Outcomes[1].why.Contains("not in the deck") && b.Outcomes[2].why.Contains("no loadout"), $"{d}: {string.Join(" / ", b.Outcomes)}"); }
        }
        {   // S12, V499: the deck of bots 8 and 9 in match d44ec0c3 (Armored Brigade + USMC), a guided target of 380 known. Planes used up: none, both X-47B, every plane with guided bombs
            var deck = build(4003, 2); string First(Func<string, bool> gone)
            {
                Tune.PlaneShare.Value = 1f; Tune.PlaneCap.Value = 5000f; var b = New(deck); b.Limit = id => (deck.First(c => c.U.Id == id).U.Name.Trim() is var n && gone(n) ? 2 : 0, 2); string first = "none"; float m = 0f;
                for (float t = 1100f; t < 1700f && first == "none"; t += 3f) { m = Math.Min(m + 12f, 1500f); var i = In(m, t); i.Seads = 1; i.DropTarget = 300; i.MissileTarget = i.GuidedTarget = 380; i.BigTarget = 400; i.Enemies = 12; var q = b.Decide(i); if (q != null && q.Card.R == AiRole.Air && q.Card.Strike && !q.Card.Sead) first = q.Card.U.Name.Trim(); }
                Tune.Reset(); return first;
            }
            var guided = deck.Where(c => c.R == AiRole.Air && c.Strike && !c.Sead && c.Lgb >= 2).Select(c => c.U.Name.Trim()).ToHashSet(); string all = First(n => false), x47 = First(n => n == "X-47B"), none = First(guided.Contains);
            Check("S12 guided target", all == "X-47B", $"nothing used up: {all}"); Check("S12 guided target", x47 != "none" && x47 != "X-47B", $"X-47B used up: {x47}"); Check("S12 guided target", none != "none" && !guided.Contains(none), $"no guided-bomb plane left ({string.Join(", ", guided)}): {none}");
        }
        Check("S9 strike plane behind a mate", behind > 0, $"{behind} decks without a SEAD plane buy one with the number on");
        Check("S0 decks", decks >= 5, $"{decks} specs with a SEAD plane"); Console.WriteLine($"sead-test: {passed} of {passed + failed} passed"); return failed > 0 ? 1 : 0;
    }
}
