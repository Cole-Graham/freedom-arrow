// What the real AiBuy makes of a purchase line of the general: for every line in the file (one JSON a line: specs, unit, loadout, out = the units of the deck that are used up, t) the cards Found and Match give, and what Asked then buys, over 24 draws.
// ai-sim TABLES_DIR SPAAG_JSON reads IN.jsonl OUT.jsonl. Nothing of AiBuy is copied here: its own methods are called. The deck is built as Commander.BuildDeck does it, and its text is compared with the one the game sent
using System.Reflection;
using System.Text.Json;
using FreedomArrow;
internal static class ReadsCheck
{
    internal static int Run(List<(int id, int country, string name)> specs, Func<List<int>, int, List<AiCard>> build, string file, string to)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public; var match = typeof(AiBuy).GetMethod("Match", all); var found = typeof(AiBuy).GetMethod("Found", all); var choose = typeof(AiBuy).GetMethod("Choose", all); var usedUp = typeof(AiBuy).GetMethod("UsedUp", all);
        Tune.Read(JsonDocument.Parse("{\"tune\":{\"general_first\":8,\"his_buys_first\":0}}").RootElement, _ => { });
        var decks = new Dictionary<string, List<AiCard>>(); var texts = new HashSet<string>(); int n = 0; using var w = new StreamWriter(to);
        foreach (var line in File.ReadLines(file))
        {
            var q = JsonDocument.Parse(line).RootElement; var sp = q.GetProperty("specs").EnumerateArray().Select(x => x.GetInt32()).ToList(); string key = string.Join("+", sp);
            if (!decks.TryGetValue(key, out var cards)) decks[key] = cards = build(sp, specs.First(s => s.id == sp[0]).country);
            if (q.TryGetProperty("deck", out var d))
            {   // the deck as the game told it, without the limits
                string Bare(string s) => System.Text.RegularExpressions.Regex.Replace(s, @" max \d+", "").Split("; rides for squads")[0]; string mine = Bare(AiGeneral.DeckText(cards, true)), his = Bare(d.GetString());
                w.WriteLine(JsonSerializer.Serialize(new { specs = sp, same = mine == his, mine = mine == his ? null : mine, his = mine == his ? null : his })); continue;
            }
            var gone = q.GetProperty("out").EnumerateArray().Select(x => x.GetString()).ToHashSet(); string unit = q.GetProperty("unit").GetString(); float age = Math.Max(0, q.GetProperty("t").GetInt32());
            var ids = cards.Where(c => gone.Contains(c.U.Name.Trim())).Select(c => c.U.Id).ToHashSet(); AiBuy New(int seed) => new(cards, new System.Random(seed)) { Plus = true, Free = true, Bot = 1, Limit = id => ids.Contains(id) ? (1, 1) : (0, 0) };
            List<object> Cards(MethodInfo m, params object[] a) => ((List<AiCard>)m.Invoke(New(0), a)).GroupBy(c => c.U.Name.Trim()).Select(g => (object)new object[] { g.Key, g.First().R.ToString(), g.Min(c => c.Cost), g.First().LrSam, g.First().Mortar }).ToList();
            var buys = new SortedSet<string>(StringComparer.Ordinal); string answer = null;
            for (int s = 0; s < 24; s++)
            {
                var b = New(s); var i = new AiBuy.In { Age = age, Enemies = 5, LrSams = 3, Spaags = 3, FrontAas = 3, Mortars = 1, Scouts = 2, AaHelis = 1, Money = 9999f, Value = new() { [AiRole.Inf] = 1000f } }; b.Ask(new[] { new AiBuy.Request { Name = unit, Loadout = q.GetProperty("loadout").GetString(), Count = 1, At = age } });
                usedUp.Invoke(b, new object[] { i }); var got = b.Requests.Count == 0 ? null : (AiBuy.Buy)choose.Invoke(b, new object[] { i, float.MaxValue, false, true, false }); if (got != null) buys.Add(got.Card.U.Name.Trim()); else answer ??= b.Answers.Count > 0 ? b.Answers[^1].what : "left for the plane money";
            }
            w.WriteLine(JsonSerializer.Serialize(new { id = q.GetProperty("id").GetInt32(), found = Cards(found, unit), match = Cards(match, unit, false), buys = buys.ToList(), answer })); n++;
        }
        Console.WriteLine($"reads: {n} lines, {decks.Count} decks"); return 0;
    }
}
