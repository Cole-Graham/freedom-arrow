// FA Commander: how the bots fight on the ground (Lateralus 22 Dec 2026: "think critically about the foundations of our custom AI's design. Don't be
// afraid to tear up some or all of the foundations"). No game types here: tools/ai-sim plays it against the old behaviour in seconds.
// Why it was replaced: until 22 Dec every unit was sent straight into a zone as it was bought. In the first tracked match 66 % of the ground units that
// died were locally outnumbered, and the usual unit had 250-500 points of friends within 400 while its side had 3,000-6,000 on the map.
// Now each bot has one battle group (tanks, IFVs, infantry, anti-tank together). It has an objective and a muster point short of it. Units gather there,
// attack together as a wave when the wave is strong enough for what its team knows is there, fall back when the wave is beaten, and hold what they
// took. Units bought later gather first too, and follow as the next wave. Groups of one team share out the objectives and add up on a hard one.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal enum OpsKind { None, Muster, Assault, Hold, FallBack, StandOff, Post }
// Busy: saves itself behind cover right now (CommanderSave.cs); it stays in the wave and gets no order
internal sealed class OpsUnit { public int Id; public float X, Z, Value; public bool Foot, Busy, Team, Sits, Rides; public int Squads; }   // Squads: 1 for a squad on foot, for a ride with squads aboard (Rides) their number; Team: an anti-tank squad; Sits: in a house or on watch, not free for a wave
internal sealed class OpsEnemy { public float X, Z, Value, Age; public string Kind = ""; }
internal sealed class OpsZone
{
    public int Id, Points, Owner, Forest, Town, Looked = -1; public float X, Z, Radius = 250f;   // Looked: seconds since one of ours was near enough to see it, -1 never (CommanderForces.cs)
    // calls for help: ours with the enemy in it, or lost less than 2 min ago
    public float LostAgo = 9999f; public bool Calls => Owner == 1 ? EnemyIn : LostAgo < 120f;
    public string Taker;   // cap_home: who of ours is on the way to take it, "" nobody, null not told
    public bool EnemyIn, Rear;   // Owner 1 ours, -1 enemy, 0 nobody. Rear: one unit caps it on the way
    // Lateralus 22 Dec 2026: "the bots should spread out across the zones that sit an equal distance between both teams spawns". Share = way from our nearest
    // spawn / (that + way from the enemy's nearest spawn): 0 at home, 0.5 in the middle, 1 at the enemy's. On all 22 maps the zones fall into three groups.
    public float Share = 0.5f; public bool Home => Share < AiOps.HomeEnd; public bool Far => Share > AiOps.FarStart; public bool Middle => !Home && !Far;
}
internal struct OpsOrder { public int Unit, Zone; public OpsKind Kind; public float X, Z; }
internal sealed class BattleGroup
{
    public int Bot, Zone = -1; public float ZoneSince, MusterX, MusterZ, LaunchedAt = -999f, WaitSince = -1f, QuietSince = -1f, Peak, Ready, Value; public string State = "", Why = "";
    public readonly HashSet<int> Wave = new(); public readonly Dictionary<int, float> Avoid = new(); public float WaveX, WaveZ, WaveValue; public int Launches, FallBacks; public bool Committed, Promised; public float Support;
    // Deeper: the zone to push on to once the zone of the opening plan is ours (AiMarks.Deeper), -1 = none. PromiseEnd, PromiseFalls: how long the promise counts, and the waves beaten before it was made
    internal int Deeper = -1, PromiseFalls; internal float PromiseEnd = 330f;
    internal readonly Dictionary<int, (OpsKind kind, int zone, float at)> Last = new();
    // Plus: a group of the team an LLM leads (Osama 22 Dec 2026: "we are not touching the non-llm AI we already have right?"). Every new rule of the LLM branch asks
    // for it, here and in AiBuy and the Commander; without it the bots play as in 0.9.16-dev.1
    internal bool Plus;
    internal float Num(Tune.Number n) => Plus ? n.For(Bot) : n.Today;   // the numbers the server may set, for the general's groups only
    // Ordinary bots, Lateralus 28 Dec 2026, match 10346180: two of them doubled up on Charlie "but they never took advantage of their overwhelming forces to try to push for Hotel". They went one after the other, with 4 and
    // with 2 vehicles, while each counted only itself. Paired: another ordinary group of the team has the same deeper zone and is at the first zone or the deeper one; the two then judge, gather and attack together.
    // Owner: who holds its zone, 1 ours, -1 the enemy's, 0 nobody's
    internal bool Paired; internal int Owner; internal bool PushesDeeper => Paired && Deeper >= 0 && Zone == Deeper;
    // units left on a zone of ours when the group went on to another one (unit -> zone)
    internal readonly List<OpsUnit> Sitting = new();   // its squads that sit in houses or on watch at its zone, or as a guard on another (leave_infantry above 1)
    internal readonly HashSet<int> Away = new();   // squads of a guard that heal, or are on their way back to it (guard_returns): not here now, their post stays theirs
    // general_first (Osama 28 Dec 2026, 15:15 and 15:17: "the Deepseek should always have authoritiy", "the commander listens to the general"; Virgil, NOTE192). Where the code would take the group off his order it asks him first (Points,
    // AiGeneral.cs) and the group goes on until he has answered or the seconds are over. AskKind: which rule waits; AskText: the question, null once it is sent; Heard: he has given this group a job since. AloneOk: the wave whose last unit may go on, by his word
    internal string AskKind = "", AskText; internal float AskSince = -1f; internal bool Heard; internal bool GoNow; internal int GatherAsked = -1; internal int AloneOk = -1, AskedFirst, FirstOut; internal int Kept = -1;   // Kept: the zone of ours its squads hold; it stays theirs to hold while nobody owns it
    internal Func<string, string, bool> Aside; internal bool Off(string rule, string would) => Aside != null && Aside(rule, would);   // his_word_rules: has he set this rule aside for the group? would: what the rule was about to do, null: not told
    internal float FrontAt = -1f; internal string Report; internal int WentNow;   // go_now: since when its wave stands at firing range; what he is told at the next look (AiGeneral.Points); for the counter
    internal int Stayed; internal string StayedSaid = "";   // squads that stayed on a zone of ours when the wave was beaten (hold_stays), for the counter
    internal readonly Dictionary<int, int> Post = new(); public int Camp = -1;   // Camp: the zone of ours the group gathers on, -1 = a point in the country
    // one of up to four groups of a bot (AiForces.cs), 0 = the only one or the first. Side: -1 the wave comes round the left of its zone, 1 the right, 0 straight. WaitFire: it does not go in
    // before the shells the general ordered there
    public int Part, Side, OrderFalls, OrderWaves; public float OrderAt = -999f, SideAt = -999f; public bool WaitFire, WaitFoot; internal readonly Dictionary<int, int> Slot = new();   // Slot: a unit's place at the muster point (Place)
     internal string Id => Bot + (Part == 0 ? "A" : Part == 1 ? "B" : Part == 2 ? "C" : "D");
    internal readonly Dictionary<int, float> Left = new(); internal bool WasAt(int zone, float now) => Plus && FallBacks == OrderFalls && Left.TryGetValue(zone, out float t) && now - t < 240f;
    // An order of the general that this group did not do, and why; in its state for 45 s, and logged (Virgil's audit, 24 Dec 2026: in match g71 5B was ordered to Juliett six times and never left Alpha, he was not told and the log said
    // "taken"). Pinned: the last group on a middle zone of ours with the enemy near, it takes no order for another zone. Only reports, the rules are the same
    // Free (the general decides, Osama 24 Dec 2026: "The llm should have more freedom to make choices and decision"): his order is a job, which stands until a decision point (AiGeneral.Points): Ask is what happened, and he answers for the
    // groups that have one. A job goes past the locks below (OpsCommand.Insisted). An empty zone at home in the opening is refused once with the reason; the same job again, after he has read it (RefusedSeen), is carried out
    internal string Ask; internal float AskAt, QuietAsked, StrongAsked, StuckAsked; internal int FallsAsked; internal bool Had, Empty; internal readonly List<(int zone, string stance, float at)> Dropped = new();
    internal int GuardRefused;   // so often in a row it stayed because its guard was refused (guard_refused)
    internal bool Free, Pinned, RefusedSeen; internal string Refused, RefusedStance = ""; internal int RefusedZone = -1; internal float RefusedAt = -999f;
    internal void Refuse(int zone, string why, float age, string stance = "") { if (Refused == null || RefusedZone != zone || age - RefusedAt >= 45f) { RefusedSeen = false; Refusals++; } Refused = why; RefusedZone = zone; RefusedAt = age; RefusedStance = stance; }
    internal bool Insists(int zone, string stance) => Free && RefusedSeen && Refused != null && RefusedZone == zone && (RefusedStance == "" || RefusedStance == stance);
    internal int Given, Taken, Refusals, Insisted, Moves, Turns, Backs;   // counted for the match report: orders, those carried out as given, changes of zone and of stance, back to an order dropped less than 2 min ago
    internal float Hidden;    // squads seen in its zone in the last minutes that the count has forgotten (CommanderGround, seen_stays): all of the group in the area go in; nobody waits for them
    internal float Company;   // squads of the group in houses near its zone (CommanderGround, alone_company): not in the planner's list
    internal int AreaTaken, AreaJoined; internal float FirstAt = -999f;   // when the wave that is out started; LaunchedAt is its last reinforcement
    // since when the tanks of this wave stand at firing range before its zone (CommanderGround, "150 s at most"). first (tanks_clock_first): since the wave went out or was sent to this zone, whichever is later; else since its last reinforcement, so every unit that joined started the 150 s again
    // and in a big push they never ended (Osama's match c62529d1, 31 Dec 2026: 8A's tanks 1,450 to 1,900 m from Lima for minutes; Virgil V842, V845)
    internal float StandsSince(bool first) => first ? Math.Max(FirstAt, ZoneSince) : LaunchedAt;
    internal float WaveNow = -1f; internal string WaveId = ""; internal (string id, bool ok, string what)? WaveSaid;   // the server's order (AiDirect.cs): the next wave starts now with this share of what the group can move, and what came of it
    internal bool Held;   // committed to its zone: orders for another one are not taken (Plan)
    internal OpsCommand Command;   // from the LLM general (AiGeneral.cs); null in every normal match
}
// attack: the wave starts at 70 % of what is there; it still stops at firing range first. hold: takes or keeps the zone by the normal rules. gather: collects at the muster point.
// retreat: the wave comes back to the muster point, then gathers.
internal sealed class OpsCommand { public int Zone; public string Stance = "hold", Told; public float Until, At; public bool Done, Seen, Insisted, Took, Went; public int? Side; internal string Word = ""; internal float GatherFor = -1f, WordAt; internal bool Firm => Went && Word == "now"; }   // Side: null = the group finds its own; Told: the general's own word when Stance is another one. Word: "now", "gather" or none (go_now), GatherFor its seconds, WordAt when he said it; Went: it has set out by that word
internal static class AiOps
{
    internal const float HomeEnd = 0.435f, FarStart = 0.565f;
    internal static float Guard = 1f; internal const float FootArea = 1150f, Near = 350f, Fight = 1000f, StandOff = 950f, StandOffQuiet = 350f;
    static float D(float ax, float az, float bx, float bz) { float x = ax - bx, z = az - bz; return MathF.Sqrt(x * x + z * z); }
    // known enemy value around a point: full for 30 s after it was last seen, then half
    // The lanes of the map, for the general's state (lanes_told). Osama 28 Dec 2026: "the tanks get side shot when rotating" (Virgil, V203). Every middle zone is a lane, named after it; two that lie behind each other, under 300 apart seen across the way from our
    // spawn to the enemy's, are one. Every other zone belongs to the lane nearest to it across that way. order: 1 is the zone of the lane nearest to our spawn
    internal static Dictionary<int, (int lane, int order)> Lanes(List<OpsZone> zones, (float x, float z) from, (float x, float z) to)
    {
        var l = new Dictionary<int, (int, int)>(); var names = LaneNames(zones, from, to); if (names.Count == 0) return l;
        foreach (var g in zones.GroupBy(z => LaneAt(names, zones, z.X, z.Z, from, to))) { int n = 0; foreach (var z in g.OrderBy(z => Along(z.X, z.Z, from, to).on)) l[z.Id] = (g.Key, ++n); } return l;
    }
    static (float on, float across) Along(float x, float z, (float x, float z) from, (float x, float z) to) { float dx = to.x - from.x, dz = to.z - from.z, len = Math.Max(1f, MathF.Sqrt(dx * dx + dz * dz)); dx /= len; dz /= len; x -= from.x; z -= from.z; return (x * dx + z * dz, -x * dz + z * dx); }
    internal static List<int> LaneNames(List<OpsZone> zones, (float x, float z) from, (float x, float z) to)
    {
        var l = new List<int>(); float last = float.MinValue; foreach (var (z, a) in zones.Where(z => z.Middle).Select(z => (z, Along(z.X, z.Z, from, to).across)).OrderBy(q => q.across)) if (last == float.MinValue || a - last >= 300f) { l.Add(z.Id); last = a; } return l;
    }
    internal static int LaneAt(List<int> names, List<OpsZone> zones, float x, float z, (float x, float z) from, (float x, float z) to) { float a = Along(x, z, from, to).across; return names.OrderBy(n => zones.First(q => q.Id == n) is var q ? Math.Abs(Along(q.X, q.Z, from, to).across - a) : 0f).First(); }
    // which group a tank that stands in this lane joins (lane_join): the one it has when that goes for a zone of the lane, else the nearest that does, -1: none. groups: number, lane of the zone it goes for, distance, whether it may take one more
    internal static int LaneGroup(int own, int lane, List<(int part, int lane, float far, bool open)> groups) => groups.Any(g => g.part == own && g.lane == lane) ? own : groups.Where(g => g.lane == lane && g.open).OrderBy(g => g.far).Select(g => g.part).DefaultIfEmpty(-1).First();
    // the lane a group stands in: that of the zone it goes for when it is within 300 of it, else by its place. A group that held a zone near the border of two lanes was told it stands in the next one (Virgil, V205; the same rule as lanes() in tools/ai-general/bridge.py)
    internal static int GroupLane(Dictionary<int, (int lane, int order)> lanes, List<int> names, List<OpsZone> zones, int zone, float x, float z, (float x, float z) from, (float x, float z) to) => zones.FirstOrDefault(q => q.Id == zone) is { } at && D(x, z, at.X, at.Z) < 300f && lanes.TryGetValue(zone, out var l) ? l.lane : LaneAt(names, zones, x, z, from, to);
    // does a tank or IFV that a deadly weapon aims at back off (tank_threat_back)? 90 matches, 1,301 tanks of the general shot dead: 862 were on their way to the repair already, ordered at 29 % health and dead 9 s later; from the first hit to that order 1 s
    internal static bool BacksOff(float hp, float limit, float sinceHit) => hp < limit || sinceHit < 10f;
    internal static float EnemyAt(List<OpsEnemy> es, float x, float z, float r) => es.Where(e => D(e.X, e.Z, x, z) < r).Sum(e => e.Age <= 30f ? e.Value : e.Value * 0.5f);

