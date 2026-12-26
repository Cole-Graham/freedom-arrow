// foot-test: the engineers' class, the staff that takes no engineer for a rifle squad (Osama 25 Dec 2026: "engineers are specialist squads, not line infantry"), and what the general reads about a squad's reach against vehicles.
// Over the decks of every spec that has an engineer squad beside rifle squads. usage: ai-sim TABLES SPAAG foot-test [-v]
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;

internal static class FootCheck
{
    static int passed, failed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; Console.WriteLine($"FAIL {test}: {what}"); } }
    static bool Line(AiCard c) => c.R == AiRole.Inf && c.U.Infantry && !c.Engineer && AiClass.Of(c.U) == "line infantry";
    // a bot after the opening that has all it must have; inf = the share of the squads of the infantry role in its ground army of 2,000 points
    static AiBuy.In In(float money, float t, float inf, int tanks = 4, int squads = 13, float armor = 0.4f) => new() { Money = money, Age = t, RearNeed = 3000f, OnHand = 3000f, LrSams = 1, Spaags = 1, Scouts = 2, AaHelis = 1, FrontAas = 5, Mortars = 1, Tanks = tanks, Squads = squads, Fighting = 20,
        Value = new() { [AiRole.Armor] = 2000f * armor, [AiRole.Inf] = 2000f * inf, [AiRole.AT] = 2000f * (1f - armor - inf) * 0.6f, [AiRole.Ifv] = 2000f * (1f - armor - inf) * 0.4f } };
    // what the bot buys in 5 minutes at 10 points every 3 s; ask: a unit the general asks for every 15 s
    static List<AiBuy.Buy> Play(List<AiCard> cards, bool plus, float inf, int seed, AiCard ask = null, int tanks = 4, int squads = 13, float armor = 0.4f)
    {
        var b = new AiBuy(cards.ToList(), new Random(seed)) { Plus = plus, Free = plus }; var got = new List<AiBuy.Buy>(); float money = 0f;
        for (float t = 60f; t < 360f; t += 3f)
        {
            if (ask != null && (int)t % 15 == 0) b.Ask(new[] { new AiBuy.Request { Name = ask.U.Name, Count = 1, At = t } });
            money += 10f; var q = b.Decide(In(money, t, inf, tanks, squads, armor)); if (q != null) { money -= q.Cost; got.Add(q); }
        }
        return got;
    }
    static IEnumerable<AiCard> All(AiBuy.Buy q) => q.Extra.Append(q.Card);
    internal static int Run(IEnumerable<AiUnit> all, List<(int id, int country, string name)> specs, Func<int, int, List<AiCard>> build, bool v)
    {
        verbose = v; passed = failed = 0;
        // E1: the list and the class
        var squads = all.Where(u => u.Type == 2).ToList(); var listed = squads.Where(u => AiClass.Engineers.Contains(u.Id)).ToList();
        Check("E1 the list is in the tables", listed.Count == AiClass.Engineers.Count, $"{listed.Count} of {AiClass.Engineers.Count} units of the list are squads of these tables");
        Check("E1 their class", listed.All(u => AiClass.Of(u) == "engineer squad") && squads.Where(u => !AiClass.Engineers.Contains(u.Id)).All(u => AiClass.Of(u) != "engineer squad"), "each squad of the list is an engineer squad and no other squad is");
        var words = new[] { "ngineer", "ionier", "uastator", "ngenery", "gnemet", "apper", "reacher" }; var missed = squads.Where(u => !AiClass.Engineers.Contains(u.Id) && words.Any(w => u.Name.Contains(w))).Select(u => $"{u.Id} {u.Name.Trim()}").ToList();
        Check("E1 nobody with an engineer's name is left out", missed.Count == 0, missed.Count == 0 ? "none" : string.Join(", ", missed));
        int decks = 0;
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); var eng = deck.Where(c => c.R == AiRole.Inf && c.Engineer).ToList(); var line = deck.Where(Line).ToList();
            if (eng.Count == 0 || line.Count == 0) continue; decks++; string d = $"spec {s.id} {s.name}";
            // E2: the staff of the general's team, squads short (5 of 13): none of its squads is an engineer; the normal AI may take one
            int mine = 0, foot = 0, theirs = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                foreach (var q in Play(deck, true, 0.10f, seed, squads: 5)) foreach (var c in All(q)) if (c.U.Infantry) { foot++; if (c.Engineer) mine++; }
                foreach (var q in Play(deck, false, 0.10f, seed, squads: 5)) foreach (var c in All(q)) if (c.Engineer) theirs++;
            }
            Check("E2 the staff takes no engineer", mine == 0 && foot > 0, $"{d}: {mine} engineers among the {foot} squads the staff of the general's team bought in 20 plays; the normal AI {theirs}");
            // E3: the general still gets one when he asks for it by name
            var asked = Play(deck, true, 0.30f, 1, eng[0]).FirstOrDefault(q => q.Req != null);
            Check("E3 his own wish", asked != null && asked.Card.Engineer, $"{d}: asked for {eng[0].U.Name.Trim()}, got {asked?.Card.U.Name.Trim() ?? "nothing"}");
            // E4: what he reads about each squad of the deck: its reach against vehicles in metres, or that it has none
            string text = AiGeneral.DeckText(deck, true); int told = 0, wrong = 0; string first = "";
            foreach (var g in deck.Where(c => c.U.Infantry && c.R != AiRole.AirAssault).GroupBy(c => c.U.Name.Trim()))
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, System.Text.RegularExpressions.Regex.Escape(g.Key) + @" \d+ \(\d+ men, (no anti-tank weapon|anti-tank (\d+) m)"); if (!m.Success) continue; told++;
                float r = g.OrderBy(x => x.Cost).First().AtRange; bool ok = r > 0f ? m.Groups[2].Value == $"{2f * r:0}" : m.Groups[1].Value == "no anti-tank weapon"; if (!ok) { wrong++; if (first == "") first = $"{g.Key}: reach {2f * r:0}, text '{m.Groups[1].Value}'"; }
            }
            int bare = System.Text.RegularExpressions.Regex.Matches(text, @"\(\d+ men[,)]").Count - System.Text.RegularExpressions.Regex.Matches(text, @"\(\d+ men, (no anti-tank weapon|anti-tank \d+ m)").Count;
            Check("E4 the reach against vehicles", told >= 5 && wrong == 0 && bare == 0, $"{d}: {told} squads in the deck text, {wrong} with the wrong reach {first}, {bare} without any");
            if (verbose && s.id == 6) Console.WriteLine("     " + string.Join("\n     ", text.Split("; ").Where(x => x.StartsWith("Inf:") || x.StartsWith("AT:"))));
        }
        Check("decks", decks > 0, $"{decks} specs have an engineer squad beside rifle squads");
        Console.WriteLine($"foot-test: {passed} checks passed, {failed} failed"); return failed == 0 ? 0 : 1;
    }
}
