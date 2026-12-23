// FA Commander: the LLM chain of command above the bots (Osama 22 Dec 2026, thread 1567745029781454889: "frontier is the highest level, flash is like a mid
// level officer, and the commander AI is micro level"). TEST ONLY: it runs in an offline test match whose flag file asks for it, never in a player's match.
//  - general: the plan, which zone each group goes for, what to buy more of. In the deployment phase, then every 15 s (Osama 23 Dec 2026: "ok ask
//    every 15 seconds"; until then 20 s for 5 minutes and 60 s after), and at once when a zone is lost or a wave is beaten.
//  - officer: OFF since 23 Dec 2026 (Osama: "drop the flash model"): DeepSeek Flash was no faster than the general, saw less and its orders added nothing (matches g16-g18); it
//    runs only when the flag file says "officer". One question after the other (high effort, 20-115 s each), may change how a group carries out its order, and move it to another of the general's goals. It cannot set a new goal.
//  - Commander: everything else. An order runs out after 90 s, so when a model is silent the groups decide for themselves as in every normal match.
// Lateralus's buying rules stay in AiBuy; nothing here can break them. No game types: tools/ai-sim/general plays it in the simulator.
// The models are asked by tools/ai-general/bridge.py on our side; this file only knows a function that takes and returns JSON.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
namespace FreedomArrow;

internal sealed class GeneralGroup { public BattleGroup G; public float X, Z, Money; public string Deck = "", Army = ""; public AiBuy Buy; }
internal sealed class AiGeneral
{
    internal const float OrderLasts = 90f;
    readonly Func<string, string, Task<string>> ask; readonly Action<string> log; readonly bool wait, officer;
    sealed class Call { public Task<string> Task; public float At, Due = -1f; public Stopwatch Watch; }
    Call general, second; float nextGeneral = float.MinValue, nextOfficer = 15f;   // the first call is in the deployment phase
    internal bool Ready => plan != "";   // the opening plan is in
    string plan = "", report = ""; readonly HashSet<int> goals = new(); readonly List<string> events = new();
    readonly Dictionary<int, int> owners = new(), falls = new(); float lost, destroyed, now; readonly Dictionary<int, int> seenOwner = new(); public float Income = 1f; public int Calls, Failed, Bad, Late; public double Seconds;
    // wait: the simulator stops for the answer and applies it as many simulated seconds later as it took
    internal AiGeneral(Func<string, string, Task<string>> ask, Action<string> log, bool officer, bool wait = false) { this.ask = ask; this.log = log; this.officer = officer; this.wait = wait; }

    // called every second or so. age: seconds of battle, below 0 in the deployment phase
    internal void Tick(float age, List<GeneralGroup> groups, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es, float lost = -1f, float destroyed = -1f, float clock = float.NaN)
    {
        now = float.IsNaN(clock) ? age : clock; this.lost = lost; this.destroyed = destroyed;
        foreach (var z in zones) { if (owners.TryGetValue(z.Id, out int o) && o == 1 && z.Owner != 1) Event(age, $"zone {name(z.Id)} lost"); else if (owners.TryGetValue(z.Id, out o) && o != 1 && z.Owner == 1) events.Add($"zone {name(z.Id)} taken"); owners[z.Id] = z.Owner; }
        foreach (var g in groups) { if (falls.TryGetValue(g.G.Bot, out int f) && g.G.FallBacks > f) Event(age, $"group {g.G.Bot} was beaten at {name(g.G.Zone)} and fell back"); falls[g.G.Bot] = g.G.FallBacks; }
        Take(ref general, true, age, groups, zones, name); Take(ref second, false, age, groups, zones, name);
        if (general == null && age >= nextGeneral) { general = Ask("general", State(age, groups, zones, name, es, true), age); events.Clear(); report = ""; nextGeneral = Math.Max(age, 0f) + 15f; }
        else if (officer && second == null && general == null && plan != "" && age >= nextOfficer) { seenOwner.Clear(); foreach (var z in zones) seenOwner[z.Id] = z.Owner; second = Ask("officer", State(age, groups, zones, name, es, false), age); nextOfficer = age + 6f; }
    }
    void Event(float age, string what) { events.Add(what); nextGeneral = Math.Min(nextGeneral, age + 3f); }

