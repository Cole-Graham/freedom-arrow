// The opening purchases of recorded matches bought again with the real AiBuy, for one or more orders of his list: which line comes at which second. Deck and limits of that match, its start money and income; nothing is shot, so it holds for the first minute.
// ai-sim TABLES_DIR SPAAG_JSON opening IN.jsonl OUT.jsonl. IN: one JSON a line: id, specs, most {unit: limit}, money, rate (points a second), tune, lists [[{unit, group, ride, count}]], and when wanted later [[second, list]] = his next answers, lost [[second, unit]], until, seed (1: another roll of the staff's choices), lean {role: factor}; OUT: for each list what was bought: [second, unit, points, group, his line, why, squads on the spare seats, ride, the ride counts as an IFV]
using System.Text.Json;
using FreedomArrow;
internal static class OpeningCheck
{
    internal static int Run(List<(int id, int country, string name)> specs, Func<List<int>, int, List<AiCard>> build, string file, string to)
    {
        var decks = new Dictionary<string, List<AiCard>>(); int n = 0; using var w = new StreamWriter(to);
        foreach (var line in File.ReadLines(file))
        {
            var q = JsonDocument.Parse(line).RootElement; var sp = q.GetProperty("specs").EnumerateArray().Select(x => x.GetInt32()).ToList(); string key = string.Join("+", sp); if (!decks.TryGetValue(key, out var cards)) decks[key] = cards = build(sp, specs.First(s => s.id == sp[0]).country);
            var most = q.GetProperty("most").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetInt32()); Tune.Reset(); Tune.Read(JsonDocument.Parse($"{{\"tune\":{q.GetProperty("tune").GetRawText()}}}").RootElement, _ => { }); var names = cards.GroupBy(c => c.U.Id).ToDictionary(g => g.Key, g => g.First().U.Name.Trim()); var all = new List<object>();
            foreach (var list in q.GetProperty("lists").EnumerateArray())
            {
                var used = new Dictionary<string, int>(); var b = new AiBuy(cards, new System.Random(q.TryGetProperty("seed", out var roll) ? roll.GetInt32() : 1)) { Plus = true, Free = true, Bot = 1, Limit = id => names.TryGetValue(id, out var nm) && most.TryGetValue(nm, out int m) ? (used.GetValueOrDefault(nm), m) : (0, 0) };
                int For(string g) => Math.Max(0, "ABCD".IndexOf(("A" + g).ToUpperInvariant()[^1])); var ask = list.EnumerateArray().Select(l => new AiBuy.Request { Name = l.GetProperty("unit").GetString(), Ride = l.GetProperty("ride").GetString() ?? "", Count = Math.Clamp(l.GetProperty("count").GetInt32(), 1, 10), For = For(l.GetProperty("group").GetString() ?? ""), Opening = true, At = -1f }).Take(16).ToList();
                var groups = ask.Select(a => a.For).Append(0).Distinct().ToList(); var at = new HashSet<int>(); b.Ask(ask, -1f); if (q.TryGetProperty("lean", out var le)) foreach (var x in le.EnumerateObject()) b.Lean[Enum.Parse<AiRole>(x.Name)] = x.Value.GetSingle(); float money = q.GetProperty("money").GetSingle(), rate = q.GetProperty("rate").GetSingle(); var val = new Dictionary<AiRole, float>(); int lr = 0, sp_ = 0, front = 0, scouts = 0, aah = 0, mort = 0, tanks = 0, squads = 0, fight = 0, rear = 0; float hand = 0f; var got = new List<object>();
                var later = q.TryGetProperty("later", out var la) ? la.EnumerateArray().Select(x => (t: x[0].GetSingle(), l: x[1])).ToList() : new(); var lost = q.TryGetProperty("lost", out var lo) ? lo.EnumerateArray().Select(x => (t: x[0].GetSingle(), name: x[1].GetString())).ToList() : new(); var units = new List<(string name, AiCard c, bool front, bool scout, bool guard, float worth)>(); float until = q.TryGetProperty("until", out var un) ? un.GetSingle() : 180f;
                for (float t = 0f, dt; t < until; t += dt)
                {
                    while (later.Count > 0 && later[0].t <= t) { b.Ask(later[0].l.EnumerateArray().Select(l => new AiBuy.Request { Name = l.GetProperty("unit").GetString(), Ride = l.GetProperty("ride").GetString() ?? "", Count = Math.Clamp(l.GetProperty("count").GetInt32(), 1, 10), For = For(l.GetProperty("group").GetString() ?? ""), At = t }).Take((int)Tune.BuysPerAnswer.For(1)), later[0].t); later.RemoveAt(0); }
                    while (lost.Count > 0 && lost[0].t <= t)
                    {   // what the record lost, when this run has one of it too
                        int k = units.FindIndex(u => u.name == lost[0].name); lost.RemoveAt(0); if (k < 0) continue; var (_, c0, f0, s0, g0, w0) = units[k]; units.RemoveAt(k); val[c0.R] = Math.Max(0f, val.GetValueOrDefault(c0.R) - w0); if (c0.LrSam) lr--; if (g0) sp_--; if (f0) front--; if (s0) scouts--; if (c0.AaHeli) aah--; if (c0.Mortar) mort--; if (c0.R == AiRole.Armor) tanks--; if (c0.U.Infantry && c0.R is AiRole.Inf or AiRole.AT) squads--; fight--;
                    }
                    dt = t < 10f ? 0.25f : 1f; money += rate * dt; int need = groups.Where(g => !at.Contains(g)).Sum(g => 1 << g);
                    var i = new AiBuy.In { Money = money, Age = t, RearNeed = 3000f, OnHand = hand, Value = val, LrSams = lr, Spaags = sp_, FrontAas = front, Scouts = scouts, AaHelis = aah, Mortars = mort, Tanks = tanks, Squads = squads, Fighting = fight, Rear = rear, NeedAt = need, LightIn = new int[4] };
                    if (b.Decide(i) is not { } p) continue; money -= p.Cost; var c = p.Card; float ride = p.Ride == null ? 0f : p.RidePrice > 0 ? p.RidePrice : AiDeck.Price(p.Ride); if (p.Ride != null) { var r = p.Ride.Role == AiUnit.IFV || p.RideArmed ? AiRole.Ifv : AiRole.Transport; val[r] = val.GetValueOrDefault(r) + ride; if (r == AiRole.Ifv) fight++; }
                    foreach (var x in p.Extra.Prepend(c)) { string nm = x.U.Name.Trim(); used[nm] = used.GetValueOrDefault(nm) + 1; if (x.U.Infantry && x.R is AiRole.Inf or AiRole.AT) squads++; if (x.R == AiRole.Armor) tanks++; if (x.R is not (AiRole.Supply or AiRole.Transport or AiRole.Other)) fight++; if (x.R is AiRole.AA or AiRole.Arty && !x.U.Infantry) rear++; if (x.R == AiRole.AT && x.U.Infantry) at.Add(p.For); }
                    val[c.R] = val.GetValueOrDefault(c.R) + p.Cost - ride; if (c.LrSam) lr++; if ((c.Spaag || p.Guard) && !p.FrontAa) sp_++; if (p.FrontAa) front++; if (p.Scout) scouts++; if (c.AaHeli) aah++; if (c.Mortar) mort++; if (c.R == AiRole.Supply) hand = 3000f; foreach (var x in p.Extra.Prepend(c)) units.Add((x.U.Name.Trim(), x, x == c && p.FrontAa, x == c && p.Scout, x == c && (c.Spaag || p.Guard) && !p.FrontAa, (p.Cost - ride) / (1 + p.Extra.Count)));
                    got.Add(new object[] { MathF.Round(t, 1), c.U.Name.Trim(), p.Cost, "ABCD"[p.For].ToString(), p.Req != null, p.Why, p.Extra.Select(x => x.U.Name.Trim()).ToArray(), p.Ride?.Name.Trim() ?? "", p.Ride != null && (p.Ride.Role == AiUnit.IFV || p.RideArmed) });
                }
                all.Add(got);
            }
            w.WriteLine(JsonSerializer.Serialize(new { id = q.GetProperty("id").GetString(), got = all })); n++;
        }
        Console.WriteLine($"opening: {n} openings, {decks.Count} decks"); return 0;
    }
}
