// One gun and the count of what it fired since it was last sent (GunBook.Since), against what really happened, kept by the order of events and not by their times (after TARS's ledger for #923, #927 and #931). Random events in the order of a real frame: a fire order of the group, the look, a fire order or a direct
// order of the staff, the order to go, a fire order of the attack. A gun that drives and gets a fire order rolls on for 0 to 30 units; its place is missing in one look of eight; an order in eight fires nothing; a new fire order takes the place of one whose shell has not fallen. Once in a while a trip to a dump.
// Not in it: shells that come back without a trip. Then a shell can go unseen (known since TARS #927)
// usage: fuzz.sh ledger COURSES [SEED]
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;
static partial class Commander
{
    sealed class Ord { internal int Seq; internal float At, Delay; internal bool Silent, Over; }
    static int Ledger(int courses, int seed)
    {
        int high = 0, low = 0, looks = 0, orders = 0, sends = 0, rolls = 0, missing = 0, lostLook = 0; string first = "";
        for (int s = seed; s < seed + courses; s++)
        {
            var r = new Random(s); const int u = 8; var bus = new EcsEventBus(); var b = new Bot { Spawn = new(1000, 0, 7000) }; GunsReset(); gunFired.Clear(); gunMoved.Clear(); gunChecks.Clear(); barrages.Clear(); hitAt.Clear(); pos.Clear(); seen.Clear(); dark.Clear(); masses = new(); threats = new(); dumps.Clear(); bots = new() { b }; reach.Clear(); reach[u] = (200, 2000);
            b.Units[u] = Role.Arty; unitIdOf[u] = AiUnit.Artillery; pos[u] = new(1000, 0, 2500); shells[u] = all[u] = 100; Vector3? goal = null; float stops = -1f, next = 100, nextOrder = 100 + r.Next(4), nextSend = 100 + r.Next(40), tripEnd = -1f, was = 100; int seq = 0, sent = -1; var list = new List<Ord>(); var log = new List<string>(); int fallen() => list.Count(o => o.Over && !o.Silent && o.Seq > sent);
            void Fire(float t, string by) { GunOrdered(bus, u, t); foreach (var o in list.Where(o => !o.Over)) o.Silent = o.Over = true; list.Add(new() { Seq = seq++, At = t, Delay = 2f + (float)r.NextDouble() * 26f, Silent = r.Next(8) == 0 }); orders++; if (goal != null && stops < 0f) { stops = t + (float)r.NextDouble() * 30f / 17f; rolls++; } log.Add($"{t:0.0} fire order by {by}, {shells[u]:0} %"); nextOrder = t + 30 + (float)r.NextDouble() * 15 * r.Next(3); }
            for (float t = 100; t < 700 && shells[u] > 12; t += 0.5f * r.Next(1, 5))
            {
                Time.unscaledTime = t; if (goal is { } q) { float to = stops >= 0f ? Math.Min(t, stops) : t, d = Flat(q, pos[u]), go = 17f * Math.Max(0f, to - was); pos[u] = d <= go ? q : pos[u] + (q - pos[u]) * (go / d); if (d <= go || stops >= 0f && t >= stops) { goal = null; stops = -1f; } } was = t;
                foreach (var o in list.Where(o => !o.Over && t >= o.At + o.Delay)) { o.Over = true; if (!o.Silent) { shells[u] -= 9; log.Add($"{t:0.0} the shell of {o.At:0.0} falls, {shells[u]:0} %"); } }
                if (tripEnd >= 0f) { if (t >= tripEnd) { tripEnd = -1f; b.Retreating.Remove(u); } else { if (t >= next) { next = t + 5; GunsLook(bus, bots, t); } continue; } }
                bool fired = false; int place = r.Next(3); if (t >= nextOrder && place == 0) { Fire(t, "the group"); fired = true; }
                if (t >= next)
                {
                    next = t + 5 + (r.Next(4) == 0 ? 5 * (float)r.NextDouble() : 0); dark.Clear(); if (r.Next(8) == 0) { dark.Add(u); missing++; } GunsLook(bus, bots, t); looks++; if (dark.Count > 0) lostLook++;
                    else if (gunBook.Since(u) is var book && fallen() is var truth && book != truth) { if (book > truth) high++; else low++; if (first == "") first = $"course {s} t={t:0.0}: the book says {book}, it was {truth}\n   " + string.Join("\n   ", log.TakeLast(8)); break; } dark.Clear();
                }
                if (!fired && t >= nextOrder && place == 1) { Fire(t, "the staff"); fired = true; }
                if (r.Next(400) == 0) { SendToDepot(bus, b, u, t, true); trips.Clear(); tripEnd = t + 11 + r.Next(60); sent = seq - 1; foreach (var o in list) o.Over = true; goal = null; stops = -1f; log.Add($"{t:0.0} a trip"); continue; }
                if (t >= nextSend) { nextSend = t + 30 + r.Next(120); var q2 = pos[u] + new Vector3(r.Next(-300, 300), 0, r.Next(-300, 300)); GunGoes(u, q2, t); goal = r.Next(6) == 0 ? null : q2; stops = -1f; sent = seq - 1; sends++; log.Add($"{t:0.0} sent {Flat(q2, pos[u]):0} away{(goal == null ? ", does not set out" : "")}"); }
                if (!fired && t >= nextOrder) Fire(t, "the attack");
            }
        }
        Console.WriteLine($"{courses} courses, {looks} looks, {missing} without its place, {orders} fire orders, {rolls} to a gun that drove, {sends} orders to go: the count too high {high}, too low {low}"); if (first != "") Console.WriteLine("  " + first); return high + low == 0 ? 0 : 1;
    }
}