    // What stands against a group that goes for this zone: within 1,000 of it, but beyond 450 only who is not nearer to another zone. Osama 24 Dec 2026, match g73: "D should have easily been retaken with that armored force but they had
    // 2000 pts of tanks and infantry just sitting around". Charlie is 900 from Delta: its 1,300 to 1,700 points counted at Delta too, so group 3A stood off for 4 min against "793" while 317 were there
    internal static bool StandsAt(OpsEnemy e, OpsZone z, List<OpsZone> zones) => D(e.X, e.Z, z.X, z.Z) is var d && d < Fight && (d < 450f || !zones.Any(q => q.Id != z.Id && D(e.X, e.Z, q.X, q.Z) < d));
    internal static float EnemyFor(List<OpsEnemy> es, OpsZone z, List<OpsZone> zones) => es.Where(e => StandsAt(e, z, zones)).Sum(e => e.Age <= 30f ? e.Value : e.Value * 0.5f);

    internal static int Choose(BattleGroup g, List<OpsEnemy> es, List<OpsZone> zones, List<BattleGroup> mates, float cx, float cz, float sx, float sz, float now, out string why)
    {
        int best = -1; float top = float.MinValue; why = "";
        // how many groups may be over on the enemy's side at once: half of the team (rounded up), all but one when we hold the whole middle and are stronger
        int team = mates.Count + 1, pushing = mates.Count(m => zones.Any(y => y.Id == m.Zone && y.Far && y.Owner != 1));
        bool ahead = zones.All(y => !y.Middle || y.Owner == 1) && es.Sum(x => x.Age <= 30f ? x.Value : x.Value * 0.5f) < 0.6f * (g.Value + mates.Sum(m => m.Value));
        int pushMax = team <= 1 ? 1 : ahead ? team - 1 : (team + 1) / 2; int deeper = zones.Any(y => y.Id == g.Zone && y.Owner == 1) ? g.Deeper : -1;
        foreach (var z in zones)
        {
            float e = EnemyAt(es, z.X, z.Z, 900f); bool ours = z.Owner == 1, threatened = z.EnemyIn || e >= 60f;
            if (z.Rear) continue;
            // defended well enough: known enemy near it under 60 % of what this group alone has, and nobody in it. Then the group goes over to the attack
            // (tracked match 3: 1,815 points stood on Echo for three minutes against 600)
            if (ours && (!threatened || (!z.EnemyIn && e < 0.6f * g.Value)))
            {   // a quiet zone of ours on the front (a zone we do not hold within 1,500, 2,500 from a middle zone) is worth one group: it was left empty the
                // moment it was taken. A quiet zone at home is not (Lateralus 22 Dec: "sitting on Foxtrot with a lot of units, even though it wasn't threatened")
                if (z.Home || g.Post.ContainsValue(z.Id) || mates.Any(m => m.Zone == z.Id || m.Post.ContainsValue(z.Id)) || !zones.Any(y => y.Owner != 1 && !y.Rear && D(y.X, y.Z, z.X, z.Z) < (z.Middle ? 2500f : 1500f))) continue;
                float q = Guard - 1.2f * D(cx, cz, z.X, z.Z) / 1000f + 0.75f * MathF.Log2(Math.Max(0, z.Points) + 1) + (z.Id == g.Zone ? 1f : 0f); if (q > top) { top = q; best = z.Id; why = "guard the front"; }
                continue;
            }
            float s = 10f - 2f * D(cx, cz, z.X, z.Z) / 1000f - 0.5f * D(sx, sz, z.X, z.Z) / 1000f + 0.75f * MathF.Log2(Math.Max(0, z.Points) + 1) + (ours ? 2f : 0f) + (z.EnemyIn && ours ? 1f : 0f);
            if (ours && z.Home) s += 2f;                                  // a breakthrough: the nearest groups come back
            // the middle first; and a middle zone of ours in danger is reinforced before another one is taken (Osama 22 Dec 2026: "center points or contested
            // points should be reinforced since they're important"; until then holding it counted 2 and taking it 2.5)
            if (z.Middle && (!ours || AiRules.HoldMiddle.On(g.Plus))) s += ours ? 3.5f : 2.5f;
            if (!ours && z.Far)
            {   // no push past the middle while the zones beside it are lost or in danger, and never with everybody
                s -= 1.5f * zones.Count(y => y.Middle && y.Id != z.Id && (y.Owner == -1 || y.EnemyIn) && D(y.X, y.Z, z.X, z.Z) < 2500f);
                if (pushing >= pushMax && z.Id != g.Zone && z.Id != deeper) s -= 4f;
            }
            if (!ours && z.Id != deeper && !(g.Promised && z.Id == g.Zone))   // the near zone before the one behind it (Lateralus: "they will drive right past a +4 zone to get to the +8 zone")
                foreach (var y in zones)
                {
                    if (y == z || y.Owner == 1 || y.Rear) continue; float dy = D(sx, sz, y.X, y.Z), dz = D(sx, sz, z.X, z.Z); if (dy + 200f >= dz || dy < 1f) continue;
                    float cos = ((y.X - sx) * (z.X - sx) + (y.Z - sz) * (z.Z - sz)) / (dy * dz); if (cos > 0.82f) { s -= 3f; break; }
                }
            float help = mates.Where(m => m.Zone == z.Id).Sum(m => Math.Max(600f, m.Value)), mine = Math.Max(300f, g.Value);
            s -= 1.5f * Math.Clamp(e / (mine + help) - 0.5f, 0f, 3f);                                                    // hard for what we have there
            s -= 0.5f * mates.Count(m => m.Zone == z.Id);                                                        // friends there: help them, but not everybody (below)
            // at most two groups on one zone, unless they cannot hold it against what is coming. Without this three or four of the bots were on the same zone two
            // thirds of the time (simulated), which wins but is no front
            if (mates.Count(m => m.Zone == z.Id) >= 2 && !(ours && e > help)) s -= 6f;
            // an intruder is dealt with once (Osama 22 Dec 2026, match g9: one squad on Foxtrot drew the groups off Charlie and Delta): no second group where one of twice the enemy's strength goes
            if (AiRules.OneGroupPerIntruder.On(g.Plus) && !z.Far && e < 400f && z.Id != g.Zone && mates.Where(m => m.Zone == z.Id).Sum(m => m.Value) >= Math.Max(200f, 2f * e)) s -= 8f;
            if (z.Id == g.Zone) s += g.Promised ? (g.Deeper >= 0 ? 14f : z.Far ? 7f : 4f) : 2.5f;   // a push needs more: every rule above speaks for the middle (first real match: both pushes were dropped after 12 s). Two bots that take a zone to push on from it stay together
            else if (z.Id == deeper && !ours) s += 14f;
            if (g.Avoid.TryGetValue(z.Id, out float until) && now < until) s -= 5f;
            if (s > top) { top = s; best = z.Id; why = $"{(ours ? "defend" : z.Owner == 0 ? "take" : "attack")}, known enemy {e:0}, friends there {help:0}"; }
        }
        if (best < 0)   // nothing to take or defend: stand on our zone nearest the enemy (furthest from our spawn), the one with the fewest groups
            foreach (var z in zones.Where(z => z.Owner == 1))
            { float s = D(sx, sz, z.X, z.Z) / 1000f - 2f * mates.Count(m => m.Zone == z.Id) + (z.Id == g.Zone ? 0.5f : 0f); if (s > top) { top = s; best = z.Id; why = "guard"; } }
        return best;
    }

