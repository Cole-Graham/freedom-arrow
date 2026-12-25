// The general's picture of the enemy (AiPicture.cs, AiClass.cs) over data of real matches: no battle is played here.
// ai-sim TABLES_DIR SPAAG_JSON classes: "id class" of every unit, for tools/ai-general/classes.py --check
// ai-sim TABLES_DIR SPAAG_JSON picture AI-TRACK.jsonl [SECOND]: what the new fields say at every 15 s of a recorded match, and how long they are. Who is spotted is not in the track: here an enemy within 700 of a unit of ours counts as seen
using System.Text.Json;
using FreedomArrow;
internal static class PictureCheck
{
    internal static int Classes(IEnumerable<AiUnit> units) { foreach (var u in units.OrderBy(u => u.Id)) Console.WriteLine($"{u.Id} {AiClass.Of(u)}"); return 0; }
    sealed class S { public float X, Z, Vx, Vz, T = -99f; public int From = -1; public string Class = ""; public float Value; public bool Air, Foot; }
    internal static int Picture(IAiDb db, string track, int show)
    {
        var spots = new Dictionary<(int, int), S>(); var units = new Dictionary<string, List<(int bot, JsonElement u)>>(); int at = -1; var zones = new List<OpsZone>(); var names = new List<string>(); var sizes = new List<int>(); int looks = 0, coming = 0;
        foreach (var line in File.ReadLines(track))
        {
            JsonElement r; try { r = JsonDocument.Parse(line).RootElement; } catch (JsonException) { continue; }
            if (r.TryGetProperty("units", out var us)) { int t = r.GetProperty("t").GetInt32(); if (t != at) { units.Clear(); at = t; } string side = r.GetProperty("side").GetString()!; if (!units.TryGetValue(side, out var l)) units[side] = l = new(); l.AddRange(us.EnumerateArray().Select(u => (r.GetProperty("bot").GetInt32(), u))); continue; }
            if (!r.TryGetProperty("zones", out var zs)) continue;
            zones = zs.EnumerateArray().Select((z, i) => new OpsZone { Id = i, X = z[1].GetSingle(), Z = z[2].GetSingle(), Radius = 200f }).ToList(); names = zs.EnumerateArray().Select(z => z[0].GetString()!).ToList();
            static float D(float a, float b, float c, float d) => MathF.Sqrt((a - c) * (a - c) + (b - d) * (b - d)); var ours = units.GetValueOrDefault("Alpha", new()).Where(q => q.u[4].GetInt32() != 0).Select(q => (x: q.u[4].GetSingle(), z: q.u[5].GetSingle())).ToList(); var alive = new HashSet<(int, int)>();
            foreach (var (bot, u) in units.GetValueOrDefault("Bravo", new()))
            {
                var k = (bot, u[0].GetInt32()); alive.Add(k); float x = u[4].GetSingle(), z = u[5].GetSingle(); if (x == 0f || u[6].GetString() == "aboard" || !ours.Any(o => D(o.x, o.z, x, z) < 700f)) continue; var c = db.Get(u[2].GetInt32()); if (c == null) continue;
                if (!spots.TryGetValue(k, out var s)) spots[k] = s = new S { Class = AiClass.Of(c), Value = AiDeck.Price(c), Air = c.Type >= 8, Foot = c.Type == 2 }; float dt = at - s.T; (s.Vx, s.Vz) = dt is > 0f and < 12f ? ((x - s.X) / dt, (z - s.Z) / dt) : (0f, 0f); (s.X, s.Z, s.T) = (x, z, at);
                var near = zones.OrderBy(q => D(q.X, q.Z, x, z)).First(); if (D(near.X, near.Z, x, z) < 450f) s.From = near.Id;
            }
            foreach (var k in spots.Keys.Where(k => !alive.Contains(k) || at - spots[k].T > (spots[k].Foot ? 600f : 300f)).ToList()) spots.Remove(k); if (at % 15 > 4 || at < 60) continue;
            var p = new EnemyPicture { Units = spots.Values.Select(s => new EnemyUnit { Class = s.Class, X = s.X, Z = s.Z, Vx = s.Vx, Vz = s.Vz, From = s.From, Value = s.Value, Age = at - s.T, Air = s.Air, Placed = at - s.T < (s.Air ? 30f : s.Foot ? 300f : 120f) }).ToList() }; var es = p.Known(); string N(int i) => names[i];
            string J(object o) => JsonSerializer.Serialize(o, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
            var lines = zones.Select(z => (z, now: new { known_enemy = (int)es.Where(e => AiOps.StandsAt(e, z, zones)).Sum(e => e.Value), enemy_units = p.SeenNow(z, zones), remembered = p.Remembered(z, zones), coming = p.Coming(z, zones, N) }, old: new { known_enemy = 100, enemy_units = p.SeenNow(z, zones) })).ToList();
            sizes.Add(lines.Sum(l => J(l.now).Length - J(l.old).Length) + J(new { enemy_army = p.Army() }).Length); looks++; if (lines.Any(l => l.now.coming != null)) coming++;
            if (show >= 0 && Math.Abs(at - show) <= 8) { Console.WriteLine($"t={at} enemy_army {J(p.Army()!)}"); foreach (var l in lines) if (l.now.known_enemy > 0 || l.now.coming != null) Console.WriteLine($"   {N(l.z.Id)}: {J(l.now)}"); }
        }
        sizes.Sort(); Console.WriteLine($"{track}: {looks} looks, {coming} with somebody coming; the new fields are {sizes[sizes.Count / 2]} characters in the median, {sizes[^1]} at most"); return 0;
    }
}