    Call Ask(string level, string state, float age)
    {
        Calls++; var c = new Call { At = age, Watch = Stopwatch.StartNew() }; try { c.Task = ask(level, state); } catch (Exception e) { c.Task = Task.FromException<string>(e); }
        if (wait) { try { c.Task.Wait(); } catch { } c.Due = age + (float)c.Watch.Elapsed.TotalSeconds; }
        return c;
    }
    void Take(ref Call c, bool top, float age, List<GeneralGroup> groups, List<OpsZone> zones, Func<int, string> name)
    {
        if (c == null || !c.Task.IsCompleted || age < c.Due) return; var done = c; c = null; double s = wait ? done.Due - done.At : done.Watch.Elapsed.TotalSeconds; Seconds += s; string who = top ? "general" : "officer";
        if (!done.Task.IsCompletedSuccessfully) { if (Failed++ < 10) log($"{who} gave no answer after {s:0.0} s: {done.Task.Exception?.GetBaseException().Message}"); return; }
        try
        {
            using var j = JsonDocument.Parse(done.Task.Result); var r = j.RootElement; var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); foreach (var z in zones) ids[name(z.Id)] = z.Id; var said = new List<string>(); var late = new List<string>();
            if (top && r.TryGetProperty("plan", out var p)) plan = p.GetString() ?? ""; if (!top && r.TryGetProperty("report", out var q) && !string.IsNullOrEmpty(q.GetString())) report = q.GetString();
            if (r.TryGetProperty("orders", out var os) && os.ValueKind == JsonValueKind.Array)
            {
                if (top) goals.Clear();
                foreach (var o in os.EnumerateArray())
                {
                    int bot = o.GetProperty("group").GetInt32(); string zn = o.TryGetProperty("zone", out var zq) ? zq.GetString() ?? "" : "", stance = o.TryGetProperty("stance", out var sq) ? sq.GetString() ?? "" : "";
                    var g = groups.FirstOrDefault(x => x.G.Bot == bot)?.G; if (g == null || !ids.TryGetValue(zn, out int id) || stance is not ("push" or "attack" or "hold" or "gather" or "retreat")) { Bad++; continue; }
                    // the officer thinks for 20-115 s (high effort, Osama 23 Dec 2026: "I'd rather have more meaningful aI than a bunch of slop orders"): what the general ordered for this
                    // group meanwhile stands, and so does what the officer saw when the zone has changed hands since
                    if (!top && ((g.Command != null && g.Command.At > done.At) || (seenOwner.TryGetValue(id, out int then) && then != zones.First(z => z.Id == id).Owner))) { Late++; late.Add($"{bot} {stance} {zn}"); continue; }
                    // the officer moves groups between the general's goals and our own zones; a new goal is refused
                    if (top) goals.Add(id); else if (!goals.Contains(id) && zones.First(z => z.Id == id).Owner != 1) { Bad++; continue; }
                    var was = g.Command; if (was != null && was.Zone == id && was.Stance == stance) { was.Until = age + OrderLasts; continue; }
                    g.Command = new OpsCommand { Zone = id, Stance = stance, Until = age + OrderLasts, At = age }; said.Add($"{bot} {stance} {zn}");
                }
            }
            if (top && r.TryGetProperty("buy", out var bs) && bs.ValueKind == JsonValueKind.Object)
                foreach (var g in groups.Where(g => g.Buy != null))
                {
                    g.Buy.Lean.Clear(); foreach (var kv in bs.EnumerateObject()) if (Enum.TryParse<AiRole>(kv.Name, true, out var role) && kv.Value.ValueKind == JsonValueKind.Number) g.Buy.Lean[role] = Math.Clamp((float)kv.Value.GetDouble(), 0.25f, 3f);
                    g.Buy.NoAir = r.TryGetProperty("no_planes", out var np) && np.ValueKind == JsonValueKind.True;
                }
            if (late.Count > 0) log($"{who} t={age:0} ({s:0.0} s): too late, dropped: {string.Join(", ", late)}");
            if (top || said.Count > 0) log($"{who} t={age:0} ({s:0.0} s): {(top ? plan + " | " : "")}{(said.Count == 0 ? "no change" : string.Join(", ", said))}");
        }
        catch (Exception e) { if (Bad++ < 10) log($"{who} answer not understood: {e.Message}"); }
    }

    // only what the team's players would know: own groups, zone owners, enemies the team has spotted
    // now: the clock of BattleGroup (its QuietSince), the battle's age is not
    string State(float age, List<GeneralGroup> groups, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es, bool top)
    {
        static double Km(float ax, float az, float bx, float bz) => Math.Round(Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz)) / 1000, 1);
        Dictionary<string, double> Way(OpsZone z) { var d = new Dictionary<string, double>(); foreach (var g in groups) d[g.G.Bot.ToString()] = Km(g.X, g.Z, z.X, z.Z); return d; }
        var far = es.Where(e => zones.All(z => Km(e.X, e.Z, z.X, z.Z) > 0.9)).ToList();
        return JsonSerializer.Serialize(new
        {
            t = (int)age, phase = age < 0f ? "deployment" : age < 300f ? "opening" : "battle", events, plan, report = top ? report : null,
            zones = zones.Select(z => new { zone = name(z.Id), points = z.Points, owner = z.Owner == 1 ? "ours" : z.Owner == 0 ? "nobody" : "enemy", place = z.Home ? "our side" : z.Far ? "enemy side" : "middle", enemy_inside = z.EnemyIn,
                known_enemy = (int)AiOps.EnemyAt(es, z.X, z.Z, 900f), goal = !top && goals.Contains(z.Id) ? true : (bool?)null, km = Way(z) }),
            groups = groups.Select(g => new { group = g.G.Bot, points = (int)g.G.Value, in_wave = (int)g.G.WaveValue, left_behind = g.G.Post.Values.Distinct().Select(name).ToArray(), quiet_seconds = g.G.QuietSince >= 0f && now >= g.G.QuietSince ? (int?)(int)(now - g.G.QuietSince) : null, going_for = zones.Any(z => z.Id == g.G.Zone) ? name(g.G.Zone) : "", state = g.G.State, order = g.G.Command != null && age < g.G.Command.Until ? g.G.Command.Stance : "own decision",
                money = (int)g.Money, army = top && g.Army != "" ? g.Army : null, deck = top && age < 20f && g.Deck != "" ? g.Deck : null }),
            our_points = (int)groups.Sum(g => g.G.Value), known_enemy_total = (int)es.Sum(e => e.Value), we_lost = lost < 0f ? (int?)null : (int)lost, we_destroyed = destroyed < 0f ? (int?)null : (int)destroyed,
            // both teams start with 1,500 a player and get 200 a minute, we Income times that ("vs AI ChatGPT" maps: VsAiLobby.GptIncome): what the enemy has is his share of what we have spent, less his losses
            enemy_total_estimate = lost < 0f ? (int?)null : Math.Max(0, (int)((groups.Sum(g => g.G.Value) + lost) * (1500f + 200f * Math.Max(0f, age) / 60f) / (1500f + 200f * Income * Math.Max(0f, age) / 60f) - destroyed)), our_income_factor = Income == 1f ? (float?)null : Income, known_enemy_away_from_zones = (int)far.Sum(e => e.Value),
        }, Options);
    }
    static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
}
