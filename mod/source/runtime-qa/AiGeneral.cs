// FA Commander: the LLM general above the bots (Osama 22 Dec 2026, thread 1567745029781454889: "frontier is the highest level ... and the commander AI is micro level"). Only on a "vs AI ChatGPT"
// map or in an offline test match whose flag file asks for it.
//  - He is asked in the deployment phase: groups, their zones and the opening purchase of every bot ("it should probably do the opening purchase and opener too that's the most important"), then every 15 s (Osama 23 Dec 2026: "ok ask every 15 seconds"), and at once when a zone is lost or a wave is beaten.
//  - Since 23 Dec 2026 (proposal v2, "ok this is fine") he leads up to four groups per bot (AiForces.cs): what is in each, its zone, stance and side; he asks for units by name (AiBuy.Requests)
//    and says which zone the guns shell and whether an attack waits for it. Before, he gave each bot one zone and one stance ("this is basically almost no control over the battlefield?").
//  - Commander: everything else. An order runs out after 90 s, so when the model is silent the groups decide for themselves as in every normal match.
// Lateralus's buying rules stay in AiBuy; nothing here can break them. No game types: tools/ai-sim/general plays it in the simulator.
// The model is asked by tools/ai-general/bridge.py on our side; this file only knows a function that takes and returns JSON. "v": 2 tells it the format; dev.4 sends none.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
namespace FreedomArrow;

internal sealed class GeneralUnit { public int Group; public AiRole Kind; public float X, Z, Value; public bool Fights; public int Escorts = -1; }   // Escorts: short-range AA that goes with this group. Fights: in one of the groups; the rest is artillery, AA, aircraft, scouts
internal sealed class GeneralBot { public int Bot; public BotForces Army; public float Money; public string Deck = "", DeckName = ""; public int[] Specs = Array.Empty<int>(); public float Refund, RefundRate; public Dictionary<string, int> Air; public AiBuy Buy; public List<GeneralUnit> Units = new(); }
internal sealed class AiGeneral
{
    internal const float OrderLasts = 90f, EvenFrom = 300f;   // no evening out before 5 min (Osama 23 Dec 2026: "commiting to moving to a point is a lot more important")
    internal static float ShellWait => Tune.ShellWait; static float FireWait => Tune.FireWait; static float OneWait => Tune.OneWait; readonly Dictionary<int, FireOrder> gave = new();   // gave: the last fire order of each zone, also when he has dropped it
    internal Func<float?> WorthRatio;   // his side by the players' side, for the server's income rule; the bridge takes it out before the question goes to him (CommanderWorth.cs)
    internal Func<object> Score;   // "score" of the state, from the Commander; null: not told. What the enemy really has is not told: Osama 28 Dec 2026, "No don't let Deepseek see the whole army"
    readonly Func<string, string, Task<string>> ask; readonly Action<string> log; readonly bool wait;
    sealed class Call { public Task<string> Task; public float At, Due = -1f; public Stopwatch Watch; public int Told; }   // Told: how many of the Outcomes this question carried
    // what became of the server's own orders ("force", later "direct"): told in every state until an answer has come to one that had them. Nothing is sent as long as the server gives no such order
    internal readonly List<(string id, string state, string why)> Outcomes = new(); internal int Cleared;
    // the server's direct orders (AiDirect.cs); the commander carries them out and gives the list of units
    internal readonly DirectBox Box = new(); internal Func<(object ours, object theirs)> UnitList; internal Func<IEnumerable<(string id, string state, string why)>> Running;
    internal void ToldElsewhere(int n) { Cleared += n; if (call != null) call.Told = Math.Max(0, call.Told - n); }
    Call call; float next = float.MinValue;   // the first call is in the deployment phase
    internal bool Ready => plan != "";   // the opening plan is in
    string plan = ""; readonly List<string> events = new(); readonly HashSet<string> weak = new(); internal readonly List<FireOrder> Fires = new();
    readonly Dictionary<int, int> owners = new(); readonly Dictionary<string, int> falls = new(); float lost, destroyed, now, unevenAt = -999f; public float Income = 1f, Start = 1f, EnemyIncome = 1f; public Func<float> IncomeNow; float paidUntil, paid; public bool Free; public EnemyPicture Picture; public int Estimate; public (float x, float z) Spawn, EnemySpawn; public int Calls, Failed, Bad; public double Seconds;
    // wait: the simulator stops for the answer and applies it as many simulated seconds later as it took
    internal AiGeneral(Func<string, string, Task<string>> ask, Action<string> log, bool wait = false) { this.ask = ask; this.log = log; this.wait = wait; }

    // the enemy at a zone and near a place, for his numbers and decision points. With the memory (Picture) every unit counts in full while its place counts; the 75 s list counts it half after 30 s, so a zone's number fell and came back
    // A zone nobody of ours has looked at was told as "known_enemy": 0, and he went there: matches g109 to g114, 49 of 87 new attacks on the enemy's side, 583 points stood there on average. Told nothing while nobody was near: 1,049 times, the zone was
    // really empty in 168 of them (Virgil, 25 Dec 2026). Now it reads "unknown" when all four hold: not ours; not looked at for 90 s (never: since the battle began); none of ours on the ground within 900; and nothing spotted there, now or earlier.
    // What a plane or a scout does see there (enemy_units in 413 of 1,573 such zones) stays a number. Unlooked: off until it has had its set of matches; a test match asks for it ("unknown_zones" in autorun.json), and the state says so ("unknown"),
    // which gives him the rulebook that fits
    bool unlooked; internal bool Unlooked { get => unlooked || Tune.UnknownTold >= 0.5f; set => unlooked = value; } /* unknown_told: the same from the server (Virgil V792, V799) */ internal const float LookLasts = 90f, LookNear = 900f;
    // A zone of ours nobody has a job at: 11 of the 25 zones lost in matches g134 to g137 and 9 of 23 in g124, g126, g128, g130 had no group with a job there; Bravo or Charlie was gone between 3:06 and 4:51 in all eight (Virgil, 26 Dec 2026).
    // The state said of such a zone "our_points_going": 0 and not what of ours stands in it. Osama 26 Dec 2026: "let the AI decide what to buy I'm just trying to make sure it knows": the same for his zones. Told: for a zone of ours the points of
    // the groups' units that stand in it ("our_points_here"), and "no_group": true while no group with units has it as its zone. Information only: no code moves a group for it. OwnZones: off until it has had its set of matches; a test match
    // asks for it ("own_zones" in autorun.json), and the state says so ("own_zones"), which gives him the rulebook that fits
    // Osama's general, 31 Dec 2026 (Virgil V802 4): "1,410 points hold it" is what belongs to the groups with that job, 52 % of it stood in the zone in seven matches. Now a number of the server turns it on in every match (own_zones_told), and it is told for every
    // zone, his or not: his groups' units within 250 units = 500 m of its middle. Before it counted up to 2 km around
    bool own; internal bool OwnZones { get => own || Tune.OwnZonesTold >= 0.5f; set => own = value; }
    static int Here(OpsZone z, List<GeneralBot> bots) => (int)bots.Sum(b => b.Units.Where(u => u.Fights && (u.X - z.X) * (u.X - z.X) + (u.Z - z.Z) * (u.Z - z.Z) < 250f * 250f).Sum(u => u.Value));
    bool Unknown(OpsZone z, List<GeneralBot> bots, float age, float known) => Unlooked && Free && z.Owner != 1 && known < 1f && (z.Looked < 0 ? age : z.Looked) >= LookLasts
        && !bots.Any(b => b.Units.Any(u => u.Kind is not (AiRole.Heli or AiRole.Air or AiRole.AirAssault) && (u.X - z.X) * (u.X - z.X) + (u.Z - z.Z) * (u.Z - z.Z) < LookNear * LookNear));
    float Against(List<OpsEnemy> es, OpsZone z, List<OpsZone> zones) => Picture != null ? es.Where(e => EnemyPicture.Stands(e.X, e.Z, z, zones)).Sum(e => e.Value) : AiOps.EnemyFor(es, z, zones);
    float Near(List<OpsEnemy> es, float x, float z, float r) => Picture != null ? es.Where(e => (e.X - x) * (e.X - x) + (e.Z - z) * (e.Z - z) < r * r).Sum(e => e.Value) : AiOps.EnemyAt(es, x, z, r);
    // called every second or so. age: seconds of battle, below 0 in the deployment phase
    internal static int Build;   // the build number of the mod, in every state since 604: the server's rulebook tells a game only what it can do (Virgil, V293)
    internal readonly WordRules Words = new(); float ageNow;   // his_word_rules (AiWord.cs)
    internal void Tick(float age, List<GeneralBot> bots, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es, float lost = -1f, float destroyed = -1f, float clock = float.NaN)
    {
        foreach (var b in bots) { foreach (var g in b.Army.G) g.Free = Free; if (b.Buy != null) b.Buy.Free = Free; }
        ageNow = age; Words.On = Free && AiRules.HisWordRules.On(true) && Tune.HisWordRules >= 0.5f; Words.Look(); Words.Tick(age); foreach (var g in bots.SelectMany(b => b.Army.G)) g.Aside ??= (rule, would) => Words.Off(rule, g.Bot, g.Part, null, ageNow) && Words.Would(rule, g.Id, would, ageNow);
        now = float.IsNaN(clock) ? age : clock; this.lost = lost; this.destroyed = destroyed;
        foreach (var z in zones) { if (owners.TryGetValue(z.Id, out int o) && o == 1 && z.Owner != 1) Event(age, $"zone {name(z.Id)} lost"); else if (owners.TryGetValue(z.Id, out o) && o != 1 && z.Owner == 1) events.Add($"zone {name(z.Id)} taken"); owners[z.Id] = z.Owner; }
        foreach (var g in bots.SelectMany(b => b.Army.Groups())) { if (falls.TryGetValue(g.Id, out int f) && g.FallBacks > f) { beaten[g.Zone] = age; Event(age, $"group {g.Id} was beaten at {name(g.Zone)} and fell back"); } falls[g.Id] = g.FallBacks; }
        Take(age, bots, zones, name, es); Points(age, bots, zones, name, es);
        foreach (var b in bots) if (b.Buy != null && b.Buy.Outcomes.Count > 0) { foreach (var o in b.Buy.Outcomes) { Outcomes.Add(o); log($"server order {o.id} for {b.Bot}: {o.state}, {o.why}"); } b.Buy.Outcomes.Clear(); }
        if (call == null && age >= next) { foreach (var s in Words.Tell(12)) { events.Add(s); log("rules: " + s); } call = Ask(State(age, bots, zones, name, es), age); events.Clear(); next = Math.Max(age, 0f) + 15f; }
        foreach (var b in bots) { b.Army.Min = First(b) ? 1 : BotForces.Least; b.Army.Small.RemoveWhere(n => !b.Army.Want.ContainsKey(n)); }
        Fires.RemoveAll(f => age >= f.Until); Count(age, bots); Untakens(age, bots, zones, name);
    }
    internal void Tell(string what) => events.Add(what);
    // the words this game carries out, for the server's rulebook; null while their numbers are off, so an older bridge never sees the field
    static string[] Words_() { var l = new List<string>(); if (Tune.HisBuysAlways >= 0.5f) l.Add("buy_always"); if (Tune.GoNow >= 0.5f) l.Add("go"); if (Tune.HisWordRules >= 0.5f) l.AddRange(new[] { "any_job", "rules", "direct" }); return l.Count > 0 ? l.ToArray() : null; }
    void Event(float age, string what) { events.Add(what); next = Math.Min(next, age + 3f); }