    // a zone of ours that the enemy can reach: not at home, and a zone we do not hold is near it
    static bool Front(OpsZone z, List<OpsZone> zones) => z.Owner == 1 && !z.Home && zones.Any(y => y.Owner != 1 && !y.Rear && D(y.X, y.Z, z.X, z.Z) < (z.Middle ? 2500f : 1500f));
    // Osama 22 Dec 2026, fifth LLM test match: "it took B point which is a center contested point but then just gave it up". The group got the next zone as its
    // objective 11 s after it took B, and all of it left. Now one unit stays on a middle zone, a squad if there is one (a third of the group: 25 % won in the simulator against
    // 36 % for the version before it against itself, a sixth 27 %, one unit about even).
    internal static int Guards(BattleGroup g) => !AiRules.GuardIsInfantry.On(g.Plus) ? 1 : (int)Tune.LeaveInfantry.For(g.Bot);
    // true: not yet, he is asked or he has said go on (word: what that means for the rule)
    // the question is over: not open any more either, else "no answer for 45 s" would end his order (Points)
    static void Over(BattleGroup g) { if (g.AskSince < 0f) return; g.AskSince = -1f; g.AskText = null; g.Ask = null; }
    static bool Waits(BattleGroup g, OpsCommand cmd, string kind, float now, Func<float, string> question, Action word, bool firm = false)   // firm: he said go now: it is not over when he does not answer
    {
        float wait = AiRules.GeneralFirst.On(g.Plus) ? Tune.GeneralFirst.For(g.Bot) : 0f; if (wait <= 0f || !g.Free || cmd is not { Insisted: true }) { g.AskSince = -1f; return false; }
        if (g.AskSince < 0f || g.AskKind != kind) { g.AskKind = kind; g.AskSince = now; g.Heard = false; g.AskText = question(wait); g.AskedFirst++; return true; }
        if (g.Heard) { g.AskSince = -1f; g.AskText = null; word(); return true; }
        if (firm || now - g.AskSince < wait) return true; Over(g); g.FirstOut++; return false;
    }
    internal static bool Stays(BattleGroup g) => AiRules.HoldersStay.On(g.Plus) && Tune.HoldStays.For(g.Bot) >= 0.5f && !g.Off("hold_stays", null);
    static void LeavePost(BattleGroup g, OpsZone z, List<OpsUnit> units, List<OpsZone> zones, List<BattleGroup> mates)
    {
        if (!AiRules.LeaveGuard.On(g.Plus) || z == null || !z.Middle || !Front(z, zones) || mates.Any(m => m.Zone == z.Id || m.Post.ContainsValue(z.Id))) return;
        int most = Guards(g); if (most < 1 || g.Off("leave_guard", "left squads on the zone it goes away from")) return; var near = units.Where(u => !u.Busy && D(u.X, u.Z, z.X, z.Z) < 600f).ToList(); int left = 0;
        if (most > 1)
        {   // Osama 28 Dec 2026, 13:2x: "if he takes a contested zone ... he should leave infantry especially AT infantry to spike it", "infantry is the ultimate defensive unit". 13 of 34 zones with one unit left there fell within 5 min. Anti-tank teams,
            // then squads, those already in a house first; squads still aboard only when nobody is on foot there (they get out and stay, the ride goes on). Never more than half of the group's squads
            var foot = units.Concat(g.Sitting).Where(u => u.Squads > 0 && !g.Post.ContainsKey(u.Id)).ToList(); int may = Math.Min(most, Math.Max(1, foot.Sum(u => u.Squads) / 2));
            foreach (var x in foot.Where(u => D(u.X, u.Z, z.X, z.Z) < 600f).OrderBy(u => u.Rides ? 1 : 0).ThenBy(u => u.Busy ? 1 : 0).ThenBy(u => u.Team ? 0 : 1).ThenBy(u => u.Sits ? 0 : 1).ThenBy(u => D(u.X, u.Z, z.X, z.Z)))
            { if (left >= may) break; if (left > 0 && left + x.Squads > may) continue; g.Post[x.Id] = z.Id; left += x.Squads; }
            if (left > 0) return;
        }
        var u = near.OrderBy(u => u.Foot ? 0 : 1).ThenBy(u => u.Value).FirstOrDefault(); if (u != null) g.Post[u.Id] = z.Id;
    }

