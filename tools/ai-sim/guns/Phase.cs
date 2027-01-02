// The timing of TARS #946: one howitzer, 30 s between its orders, fire orders every 3 s, places every 6 s, a look at the guns before each fire order. Orders at 103, 133, 163 and 193; the shell of the last one falls so many seconds after it. Between the look at 214 and the places at
// 218 that is a shell nobody has counted: the gun was sent with three in the book, without gunLeaves, and the next fire order stopped it after 96 of 255 units. Silent: the fourth order fires nothing, then it must not be counted as the fourth.
// 26 s: it falls at 219, after the gun was sent; nobody could know, and the gun is stopped as before
using System.Text.Json;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;
static partial class Commander
{
    static int Phase()
    {
        int wrong = 0, n = 0; foreach (var (late, silent) in new[] { (20, false), (21, false), (22, false), (23, false), (24, false), (25, false), (26, false), (22, true), (24, true) })
        {
            const int u = 8; var bus = new EcsEventBus(); var b = new Bot { Spawn = new(1000, 0, 7000) }; GunsReset(); gunFired.Clear(); gunTo.Clear(); gunMoved.Clear(); gunChecks.Clear(); barrages.Clear(); hitAt.Clear(); pos.Clear(); seen.Clear(); dark.Clear(); sent.Clear(); reach.Clear(); all.Clear(); shells.Clear(); dumps.Clear(); unitIdOf.Clear(); masses = new(); threats = new(); ground = (_, _) => true;
            bots = new() { b }; var f = new TaskForce(); f.Units.Add(u); b.Forces.Add(f); b.Units[u] = Role.Arty; unitIdOf[u] = AiUnit.Artillery; reach[u] = (200, 2000); shells[u] = all[u] = 100; var start = pos[u] = new(1000, 0, 3055); zones = new[] { new Zone { position = new(1000, 0, 1000) } };
            Tune.Led = _ => true; Tune.Reset(); Tune.Read(JsonDocument.Parse("{\"tune\":{\"gun_apart\":300,\"gun_salvos\":1,\"gun_missions\":4,\"gun_dump\":1,\"gun_every\":30}}").RootElement, _ => { });
            var orders = new List<int>(); int first = -1, book = -1; float way = 0f, held = 0f; Vector3? goal = null; seen.Add(new() { At = new(5000, 0, 5000), Role = AiUnit.MLRS, T = 100 });
            for (int i = 100; i <= 323; i++)
            {
                float t = Time.unscaledTime = i; if (goal is { } g) { var d = g - pos[u]; if (d.magnitude > 0f) pos[u] += d / d.magnitude * Math.Min(17f, d.magnitude); }
                if (orders.Contains(i - 10) && i != 203 || i == 193 + late && !silent) shells[u] = all[u] -= 9; masses = new(); threats = new();
                if (i is >= 103 and <= 193 or >= 223) for (int k = 0; k < 3; k++) { Vector3 q = new(700 + k * 300, 0, 1600); masses.Add((q, 210)); threats.Add(q); }
                if ((i - 100) % 3 == 0) { GunsLook(bus, bots, t); foreach (var m in masses) if (Barrage(bus, b, m.at, m.worth, t)) break; if (gunFired.GetValueOrDefault(u) == t) { orders.Add(i); if (goal is { } q) { var d = q - pos[u]; if (d.magnitude > 0f) pos[u] += d / d.magnitude * Math.Min(11f, d.magnitude); } goal = null; } }
                if ((i - 104) % 6 == 0) { sent.Clear(); Artillery(bus, b, t, default); Guns(bus, b, f, t); int now = gunBook.Since(u); if (sent.Count > 0) { goal = sent[^1].to; if (first < 0) { first = i; way = Flat(start, goal.Value); book = now; held = gunLeaves.GetValueOrDefault(u); } } }
            }
            float gone = Flat(start, pos[u]); bool counted = 193 + late <= first && !silent, ok = first > 0 && (counted ? held > first && gone >= 0.9f * way : held <= 0f); n++; if (!ok) wrong++;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} the fourth shell {(silent ? "never falls" : $"falls {late} s after its order")}: sent at {first} for {way:0}, held free until {held:0}, {gone:0} away at the end, orders {string.Join(" ", orders)}");
        }
        Console.WriteLine($"phase: {n - wrong} of {n} passed"); return wrong == 0 ? 0 : 1;
    }
}