    Call Ask(string state, float age)
    {
        Calls++; var c = new Call { At = age, Watch = Stopwatch.StartNew(), Told = Math.Min(60, Outcomes.Count) }; try { c.Task = ask("general", state); } catch (Exception e) { c.Task = Task.FromException<string>(e); }
        if (wait) { try { c.Task.Wait(); } catch { } c.Due = age + (float)c.Watch.Elapsed.TotalSeconds; }
        return c;
    }
    static string Text(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString().Trim() : "";
    static int Num(JsonElement o, string k, int none) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : none;
    static IEnumerable<JsonElement> List(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object) : Enumerable.Empty<JsonElement>();
    // With jobs a middle zone that is ours is contested only while an enemy is known there. Match g79: every middle zone was, so when a group had won one and went forward, the state said "0 points of an even share of 500" there, and he called
    // the group back: 12 of 19 overrides went to a quiet zone of ours, 37 changes of zone (11 in g78). A unit left behind holds it, and it calls when somebody comes (Points)
    HashSet<int> Contested(List<OpsZone> zones, List<OpsEnemy> es, Dictionary<int, float> going) => Free ? zones.Where(z => z.Owner == 1 ? z.EnemyIn || Against(es, z, zones) >= 100f : !z.Home && !z.Far || !z.Far && going[z.Id] > 0f).Select(z => z.Id).ToHashSet() : zones.Where(z => !z.Home && !z.Far || (z.Owner == 1 ? AiOps.EnemyAt(es, z.X, z.Z, 900f) > 0f || z.EnemyIn : !z.Far && going[z.Id] > 0f)).Select(z => z.Id).ToHashSet();   // a probe behind the enemy's line is no contested zone
    static float Share(HashSet<int> contested, Dictionary<int, float> going) => contested.Count == 0 ? 0f : contested.Sum(z => going[z]) / contested.Count;
    // The code evens the points out when the general does not. On eight states of match g30 he read the numbers and the rule and repeated his orders: the biggest zone's share went from 51 to 49 %. After an answer, once in 40 s at
    // most: the poorest contested zone (under half an even share) gets a group from the richest (over 1.3), one that is not in a fight; when that is one big group, half of it. Not where the enemy is too strong for what
    // would stand there: 0.8 times the known enemy, 2.5 times where a group of ours was beaten in the last 4 minutes (Lateralus 23 Dec 2026: "build up a 2.5:1 force advantage"). The order stands for 90 s whatever he answers; new units he did not ask for join the group at the poorest zone
    readonly Dictionary<int, float> beaten = new(); readonly Dictionary<string, (int zone, float until)> evened = new(); float evenAt = -999f;
    void Even(float age, List<GeneralBot> bots, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es, List<string> said)
    {
        int Goes(BattleGroup g) => g.Command != null && age < g.Command.Until ? g.Command.Zone : g.Zone; float X(List<GeneralUnit> l) => l.Average(u => u.X); float Z(List<GeneralUnit> l) => l.Average(u => u.Z);
        var all = bots.SelectMany(b => b.Army.Groups().Select(g => (b, g, l: b.Units.Where(u => u.Fights && u.Group == g.Part).ToList()))).Where(q => q.l.Count > 0).Select(q => (q.b, q.g, q.l, v: q.l.Sum(u => u.Value), zone: Goes(q.g))).ToList();
        var going = zones.ToDictionary(z => z.Id, z => all.Where(q => q.zone == z.Id).Sum(q => q.v)); var contested = Contested(zones, es, going); float even = Share(contested, going); if (contested.Count < 2 || even <= 0f) return;
        int main = contested.OrderByDescending(z => going[z]).First();   // the main effort
        foreach (var b in bots.Where(b => b.Buy != null)) { var w = all.Where(q => q.b == b && contested.Contains(q.zone)).OrderBy(q => going[q.zone]).FirstOrDefault(); b.Buy.Weak = Tune.BuyWeak.For(b.Bot) < 0.5f ? 0 : Tune.BuyWeak.For(b.Bot) >= 1.5f ? all.Where(q => q.b == b && q.zone == main).OrderByDescending(q => q.v).Select(q => q.g.Part).FirstOrDefault() : w.g != null && going[w.zone] < 0.8f * even ? w.g.Part : 0; }
        if (Free || age - evenAt < 40f) return;   // Free: he reads "uneven" and decides
        foreach (int low in contested.Where(z => going[z] < 0.5f * even).OrderBy(z => going[z]))
            foreach (int high in contested.Where(z => going[z] > 1.3f * even).OrderByDescending(z => going[z]))
            {
                var to = zones.First(z => z.Id == low); float enemy = AiOps.EnemyAt(es, to.X, to.Z, 900f), least = Math.Max(200f, (beaten.TryGetValue(low, out float bt) && age - bt < 240f ? 2.5f : 0.8f) * enemy - going[low]), most = going[high] - 0.6f * even;
                var free = all.Where(q => q.zone == high && !q.g.Held && AiOps.EnemyAt(es, X(q.l), Z(q.l), 700f) < 60f).OrderBy(q => (X(q.l) - to.X) * (X(q.l) - to.X) + (Z(q.l) - to.Z) * (Z(q.l) - to.Z)).ToList();
                var whole = free.FirstOrDefault(q => !q.g.WasAt(low, now) && q.v >= least && q.v <= most && (zones.First(z => z.Id == high).Owner == 1 || going[high] - q.v >= 0.7f * even));   // never the last strength on a zone we do not hold yet
                if (whole.g != null) { Send(whole.g, low, $"{whole.g.Id} to {name(low)}"); return; }
                foreach (var q in free.Where(q => q.v * 0.5f >= least && q.l.Count >= 2 * BotForces.Least + 1).OrderByDescending(q => q.v))
                {
                    int part = Enumerable.Range(1, BotForces.Max - 1).FirstOrDefault(n => !q.b.Army.Want.ContainsKey(n) && !q.b.Army.Live(n)); if (part == 0) continue;
                    if (q.g.Part > 0) continue;   // a new group is filled from A
                    var w = BotForces.Kinds.ToDictionary(k => k, k => q.l.Count(u => u.Kind == k) / 2); if (w.Values.Sum() < BotForces.Least) continue; q.b.Army.Want[part] = w; Send(q.b.Army.G[part], low, $"{q.b.Army.G[part].Id}, half of {q.g.Id}, to {name(low)}"); return;
                }
            }
        void Send(BattleGroup g, int zone, string text) { evenAt = age; evened[g.Id] = (zone, age + OrderLasts); g.Command = new OpsCommand { Zone = zone, Stance = "push", Until = age + OrderLasts, At = age }; said.Add("EVENED OUT: " + text); events.Add($"your staff sent {text} to even out the points; keep it so"); }
    }
    // what a group B, C or D is to have. false: not enough for a group, it joins A
    bool Units(JsonElement o, GeneralBot b, int part, ref string units)
    {
        if (o.TryGetProperty("units", out var us) && us.ValueKind == JsonValueKind.Object)
        {
            var w = new Dictionary<AiRole, int>(); foreach (var kv in us.EnumerateObject()) if (Enum.TryParse<AiRole>(kv.Name, true, out var k) && Array.IndexOf(BotForces.Kinds, k) >= 0 && kv.Value.ValueKind == JsonValueKind.Number) w[k] = Math.Clamp((int)kv.Value.GetDouble(), 0, 20);
            if (w.Values.Sum() < b.Army.Min) { Bad++; if (First(b)) events.Add($"{b.Army.G[part].Id} {(b.Army.Live(part) ? "keeps its job" : "is not made")}: no unit named, a group needs one"); return false; }
            if (First(b) && w.Values.Sum() < BotForces.Least) b.Army.Small.Add(part);
            if (!b.Army.Want.TryGetValue(part, out var was) || BotForces.Kinds.Any(k => was.GetValueOrDefault(k) != w.GetValueOrDefault(k))) { if (First(b)) b.Army.Tell.Add(part); } if (!b.Army.Want.TryGetValue(part, out was) || BotForces.Kinds.Any(k => was.GetValueOrDefault(k) != w.GetValueOrDefault(k))) units = $" ({string.Join(", ", w.Where(x => x.Value > 0).Select(x => $"{x.Value} {x.Key}"))})"; b.Army.Want[part] = w;
        }
        else if (!b.Army.Want.ContainsKey(part)) { Bad++; if (First(b)) events.Add($"{b.Army.G[part].Id} not made: there is no such group, name its \"units\""); return false; }
        return true;
    }
    // a new order: a change of stance on the same zone, and back to one that was dropped less than 2 min ago (match g78: 3B to Golf, Bravo, hold, push, hold)
    void Counted(BattleGroup g, int zone, string stance, float age)
    {
        g.Given++; var c = g.Command; if (c == null) return; string was = c.Told ?? c.Stance; if (c.Zone == zone && was == stance) return; if (c.Zone == zone) g.Turns++;
        if (g.Dropped.Any(d => d.zone == zone && d.stance == stance && age - d.at < 120f)) g.Backs++; g.Dropped.Add((c.Zone, was, age));
    }
    // ---- one group a bot until it is strong enough for two (Virgil, 25 Dec 2026) ----
    // The rulebook Osama approved on 23 Dec says it: a group is worth 500 points or more, A keeps as much. The general did not hold it: two groups a bot of about 400 points from the deployment on, 38 to 62 % of his groups under 500, and
    // his waves were 255 to 285 points and 2 to 3 units in the median, the normal AI's 685 to 860 and 9 to 12 (g109 to g114); 30 to 42 % of his fell back, 8 to 16 % of theirs. It counts what can move (BattleGroup.Value): squads that hold
    // houses attack nobody. No insisting: this is strength, not a lock. It holds where the general decides (Free, every match since 24 Dec): the evening out by the staff and the old order format make groups without asking it. Split: off until it has had its set of matches (Osama 25 Dec 2026: "slow and methodical with tuning"); a test match asks for it ("split_rule" in autorun.json), and the
    // state says so (one_group), which gives him the rulebook that fits
    // Since the build after 0.9.16-dev.11 the rule is ON in every live match (set 2, g124 to g131: no difference in the result, groups of 640 to 1,030 points instead of 450 to 500; Virgil's decision of 25 Dec, Osama 26 Dec 16:24 "put the new AI on the next dev build"); an offline test still asks for it.
    internal bool Split; internal int SplitLooks;   // SplitLooks: how often the rule was asked, for the test that off means off
    // The opening apart (Virgil, NOTE160; Osama 27 Dec 2026, 23:54: "especially in the opener the AI isn't aggressive enough"). In 22 matches the bots had twice the ground points of the players, three groups for six or seven middle zones, and 71 of 147 such
    // zones had no group in the first minute. With open_group his first answer may name 8B, 8C and 8D with units and a zone each; what he buys for them joins them. After open_until the rule above holds again, and what is under group_weak then goes back to A
    static bool Opens(float age) => Tune.OpenGroup > 0f && age < Tune.OpenUntil; static float WeakAt(float age) => Opens(age) ? Math.Min(TooWeak, 0.6f * Tune.OpenGroup) : TooWeak;
    internal static float GroupWorth => Tune.GroupWorth; internal static float TooWeak => Tune.GroupWeak; internal static float WeakFor => Tune.GroupWeakFor; readonly Dictionary<int, float> splitTold = new(); readonly Dictionary<string, float> weakSince = new();
    // the units he names for a group; null: none, or too few for one (Units says so)
    static Dictionary<AiRole, int> Named(JsonElement o, int least)
    {
        if (!o.TryGetProperty("units", out var us) || us.ValueKind != JsonValueKind.Object) return null; var w = new Dictionary<AiRole, int>();
        foreach (var kv in us.EnumerateObject()) if (Enum.TryParse<AiRole>(kv.Name, true, out var k) && Array.IndexOf(BotForces.Kinds, k) >= 0 && kv.Value.ValueKind == JsonValueKind.Number) w[k] = Math.Clamp((int)kv.Value.GetDouble(), 0, 20);
        return w.Values.Sum() < least ? null : w;
    }
    string small = "";   // told with a group that is made although it is under the usual worth
    // an empty zone on our side that nobody of ours takes: no unit on its way, no group with that job (cap_home)
    static bool Untaken(OpsZone z, List<GeneralBot> bots) => z.Taker == "" && !bots.Any(b => b.Army.Groups().Any(g => g.Zone == z.Id)); readonly Dictionary<int, float> untakenAt = new();
    void Untakens(float age, List<GeneralBot> bots, List<OpsZone> zones, Func<int, string> name) { if (age < 10f) return; foreach (var z in zones) if (!Untaken(z, bots)) untakenAt.Remove(z.Id); else if (!untakenAt.TryGetValue(z.Id, out float t) || age - t >= 45f) { untakenAt[z.Id] = age; events.Add($"{name(z.Id)} is on our side, {z.Points} points, nobody's, and nobody of ours is on the way: no unit is free for it"); } }
    // may this bot make a second (third, fourth) group of these units now? They count at A's mean price for each kind, and only as many as A has
    bool Splits(GeneralBot b, Dictionary<AiRole, int> units, float age, out string no, OpsZone to = null, int part = 1)
    {
        SplitLooks++; var a = b.Army.G[0]; bool opens = Opens(age); float least = opens ? Tune.OpenGroup : GroupWorth; no = $"no second group for bot {b.Bot} before the battle runs: all its units are {a.Id}"; if (age < 0f) return opens; float worth = 0f;
        foreach (var (k, n) in units) { var l = b.Units.Where(u => u.Fights && u.Group == 0 && u.Kind == k).ToList(); if (l.Count > 0) worth += Math.Min(n, l.Count) * l.Average(u => u.Value); }
        small = ""; if (First(b) && to != null && b.Army.Seen.Count > 0)
        {   // he named the units: his group is made, whatever it is worth, and he is told (Virgil, NOTE196: 8B for Golf refused three times "at 434 points, a group needs 500", 28 Dec 2026)
            var l = b.Army.Picks(part, units, (to.X, to.Z), b.Army.Seen, Array.Empty<int>(), to.Id); int size = l.Sum(p => p.Size); float sum = l.Sum(p => p.Value); if (sum < least) small = $"{b.Army.G[part].Id} is made as you ordered, with {sum:0} points; {a.Id} keeps {Math.Max(0f, a.Value - sum):0}";
            no = $"no second group: only {size} of the units you named can change group now (the others are on watch, in a fight or in repair)"; return size >= b.Army.Min;
        }
        if (!opens && to != null && Tune.SplitMoves.For(b.Bot) > 0f && b.Army.Seen.Count > 0)
        {   // the same choice as in Assign: with three teams on watch {"AT": 3, "Inf": 4} was worth 500 here and became four squads of 240, dissolved after a minute (28 Dec 2026)
            var picks = b.Army.Picks(part, units, (to.X, to.Z), b.Army.Seen, Array.Empty<int>(), to.Id); float can = picks.Sum(p => p.Value), keeps = a.Value + b.Army.Seen.Where(p => p.House && b.Army.Of(p.Id) == 0).Sum(p => p.Value) - picks.Where(p => p.Watches != to.Id).Sum(p => p.Value);   // teams on watch are not in what A can move
            no = $"no second group: of these units {picks.Sum(p => p.Size)} worth {can:0} can change group now (not those on watch, in a fight or in repair), a group needs {least:0}; {a.Id} would keep {keeps:0} and must keep {least:0}"; return picks.Sum(p => p.Size) >= BotForces.Least && can >= least && keeps >= least;
        }
        no = $"no second group: {a.Id} can move {a.Value:0} points, a group needs {least:0} (these units are {worth:0}) and {a.Id} must keep {least:0}"; return worth >= least && a.Value - worth >= least;   // so A has 1,000 or more
    }
    // a group goes back to A when it has had under 300 points alive for a minute; also one that was allowed and got no units in that time. All its living units count, not what can move: squads that hold houses are not weak (match g115: from 240 s
    // on a group could move 58 % of its points in the median). A weak A calls nobody back: it is refilled by what is bought (Virgil)
    // general_first is on for this bot; its group is on a zone of ours, or on its way there, by his order
    internal static bool First(GeneralBot b) => Tune.GeneralFirst.For(b.Bot) > 0f; internal static bool Holds(BattleGroup g, List<OpsZone> zones, float age) => g.Command != null && age < g.Command.Until && g.Command.Stance != "retreat" && zones.Any(z => z.Id == g.Command.Zone && z.Owner == 1);
    void Rejoin(float age, List<GeneralBot> bots, List<OpsZone> zones)
    {
        SplitLooks++; foreach (var b in bots) for (int n = 1; n < BotForces.Max; n++)
        {
            var g = b.Army.G[n]; if (age < 0f || !b.Army.Want.ContainsKey(n) || b.Units.Where(u => u.Fights && u.Group == n).Sum(u => u.Value) >= WeakAt(age)) { weakSince.Remove(g.Id); continue; }
            if (First(b) && (Holds(g, zones, age) || b.Army.Small.Contains(n))) { weakSince.Remove(g.Id); continue; }   // his guard stays his guard, however small
            if (!weakSince.TryGetValue(g.Id, out float since)) weakSince[g.Id] = since = age; if (age - since < WeakFor) continue; weakSince.Remove(g.Id); if (g.Off("small_group", $"put it into {b.Army.G[0].Id}")) continue; b.Army.Want.Remove(n); g.Ask = null; events.Add($"{g.Id} joined {b.Army.G[0].Id}: under {WeakAt(age):0} points left{(First(b) ? $" for {WeakFor:0} s ({b.Units.Count(u => u.Fights && u.Group == n)} units)" : "")}"); if (First(b)) g.Had = false;
        }
    }
    // ---- jobs (Virgil's audit, part 11; Osama 24 Dec 2026, watching match g78: "Is there a solution to our llm backtracking on itself so often making it not decesive?"). He was asked for an order for every group every 15 s, about 340
    // chances a match to change his mind, and chose push or hold anew each time. Now an order is a job: a zone, a task (take, hold, fall_back) and a side. It stands until something has happened that needs a decision; he is asked about
    // those groups only. One "override" an answer changes any other job, with a reason ----
    internal static string JobOf(string stance) => stance switch { "hold" => "hold", "retreat" => "fall_back", _ => "take" };
    readonly Dictionary<int, bool> calls = new(); int asked, released, overrides, habits;
    void Points(float age, List<GeneralBot> bots, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es)
    {
        if (!Free) return; static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        var all = bots.SelectMany(b => b.Army.Groups().Select(g => (b, g, l: b.Units.Where(u => u.Fights && u.Group == g.Part).ToList()))).Select(q => (q.b, q.g, v: q.l.Sum(u => u.Value), x: q.l.Count == 0 ? Spawn.x : q.l.Average(u => u.X), z: q.l.Count == 0 ? Spawn.z : q.l.Average(u => u.Z))).ToList();
        // general_first: at once, not at the next tick; it goes before a question that is still open
        foreach (var q in all) if (q.g.AskText != null) { q.g.Ask = q.g.AskText; q.g.AskText = null; q.g.AskAt = Math.Max(0f, age); asked++; next = Math.Min(next, age); }
        foreach (var q in all) if (q.g.Report != null) { Event(age, q.g.Report); q.g.Report = null; }
        void Ask(BattleGroup g, string what) { if (g.Ask != null) return; g.Ask = what; g.AskAt = Math.Max(0f, age); asked++; if (age >= 0f) next = Math.Min(next, age + 2f); }
        if (Split) Rejoin(age, bots, zones); foreach (var b in bots) { if (b.Army.Said.Count > 0) { if (First(b)) foreach (var s in b.Army.Said) Event(age, s); b.Army.Said.Clear(); } }
        // a group B, C or D whose last unit is gone is not made again by itself; one that was sent back to A (join, Rejoin) has been told already
        foreach (var b in bots) for (int n = 1; n < BotForces.Max; n++) if (b.Army.G[n].Had && !b.Army.Live(n)) { b.Army.G[n].Had = false; b.Army.G[n].Ask = null; if (b.Army.Want.Remove(n) || !Split) events.Add($"group {b.Army.G[n].Id} is gone: its units are lost or joined A"); }
        foreach (var (b, g, v, x, z) in all)
        {
            if (g.Part > 0) g.Had = true; if (Split && g.Part > 0 && !b.Army.Want.ContainsKey(g.Part)) { g.Ask = null; continue; }   // on its way back to A: units in a fight go when it is over
            var c = g.Command != null && age < g.Command.Until ? g.Command : null; var to = c == null ? null : zones.FirstOrDefault(q => q.Id == c.Zone);
            // no answer for 45 s: the group decides for itself until he does
            if (c is { Firm: true } && g.Ask != null && age - g.AskAt > Tune.AnswerWait.For(b.Bot)) { g.Ask = null; g.AskSince = -1f; }   // he said go now: it goes on without an answer, and he is asked again if it still goes badly
            if (c != null && g.Ask != null && age - g.AskAt > Tune.AnswerWait.For(b.Bot) && g.Off("no_answer", "let it decide for itself")) { g.Ask = null; g.AskSince = -1f; }
            if (c != null && g.Ask != null && age - g.AskAt > Tune.AnswerWait.For(b.Bot)) { released++; events.Add($"no answer for {g.Id}: it decides for itself"); c.Until = age; c = null; }
            if (c == null || to == null) { Ask(g, "it has no job"); continue; }
            if (v <= 0f) { if (!g.Empty && age > 60f) { g.Empty = true; Ask(g, $"no units left; new ones go to {name(to.Id)}"); } continue; } g.Empty = false;
            float friends = all.Where(q => q.g != g && q.g.Zone == to.Id).Sum(q => q.v), enemy = Against(es, to, zones); bool back = c.Stance == "retreat"; string job = $"{JobOf(c.Stance)} {name(to.Id)}";
            if (back) { if (age - c.At > 30f) Ask(g, $"it has fallen back: {v:0} points, {enemy:0} known at {name(to.Id)}"); continue; }
            if (g.FallBacks > g.FallsAsked) { g.FallsAsked = g.FallBacks; Ask(g, $"beaten at {name(to.Id)}: {v:0} points left, {friends:0} of friends there, {enemy:0} known enemy; without an answer it gathers and tries again"); }
            if (g.Zone != to.Id) continue;   // not under way yet
            if (to.Owner == 1) held.Add((g.Id, to.Id)); else if (held.Remove((g.Id, to.Id))) Ask(g, $"{name(to.Id)} was lost under it: {v:0} points against {enemy:0}");
            if (to.Owner == 1 && g.QuietSince >= 0f && now - g.QuietSince >= 30f && age - g.QuietAsked > 60f) { g.QuietAsked = age; Ask(g, $"{name(to.Id)} is ours and quiet for {now - g.QuietSince:0} s: where next?"); }
            if (enemy > Tune.StrongRatio * (v + friends) && age - Math.Max(c.At, g.StrongAsked) > 60f) { g.StrongAsked = age; Ask(g, $"{enemy:0} known enemy at {name(to.Id)} against {v:0} and {friends:0} of friends"); }
            if (to.Owner != 1 && g.WaveValue <= 0f && g.WaitSince >= 0f && now - g.WaitSince >= Tune.StuckAfter && age - Math.Max(c.At, g.StuckAsked) > 90f) { g.StuckAsked = age; Ask(g, $"it gathers for {name(to.Id)} for {now - g.WaitSince:0} s: {g.Ready:0} of {v:0} points ready against {enemy:0}"); }
        }
        // a zone of ours calls and nobody goes there: the nearest group within 1,800 is asked, once for each call
        foreach (var q in zones)
        {
            bool Small((GeneralBot b, BattleGroup g, float v, float x, float z) o) => o.b.Army.Trimmed.Contains(o.g.Part) && o.v <= Tune.GuardWorth.For(o.b.Bot) + 60f; bool There((GeneralBot b, BattleGroup g, float v, float x, float z) o) => (o.g.Command?.Zone ?? o.g.Zone) == q.Id && o.v > 0f;
            bool small = q.Owner == 1 && all.Any(o => There(o) && Small(o)) && Against(es, q, zones) >= 300f;   // a small guard with the enemy coming: the same call, and the guard does not count as somebody who is there
            if (!q.Calls && !small || age < 60f) { calls[q.Id] = false; continue; } if (calls.GetValueOrDefault(q.Id) || all.Any(o => There(o) && !Small(o))) continue;
            var near = all.Where(o => o.v > 0f && o.g.Ask == null && o.g.Command != null && !(There(o) && Small(o)) && D(o.x, o.z, q.X, q.Z) < 1800f).OrderBy(o => D(o.x, o.z, q.X, q.Z)).FirstOrDefault(); if (near.g == null) continue;
            calls[q.Id] = true; Ask(near.g, $"{name(q.Id)} {(q.Owner == 1 ? small && !q.EnemyIn ? "has only a small guard and the enemy is near" : "has the enemy in it" : "was lost")}, {Against(es, q, zones):0} known there, {D(near.x, near.z, q.X, q.Z):0} m away, no{(small ? " other" : "")} group goes there; its job: {JobOf(near.g.Command.Stance)} {name(near.g.Command.Zone)}");
        }
    }
    readonly HashSet<(string group, int zone)> held = new();
    // Bots that name a guard for the middle zone of ours A stands on, which the game refuses, while no other group of ours has a job there: A's own new job in the same answer would leave the zone empty. Why it is refused (Virgil, NOTE171: "a refused
    // guard did not stop A": the zone was left by an answer that did everything right but the count)
    // another group of ours stays on this zone or is sent there by this answer
    static bool Other(BattleGroup a, int zone, List<(GeneralBot b, int part, int zone, string task)> answer, List<GeneralBot> bots) => bots.SelectMany(x => x.Army.Groups()).Any(g => { if (g == a) return false; var job = answer.FirstOrDefault(q => q.b?.Army.G[Math.Max(0, q.part)] == g); return (job.b != null && job.zone >= 0 ? job.zone : g.Command?.Zone ?? g.Zone) == zone && job.task != "fall_back"; });
    // guard_job (Osama 28 Dec 2026, 13:33: "infantry can creep up to the next Zone but they will never rotate off that zone because infantry is slow in this game"). The lesson says it, one answer in ten does not follow it. Why this job is refused, null: it is not
    string Rotates(BattleGroup g, GeneralBot b, int part, int zone, string task, float age, JsonElement r, List<GeneralBot> bots, List<OpsZone> zones, Dictionary<string, int> ids, Func<int, string> name)
    {
        var c = g.Command != null && age < g.Command.Until ? g.Command : null; if (Tune.GuardJob.For(b.Bot) <= 0f || c == null || c.Stance != "hold" || task == "fall_back" || zone == c.Zone && task == "hold") return null; var own = zones.FirstOrDefault(z => z.Id == c.Zone); if (own == null || own.Owner != 1 || !own.Middle) return null; if (g.Off("guard_job", null)) return null;
        var units = b.Units.Where(u => u.Fights && u.Group == part).ToList(); if (units.Count == 0 || units.Any(u => u.Kind is AiRole.Armor or AiRole.Ifv)) return null;
        var near = zones.Where(z => z != own && !z.Home).OrderBy(z => (z.X - own.X) * (z.X - own.X) + (z.Z - own.Z) * (z.Z - own.Z)).FirstOrDefault(); var answer = List(r, "jobs").ToList(); if (r.TryGetProperty("override", out var ov) && ov.ValueKind == JsonValueKind.Object) answer.Add(ov);
        if (near != null && zone == near.Id && task == "hold" && Other(g, own.Id, answer.Select(o => Read(o, bots, ids)).ToList(), bots)) return null;
        return $"{g.Id} is infantry on foot and holds {name(own.Id)}: it stays there{(near == null ? "" : $", or gets \"hold\" on {name(near.Id)}, the next zone, while another group of ours has a job on {name(own.Id)}")}";
    }
    static (GeneralBot b, int part, int zone, string task) Read(JsonElement o, List<GeneralBot> bots, Dictionary<string, int> ids) { string id = Text(o, "group").ToUpperInvariant(); int part = id.Length > 1 ? "ABCD".IndexOf(id[^1]) : -1; return (part < 0 || !int.TryParse(id[..^1], out int uid) ? null : bots.FirstOrDefault(x => x.Bot == uid), part, ids.TryGetValue(Text(o, "zone"), out int z) ? z : -1, Text(o, "task")); }
    Dictionary<int, string> Lacks(JsonElement r, float age, List<GeneralBot> bots, List<OpsZone> zones, Dictionary<string, int> ids, HashSet<GeneralBot> split)
    {
        var l = new Dictionary<int, string>(); if (!Split || bots.All(b => Tune.GuardRefused.For(b.Bot) < 1f)) return l; var all = List(r, "jobs").Select(o => (o, over: false)).ToList(); if (r.TryGetProperty("override", out var ov) && ov.ValueKind == JsonValueKind.Object) all.Add((ov, true));
        (GeneralBot b, int part, int zone, string task) Read(JsonElement o) => AiGeneral.Read(o, bots, ids);
        foreach (var (o, over) in all)
        {
            var (b, part, zone, task) = Read(o); if (b == null || part < 1 || task is not ("hold" or "take") || b.Army.Want.ContainsKey(part) || b.Army.Live(part) || !over && !Words.On && !split.Contains(b) || Tune.GuardRefused.For(b.Bot) < 1f || b.Army.G[0].Off("guard_refused", null)) continue;
            var a = b.Army.G[0]; var z = zones.FirstOrDefault(z => z.Id == zone); if (z == null || a.Zone != zone || z.Owner != 1 || !z.Middle || !o.TryGetProperty("units", out _)) continue;
            string no; if (Named(o, b.Army.Min) is not { } wish) no = $"a group needs {b.Army.Min} units"; else if (Splits(b, wish, age, out no, z, part)) continue;
            if (Other(a, zone, all.Select(q => Read(q.o)).ToList(), bots)) continue;
            l[b.Bot] = no;
        }
        return l;
    }
    static bool SaysAgain(OpsCommand c, string word, float secs) => word == "now" ? c.Word == "now" : c.GatherFor == secs && (c.Word == word || secs >= 0f && c.Word == "now");   // after its seconds a "gather" is a "now"
    // the word of a job: "go": "now", "gather" or a number of seconds to gather, then it goes; 0 = now
    static (string word, float secs) GoWord(JsonElement o)
    {
        if (!o.TryGetProperty("go", out var v)) return ("", -1f); if (v.ValueKind == JsonValueKind.Number) { float s = Math.Clamp((float)v.GetDouble(), 0f, 600f); return s < 1f ? ("now", -1f) : ("gather", s); }
        return v.ValueKind == JsonValueKind.True ? ("now", -1f) : v.ValueKind == JsonValueKind.String && v.GetString() is "now" or "gather" ? (v.GetString(), -1f) : ("", -1f);
    }
    void Jobs(JsonElement r, float age, List<GeneralBot> bots, List<OpsZone> zones, Dictionary<string, int> ids, Func<int, string> name, List<OpsEnemy> es, List<string> said, List<string> refused)
    {
        var open = bots.SelectMany(b => b.Army.Groups()).Where(g => g.Ask != null).ToHashSet(); var split = bots.Where(b => b.Army.Groups().Any(open.Contains)).ToHashSet();   // a bot with a group at a decision point may make a new group
        var lacks = Lacks(r, age, bots, zones, ids, split);   // bots whose guard for A's zone is refused in this answer (guard_refused)
        void One(JsonElement o, bool over)
        {
            string id = Text(o, "group").ToUpperInvariant(), task = Text(o, "task"), side = Text(o, "side"); int part = id.Length > 1 ? "ABCD".IndexOf(id[^1]) : -1; var b = part < 0 || !int.TryParse(id[..^1], out int uid) ? null : bots.FirstOrDefault(x => x.Bot == uid); int zone = -1;
            if (b == null || task is not ("take" or "hold" or "fall_back" or "join") || task != "join" && !ids.TryGetValue(Text(o, "zone"), out zone)) { Bad++; if (bots.Any(First)) events.Add($"dropped, not understood: {(over ? "override" : "job")} group \"{id}\", zone \"{Text(o, "zone")}\", task \"{task}\""); return; }
            // he repeats a job with its word in every answer: only a new word is news
            var g = b.Army.G[part]; var (word, secs) = task == "take" && AiRules.HisWordGo.On(b.Army.G[0].Plus) && Tune.GoNow.For(b.Bot) >= 0.5f ? GoWord(o) : ("", -1f); bool live = b.Army.Live(part), insists = g.Insists(zone, task); bool same = g.Command is { } h && age < h.Until && h.Zone == zone && JobOf(h.Stance) == task, news = word != "" && !(same && SaysAgain(g.Command, word, secs)); insists |= same && news; int? side0 = side switch { "left" => -1, "right" => 1, "front" => 0, _ => null }; bool turns = same && side0 != null && side0 != (g.Command.Side ?? 0); string stance = task switch { "take" => "push", "hold" => "hold", _ => "retreat" }, units = ""; var c = g.Command != null && age < g.Command.Until ? g.Command : null;
            if (Words.On && same && !over && !insists && !open.Contains(g) && !turns && !(part > 0 && o.TryGetProperty("units", out _))) return;   // nothing new
            if (!over && !insists && !Words.On && !(live ? open.Contains(g) : split.Contains(b) || g.Ask != null)) { if (c == null || c.Zone != zone || JobOf(c.Stance) != task) { habits++; refused.Add($"{g.Id} {task} {(zone < 0 ? "" : name(zone))}: not asked, it keeps its job"); if (First(b)) events.Add($"dropped: {g.Id} {task} {(zone < 0 ? "" : name(zone))}. {g.Id} is not in \"decide\", so it needs the \"override\", one an answer"); } return; }
            if (part == 0 && zone != g.Zone && task != "fall_back" && lacks.TryGetValue(b.Bot, out string lack) && g.GuardRefused < (int)Tune.GuardRefused.For(b.Bot))
            {
                g.GuardRefused++; string on = name(g.Zone); refused.Add($"{g.Id} {task} {name(zone)}: it stays on {on}, its guard is refused"); events.Add($"{g.Id} stays on {on}: the guard for it was refused ({lack})"); g.Ask = $"it stays on {on}, the guard for it was refused: {lack}. Hold {on} with {g.Id}, or name a guard that is big enough"; g.AskAt = Math.Max(0f, age);
                if (c == null || c.Zone != g.Zone) g.Command = new OpsCommand { Zone = g.Zone, Stance = "hold", Until = float.MaxValue, At = age, Insisted = true }; return;
            }
            if (Rotates(g, b, part, zone, task, age, r, bots, zones, ids, name) is { } stay) { refused.Add($"{g.Id} {task} {(zone < 0 ? "" : name(zone))}: {stay}"); events.Add($"refused: {stay}"); g.Ask = $"refused: {stay}"; g.AskAt = Math.Max(0f, age); return; }
            if (task == "join") { if (part > 0 && b.Army.Want.Remove(part)) said.Add($"{g.Id} joins {b.Army.G[0].Id}"); g.Ask = null; g.Command = null; return; }
            if (Split && part > 0 && !b.Army.Want.ContainsKey(part) && Named(o, b.Army.Min) is { } wish && !Splits(b, wish, age, out string no, zones.First(z => z.Id == zone), part))
            {
                refused.Add($"{g.Id} {task} {name(zone)}: {no}"); var a = b.Army.G[0]; if (a.Refused == null || a.RefusedStance == "split" || age - a.RefusedAt >= 45f) a.Refuse(zone, no, age, "split");   // "split": no stance, so the same order again is no insisting
                if (!splitTold.TryGetValue(b.Bot, out float told) || age - told >= 45f) { splitTold[b.Bot] = age; events.Add($"refused: {no}"); } return;
            }
            if (small != "") { if (Split && part > 0 && !b.Army.Want.ContainsKey(part)) { events.Add(small); b.Army.Small.Add(part); } small = ""; }
            if (part > 0 && !Units(o, b, part, ref units)) return;
            if (!First(b) && !insists && age < 300f && task != "fall_back" && zones.First(z => z.Id == zone) is { Home: true, EnemyIn: false } back && back.Owner != -1 && AiOps.EnemyAt(es, back.X, back.Z, 900f) < 100f)
            { g.Refuse(zone, $"{name(zone)} is empty and on our side, one vehicle takes it on its way", age); refused.Add($"{g.Id} {task} {name(zone)}: {g.Refused}"); g.Ask = $"refused, give another job or the same again: {g.Refused}"; g.AskAt = Math.Max(0f, age); return; }
            if (!Words.On || !same || over || insists || turns || open.Contains(g)) g.Heard = true; g.GuardRefused = 0; int? turn = side switch { "left" => -1, "right" => 1, "front" => 0, _ => null }; if (insists) g.Insisted++; if (over) overrides++; string why = Text(o, "because");
            if (c == null || c.Zone != zone || c.Stance != stance) { Counted(g, zone, stance, age); g.Command = new OpsCommand { Zone = zone, Stance = stance, Side = turn, Until = float.MaxValue, At = age, Insisted = true }; g.QuietAsked = g.StrongAsked = g.StuckAsked = age - 60f; }
            else { if (!Words.On || over || insists || turns || open.Contains(g)) c.At = age; if (turn != null) c.Side = turn; if (stance == "retreat") c.Done = false; }
            if (news) { var q = g.Command; q.Word = word; q.GatherFor = secs; q.WordAt = age; q.Went = false; }
            said.Add($"{(over ? "OVERRIDE " : "")}{g.Id}{units} {task} {name(zone)}{(word == "" ? "" : word == "now" ? " NOW" : secs < 0f ? " gather" : $" gather {secs:0} s")}{(turn is null or 0 ? "" : " " + side)}{(g.Ask != null ? $" [{g.Ask}]" : "")}{(why != "" ? $" ({why})" : "")}"); g.Ask = g.Refused = null; g.FallsAsked = g.FallBacks;
        }
        foreach (var o in List(r, "jobs")) One(o, false); if (r.TryGetProperty("override", out var ov) && ov.ValueKind == JsonValueKind.Object && Text(ov, "group") != "") One(ov, true); if (Words.On) foreach (var o in List(r, "override").Where(o => Text(o, "group") != "")) One(o, true);   // his_word_rules: any number of them
    }
    // numbers of the match so far, once a minute: how many orders were given, carried out as given, refused, and carried out because he insisted; changes of zone and stance; the share of our points in a wave; whose purchases the money after 60 s went to
    // and where the money of each bot lies: its plane fund, his fund, what the staff may spend (Virgil, 25 Dec 2026: 288 to 315 points a bot in the bank in the median, the normal AI 104 to 116; three purses that each save)
    float countedAt = -999f; double waveSum, valueSum, groupSum; int looks; readonly Dictionary<int, (double planes, double his, double free)> purse = new(); string Purses() => string.Join(", ", purse.OrderBy(q => q.Key).Select(q => $"{q.Key} {q.Value.planes / Math.Max(1, looks):0}/{q.Value.his / Math.Max(1, looks):0}/{q.Value.free / Math.Max(1, looks):0}"));
    void Count(float age, List<GeneralBot> bots)
    {
        if (age < 60f) return; foreach (var g in bots.SelectMany(b => b.Army.Groups())) { waveSum += g.WaveValue; valueSum += g.Value; groupSum++; } looks++;
        foreach (var b in bots) { float planes = b.Buy?.PlaneFund ?? 0f, his0 = b.Buy?.WishFund ?? 0f; var q = purse.GetValueOrDefault(b.Bot); purse[b.Bot] = (q.planes + planes, q.his + his0, q.free + b.Money - planes - his0); }
        if (age - countedAt < 60f) return; countedAt = age;
        int N(Func<BattleGroup, int> f) => bots.Sum(b => b.Army.G.Sum(f)); float paid = bots.Sum(b => b.Buy?.PaidAll ?? 0f), his = bots.Sum(b => b.Buy?.PaidGeneral ?? 0f), mine = bots.Sum(b => b.Buy?.PaidFund ?? 0f);
        log($"numbers t={age:0} free={(Free ? 1 : 0)}: orders given={N(g => g.Given)} done={N(g => g.Taken)} refused={N(g => g.Refusals)} insisted={N(g => g.Insisted)}, zone_changes={N(g => g.Moves)} stance_changes={N(g => g.Turns)} back_within_2min={N(g => g.Backs)}, decisions asked={asked} asked_first={N(g => g.AskedFirst)} not_answered_in_time={N(g => g.FirstOut)} released={released} overrides={overrides} not_asked={habits}, groups={groupSum / Math.Max(1, looks):0.0}, in_wave={(valueSum <= 0 ? 0 : waveSum / valueSum):P0}, money after 60 s: all={paid:0} general={his:0} from_his_fund={mine:0}, in the bank on average (planes/his/free): {Purses()}, for planes: {string.Join(", ", bots.Where(b => b.Buy != null).Select(b => $"{b.Bot} {b.Buy.PaidPlanes:0} of {b.Buy.PaidAll:0}"))}");
    }
    float toldAt = -999f;   // the last answer that was read
    void Take(float age, List<GeneralBot> bots, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es)
    {
        if (toldAt > -999f && age - toldAt > Tune.Silent) { toldAt = -999f; Tune.Drop(log); }
        if (call == null || !call.Task.IsCompleted || age < call.Due) return; var done = call; call = null; double s = wait ? done.Due - done.At : done.Watch.Elapsed.TotalSeconds; Seconds += s;
        if (!done.Task.IsCompletedSuccessfully) { if (Failed++ < 10) log($"no answer after {s:0.0} s: {done.Task.Exception?.GetBaseException().Message}"); if (done.At < 0f && age < 0f && Failed <= 3) next = age + (wait ? 1f : 0f); return; }   // the opening is asked for again
        try
        {
            using var j = JsonDocument.Parse(done.Task.Result); var r = j.RootElement; var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); foreach (var z in zones) ids[name(z.Id)] = z.Id; var said = new List<string>(); string p = Text(r, "plan"); if (p != "") plan = p; int told = Math.Min(done.Told, Outcomes.Count); Outcomes.RemoveRange(0, told); Cleared += told; Tune.Read(r, log); toldAt = age; Words.On = Free && Tune.HisWordRules >= 0.5f; Words.Look(); Words.Read(r, age, bots.Select(b => b.Bot).ToHashSet()); Box.Read(r, (id, state, why) => { Outcomes.Add((id, state, why)); log($"direct order {id}: {state}, {why}"); });
            var named = new HashSet<string>(); int kept = 0; var refused = new List<string>();
            if (Free) Jobs(r, age, bots, zones, ids, name, es, said, refused);
            else
            {
            var sent = zones.ToDictionary(z => z.Id, z => List(r, "groups").Count(o => Text(o, "zone").Equals(name(z.Id), StringComparison.OrdinalIgnoreCase)));
            foreach (var o in List(r, "groups"))
            {
                string id = Text(o, "group").ToUpperInvariant(), stance = Text(o, "stance"), side = Text(o, "side"); int part = id.Length > 1 ? "ABCD".IndexOf(id[^1]) : -1; var b = part < 0 || !int.TryParse(id[..^1], out int uid) ? null : bots.FirstOrDefault(x => x.Bot == uid);
                if (b == null || !ids.TryGetValue(Text(o, "zone"), out int zone) || stance is not ("push" or "attack" or "hold" or "gather" or "retreat")) { Bad++; continue; }
                var g = b.Army.G[part]; string units = "";
                // Osama 24 Dec 2026, match g60: "what the fuck is the AI doing with infantry in H on the opener?" The model sent a group to an empty zone on our own side, which one vehicle takes on its way (Cappers), although its
                // rules forbid it; asked again with more reasoning it did the same. In the opening such a group goes to the middle zone it is already going for, else to the one with the fewest groups, the nearest of those
                if (age < 300f && stance != "retreat" && zones.First(z => z.Id == zone) is { Home: true, EnemyIn: false } back && back.Owner != -1 && AiOps.EnemyAt(es, back.X, back.Z, 900f) < 100f
                    && zones.Where(z => !z.Home && !z.Far).OrderBy(z => z.Id == g.Zone ? 0 : 1).ThenBy(z => sent[z.Id]).ThenBy(z => (z.X - back.X) * (z.X - back.X) + (z.Z - back.Z) * (z.Z - back.Z)).FirstOrDefault() is { } mid)
                { said.Add($"{g.Id}: {name(zone)} is empty and on our side, sent to {name(mid.Id)}"); zone = mid.Id; sent[zone]++; }
                // a zone that calls for help and that no group goes for may have a committed group too. Match g72 ("the AI should recognize D is in trouble but I'm not seeing any marks"): he sent 5A back to Delta 20 s after it was lost, this
                // line refused it twice before AiOps, which knew the exception, was asked: 33 s
                if (zones.First(z => z.Id == zone).Calls && !bots.SelectMany(x => x.Army.Groups()).Any(q => q != g && q.Zone == zone)) evened.Remove(g.Id);
                else if (evened.TryGetValue(g.Id, out var ev) && age < ev.until && ev.zone != zone || (g.Held || g.WasAt(zone, now)) && g.Zone != zone && stance != "retreat" && bots.SelectMany(x => x.Army.Groups()).Contains(g))
                {
                    g.Refuse(zone, ev.zone != 0 && age < ev.until && ev.zone != zone ? "the staff has just sent it to another zone" : g.Held ? "it is committed to its zone until it has attacked" : "it left that zone less than 4 minutes ago", age); refused.Add($"{g.Id} to {name(zone)}: {g.Refused}");
                    named.Add(g.Id); if (g.Command != null && g.Command.Zone == g.Zone) g.Command.Until = age + OrderLasts; kept++; continue;
                }
                if (part > 0)
                {
                    if (o.TryGetProperty("units", out var us) && us.ValueKind == JsonValueKind.Object)
                    {
                        var w = new Dictionary<AiRole, int>(); foreach (var kv in us.EnumerateObject()) if (Enum.TryParse<AiRole>(kv.Name, true, out var k) && Array.IndexOf(BotForces.Kinds, k) >= 0 && kv.Value.ValueKind == JsonValueKind.Number) w[k] = Math.Clamp((int)kv.Value.GetDouble(), 0, 20);
                        if (w.Values.Sum() < BotForces.Least) { Bad++; continue; }   // no group: it joins A
                        if (!b.Army.Want.TryGetValue(part, out var was) || BotForces.Kinds.Any(k => was.GetValueOrDefault(k) != w.GetValueOrDefault(k))) units = $" ({string.Join(", ", w.Where(x => x.Value > 0).Select(x => $"{x.Value} {x.Key}"))})"; b.Army.Want[part] = w;
                    }
                    else if (!b.Army.Want.ContainsKey(part)) { Bad++; continue; }
                }
                named.Add(g.Id); int? turn = side switch { "left" => -1, "right" => 1, "front" => 0, _ => null }; var c = g.Command;
                if (c != null && c.Zone == zone && (c.Told ?? c.Stance) == stance && c.Side == turn) { c.Until = age + OrderLasts; if (units != "") said.Add(g.Id + units); continue; }
                Counted(g, zone, stance, age); g.Command = new OpsCommand { Zone = zone, Stance = stance, Side = turn, Until = age + OrderLasts, At = age }; g.Refused = null; said.Add($"{g.Id}{units} {stance} {name(zone)}{(turn is null or 0 ? "" : " " + side)}");
            }
            if (named.Count > 0) foreach (var b in bots) for (int n = 1; n < BotForces.Max; n++) if (!named.Contains(b.Army.G[n].Id) && !(evened.TryGetValue(b.Army.G[n].Id, out var ev) && age < ev.until) && b.Army.Want.Remove(n)) said.Add($"{b.Army.G[n].Id} joins {b.Army.G[0].Id}");
            }
            if (r.TryGetProperty("lean", out var lean) && lean.ValueKind == JsonValueKind.Object)
                foreach (var b in bots.Where(b => b.Buy != null))
                {
                    b.Buy.Lean.Clear(); foreach (var kv in lean.EnumerateObject()) if (Enum.TryParse<AiRole>(kv.Name, true, out var role) && kv.Value.ValueKind == JsonValueKind.Number) b.Buy.Lean[role] = Math.Clamp((float)kv.Value.GetDouble(), 0.25f, 3f);
                    // "no_planes" is not read any more: Muse answered it with true all through match g66, so no bomber was ever bought (Osama 24 Dec 2026). When a plane flies is decided by the target, the escort and the losses (AiBuy.Allowed)
                }
            // general_first: his "no_planes" is an order again. Not read from 24 to 28 Dec 2026, since a model had set it all through a match; what he names himself is still bought
            foreach (var b in bots.Where(b => b.Buy != null)) { bool no = First(b) && r.TryGetProperty("no_planes", out var np) && np.ValueKind == JsonValueKind.True; if (no != b.Buy.Grounded) { b.Buy.Grounded = no; said.Add($"{b.Bot}: the staff buys {(no ? "no planes" : "planes again")}"); } }
            // "force": true: an order of the server, not a wish (AiBuy.Orders); it does not count against his purchases
            bool Forced(JsonElement q) => q.TryGetProperty("force", out var f) && f.ValueKind == JsonValueKind.True;
            foreach (var q in List(r, "buy").Where(Forced))
            {
                string id = Text(q, "id"), unit = Text(q, "unit"); if (!Box.New(id)) continue; var to = bots.FirstOrDefault(b => b.Bot == Num(q, "bot", 0) && b.Buy != null); if (to == null || unit == "") { Outcomes.Add((id, "refused", unit == "" ? "no unit named" : "no such bot")); continue; }
                to.Buy.Orders.Add(new AiBuy.Order { Id = id, Name = unit, Ride = Text(q, "ride"), Loadout = Text(q, "loadout"), Count = Math.Clamp(Num(q, "count", 1), 1, 10), For = Math.Max(0, "ABCD".IndexOf(("A" + Text(q, "group")).ToUpperInvariant()[^1])) }); said.Add($"{to.Bot} is ordered to buy {unit}");
            }
            var buys = List(r, "buy").Where(q => !Forced(q)).Select(q => (bot: Num(q, "bot", 0), q: new AiBuy.Request { Name = Text(q, "unit"), Ride = Text(q, "ride"), Flight = q.TryGetProperty("flight", out var fl) && fl.ValueKind == JsonValueKind.True, With = Text(q, "with"), WithCount = Math.Clamp(Num(q, "with_count", 1), 1, 4), Loadout = Text(q, "loadout"), Opening = done.At < 0f, Count = Math.Clamp(Num(q, "count", 1), 0, 10), For = Math.Max(0, "ABCD".IndexOf(("A" + Text(q, "group")).ToUpperInvariant()[^1])), At = age })).Where(q => q.q.Name != "").ToList();
            if (Free && Split) foreach (var q in buys) if (bots.FirstOrDefault(b => b.Bot == q.bot) is { } o && !o.Army.Want.ContainsKey(q.q.For)) { if (q.q.For > 0 && First(o)) events.Add($"{q.q.Name} was ordered for {o.Army.G[q.q.For].Id}, there is no such group: it goes to {o.Army.G[0].Id}"); q.q.For = 0; }   // for a group that does not exist: they are A's
            if (done.At >= 0f) foreach (var b in bots.Where(b => b.Buy != null && First(b))) { var cut = buys.Where(q => q.bot == b.Bot).Skip((int)Tune.BuysPerAnswer.For(b.Bot)).Select(q => q.q.Name).ToList(); if (cut.Count > 0) events.Add($"purchases dropped for {b.Bot}: {string.Join(", ", cut)}. Only {(int)Tune.BuysPerAnswer.For(b.Bot)} an answer for one bot"); }
            foreach (var b in bots.Where(b => b.Buy != null)) { b.Buy.Ask(buys.Where(q => q.bot == b.Bot).Take(done.At < 0f ? 16 : (int)Tune.BuysPerAnswer.For(b.Bot)).Select(q => q.q), done.At); if (Split && b.Buy.Always) foreach (var q in b.Buy.Requests.Where(q => q.For > 0 && !b.Army.Want.ContainsKey(q.For))) q.For = 0; if (b.Buy.Requests.Count > 0) said.Add($"{b.Bot} buys {string.Join(", ", b.Buy.Requests.Select(q => q.Text))}"); }
            // One wait for a zone and attack: an order that is repeated, or dropped and given again, keeps its clock until 3 min after its wait was over. Fight 10337446, 27 Dec 2026 ("he has a lot of healthy units just sitting around doing nothing"):
            // he left the order out of one answer at t=189 and gave it again at t=203, and the 60 s began anew
            int most = Words.OffBot("fires_3", bots.Count > 0 ? bots[0].Bot : -1, age) ? 8 : (int)Tune.FiresMost; if (bots.Any(First) && List(r, "fires").Skip(most).Select(q => Text(q, "zone")).ToList() is { Count: > 0 } silent) events.Add($"shells dropped: {string.Join(", ", silent)}. Only {most} zones an answer");
            var fires = new List<FireOrder>(); foreach (var q in List(r, "fires").Take(most)) if (Targets != null && Text(q, "target") is { Length: > 0 } tg) TargetOrder(q, tg, age, fires, said); else if (ids.TryGetValue(Text(q, "zone"), out int fz) && !fires.Any(f => f.Zone == fz && f.Target == "")) { var f = gave.GetValueOrDefault(fz); if (f == null || age >= WaitEnd(f) + OneWait) { f = gave[fz] = new FireOrder { Zone = fz, At = age }; said.Add($"shells on {name(fz)}"); } f.Until = age + OrderLasts; f.Wait = q.TryGetProperty("wait", out var w) && w.ValueKind == JsonValueKind.True; if (f.Wait && f.WaitAt < 0f) f.WaitAt = age; fires.Add(f); }
            Fires.Clear(); Fires.AddRange(fires); if (age >= EvenFrom) Even(age, bots, zones, name, es, said);
            log($"t={age:0} ({s:0.0} s): {plan} | {(said.Count == 0 ? "no change" : string.Join(", ", said))}{(refused.Count > 0 ? $" (not taken: {string.Join("; ", refused)})" : "")}");
        }
        catch (Exception e) { if (Bad++ < 10) log($"answer not understood: {e.Message}"); }
    }

    // only what the team's players would know: own groups, zone owners, enemies the team has spotted. Places are [x, z] in km
    string State(float age, List<GeneralBot> bots, List<OpsZone> zones, Func<int, string> name, List<OpsEnemy> es)
    {
        var results = Outcomes.Take(60).Concat(bots.Where(b => b.Buy != null).SelectMany(b => b.Buy.Orders).Take(20).Select(o => (id: o.Id, state: "running", why: $"{o.Got} of {o.Count} {o.Name} bought"))).Concat(Running?.Invoke() ?? Enumerable.Empty<(string, string, string)>()).ToList(); var each = Box.Units ? UnitList?.Invoke() : null;
        static double[] Km(float x, float z) => new[] { Math.Round(x / 1000.0, 1), Math.Round(z / 1000.0, 1) }; static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        static Dictionary<string, int> Kinds(IEnumerable<OpsEnemy> l) { var d = l.GroupBy(e => e.Kind).Where(k => k.Key != "").ToDictionary(k => k.Key, k => k.Count()); return d.Count > 0 ? d : null; }
        // can_move (Virgil, 25 Dec 2026): "points" is every living unit of a group, but squads that hold a building as a garrison, teams on watch and units in repair are not in the planner's list (CommanderGround.cs). While a group gathered he
        // was told points of which 60, 70, 62, 47 and 73 % could be ordered (matches g109 to g113), and he planned and overrode with the full number. can_move is what the planner has: BattleGroup.Value
        // a group that has no units yet is not in the list below: its refused order is told as an event
        if (Free) foreach (var b in bots) b.Buy?.Told(age);
        if (Free) foreach (var g in bots.SelectMany(b => b.Army.G.Except(b.Army.Groups()))) if (g.Refused != null && !g.RefusedSeen && age - g.RefusedAt < 45f) { g.RefusedSeen = true; events.Add($"refused: {g.Id} to {name(g.RefusedZone)}, {g.Refused}"); }
        var groups = bots.SelectMany(b => b.Army.Groups().Select(g => { var l = b.Units.Where(u => u.Fights && u.Group == g.Part).ToList(); float v = l.Sum(u => u.Value), w = Math.Max(1f, v); return (b, g, l, v, x: l.Count == 0 ? Spawn.x : l.Sum(u => u.X * u.Value) / w, z: l.Count == 0 ? Spawn.z : l.Sum(u => u.Z * u.Value) / w); })).ToList(); var strong = new Dictionary<string, (float enemy, float friends)>();
        foreach (var q in groups)
        {
            float e = Near(es, q.x, q.z, 900f), f = groups.Where(o => o.g != q.g && D(o.x, o.z, q.x, q.z) < 900f).Sum(o => o.v); strong[q.g.Id] = (e, f);
            if (q.l.Count > 0 && e > 1.5f * (q.v + f)) { if (weak.Add(q.g.Id)) events.Add($"group {q.g.Id} is outnumbered: {q.v:0} and {f:0} of friends near it against {e:0}"); } else weak.Remove(q.g.Id);
        }
        // the same points on every contested zone (Osama 23 Dec 2026: "the llm needs to do a better job of making sure there's an even number of points being invested on each contested point"). Matches g28-g30: 50-58 % of the
        // groups' points went to one zone, a third of the contested ones had less than half an even share, often nothing
        var going = zones.ToDictionary(z => z.Id, z => groups.Where(q => q.g.Zone == z.Id).Sum(q => q.v)); var contested = Contested(zones, es, going); float even = Share(contested, going);
        if (Tune.EvenTold >= 0.5f && age >= EvenFrom && contested.Count > 1 && even > 0f && now - unevenAt > 40f)
        {
            int low = contested.OrderBy(z => going[z]).First(), high = contested.OrderByDescending(z => going[z]).First();
            if (going[low] < 0.5f * even && going[high] > 1.4f * even) { unevenAt = now; events.Add($"uneven: {going[high]:0} points go to {name(high)}, {going[low]:0} to {name(low)}, an even share is {even:0}"); }
        }
        // enemies that stand at no zone, gathered in heaps of 700 radius, the biggest six
        var far = es.Where(e => zones.All(z => Free ? !AiOps.StandsAt(e, z, zones) : D(e.X, e.Z, z.X, z.Z) > 900f)).ToList(); var heaps = new List<object>(); while (far.Count > 0 && heaps.Count < 6) { var c = far.OrderByDescending(e => far.Where(o => D(o.X, o.Z, e.X, e.Z) < 700f).Sum(o => o.Value)).First(); var h = far.Where(o => D(o.X, o.Z, c.X, c.Z) < 700f).ToList(); heaps.Add(new { pos = Km(h.Average(e => e.X), h.Average(e => e.Z)), points = (int)h.Sum(e => e.Value), units = Kinds(h) }); far.RemoveAll(h.Contains); }
        float ours = bots.Sum(b => b.Units.Sum(u => u.Value));
        if (IncomeNow?.Invoke() is float factor && factor != Income) { float t = Math.Max(0f, age); paid += 200f * Income * (t - paidUntil) / 60f; paidUntil = t; Income = factor; }   // the server set another income (Tune.IncomeFactor): what was paid until now stays
        // Without the picture: both teams start with 1,500 a player and get 200 a minute, we Start and Income times that ("vs AI ChatGPT" maps: VsAiLobby.GptStart, GptIncome): what the enemy has is his share of what we have spent, less his losses. EnemyIncome: a test match in which he earns more
        int? estimate = lost < 0f ? null : Picture != null ? Picture.Total(age, EnemyIncome, destroyed) : Math.Max(0, (int)((ours + lost) * (1500f + 200f * EnemyIncome * Math.Max(0f, age) / 60f) / (1500f * Start + paid + 200f * Income * Math.Max(0f, age - paidUntil) / 60f) - destroyed)); Estimate = estimate ?? 0;
        var lanes = Tune.LanesTold >= 0.5f ? AiOps.Lanes(zones, Spawn, EnemySpawn) : new(); var laneNames = lanes.Count > 0 ? AiOps.LaneNames(zones, Spawn, EnemySpawn) : null;
        // with the switch on an enemy counts at one zone, the nearest, as for the group that goes there; within 900 of each it was told at about two (audit, F9)
        return JsonSerializer.Serialize(new
        {
            v = 2, build = Build > 0 ? (int?)Build : null, free = Free ? (bool?)true : null, unknown = Unlooked && Free ? (bool?)true : null, own_zones = OwnZones && Free ? (bool?)true : null, memory = Picture != null ? (bool?)true : null, one_group = Split ? (bool?)true : null, open_group = Split && (age < 0f || Opens(age)) ? (int?)Tune.OpenGroup : null, t = (int)age, phase = age < 0f ? "deployment" : age < 300f ? "opening" : "battle", events = events.Take(60).Select(e => e.Length > 180 ? e[..180] : e).ToList(), plan, our_spawn = Km(Spawn.x, Spawn.z), enemy_spawn = Km(EnemySpawn.x, EnemySpawn.z),
            zones = zones.Select(z => new { zone = name(z.Id), points = z.Points, owner = z.Owner == 1 ? "ours" : z.Owner == 0 ? "nobody" : "enemy", place = z.Home ? "our side" : z.Far ? "enemy side" : "middle", pos = Km(z.X, z.Z), forest = z.Forest, buildings = z.Town, looked_seconds_ago = z.Looked, contested = contested.Contains(z.Id) ? (bool?)true : null, lane = lanes.TryGetValue(z.Id, out var ln) ? name(ln.lane) : null, lane_order = lanes.ContainsKey(z.Id) ? (int?)lanes[z.Id].order : null, our_points_going = (int)going[z.Id], our_points_here = OwnZones && Free ? (int?)Here(z, bots) : null, no_group = OwnZones && Free && z.Owner == 1 && !groups.Any(q => q.l.Count > 0 && q.g.Zone == z.Id) || Untaken(z, bots) ? (bool?)true : null, taker = string.IsNullOrEmpty(z.Taker) ? null : z.Taker, enemy_inside = z.EnemyIn, known_enemy = (Free ? Against(es, z, zones) : AiOps.EnemyAt(es, z.X, z.Z, 900f)) is var known && Unknown(z, bots, age, known) ? "unknown" : (object)(int)known, enemy_units = Picture != null ? Picture.SeenNow(z, zones) : Kinds(es.Where(e => Free ? AiOps.StandsAt(e, z, zones) : D(e.X, e.Z, z.X, z.Z) < 900f)), remembered = Picture?.Remembered(z, zones), coming = Picture?.Coming(z, zones, name) }),
            groups = groups.Select(q => new { group = q.g.Id, units = BotForces.Kinds.Select(k => (k, n: q.l.Count(u => u.Kind == k))).Where(k => k.n > 0).ToDictionary(k => k.k.ToString(), k => k.n), points = (int)q.v, can_move = age < 0f ? (int?)null : (int)Math.Min(q.v, q.g.Value), in_wave = (int)q.g.WaveValue, ready = age < 0f || q.v <= 0f ? (int?)null : (int)Math.Min(q.v, q.g.Ready), on_the_road = age < 0f || q.v <= 0f ? (int?)null : (int)Math.Max(0f, Math.Min(q.v, q.g.Value) - q.g.WaveValue - q.g.Ready), pos = Km(q.x, q.z), lane = laneNames == null || q.l.Count == 0 ? null : name(AiOps.GroupLane(lanes, laneNames, zones, q.g.Zone, q.x, q.z, Spawn, EnemySpawn)), enemy_near = (int)strong[q.g.Id].enemy, friends_near = (int)strong[q.g.Id].friends, aa = Free ? (int?)q.b.Units.Count(u => u.Escorts == q.g.Part) : null,
                left_behind = q.g.Post.Count == 0 ? null : q.g.Post.Values.Distinct().Select(name).ToArray(), quiet_seconds = q.g.QuietSince >= 0f && now >= q.g.QuietSince ? (int?)(int)(now - q.g.QuietSince) : null, going_for = zones.Any(z => z.Id == q.g.Zone) ? name(q.g.Zone) : "", side = q.g.Side == 0 ? null : q.g.Side < 0 ? "left" : "right", committed = q.g.Held && !Free ? (bool?)true : null, refused = (q.g.RefusedSeen = q.g.Refused != null && age - q.g.RefusedAt < 45f && zones.Any(z => z.Id == q.g.RefusedZone)) ? $"{name(q.g.RefusedZone)}: {q.g.Refused}" : null, arrives_in = q.l.Count > 0 && zones.FirstOrDefault(z => z.Id == q.g.Zone) is { } to && D(q.x, q.z, to.X, to.Z) > 900f ? (int?)(int)(D(q.x, q.z, to.X, to.Z) * 1.25f / 17f) : null, seconds_on_zone = age >= 0f && now >= q.g.ZoneSince ? (int?)(int)(now - q.g.ZoneSince) : null, state = q.g.WaitFire ? "waits for the shells" : q.g.State, order = q.g.Command == null || age >= q.g.Command.Until ? "own decision" : Free ? $"{JobOf(q.g.Command.Stance)} {name(q.g.Command.Zone)}" : q.g.Command.Stance }),
            score = Score?.Invoke(), worth_ratio = WorthRatio?.Invoke(),
            words = Words_(), rules_off = Words.On && Words.Now(age) is { Count: > 0 } offs ? offs.Select(o => new { o.rule, o.whom, o.seconds }).ToArray() : null,
            decide = Free ? groups.Where(q => q.g.Ask != null).Select(q => new { group = q.g.Id, what = q.g.Ask }).ToArray() : null,
            bots = bots.Select(b => new { bot = b.Bot, deck_name = b.DeckName == "" ? null : b.DeckName, specs = b.Specs.Length == 0 ? null : b.Specs, plane_fund = b.Buy == null ? (int?)null : (int)b.Buy.PlaneFund, refund_coming = b.Air == null ? (int?)null : (int)b.Refund, refund_per_minute = b.Air == null || Tune.RefundRate < 0.5f ? (int?)null : (int)b.RefundRate, air = b.Air, sead_planes = age < 20f && b.Buy != null ? b.Buy.SeadPlanes().Select(p => new { p.name, p.price, p.missiles }).ToArray() : null, money = (int)(b.Buy?.Locked == true ? Math.Max(0f, b.Money - b.Buy.PlaneFund) : b.Money), air_share = b.Buy?.Locked == true ? (float?)Tune.AirShare.For(b.Bot) : null, unit_limits = b.Buy?.LimitsTold(), saving_for = b.Buy?.Saving, your_fund = Free && b.Buy != null ? (int?)(int)b.Buy.WishFund : null, staff_wants = Free ? b.Buy?.StaffWants : null, still_to_buy = b.Buy == null || b.Buy.Requests.Count == 0 ? null : b.Buy.Requests.Take(20).Select(q => q.Text).ToArray(), requests = b.Buy == null ? null : b.Buy.Answers.Where(a => age - a.at < 45f).Select(a => a.what).ToArray(),
                support = b.Units.Where(u => !u.Fights).GroupBy(u => u.Kind).ToDictionary(k => k.Key.ToString(), k => k.Count()), deck = age < 20f && b.Deck != "" ? b.Deck : null }),
            free_to_move = Free ? null : groups.Where(q => !q.g.Held && !q.g.Pinned && q.g.Zone >= 0).Select(q => q.g.Id).ToArray(),
            fires = Fires.Count == 0 ? null : Fires.Take(Math.Max(3, (int)Tune.FiresMost)).Select(f => new { zone = name(f.Zone), target = f.Target == "" ? null : f.Target, state = f.Note }), targets = Targets?.Invoke() is { Count: > 0 } aims ? aims.Select(Told).ToArray() : null, enemies_elsewhere = heaps,
            even_share = Tune.EvenTold >= 0.5f ? (int?)(int)even : null, our_points = (int)ours, known_enemy_total = (int)(Picture?.Believed ?? es.Sum(e => e.Value)), we_lost = lost < 0f ? (int?)null : (int)lost, we_destroyed = destroyed < 0f ? (int?)null : (int)destroyed,
            units = each?.ours, enemy_units = each?.theirs, direct_results = results.Count == 0 ? null : results.Select(o => new { o.id, o.state, why = o.why == "" ? null : o.why }),
            long_range_sams = Picture?.Sams() is { Count: > 0 } sams ? sams.OrderBy(u => u.Age).Take(12).Select(u => new { zone = zones.OrderBy(z => D(u.X, u.Z, z.X, z.Z)).FirstOrDefault() is { } z && D(u.X, u.Z, z.X, z.Z) < 1000f ? name(z.Id) : null, x = (int)u.X, z = (int)u.Z, seconds_ago = (int)u.Age }).ToArray() : null,
            enemy_army = Picture?.Army(), planes_seen_5min = Picture?.PlanesSeen(), killed_us_unseen = Picture?.Unseen(), lost_to = Picture?.Losses, enemy_total_estimate = estimate, our_income_factor = Income == 1f ? (float?)null : Income, enemy_income_factor = EnemyIncome == 1f ? (float?)null : EnemyIncome,
        }, Options);
    }
    // AiBuy.Choose buys these before the general's list: the long-range SAM (Lateralus), the helicopter with air-to-air missiles, a recon vehicle, a recon helicopter and a fighter (Osama)
    static IEnumerable<string> First(List<AiCard> cards)
    {
        foreach (var (name, l) in new[] { ("long-range SAM", cards.Where(c => c.LrSam)), ("AA helicopter", cards.Where(c => c.AaHeli)), ("recon vehicle", cards.Where(c => c.Scout && c.U.Vehicle)), ("recon helicopter", cards.Where(c => c.Scout && c.U.Type == 8)), ("fighter", Tune.OpenFighter >= 0.5f && AiBuy.BestOf(cards, Tune.OpenFighterMax) is { Count: > 0 } best ? best : cards.Where(c => AiBuy.OpeningFighter && c.Asf)) })
        { var x = l.ToList(); if (x.Count > 0) yield return $"{name} about {x.Min(c => c.Cost)}"; }
    }
    // A plane is a "fighter" by its default loadout, but the card may have bombs or missiles for ground targets as an option: 15 of the 21 Chinese planes, 9 Russian, 5 American (Virgil, 28 Dec 2026). Only his own deck says so; the loadout of an enemy plane nobody can see
    internal static bool AlsoStrikes(IEnumerable<AiCard> plane) => plane.Any(c => c.R == AiRole.Air && c.Strike && !c.Sead) && AiClass.Of(plane.First().U) == "fighter";
    // what a bot can buy, with prices: units by role, the vehicles its squads can ride in, and what it buys first by itself
    internal static string DeckText(List<AiCard> cards, bool classes = false, Func<int, int> most = null)   // most: of a unit no more than so many (unit limits); 0 = no limit
    {
        string Max(IGrouping<string, AiCard> c) { int m = most == null ? 0 : c.Max(x => most(x.U.Id)); return m > 0 ? $" max {m}" : ""; }
        var rides = cards.Where(c => c.Rides != null).SelectMany(c => c.Rides).GroupBy(r => r.Name.Trim()).Select(r => r.First()).OrderBy(r => AiFacts.Cannon(r.Id).has ? 0 : 1).ThenBy(r => AiDeck.Price(r)).ToList();
        // A squad's reach against vehicles stands with it, in metres as on its card, or that it has no such weapon (Osama 26 Dec 2026: "let the AI decide what to buy I'm just trying to make sure it knows what it's buying. Combat
        // engineers have no at abilities"). Until then he read "Combat Engineers 70 (9 men)" beside "Troopers 70 (9 men)": the first has no round that goes through 100 of armour, the second reaches 400 m. Of the card whose price is shown
        string At(IGrouping<string, AiCard> c) { float r = c.OrderBy(x => x.Cost).First().AtRange; return r > 0f ? $", anti-tank {2f * r:0} m" : ", no anti-tank weapon"; }
        string Card(IGrouping<string, AiCard> c) => $"{c.Key} {c.Min(x => x.Cost)}{Max(c)}{(c.First().U.Infantry ? $" ({AiDeck.Men(c.First())} men{At(c)}{(c.First().Rides?.Any(r => AiFacts.Fast(r.Id)) != false ? "" : ", slow rides only")})" : c.All(x => x.GunAa) ? " (guns only: guards a long-range SAM, not for the front)" : c.First().LightTank ? " (fire support for squads, not a tank)" : c.Any(AiBuy.Escorts) ? $" (SEAD plane, {c.Where(AiBuy.Escorts).Min(x => x.Cost)}: ask for it by name)" : "")}{(classes && AlsoStrikes(c) ? " (also with bombs or missiles for ground targets)" : "")}";
        // classes: with the memory of the enemy (AiPicture.cs) the names stand behind the class the enemy's units are told with, so he can match class against class
        string Names(IEnumerable<IGrouping<string, AiCard>> l) => classes ? string.Join(" | ", l.GroupBy(c => AiClass.Of(c.First().U)).Select(k => $"{k.Key} = {string.Join(", ", k.Select(Card))}")) : string.Join(", ", l.Select(Card));
        return string.Join("; ", cards.Where(c => c.R is not (AiRole.Supply or AiRole.Other) && !c.U.Name.Contains("A-10")).GroupBy(c => c.R).Select(g => $"{g.Key}: {Names(g.GroupBy(c => c.U.Name.Trim()).OrderByDescending(c => c.Any(AiBuy.Escorts)).Take(12))}"))
            + $"; rides for squads (price/seats): {string.Join(", ", rides.Take(18).Select(r => $"{r.Name.Trim()} {AiDeck.Price(r) + AiFacts.Cannon(r.Id).extra}/{r.Seats}{(AiFacts.Cannon(r.Id).has ? " cannon" : "")}{(AiFacts.Fast(r.Id) ? " fast" : "")}"))}" + $"; bought first by itself: {string.Join(", ", First(cards))}" + (most == null ? "" : "; max = so many of that unit this bot can bring in the whole match, a plane that comes home may go again");
    }
    // "fires": [{"target": "T3"}] (target_ids). A place that is gone is told; the same place again keeps its clock, as a zone does
    internal Func<List<AiTarget>> Targets; readonly Dictionary<string, FireOrder> gaveTarget = new(StringComparer.OrdinalIgnoreCase);
    void TargetOrder(JsonElement q, string id, float age, List<FireOrder> fires, List<string> said)
    {
        if (fires.Any(f => string.Equals(f.Target, id, StringComparison.OrdinalIgnoreCase))) return; var t = Targets().FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)); if (t == null) { events.Add($"no shells on {(id.Length > 6 ? id[..6] : id)}: it is not in targets any more"); return; }
        var f = gaveTarget.GetValueOrDefault(t.Id); if (f == null || age >= WaitEnd(f) + OneWait) { f = gaveTarget[t.Id] = new FireOrder { Zone = t.Zone, Target = t.Id, At = age }; said.Add($"shells on {t.Id}, {t.At}"); }
        f.Zone = t.Zone; f.Until = age + OrderLasts; f.Wait = q.TryGetProperty("wait", out var w) && w.ValueKind == JsonValueKind.True; if (f.Wait && f.WaitAt < 0f) f.WaitAt = age; fires.Add(f);
    }
    static object Told(AiTarget t) => new { id = t.Id, at = t.At, units = t.Units, points = (int)t.Points, seconds_ago = (int)t.Age, missile_squad = t.Squad ? (bool?)true : null, reach_m = t.Squad && t.Reach > 0f ? (int?)(int)(2f * t.Reach) : null, ours_in_reach = t.Ours, guess = t.Guess ? (bool?)true : null, why = t.Why };
    // Fires (every 3 s): does an attack on this zone wait. near: an enemy is known there. Only for shells that are on their way: a gun that is loaded and reaches the zone fires in the same tick that asks this, so FiredAt is set by then; when none
    // could, the attack goes. Until 27 Dec 2026 it waited up to 60 s for a gun that had yet to come into range or to load (fight 10337446: 211 s in all at Bravo, and not one shell)
    internal static bool Waits(FireOrder f, float age, bool near) => f.Wait && near && f.FiredAt >= 0f && age - f.FiredAt < ShellWait && age < WaitEnd(f);
    // when the wait for this order is over at the latest; an order without a wait counts from when it was given
    static float WaitEnd(FireOrder f) => f.WaitAt < 0f ? f.At : f.FiredAt >= f.WaitAt ? Math.Min(f.FiredAt + ShellWait, f.WaitAt + FireWait) : f.WaitAt + FireWait;
    static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
}