    // two groups of the LLM's team on one zone come from different sides (Osama 23 Dec 2026: "the issue we have now is armies blob"): straight, right, left; the first one there keeps its side
    static int OwnSide(BattleGroup g, List<BattleGroup> mates)
    {
        if (!AiRules.OwnSides.On(g.Plus)) return 0; var there = mates.Where(m => m.Zone == g.Zone && m.Zone >= 0 && m.Value > 0f).ToList(); if (there.Count == 0) return g.Side;
        bool First(BattleGroup m) => m.ZoneSince < g.ZoneSince || (m.ZoneSince == g.ZoneSince && (m.Bot, m.Part).CompareTo((g.Bot, g.Part)) < 0); if (!there.Any(m => m.Side == g.Side && First(m))) return g.Side;
        foreach (int s in new[] { 0, 1, -1 }) if (!there.Any(m => m.Side == s)) return s; return g.Side;
    }
    // each unit has a place of its own at the muster point, seven beside each other 90 apart, rows 80 behind: until now all of them drove to the same point
    static (float, float) Place(BattleGroup g, int u, OpsZone cur)
    {
        if (!g.Slot.TryGetValue(u, out int n)) { while (g.Slot.ContainsValue(n)) n++; g.Slot[u] = n; }
        float dx = cur.X - g.MusterX, dz = cur.Z - g.MusterZ, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 1f) return (g.MusterX, g.MusterZ); dx /= d; dz /= d; int c = n % 7; float off = (c % 2 == 0 ? -1 : 1) * ((c + 1) / 2) * 90f, row = n / 7 % 3 * 80f;
        return (g.MusterX - dz * off - dx * row, g.MusterZ + dx * off - dz * row);
    }

    // one pass (every 6 s) for one bot. units = its ground fighters that are free to be ordered; spawn = its team's spawn; cover = best cover near a point
    internal static List<OpsOrder> Plan(BattleGroup g, List<OpsUnit> units, List<OpsEnemy> es, List<OpsZone> zones, List<BattleGroup> mates, float sx, float sz, float now, float age, Func<float, float, (float, float)> cover)
    {
        var o = new List<OpsOrder>(); var live = units.ToDictionary(u => u.Id);
        g.Wave.RemoveWhere(u => !live.ContainsKey(u)); foreach (var k in g.Last.Keys.Where(k => !live.ContainsKey(k)).ToList()) g.Last.Remove(k); foreach (var k in g.Slot.Keys.Where(k => !live.ContainsKey(k) || g.Wave.Contains(k)).ToList()) g.Slot.Remove(k);
        if (units.Count == 0 || g.Wave.Count == 0 && g.AskKind != "gathers") Over(g);   // nobody is left to ask about
        // the units left on a zone hold it until it is lost, no longer at the front, the group comes back to it, or three times their strength is there
        OpsUnit Here(int u) => live.TryGetValue(u, out var x) ? x : g.Sitting.FirstOrDefault(q => q.Id == u);
        var every = units; foreach (var p in g.Post.GroupBy(p => p.Value).ToList())
        {
            var z = zones.FirstOrDefault(z => z.Id == p.Key); bool returns = Guards(g) > 1 && Tune.GuardReturns.For(g.Bot) > 0f; float here = p.Sum(u => Here(u.Key) is { } x && (!returns || z == null || D(x.X, x.Z, z.X, z.Z) < 900f) ? x.Value : 0f);
            // guard_stays (Osama 28 Dec 2026, 13:33: "infantry can creep up to the next Zone but they will never rotate off that zone because infantry is slow in this game"): squads on foot stay when the front moves on and when the group only
            // sets out for their zone; they join it when it stands there or on the zone nearest to theirs, our own side not counted (that would be the way back). A lost zone and three times their strength end it as before
            bool stays = z != null && Guards(g) > 1 && Tune.GuardStays.For(g.Bot) > 0f, quiet = z != null && z.Owner == 1 && !Front(z, zones), back = z != null && z.Id == g.Zone; if (stays && (quiet || back))
            {
                bool At(OpsZone q) => q != null && q.Id == g.Zone && (D(g.WaveX, g.WaveZ, q.X, q.Z) < 900f || !every.Any(u => !g.Post.ContainsKey(u.Id))); bool here0 = At(z) || At(zones.Where(q => q != z && !q.Home).OrderBy(q => D(q.X, q.Z, z.X, z.Z)).FirstOrDefault());
                if (!here0) { foreach (var u in p.Select(u => u.Key).ToList()) if (Here(u) is not { Squads: > 0, Rides: false } && !(returns && (g.Away.Contains(u) || Here(u) is { Rides: true }))) g.Post.Remove(u); quiet = back = false; }
            }
            bool end = z == null || z.Owner == -1 || quiet || back, beaten = !end && EnemyAt(es, z.X, z.Z, 700f) > Math.Max(300f, 3f * (here + mates.Where(m => m.Zone == z.Id).Sum(m => m.WaveValue + m.Ready)));
            foreach (var u in p.Select(u => u.Key).ToList()) if (end || beaten && !(Stays(g) && z.Owner == 1 && Here(u) is { Foot: true, Rides: false }) || Here(u) == null && !(returns && g.Away.Contains(u))) g.Post.Remove(u);
        }
        void Posted()
        {
            foreach (var u in every) if (g.Post.TryGetValue(u.Id, out int pz) && !u.Busy) { g.Wave.Remove(u.Id); if (g.Last.TryGetValue(u.Id, out var l) && l.kind == OpsKind.Post && l.zone == pz) continue; var z = zones.First(z => z.Id == pz); g.Last[u.Id] = (OpsKind.Post, pz, now); o.Add(new OpsOrder { Unit = u.Id, Kind = OpsKind.Post, Zone = pz, X = z.X, Z = z.Z }); }
            units = every.Where(u => !g.Post.ContainsKey(u.Id)).ToList();
        }
        Posted();
        g.Value = units.Sum(u => u.Value);
        if (units.Count == 0)
        {
            // A group that can move nothing takes the zone of its job all the same (Virgil, 25 Dec 2026). Match g112: 3A had two squads left, both in buildings as a garrison, so no unit came here. It was ordered to India and went on
            // "going for Kilo, no units" for 392 s: this line returned before the job was read, the general's decision points wait for the zone, and he spent 9 overrides on it. Its squads come back when the group's zone is near them,
            // and new units drive to the right zone. A job only (Insisted): the locks of the other way are further down
            g.State = "no units"; g.Ready = g.WaveValue = 0f; var job = g.Command; var to = job != null && job.Insisted && age < job.Until ? zones.FirstOrDefault(z => z.Id == job.Zone) : null;
            if (to != null && to.Id != g.Zone)
            {
                if (Guards(g) > 1) LeavePost(g, zones.FirstOrDefault(z => z.Id == g.Zone), units, zones, mates);   // all of it sits in houses: the guard is chosen among them
                if (g.Zone >= 0) { g.Left[g.Zone] = now; g.Moves++; } g.Zone = to.Id; g.Why = "ordered"; g.ZoneSince = now; g.QuietSince = g.WaitSince = -1f; g.MusterX = g.MusterZ = 0f; g.Committed = g.Promised = false; g.Avoid.Remove(to.Id);
                g.OrderAt = now; g.OrderFalls = g.FallBacks; g.OrderWaves = g.Launches; if (!job.Took) { job.Took = true; g.Taken++; }
            }
            else if (g.Zone < 0) g.Zone = Choose(g, es, zones, mates, sx, sz, sx, sz, now, out g.Why);
            return o;
        }
        var wave = units.Where(u => g.Wave.Contains(u.Id)).ToList(); g.WaveValue = wave.Sum(u => u.Value);
        var body = wave.Count > 0 ? wave : units; float w = Math.Max(1f, body.Sum(u => u.Value)); float cx = body.Sum(u => u.X * u.Value) / w, cz = body.Sum(u => u.Z * u.Value) / w; g.WaveX = cx; g.WaveZ = cz;

        // objective: kept while there is work there, and 20 s after it is ours and quiet
        var cur = zones.FirstOrDefault(z => z.Id == g.Zone); bool pick = cur == null || cur.Rear;
        var twins = !AiRules.PushTogether.On(g.Plus) || g.Deeper < 0 ? new List<BattleGroup>() : mates.Where(m => AiRules.PushTogether.On(m.Plus) && m.Deeper == g.Deeper && m.Value >= 150f && (m.Zone == g.Zone || m.Zone == g.Deeper || g.Zone == g.Deeper)).ToList(); g.Paired = twins.Count > 0; float twinValue = twins.Sum(m => m.Value);
        if (cur != null && cur.Owner == 1)
        {
            float round = EnemyAt(es, cur.X, cur.Z, 900f); if (cur.EnemyIn || round >= Math.Max(60f, 0.6f * (g.Value + twinValue))) g.QuietSince = -1f; else if (g.QuietSince < 0f) g.QuietSince = now;
            if (g.QuietSince >= 0f && now - g.QuietSince >= 20f) pick = true;
            if (g.Zone != g.Deeper && g.QuietSince >= 0f && twins.Any(m => m.Zone == g.Deeper)) pick = true;   // the other one goes on now: with it
        }
        else if (cur != null) { g.QuietSince = -1f; if (wave.Count == 0 && now - g.ZoneSince > 30f) pick = true; }   // still gathering: a better objective may have come up
        if (pick && cur != null && wave.Count > 0 && EnemyAt(es, cx, cz, 700f) >= 0.3f * (g.WaveValue + twins.Where(m => D(m.WaveX, m.WaveZ, cx, cz) < 700f).Sum(m => m.WaveValue))) pick = false;   // in a fight: no new objective until it is won or lost
        // the zone of the opening plan (AiMarks.cs), which the bot marked for its players, counts extra until it is taken, a wave was beaten there, or 5 1/2
        // minutes. A preference, not an order: with a fixed zone the bots lost 60 % of the simulated matches against 0.9.15 (tools/ai-sim, all maps).
        // Two bots with a deeper zone to go to get 8 minutes for the first one: 6 km from the spawn they were still on the road after 5 1/2
        if (g.Promised && (cur == null || cur.Owner == 1 || g.FallBacks > g.PromiseFalls + (g.PushesDeeper ? 1 : 0) || age > g.PromiseEnd + (g.Deeper >= 0 && g.Zone != g.Deeper ? 150f : 0f) || g.Avoid.ContainsKey(cur.Id))) { g.Promised = false; if (g.Zone == g.Deeper) g.Deeper = -1; }
        // Until is battle time (age). It was compared with now, the game's clock since its start: in all real matches up to g9 every order had run out when it came in,
        // and the groups decided for themselves; in the simulator both clocks are the same, so it did not show there
        var cmd = g.Command != null && age < g.Command.Until && zones.Any(z => z.Id == g.Command.Zone) ? g.Command : null;   // an order from above beats the group's own choice
        // the last group on a middle zone of ours stays while the enemy is near it, whatever the order says (fifth test match: both groups were sent off Bravo, it was lost)
        bool pinned = (cmd != null || AiRules.HoldMiddle.On(g.Plus)) && cur != null && cur.Middle && cur.Owner == 1 && D(cx, cz, cur.X, cur.Z) < 900f && EnemyAt(es, cur.X, cur.Z, 1800f) >= 0.4f * g.Value && !mates.Any(m => m.Zone == cur.Id); g.Pinned = pinned;
        if (cmd != null && cmd.Zone != g.Zone && cmd.Stance != "retreat" && pinned && !cmd.Insisted) { g.Refuse(cmd.Zone, "it is the last group on its middle zone and the enemy is near", age); g.Why = "stays: last group on this zone, enemy near"; cmd = null; pick = false; }
        // The general is asked every 15 s and changed his mind too often: in the first simulated matches with groups he moved a group to another zone or side 110 times a match, each time it gathered
        // from the start, 21-39 % of the army was attacking (66 % before) and he held a third of the zone points instead of three quarters. An ordered zone stands until the group has attacked it, 180 s at most, and 60 s in any case (first match in the game: two groups swapped zones after 19 s, on the road), unless the group was beaten there,
        // the zone is ours and quiet, or a zone of ours has the enemy in it
        // 23 Dec 19:23 (Osama: "this game hte llm just seemed so confused, couldn't make up its mind where to go"; "it had units going to A and then diverted them off"). Match g33: 1,055 points drove 210 s to Alpha (4,800
        // away) and were sent elsewhere 120 short of it; another group was sent Delta-Alpha-Delta-Alpha-Delta-Alpha. A group on its way or gathering keeps its zone for 420 s, one that has attacked for 150 s after its last wave, whoever wants
        // it changed, unless it was beaten there, the zone is ours and quiet for 30 s, or more than twice our strength is known there; and a zone of ours with the enemy in it and none of our groups may call it, when it is within 1,800.
        // And no way back (20:05, "AI needs to be more committed"): a zone it left stays closed to a group for 4 min, unless it was beaten or that zone calls for help. Match g35: 25 changes of zone, 17 of them the moment
        // the zone was ours, one group Alpha-Echo-Alpha-Echo-Alpha
        g.Held = g.Plus && cur != null && g.OrderAt >= 0f && (g.Launches == g.OrderWaves ? now - g.OrderAt < 420f : now - g.LaunchedAt < 150f && now - g.OrderAt < 600f) && g.FallBacks == g.OrderFalls && !(cur.Owner == 1 && g.QuietSince >= 0f && now - g.QuietSince >= 30f) && (now - g.OrderAt < 120f || EnemyAt(es, cur.X, cur.Z, Fight) <= 3f * (units.Sum(u => u.Value) + mates.Where(m => m.Zone == cur.Id).Sum(m => m.Value)));
        // Osama 23 Dec 2026, 21:06: "the AI really needs to stop being so indecisive, it keeps rotating units, just push instead". Match g39: 18 changes of zone and 33 of stance in 8 1/2 min, most of them push-hold-gather-push
        // in front of a zone that was not ours. There, hold and gather count only against 1.5 times our strength; else the group pushes (a push gathers its wave first by itself). So the 2 above became 3, and never in the first 120 s
        if (cmd is { Insisted: true }) cmd.Stance = cmd.Told ?? cmd.Stance;
        else if (cmd != null && g.Plus && (cmd.Told ?? cmd.Stance) is "hold" or "gather") { cmd.Told ??= cmd.Stance; var at = zones.First(z => z.Id == cmd.Zone); cmd.Stance = at.Owner != 1 && EnemyAt(es, at.X, at.Z, Fight) < 1.5f * (units.Sum(u => u.Value) + mates.Where(m => m.Zone == at.Id).Sum(m => m.Value)) ? "push" : cmd.Told; if (cmd.Stance != cmd.Told) g.Refuse(cmd.Zone, $"{cmd.Told} became push, the enemy there is under 1.5 times our strength", age, cmd.Told); }
        if (cmd != null && cur != null && cmd.Zone != g.Zone && cmd.Stance != "retreat" && !cmd.Insisted && (g.Held || g.WasAt(cmd.Zone, now)) && !zones.Any(z => z.Id == cmd.Zone && z.Calls && D(cx, cz, z.X, z.Z) < 2500f && !mates.Any(m => m.Zone == z.Id))) { g.Refuse(cmd.Zone, g.Held ? "it is committed to its zone until it has attacked" : "it left that zone less than 4 minutes ago", age); cmd = null; pick = false; g.Why = "keeps its last order until it has attacked"; }
        if (cmd != null && !cmd.Took && cmd.Stance == (cmd.Told ?? cmd.Stance)) { cmd.Took = true; g.Taken++; }
        if (cmd != null) { pick = cmd.Zone != g.Zone; g.Promised = false; g.Deeper = -1; g.Avoid.Remove(cmd.Zone); if (pick || g.Plus && g.OrderAt < 0f) { g.OrderAt = now; g.OrderFalls = g.FallBacks; g.OrderWaves = g.Launches; } }
        bool moves = cmd != null && cmd.Zone != g.Zone; int turn = cmd?.Side ?? (moves ? 0 : OwnSide(g, mates)); if (moves || (turn != g.Side && now - g.SideAt >= 120f)) { g.SideAt = moves && cmd.Side == null ? -999f : now; g.Side = turn; if (wave.Count == 0) g.MusterX = g.MusterZ = 0f; }   // another side: it gathers there; a wave under way is not turned round
        if (pick)
        {
            string why = "ordered"; int z = cmd != null ? cmd.Zone : Choose(g, es, zones, mates, cx, cz, sx, sz, now, out why);
            if (z >= 0 && z != g.Zone) { if (cur != null) { LeavePost(g, cur, units, zones, mates); Posted(); wave.RemoveAll(u => g.Post.ContainsKey(u.Id)); g.Value = units.Sum(u => u.Value); g.WaveValue = wave.Sum(u => u.Value); if (units.Count == 0) { g.Zone = z; g.State = "no units"; return o; } } if (cur != null) { g.Left[cur.Id] = now; g.Moves++; } g.Zone = z; g.Why = why; if (z == g.Deeper) { g.Promised = true; g.PromiseEnd = age + (g.Paired ? 420f : 330f); g.PromiseFalls = g.FallBacks; g.Why = "pushes deeper, " + why; } else g.Deeper = -1; g.ZoneSince = now; g.QuietSince = -1f; g.WaitSince = -1f; g.MusterX = g.MusterZ = 0f; g.Committed = false; cur = zones.First(q => q.Id == z); g.Peak = g.WaveValue;
                // a wave that is still together and strong enough goes straight on to the next objective; otherwise it gathers again first
                float en = EnemyAt(es, cur.X, cur.Z, Fight); if (en == 0f && cur.Owner == -1) en = 250f; float close = wave.Where(u => D(u.X, u.Z, cx, cz) < 500f).Sum(u => u.Value);
                float pals = mates.Where(m => m.Zone == z && D(m.WaveX, m.WaveZ, cur.X, cur.Z) < 1200f).Sum(m => m.WaveValue);
                if (wave.Count > 0 && (g.PushesDeeper || close < 0.6f * g.WaveValue || g.WaveValue + pals < (cur.Owner == 1 ? 0.8f : 1.2f) * en)) { g.Wave.Clear(); wave.Clear(); g.WaveValue = 0f; g.Peak = 0f; }
            }
        }
        cur = zones.FirstOrDefault(z => z.Id == g.Zone); if (cur == null) { g.State = "no zone"; return o; } g.Owner = cur.Owner;

        // muster point: on the way from the objective to our spawn, out of tank and missile range (700-800) when an enemy is known or holds it
        float e = AiRules.EnemyOfThisZone.On(g.Plus) ? EnemyFor(es, cur, zones) : EnemyAt(es, cur.X, cur.Z, Fight); bool ours = cur.Owner == 1; float V(Tune.Number n) => g.Num(n);   // the numbers the server may set, for the general's groups only
        // hold_stays (Osama 28 Dec 2026, 15:12, watching a match against the general: "yeah I just watched in our current match, all his infantry ran out of I", "he could have held that probably", "him running is causing him to lose his units").
        // 10A held India by order: "falls back: wave 480 against 765", then 305 against 730; the squads left their houses for the gathering point, 750 behind, and the group went from 373 to 135 points in 57 s, outside the zone. On a zone of ours
        // every squad on foot within 1,150 of it is in, not at the gathering point, and stays; the vehicles fall back as before, behind this zone and not to another one of ours
        // A zone of ours that nobody owns any more, with its squads still in the houses, is still fought for (Virgil, NOTE192): theirs until it is the enemy's
        if (ours) g.Kept = cur.Id; else if (cur.Owner == -1 || g.Kept != cur.Id) g.Kept = -1;
        bool keep = g.Kept == cur.Id && Stays(g) && cmd?.Stance != "retreat"; bool Holder(OpsUnit u) => keep && u.Foot && !u.Rides;
        if (keep)
        {
            foreach (var u in units.Where(u => Holder(u) && !g.Wave.Contains(u.Id) && D(u.X, u.Z, cur.X, cur.Z) < FootArea)) { if (wave.Count == 0) g.FirstAt = now; g.Wave.Add(u.Id); wave.Add(u); g.WaveValue += u.Value; g.Peak += u.Value; }
            if (g.Camp >= 0) g.MusterX = g.MusterZ = 0f;
        }
        float expect = e > 0f ? V(Tune.KnownFactor) * e : cur.Owner == -1 ? V(Tune.UnknownEnemy) : 0f;
        float dm = D(sx, sz, cur.X, cur.Z);
        if ((g.MusterX == 0f && g.MusterZ == 0f) || (wave.Count == 0 && EnemyAt(es, g.MusterX, g.MusterZ, 500f) >= Math.Max(100f, g.Camp >= 0 ? 0.8f * g.Ready : 0f) && D(g.MusterX, g.MusterZ, sx, sz) > 500f))
        {
            // a zone of ours 600-1,900 from the objective, not further from the group than the objective itself, is where it gathers: it holds the front while it waits
            bool first = g.MusterX == 0f && g.MusterZ == 0f; var camp = !first || keep || !AiRules.CampOnZone.On(g.Plus) || g.Side != 0 ? null : zones.Where(h => h.Owner == 1 && h.Id != cur.Id && D(h.X, h.Z, cur.X, cur.Z) is >= 600f and <= 1900f && D(cx, cz, h.X, h.Z) < D(cx, cz, cur.X, cur.Z) + 200f && EnemyAt(es, h.X, h.Z, 500f) < 0.5f * g.Value).OrderBy(h => D(h.X, h.Z, cur.X, cur.Z)).FirstOrDefault();
            float back = (g.MusterX == 0f && g.MusterZ == 0f) ? (ours && e < g.Value ? 250f : expect > 0f ? V(Tune.StandOffAt) : StandOffQuiet) : D(g.MusterX, g.MusterZ, cur.X, cur.Z) + 350f; back = Math.Min(back, 0.7f * dm);
            float k = dm > 1f ? back / dm : 0f; g.Camp = camp?.Id ?? -1; float vx = (sx - cur.X) * k, vz = (sz - cur.Z) * k;
            // round the side: 60 degrees off the direct way, 35 when the enemy is known there, else straight. Left and right as the attacker sees them
            if (g.Side != 0 && !ours) foreach (float deg in new[] { 60f, 35f }) { float a = g.Side * deg * MathF.PI / 180f, rx = vx * MathF.Cos(a) - vz * MathF.Sin(a), rz = vx * MathF.Sin(a) + vz * MathF.Cos(a); if (EnemyAt(es, cur.X + rx, cur.Z + rz, 500f) >= 100f || zones.Any(q => q.Owner == -1 && q.Id != cur.Id && D(q.X, q.Z, cur.X + rx, cur.Z + rz) < 500f)) continue; vx = rx; vz = rz; break; }
            (g.MusterX, g.MusterZ) = camp != null ? (camp.X, camp.Z) : cover(cur.X + vx, cur.Z + vz);
        }
        float dMuster = D(g.MusterX, g.MusterZ, cur.X, cur.Z);
        var waiting = units.Where(u => !g.Wave.Contains(u.Id)).ToList();
        // Osama 27 Dec 2026, 23:37: "if he's pushing he should just push with all the units in the area right?", "just force mass" (Virgil, NOTE154). In 22 matches 47 % of our fighting points within 1,500 of an attacked zone were in a wave. all_in: what
        // stands within that distance of the zone is ready wherever it stands. On foot 1,150: from 1,200 on a squad does not walk to the zone (StayBehind)
        bool Comes(OpsUnit u) => !u.Busy && (!u.Foot || u.Rides || D(u.X, u.Z, cur.X, cur.Z) < V(Tune.WalkMost));   // who sets out at a word: a squad on foot too far away waits for a ride, it does not walk across the map
        float area = ours ? 0f : g.Hidden > 0f && cmd?.Stance is "push" or "attack" ? Math.Max(FootArea, V(Tune.AllIn)) : V(Tune.AllIn); bool InArea(OpsUnit u) => area > 0f && D(u.X, u.Z, cur.X, cur.Z) < (u.Foot ? Math.Min(area, FootArea) : area);
        var ready = waiting.Where(u => D(u.X, u.Z, g.MusterX, g.MusterZ) < Near || D(u.X, u.Z, cur.X, cur.Z) < dMuster || InArea(u)).ToList(); g.Ready = ready.Sum(u => u.Value);
        float friends = g.Support + mates.Where(m => m.Zone == cur.Id).Sum(m => (V(Tune.FriendsOut) >= 0.5f ? 0f : m.Ready) + (D(m.WaveX, m.WaveZ, cur.X, cur.Z) < 1200f ? m.WaveValue : 0f)); float worth = V(Tune.AloneWorth);

        // beaten: the wave is down to 60 % of what went in and faces 1.5 times its strength
        if (wave.Count > 0)
        {
            float local = EnemyAt(es, cx, cz, 800f), own = g.WaveValue + mates.Where(m => D(m.WaveX, m.WaveZ, cx, cz) < 700f).Sum(m => m.WaveValue);
            bool back = cmd?.Stance == "retreat" && !cmd.Done; if (back) cmd.Done = true;
            // Nobody attacks alone (Osama 24 Dec 2026, match g74: "I just watched a tank wander through a forest himself"): tank 206 went on for Golf for 90 s after the other three of its group were gone, since no enemy was known near it. The last one of a
            // wave goes back to the gathering point, unless others of ours are at that zone
            bool alone = AiRules.NobodyAlone.On(g.Plus) && !ours && wave.Count == 1 && expect > 0f && friends + g.Company < 150f && now - g.LaunchedAt > 12f && g.AloneOk != g.Launches && !(worth > 0f && g.WaveValue >= worth && g.Peak <= g.WaveValue + 1f);   // the last: it set out alone (alone_worth)
            bool lost = g.WaveValue < V(Tune.FallBackAt) * g.Peak && local > V(Tune.FallBackAgainst) * own; var stay = keep && lost && !back ? wave.Where(Holder).ToList() : null;
            if (lost && !back && g.Off("fall_back", $"taken it back, {own:0} points against {local:0} known")) lost = false; if (alone && !back && !lost && g.Off("alone", "sent its last unit back")) alone = false; if (!lost) stay = null;
            string has = $"{own:0} points against {local:0} known near it, {friends:0} of friends at the zone"; bool asks = !back && (lost || alone), firm = cmd is { Firm: true } && !ours;
            if (asks && Waits(g, cmd, lost ? "beaten" : "alone", now, s => $"{(lost ? $"it is being beaten, {has}" : $"its last unit is alone, {has}")}. {(firm ? "It goes on, as you said go now" : $"It goes on until you answer; after {s:0} s without one {(stay is { Count: > 0 } ? "its vehicles fall back" : "it falls back")}")}. The same job again: it stays and fights. Or fall_back, or another zone", () => { if (lost) g.Peak = g.WaveValue; else g.AloneOk = g.Launches; }, firm) || asks && firm) { lost = alone = false; stay = null; }
            else if (!asks && g.AskKind is "beaten" or "alone") Over(g);
            if (stay is { Count: > 0 })
            {   // the squads go on holding; what they have now is their best, so they are looked at again only after new losses
                foreach (var u in wave.Where(u => !stay.Contains(u))) { o.Add(new OpsOrder { Unit = u.Id, Kind = OpsKind.FallBack, Zone = cur.Id, X = g.MusterX, Z = g.MusterZ }); g.Last[u.Id] = (OpsKind.FallBack, cur.Id, now); g.Wave.Remove(u.Id); }
                bool some0 = wave.Count > stay.Count; g.WaveValue = g.Peak = stay.Sum(u => u.Value); g.Stayed += stay.Count; if (some0) { g.WaitSince = now; g.FallBacks++; g.ZoneSince = now; } g.State = $"holds: {stay.Count} squad(s) stay{(some0 ? ", the vehicles fall back" : "")}, {own:0} against {local:0}"; g.StayedSaid = g.State; if (some0) return o;
                wave = stay;
            }
            else if (back || alone || lost)
            {
                foreach (var u in wave) { o.Add(new OpsOrder { Unit = u.Id, Kind = OpsKind.FallBack, Zone = cur.Id, X = g.MusterX, Z = g.MusterZ }); g.Last[u.Id] = (OpsKind.FallBack, cur.Id, now); }
                g.Wave.Clear(); g.Peak = 0f; g.WaitSince = now; g.FallBacks++; g.ZoneSince = now; g.Committed = false; g.State = $"falls back: wave {own:0} against {local:0}"; return o;
            }
        }
        // attack: enough of the group is gathered and it is strong enough for what is there
        float left = Math.Max(1f, waiting.Sum(u => u.Value)), power = g.WaveValue + g.Ready + friends;
        if (g.Ready > 0f && g.WaitSince < 0f) g.WaitSince = now; if (waiting.Count == 0) g.WaitSince = -1f; float waited = g.WaitSince < 0f ? 0f : now - g.WaitSince;
        bool together = g.Ready >= Math.Min(V(Tune.WaveTogetherPoints), V(Tune.WaveTogetherShare) * left), some = g.Ready >= Math.Min(V(Tune.WaveSomePoints), V(Tune.WaveSomeShare) * left);
        bool go = ready.Count > 0 && (
            (ours && some && power >= V(Tune.WaveDefend) * expect) || (expect == 0f && (some || (waited > 30f && g.Ready >= 150f) || waited > 60f)) || (together && power >= V(Tune.WavePower) * expect) || (g.WaveValue > 0f && some && power >= V(Tune.WaveJoin) * expect) || (waited > 60f && power >= V(Tune.WavePower) * expect) || (waited > 120f && power >= V(Tune.WaveLate) * expect));
        if (cmd != null) go = cmd.Stance is "gather" or "retreat" ? false : go || (cmd.Stance is "attack" or "push" && ready.Count > 0 && some && power >= V(Tune.WavePush) * expect);
        // Two groups of the LLM's team on one enemy zone go in together (match g22, 23 Dec 2026: at Bravo one attacked while the other gathered, then the other way round): one that is ready waits
        // for one that is on the last kilometre, 60 s at most, and goes with one that went in less than 40 s ago
        // Lateralus 23 Dec 2026: "in the opening stages of a game its important for motorized (fast wheeled forces) to take advantage of their speed and not wait for mechanized units to catch up": to a zone nobody holds, with no enemy
        // known, whoever arrives in the first 3 minutes goes in at once, and no group waits for another one
        bool race = AiRules.OpeningRace.On(g.Plus) && age < 180f && cur.Owner == 0 && e <= 0f; if (race && ready.Count > 0 && cmd?.Stance is not ("gather" or "retreat")) go = true;
        string why0 = ""; bool told = g.Free && AiRules.GeneralFirst.On(g.Plus) && V(Tune.GeneralFirst) > 0f; bool strong = go;   // why0: in one short reason, what the group waits for (told in its state)
        if (g.Plus && !race && !ours && g.WaveValue <= 0f && cmd != null && cmd.Stance is "push" or "attack")
        {
            var pair = mates.Where(m => m.Plus && m.Zone == cur.Id && m.Value >= 150f && m.Command?.Stance is "push" or "attack").ToList();
            if (go && waited < V(Tune.GroupWait) && pair.Any(m => m.WaveValue <= 0f && m.Ready < 0.5f * m.Value && D(m.WaveX, m.WaveZ, m.MusterX, m.MusterZ) < 1000f) && !g.Off("wait_group", "waited for the other group")) { go = false; why0 = $"waits for {pair.First(m => m.WaveValue <= 0f && m.Ready < 0.5f * m.Value).Id}, {V(Tune.GroupWait) - waited:0} s at most"; }
            else if (!go && some && ready.Count > 0 && power >= 0.6f * expect && pair.Any(m => m.WaveValue > 0f && now - m.LaunchedAt < 40f)) go = true;
        }
        // the ordinary bots' push from a zone they took together: the same, and the one that is ready also waits for one that is still at the told zone
        if (g.PushesDeeper && !ours && g.WaveValue <= 0f)
        {
            if (go && waited < 60f && twins.Any(m => m.WaveValue <= 0f && m.Ready < 0.5f * m.Value || m.Zone != cur.Id && m.Owner == 1)) go = false;
            else if (!go && some && ready.Count > 0 && power >= 0.6f * expect && twins.Any(m => m.Zone == cur.Id && m.WaveValue > 0f && now - m.LaunchedAt < 40f)) go = true;
        }
        // all_in: another group of ours attacks this zone now: with it, not after it
        bool joins = area > 0f && g.WaveValue <= 0f && ready.Count > 0 && cmd?.Stance is not ("gather" or "retreat") && power >= V(Tune.WaveJoin) * expect && mates.Any(m => m.Plus && m.Zone == cur.Id && m.WaveValue > 0f); if (joins && !go) { go = true; g.AreaJoined++; }
        // tanks wait up to a minute for the squads of their group before they go at an enemy (Osama 24 Dec 2026, match g60: "there's no infantry screaning for the tanks"). Foot: squads and loaded rides
        if (AiRules.TanksWaitForSquads.On(g.Plus) && go && !race && !joins && !ours && expect > 0f && waited < V(Tune.SquadsWait) && g.WaveValue <= 0f && !ready.Any(u => u.Foot) && waiting.Any(u => u.Foot && !ready.Contains(u)) && !g.Off("wait_squads", "kept the tanks waiting for their squads")) { go = false; g.WaitFoot = true; if (told) why0 = $"waits for its squads, {V(Tune.SquadsWait) - waited:0} s at most"; } else g.WaitFoot = false;
        if (AiRules.NobodyAlone.On(g.Plus) && go && !race && !ours && expect > 0f && ready.Count + wave.Count < 2 && friends + g.Company < 150f && !(worth > 0f && g.Ready >= worth && waited >= 60f) && !g.Off("alone", "kept a single unit from going")) { go = false; why0 = "one unit does not go alone"; }   // and none sets out alone (g74: "wave of 1 worth 165 goes in against 450")
        if (go && !race && !joins && !ours && expect > 0f && g.WaveValue <= 0f && waited < 120f && g.Ready < V(Tune.WaveLeast) * g.Value && !g.Off("gather", null)) { go = false; why0 = $"waits for more of the group, {120f - waited:0} s at most"; }   // the told wave takes a share of the group with it (0: no such rule)
        if (!go && !ours && cmd?.Stance is not ("gather" or "retreat") && waiting.Any(Comes) && g.Off("gather", $"gathered, {g.Ready:0} of {g.Value:0} points are ready against {expect:0}")) { ready = waiting.Where(Comes).ToList(); g.Ready = ready.Sum(u => u.Value); go = true; g.WaitFoot = false; why0 = ""; }
        if (g.WaitFire && !ours && g.WaveValue <= 0f && !g.Off("wait_shells", "waited for the shells")) go = false;
        // general_first, "gathers N against M": found too weak for his order, it waits, 11 times a match. He is asked once for each time it gathers, when half of it is there or after 15 s; the same job again = go now with what is there
        // go_now (Osama 29 Dec 2026, 00:01 and 00:03: "if he says go they go", "his words are treated like a command and must be listened to"; Virgil, V287 and V288). The word of this job: now = all it can move sets out, wherever it stands, without a look at
        // strength, squads, shells or the second group; in the first minute, while its first units still come, again at every look; later ones join by the usual rules. gather = nobody sets out until he says now or his seconds are over
        string word = cmd is { Insisted: true, Stance: "push" or "attack" } ? cmd.Word : ""; if (word != "" && ours) { cmd.Word = word = ""; cmd.Went = false; }   // the zone is taken: carried out
        if (word == "now" && cmd.Went && age >= 60f && g.WaveValue <= 0f) { cmd.Word = word = ""; cmd.Went = false; g.Report = $"the wave of {g.Id} you sent is lost or back for repairs; what is left of the group gathers by the usual rules until you say more"; }
        if (word == "gather" && cmd.GatherFor >= 0f && age - cmd.WordAt >= cmd.GatherFor) { cmd.Word = word = "now"; cmd.Went = false; }
        if (word == "gather") { go = false; g.WaitFoot = false; why0 = cmd.GatherFor >= 0f ? $"by your word, {cmd.GatherFor - (age - cmd.WordAt):0} s left" : "by your word, until you say go now"; }
        else if (word == "now" && (!cmd.Went || age < 60f))
        {
            var all0 = waiting.Where(Comes).ToList(); if (all0.Count > 0) { ready = all0; g.Ready = ready.Sum(u => u.Value); go = true; g.WentNow++; if (g.WaveValue <= 0f) g.FrontAt = -1f; } if (go || g.WaveValue > 0f) cmd.Went = true; g.WaitFoot = false; why0 = "";
        }
        int time = g.Launches * 1000 + g.Zone; bool open = g.AskKind == "gathers" && g.AskSince >= 0f && g.GatherAsked == time;
        if (told && !go && !strong && word == "" && g.WaveValue <= 0f && ready.Count > 0 && expect > 0f && cmd is { Insisted: true, Stance: "push" or "attack" or "hold" })
        {
            if (open || g.GatherAsked != time && (g.Ready >= 0.5f * left || waited >= 15f)) { g.GatherAsked = time; Waits(g, cmd, "gathers", now, s => $"it gathers for your order: {g.Ready:0} of {g.Value:0} points are ready against {expect:0}, {friends:0} of friends there; the staff finds that too weak and waits. The same job again: it goes now with what is there. No answer: it waits. Or fall_back, or another zone", () => g.GoNow = true); }
        }
        else if (g.AskKind == "gathers") Over(g);
        if (g.GoNow) { g.GoNow = false; go = ready.Count > 0; g.WaitFoot = false; why0 = ""; }
        if (g.WaveNow >= 0f)
        {   // ordered by the server: now, whoever is nearest to the zone, whatever stands there
            float need = g.WaveNow * g.Value - g.WaveValue, got = 0f; ready = waiting.Where(u => !u.Busy).OrderBy(u => D(u.X, u.Z, cur.X, cur.Z)).TakeWhile(u => { bool more = got < need; if (more) got += u.Value; return more; }).ToList(); g.Ready = ready.Sum(u => u.Value); go = ready.Count > 0;
            g.WaveSaid = (g.WaveId, go, go ? $"{ready.Count} unit(s) worth {g.Ready:0} go for the zone, {g.WaveValue + g.Ready:0} of {g.Value:0} in the wave" : need <= 0f ? $"{g.WaveValue:0} of {g.Value:0} are in the wave already" : "no unit is free"); g.WaveNow = -1f;
        }
        if (go)
        {
            if (area > 0f) g.AreaTaken += ready.Count(u => D(u.X, u.Z, g.MusterX, g.MusterZ) >= Near && D(u.X, u.Z, cur.X, cur.Z) >= dMuster);
            foreach (var u in ready) g.Wave.Add(u.Id); g.WaveValue += g.Ready; g.Peak = wave.Count > 0 ? area > 0f ? Math.Max(g.Peak, g.WaveValue) : g.Peak + g.Ready : g.WaveValue; if (wave.Count == 0) g.FirstAt = now; g.LaunchedAt = now; g.WaitSince = -1f; g.Launches++;
            g.State = $"wave of {g.Wave.Count} worth {g.WaveValue:0} goes in against {expect:0}{(friends > 0 ? $", friends {friends:0}" : "")}{(cmd is { Firm: true } ? ", by your word" : "")}"; g.Ready = 0f;
        }
        else if (waited > 150f) { g.Avoid[cur.Id] = now + 150f; g.WaitSince = -1f; }   // too strong for us: look for another objective (who waited 150 s has been sent here more than 30 s ago, so the pick above is open). ZoneSince stays true: it was set to -999 here and the general read "has been at Bravo for 8917 s" (Virgil V907 3)
        if (!go) g.State = g.Wave.Count > 0 ? (ours ? "holds" : "fights") : $"gathers {g.Ready:0} of {g.Value:0} against {expect:0}{((told || word != "") && why0 != "" ? ", " + why0 : g.WaitFoot ? ", waits for its squads" : "")}";

        bool hold = ours && !cur.EnemyIn;
        // stand-off: with a real enemy there the wave first stops at firing range and shoots; it goes in once it is clearly stronger (tracked match 5: most
        // vehicles died driving into the zone). Once it has gone in it stays in.
        float since0 = now - (area > 0f || V(Tune.WaveClock) >= 0.5f ? g.FirstAt : g.LaunchedAt), all = g.WaveValue + friends;
        if (!g.Committed && (e <= V(Tune.CommitNow) * all || (since0 > 30f && all >= V(Tune.CommitAfter30) * e) || (since0 > 90f && all >= V(Tune.CommitAfter90) * e))) g.Committed = g.Wave.Count > 0;
        if (!g.Committed && cmd?.Stance == "push" && ((since0 > 20f && all >= V(Tune.PushAfter20) * e) || (since0 > 50f && all >= V(Tune.PushAfter50) * e))) g.Committed = g.Wave.Count > 0;
        // by his word it does not stand at firing range for as long as the enemy is stronger: 20 s of fire, then in
        if (cmd is { Firm: true } && !ours && g.Wave.Count > 0 && !g.Committed) { if (D(cx, cz, cur.X, cur.Z) > V(Tune.StandOffAt) + 150f) g.FrontAt = -1f; else if (g.FrontAt < 0f) g.FrontAt = now; else if (now - g.FrontAt >= 20f) g.Committed = true; }
        if (!ours && !g.Committed && g.Wave.Count > 0 && g.Off("stand_off", "kept it at firing range")) g.Committed = true;
        bool standoff = !ours && !g.Committed;
        foreach (var u in units)
        {
            if (u.Busy) continue;
            var kind = !g.Wave.Contains(u.Id) ? OpsKind.Muster : hold || Holder(u) ? OpsKind.Hold : standoff ? OpsKind.StandOff : OpsKind.Assault; g.Last.TryGetValue(u.Id, out var last); float since = now - last.at;
            if (last.kind == OpsKind.FallBack && since < 12f) continue;   // reversing out first
            bool same = last.kind == kind && last.zone == cur.Id && !(Holder(u) && since >= 60f && D(u.X, u.Z, cur.X, cur.Z) > cur.Radius + 200f);   // driven out of the zone: back into it
            if (same && (kind is OpsKind.Hold or OpsKind.StandOff || since < (kind == OpsKind.Muster ? 45f : 60f) || (kind == OpsKind.Muster && D(u.X, u.Z, g.MusterX, g.MusterZ) < Near))) continue;
            g.Last[u.Id] = (kind, cur.Id, now);
            var (mx, mz) = AiRules.SpreadOut.On(g.Plus) && kind == OpsKind.Muster ? Place(g, u.Id, cur) : (g.MusterX, g.MusterZ); o.Add(new OpsOrder { Unit = u.Id, Kind = kind, Zone = cur.Id, X = kind == OpsKind.Muster ? mx : cur.X, Z = kind == OpsKind.Muster ? mz : cur.Z });
        }
        return o;
    }
}
