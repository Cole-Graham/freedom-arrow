// The LLM's opening (AiGeneral.cs) with real decks on a real map: asks the model once as in the deployment phase, then buys for two minutes with AiBuy and shows what each bot really gets.
// PORT=8979 ai-sim TABLES_DIR SPAAG_JSON opener MAP COUNTRY [seed]; start tools/ai-general/bridge.py first
using System.Text.Json;
using FreedomArrow;
internal static class OpenerSim
{
    static readonly float Cash = float.Parse(Environment.GetEnvironmentVariable("CASH") ?? "1500");   // CASH=2250: "vs AI ChatGPT" maps
    internal static int Run(IAiDb db, Func<int, System.Random, List<AiCard>> deck, string[] a)
    {
        int k = Array.IndexOf(a, "opener"), country = int.Parse(a[k + 2]), seed = a.Length > k + 3 ? int.Parse(a[k + 3]) : 0; var rng = new System.Random(seed); var map = JsonDocument.Parse(File.ReadAllText("zones.json")).RootElement.EnumerateArray().First(m => m.GetProperty("map").GetString().Contains(a[k + 1])); var http = new System.Net.Http.HttpClient();
        var sp = map.GetProperty("spawns").EnumerateObject().Select(p => p.Value.EnumerateArray().Select(q => (x: q[0].GetSingle(), z: q[1].GetSingle())).ToList()).ToList(); float D((float x, float z) p, OpsZone z) => MathF.Sqrt((p.x - z.X) * (p.x - z.X) + (p.z - z.Z) * (p.z - z.Z)); var names = new List<string>(); var zones = new List<OpsZone>();
        foreach (var j in map.GetProperty("zones").EnumerateArray()) { names.Add(j[0].GetString()); var z = new OpsZone { Id = names.Count, X = j[1].GetSingle(), Z = j[2].GetSingle(), Points = j[3].GetInt32() }; float o = sp[0].Min(p => D(p, z)), t = sp[1].Min(p => D(p, z)); z.Share = o / (o + t); zones.Add(z); }
        string match = $"game-{Guid.NewGuid()}", url = $"http://127.0.0.1:{Environment.GetEnvironmentVariable("PORT") ?? "8977"}/";
        var g = new AiGeneral(async (level, state) => { var r = await http.PostAsync(url + level + "/" + match, new System.Net.Http.StringContent(state)); string t = await r.Content.ReadAsStringAsync(); return r.IsSuccessStatusCode ? t : throw new Exception(t); }, s => Console.WriteLine("GENERAL " + s)) { Spawn = sp[0][0], EnemySpawn = sp[1][0], Income = 1.5f, Start = Cash / 1500f };
        var bots = Enumerable.Range(1, 3).Select(i => { var f = new BotForces(); f.Init(i, true); var cards = deck(country, rng); return new GeneralBot { Bot = i, Army = f, Money = Cash, Buy = new AiBuy(cards, rng) { Plus = true }, Deck = AiGeneral.DeckText(cards) }; }).ToList(); foreach (var b in bots) Console.WriteLine($"deck {b.Bot} ({b.Deck.Length} letters): {b.Deck}");
        while (!g.Ready && g.Failed < 3) { g.Tick(-1f, bots, zones, i => names[i - 1], new()); Thread.Sleep(200); }
        foreach (var b in bots)
        {
            var units = new List<AiCard>(); var val = new Dictionary<AiRole, float>(); float money = Cash; var for0 = new Dictionary<string, List<string>>(); int lr = 0, front = 0, scouts = 0, squads = 0; var at = new HashSet<int>(); int needs() { int need = 0; for (int n = 0; n < 4; n++) if (b.Army.G[n].Command != null && !at.Contains(n)) need |= 1 << n; return need; } Console.WriteLine($"bot {b.Bot}: groups {string.Join(", ", b.Army.G.Where(q => q.Command != null).Select(q => $"{q.Id} {q.Command.Stance} {names[q.Command.Zone - 1]}"))}");
            for (float t = 0f, dt; t < 120f; t += dt)   // four purchases a second in the first 10 s, as the Commander does it
            {
                dt = t < 10f ? 0.25f : 3f; money += 5f * dt; var i = new AiBuy.In { Money = money, Age = t, RearNeed = 3000f, OnHand = 0f, Value = val, LrSams = lr, FrontAas = front, Scouts = scouts, NeedAt = needs(), Tanks = units.Count(u => u.R == AiRole.Armor), Squads = squads, Fighting = units.Count }; var p = b.Buy.Decide(i); if (p == null) continue; money -= p.Cost; var c = p.Card; units.Add(c); val[c.R] = val.GetValueOrDefault(c.R) + p.Cost; if (c.LrSam) lr++; if (p.FrontAa) front++; if (p.Scout) scouts++; if (c.R == AiRole.AT && c.U.Infantry) at.Add(p.For); foreach (var e in p.Extra) if (e.R == AiRole.AT) at.Add(p.For); if (c.U.Infantry) squads += 1 + p.Extra.Count;
                Console.WriteLine($"   {t,4} s {p.Cost,4} {"ABCD"[p.For]} {c.U.Name}{(p.Ride != null ? " in " + p.Ride.Name + (p.RideArmed ? " (cannon)" : "") : "")}{string.Concat(p.Extra.Select(e => " + " + e.U.Name))} | {p.Why}, {money:0} left");
            }
            foreach (var x in b.Buy.Answers.Where(x => x.what.Contains(": "))) Console.WriteLine($"   refused: {x.what}");
        }
        return 0;
    }
}
