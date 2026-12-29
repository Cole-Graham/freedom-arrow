using System.Text.Json;

namespace FreedomArrow.Conquest;

// 0.4 crit rules (Osama, 5 November 2026). Targets are tanks and IFVs.
// Rear hit by a direct anti-tank weapon: red mobility.
// Front or side hit by a tank-gun sabot or HEAT round (100mm and up) doing at least CritDamage: yellow mobility plus one random yellow.
// dev.12: the same for a front or side hit by an ATGM doing at least AtgmCritDamage. Top-attack missiles are excluded.
public static class CritRule
{
    public const int Yellow = 1, Red = 2;
    const int Front = 0, Sides = 1, Back = 2, DirectShot = 10, Vehicle = 4, Kinetic = 1, Heat = 2;
    public static bool Target(int role) => role is 10 or 11;
    public static bool RearAntiTank(int trajectory, long targetType, float penetration, float minimum) =>
        trajectory is DirectShot or (>= 100 and <= 120) && (targetType & Vehicle) != 0 && penetration >= minimum;
    // Tank-gun ammunition: a sabot (AP / APFSDS) or HEAT (HEAT / HEAT-MP) round of 100 mm or more. Vanilla names start with "Round" and the
    // caliber ("Round 125 2A46 AP T1"). Osama 30 Nov 2026 11:1x ("Can you fix the tank apfsds bug"): the rule matched only that shape, so 33 FA
    // rounds never critted: every China tank and tank-destroyer gun ("PLA ZTZ-99A ZPT-98 125 mm APFSDS", "PLA CN Round 105 XM35 AP T3") and the
    // Blue Dragon rounds ("Round 120 Type 10 APFSDS BlueDragon", "Round K279 APFSDS BlueDragon" with no caliber word). It now also takes
    // "APFSDS"/"HEAT-MP", "Round" after a prefix, a "Round <name>" without a caliber, and "PLA ... <caliber> mm ...". No vanilla round changes.
    public static bool TankGun(int trajectory, int armorTargeted, string name)
    {
        if (trajectory != DirectShot || armorTargeted is not (Kinetic or Heat) || name == null) return false;
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!words.Any(w => w is "AP" or "APFSDS" or "HEAT" or "HEAT-MP")) return false;
        int round = Array.IndexOf(words, "Round");
        if (round >= 0)
            return round + 1 < words.Length && int.TryParse(words[round + 1], out int caliber) ? caliber >= 100 : round == 0 && words.Length > 2;
        int mm = Array.IndexOf(words, "mm");
        return words[0] == "PLA" && mm > 0 && int.TryParse(words[mm - 1], out int plaCaliber) && plaCaliber >= 100;
    }
    // The dedicated LOSAT round follows tank-shell thresholds, without broadening other missiles.
    public static bool Losat(int trajectory,int armorTargeted,string name) =>
        trajectory is >= 100 and <= 120 && armorTargeted == Kinetic && name == "Missile AT LOSAT KE";
    // ATGM names start with "Missile AT" or "Missile GLAT" (gun-launched). Chinese ATGMs are named "PLA <carrier> <missile>"
    // (Osama 30 Nov 2026: HJ-8, HJ-73, HJ-9, QN-201 and the 105/125 mm gun-launched missiles must crit like the others).
    static readonly string[] PlaAtgm = { "HJ-8", "HJ-73", "HJ-9", "QN-201", "gun-launched missile" };
    public static bool Atgm(int trajectory, int armorTargeted, bool topAttack, string name) =>
        trajectory is >= 100 and <= 120 && armorTargeted == Heat && !topAttack && name != null &&
        (name.StartsWith("Missile AT ") || name.StartsWith("Missile GLAT ") || (name.StartsWith("PLA ") && PlaAtgm.Any(name.Contains)));
    // 0 none, 1 rear red, 2 yellow mobility plus one random yellow.
    public static int Kind(int side, float damage, float minimumDamage, bool rearAntiTank, bool tankGun, bool atgm = false, float atgmMinimumDamage = 0) =>
        damage <= 0 ? 0 : side == Back ? (rearAntiTank ? 1 : 0) :
        side is Front or Sides && ((tankGun && damage >= minimumDamage) || (atgm && damage >= atgmMinimumDamage)) ? 2 : 0;
    // The game reports Front below 45 degrees. A wider front arc turns a side hit inside the arc into a front hit.
    public static bool WidenFront(int side, float horizontalAngle, float frontArc) => side == Sides && Math.Abs(horizontalAngle) < frontArc;
}
public sealed class Settings
{
    public bool Enabled { get; set; } = true;
    public float FixedIncomePerMinute { get; set; } = 0;
    public int TestDurationSeconds { get; set; } = 0;
    public int TickSeconds { get; set; } = 30;
    public int SetupSeconds { get; set; } = 0;
    public int OnlineDeploySeconds { get; set; } = 0;
    public int OpeningDelaySeconds { get; set; } = 180;
    public int DefaultZoneWeight { get; set; } = 1;
    public string Scoring { get; set; } = "advantage";
    public string Contested { get; set; } = "exclude";
    public string Ending { get; set; } = "time_limit";
    public int ScoreLimit { get; set; } = 0;
    // Osama 15 Nov 2026 01:04 PST: "1v1 should all be 100 points". A map listed here uses its own score limit; others use ScoreLimit.
    public Dictionary<string, int> MapScoreLimits { get; set; } = new();
    public int ScoreLimitFor(string map) => map != null && MapScoreLimits.TryGetValue(map, out int limit) ? limit : ScoreLimit;
    // Lateralus 12 November 2026: when time runs out, a side with at least this many percent more points wins; otherwise a draw.
    public int TimeWinMarginPercent { get; set; } = 10;
    // Lateralus 21 Nov 2026: a Major victory is a lead of more than this many percent at the end (result screen, ResultLevel.cs).
    public int MajorVictoryMarginPercent { get; set; } = 30;
    public string PhasePolicy { get; set; } = "native";
    public bool EnableDeveloperFixtures { get; set; } = false;
    // Runtime-only layer: never serialize synthetic weights into packaged/saved defaults.
    internal string FixtureMap;
    internal readonly Dictionary<int,int> FixtureWeights = new();
    public double MaximumSampleLatenessSeconds { get; set; } = 2;
    public bool ShowOverlay { get; set; } = true;
    public bool StateLog { get; set; } = false;
    public bool Crits { get; set; } = false;
    public float CritDamage { get; set; } = 9.3f;
    public float AtgmCritDamage { get; set; } = 8.9f;
    public float RearCritMinPenetration { get; set; } = 250;
    public float FrontArcDegrees { get; set; } = 45;
    public bool PilotRescue { get; set; } = true;
    // Destruction score (Lateralus 11 Dec 2026, thread Lateralus2; spec work/trade-score-1211/SPEC.md). In the last DestructionWindowSeconds, each
    // scoring tick gives the team with the trade lead (enemy value lost - own value lost, whole match) average conquest score x (lead / average
    // team income) x DestructionRate, kept in tenths. Full weight from the window start (Lateralus 11 Dec 2026: "I don't think the ramp is
    // necessary"; the 20/40/60/80 % ramp is gone). 0 = off. 0.07 until 28 Dec 2026 (Lateralus: "too conservative", 0.15, then "actually, make it 0.10").
    public double DestructionRate { get; set; } = 0.10;
    public int DestructionWindowSeconds { get; set; } = 600;
    public Dictionary<string, Dictionary<string, int>> MapZoneWeights { get; set; } = new();
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public void Validate()
    {
        if (FixedIncomePerMinute != 0) EconomyWindow.PerSecond(FixedIncomePerMinute);
        if(TestDurationSeconds!=0 && (TestDurationSeconds<240||TestDurationSeconds>3600))throw new ArgumentException("TestDurationSeconds must be zero or 240..3600");
        if (TickSeconds < 1 || TickSeconds > 3600) throw new ArgumentException("TickSeconds must be 1..3600");
        if (!double.IsFinite(DestructionRate) || DestructionRate < 0 || DestructionRate > 10) throw new ArgumentException("DestructionRate must be 0..10");
        if (DestructionWindowSeconds < 0 || DestructionWindowSeconds > 86400) throw new ArgumentException("DestructionWindowSeconds must be 0..86400");
        if (SetupSeconds < 0 || SetupSeconds > 3600) throw new ArgumentException("SetupSeconds must be 0..3600");
        if (!(CritDamage > 0 && CritDamage <= 100)) throw new ArgumentException("CritDamage must be above 0 and at most 100");
        if (!(AtgmCritDamage > 0 && AtgmCritDamage <= 100)) throw new ArgumentException("AtgmCritDamage must be above 0 and at most 100");
        if (!(RearCritMinPenetration > 0)) throw new ArgumentException("RearCritMinPenetration must be above 0");
        if (!(FrontArcDegrees >= 45 && FrontArcDegrees <= 90)) throw new ArgumentException("FrontArcDegrees must be 45..90");
        if (OpeningDelaySeconds < 0 || OpeningDelaySeconds > 86400) throw new ArgumentException("OpeningDelaySeconds must be 0..86400");
        if (DefaultZoneWeight < 0 || DefaultZoneWeight > 100) throw new ArgumentException("DefaultZoneWeight must be 0..100");
        if (Scoring is not ("per_team" or "advantage")) throw new ArgumentException("Scoring must be per_team or advantage");
        if (Contested is not ("exclude" or "owner")) throw new ArgumentException("Contested must be exclude or owner");
        if (Ending is not ("time_limit" or "score_or_time")) throw new ArgumentException("Ending must be time_limit or score_or_time");
        if (Ending == "score_or_time" && (ScoreLimit < 1 || ScoreLimit > 1000000)) throw new ArgumentException("ScoreLimit must be 1..1000000 for score_or_time");
        if (Ending == "time_limit" && ScoreLimit != 0) throw new ArgumentException("ScoreLimit must be zero for time_limit");
        if (TimeWinMarginPercent < 0 || TimeWinMarginPercent > 1000) throw new ArgumentException("TimeWinMarginPercent must be 0..1000");
        if (MajorVictoryMarginPercent < 0 || MajorVictoryMarginPercent > 1000) throw new ArgumentException("MajorVictoryMarginPercent must be 0..1000");
        if (PhasePolicy is not ("native" or "continuous")) throw new ArgumentException("PhasePolicy must be native or continuous");
        if (!double.IsFinite(MaximumSampleLatenessSeconds) || MaximumSampleLatenessSeconds < 0 || MaximumSampleLatenessSeconds > 5)
            throw new ArgumentException("MaximumSampleLatenessSeconds must be finite, 0..5");
        if (MapScoreLimits == null) throw new ArgumentException("MapScoreLimits cannot be null");
        foreach (var map in MapScoreLimits)
            if (string.IsNullOrWhiteSpace(map.Key) || map.Value < 1 || map.Value > 1000000)
                throw new ArgumentException("MapScoreLimits must be 1..1000000 per map (used only when Ending is score_or_time)");
        if (MapZoneWeights == null) throw new ArgumentException("MapZoneWeights cannot be null");
        foreach (var map in MapZoneWeights)
        {
            if (string.IsNullOrWhiteSpace(map.Key) || map.Value == null) throw new ArgumentException("Invalid map weights");
            foreach (var zone in map.Value)
                if (!int.TryParse(zone.Key, out _) || zone.Value < 0 || zone.Value > 100)
                    throw new ArgumentException("Zone keys must be integer UIDs; weights must be 0..100");
        }
    }
    // A joining client may have no local scenario name. The exact zone IDs then identify a configured map.
    public string ResolveMap(string name, IEnumerable<int> uids)
    {
        if (name != OnlineUnknownMap) return name;
        var ids = uids.Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
        var maps = MapZoneWeights.Where(m => m.Value.Keys.ToHashSet().SetEquals(ids)).Select(m => m.Key).ToList();
        if (maps.Count == 1) return maps[0];
        // Network and Skirmish flavors of the same authored map share zone IDs. Online joiners get the network name.
        var network = maps.Where(m => m.IndexOf("Skirmish", StringComparison.Ordinal) < 0).ToList();
        if (network.Count == 1) return network[0];
        // Lateralus 23 Nov 2026 ("queue 1"): a PvE copy has its base map's zone IDs and the same values (the map build requires it,
        // maps/scenarios/make_scenario.py registry). When every match scores the same, any of them gives the right values.
        var same = network.Count > 0 ? network : maps;
        if (same.Count > 1 && same.Select(m => string.Join(",", MapZoneWeights[m].OrderBy(z => z.Key, StringComparer.Ordinal).Select(z => z.Key + "=" + z.Value))).Distinct().Count() == 1)
            return same.OrderBy(m => m.Contains(" PvE ") ? 1 : 0).ThenBy(m => m, StringComparer.Ordinal).First();   // the PvP name, for clearer logs
        return name;
    }
    public const string OnlineUnknownMap = "online scenario";
    const int RoundAnnouncementSeconds = 8;
    static string Clock(double seconds)
    {
        int left = (int)Math.Ceiling(seconds);
        return $"{left / 60}:{left % 60:00}";
    }
    // Online, the native clock reads one deployment short when the mode starts, then holds until it is correct.
    // Show the true time for that hold. Scoring keeps the native clock.
    public static double ShownElapsed(double elapsed, double startOffset, double secondsSinceStart) =>
        secondsSinceStart < startOffset ? secondsSinceStart : elapsed;
    // The setup phase pauses the game, so it uses wall-clock seconds and not the match clock.
    public static string SetupBanner(double remaining) => $"DEPLOYMENT  {Clock(remaining)}";
    // Round 1 has no scoring. Zones can still be captured.
    // Destruction round (Lateralus 11 Dec 2026): the last DestructionWindowSeconds; 0 when off or no match length is known.
    public double DestructionRoundStart(double duration) => DestructionRate > 0 && DestructionWindowSeconds > 0 && duration > DestructionWindowSeconds ? duration - DestructionWindowSeconds : 0;
    public string RoundAnnouncement(double elapsed, double duration = 0)
    {
        double r3 = DestructionRoundStart(duration);
        if (r3 > 0 && elapsed >= r3 && elapsed < r3 + RoundAnnouncementSeconds) return "ROUND 3: DESTRUCTION + CONQUEST";
        if (OpeningDelaySeconds > 0 && elapsed < RoundAnnouncementSeconds) return "ROUND 1: FIRST CONTACT";
        return OpeningDelaySeconds > 0 && elapsed >= OpeningDelaySeconds && elapsed < OpeningDelaySeconds + RoundAnnouncementSeconds ? "ROUND 2: CONQUEST" : null;
    }
    // The native phase bar: Round 1 fills over the opening, Round 2 over the rest of the match.
    public (string Text, float Progress) RoundBar(double elapsed, double duration)
    {
        if (elapsed < OpeningDelaySeconds) return ("ROUND 1: FIRST CONTACT", (float)(elapsed / OpeningDelaySeconds));
        double r3 = DestructionRoundStart(duration);
        if (r3 > OpeningDelaySeconds && elapsed >= r3) return ("ROUND 3: DESTRUCTION", (float)Math.Clamp((elapsed - r3) / Math.Max(1, duration - r3), 0, 1));
        double end = r3 > OpeningDelaySeconds ? r3 : duration;
        double scoring = Math.Max(1, end - OpeningDelaySeconds);
        return ("ROUND 2: CONQUEST", (float)Math.Clamp((elapsed - OpeningDelaySeconds) / scoring, 0, 1));
    }
    // Under the totals (Lateralus 28 Dec 2026): conquest + destruction of the next tick. A decimal only when destruction is part of it.
    public static string TotalTickLabel(int points, int destructionTenths) => destructionTenths <= 0 ? NextTickLabel(points)
        : "+" + ((points * 10 + destructionTenths) / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    public static string NextTickLabel(int points) => points > 0 ? "+" + points.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
    public string ZoneLabel(string map, int uid) => "+" + Weight(map, uid).ToString(System.Globalization.CultureInfo.InvariantCulture);
    public int Weight(string map, int uid) => FixtureMap == map && FixtureWeights.TryGetValue(uid,out int fixture) ? fixture : MapZoneWeights.TryGetValue(map, out var zones)
        && zones.TryGetValue(uid.ToString(System.Globalization.CultureInfo.InvariantCulture), out int value) ? value : DefaultZoneWeight;
}

// No game dependencies: this is the exact scoring code compiled into the mod and host tests.
public sealed class Zone
{
    public int Uid { get; }
    public int Owner { get; }
    public bool Contested { get; }
    public Zone(int uid, int owner, bool contested) { Uid = uid; Owner = owner; Contested = contested; }
}
public sealed class Award
{
    public double Scheduled { get; }
    public double Sampled { get; }
    public int Alpha { get; }
    public int Bravo { get; }
    public int TotalAlpha { get; }
    public int TotalBravo { get; }
    // Destruction awarded at this tick and the running totals, in tenths (0 outside the destruction window).
    public int DestructionAlphaTenths { get; }
    public int DestructionBravoTenths { get; }
    public int DestructionTotalAlphaTenths { get; }
    public int DestructionTotalBravoTenths { get; }
    public double TradeLead { get; }
    public double TeamIncome { get; }
    public bool Window { get; }
    public bool Recorded { get; }
    public Award(double scheduled, double sampled, int alpha, int bravo, int totalAlpha, int totalBravo, int dAlpha = 0, int dBravo = 0,
        int dTotalAlpha = 0, int dTotalBravo = 0, double tradeLead = 0, double teamIncome = 0, bool window = false, bool recorded = false)
    { Scheduled = scheduled; Sampled = sampled; Alpha = alpha; Bravo = bravo; TotalAlpha = totalAlpha; TotalBravo = totalBravo;
      DestructionAlphaTenths = dAlpha; DestructionBravoTenths = dBravo; DestructionTotalAlphaTenths = dTotalAlpha; DestructionTotalBravoTenths = dTotalBravo;
      TradeLead = tradeLead; TeamIncome = teamIncome; Window = window; Recorded = recorded; }
}

public sealed class TickForecast
{
    public int AlphaHeld { get; }
    public int BravoHeld { get; }
    public int Alpha { get; }
    public int Bravo { get; }
    public TickForecast(int heldA,int heldB,int alpha,int bravo)
    {AlphaHeld=heldA;BravoHeld=heldB;Alpha=alpha;Bravo=bravo;}
}

// Inputs for one destruction tick, read by the mod at the tick. LostAlpha/LostBravo: unit value each team lost over the whole match (the
// snapshot from the previous tick, so every PC uses the same numbers). TeamIncome: average team income so far (start points + flat income).
// Recorded*: a replay with a match record replays the live awards (tenths) instead of computing them.
public sealed class DestructionInput
{
    public double LostAlpha { get; init; }
    public double LostBravo { get; init; }
    public double TeamIncome { get; init; }
    public int? RecordedAlphaTenths { get; init; }
    public int? RecordedBravoTenths { get; init; }
}
public sealed class Ledger
{
    public Settings Config { get; }
    public string Map { get; }
    public double Duration { get; }
    public double Elapsed { get; private set; }
    public double NextTick { get; private set; }
    public int MissedTicks { get; private set; }
    public int Alpha { get; private set; }
    public int Bravo { get; private set; }
    public bool Finished { get; private set; }
    // The first sample came after one or more scoring ticks (a client that joined mid-match): this ledger lacks those points.
    public bool JoinedLate { get; private set; }
    public int ScoreLimit => Config.ScoreLimitFor(Map);
    // Destruction score in tenths; shown and counted rounded half up (Lateralus: "standard rounding").
    public int DestructionAlphaTenths { get; private set; }
    public int DestructionBravoTenths { get; private set; }
    public static int RoundTenths(int tenths) => (tenths + 5) / 10;
    public int DestructionAlpha => RoundTenths(DestructionAlphaTenths);
    public int DestructionBravo => RoundTenths(DestructionBravoTenths);
    // Conquest + rounded destruction: the score limit, time-out margin, result and native victory points use these.
    public int TotalAlpha => Alpha + DestructionAlpha;
    public int TotalBravo => Bravo + DestructionBravo;
    public bool ReachedScoreLimit => Config.Ending == "score_or_time" && ScoreLimitWinner != null;
    // Both totals checked once per tick, after conquest and destruction. Equal totals at or over the limit: higher conquest wins; still
    // equal: no winner yet (the next tick or time-out decides).
    public int? ScoreLimitWinner
    {
        get
        {
            if (Config.Ending != "score_or_time" || Math.Max(TotalAlpha, TotalBravo) < ScoreLimit) return null;
            if (TotalAlpha != TotalBravo) return TotalAlpha > TotalBravo ? 0 : 1;
            if (Alpha != Bravo) return Alpha > Bravo ? 0 : 1;
            return null;
        }
    }
    // True for a tick at `scheduled` seconds inside the destruction window (the last DestructionWindowSeconds, window start included).
    public bool InDestructionWindow(double scheduled)
    {
        if (Config.DestructionRate <= 0 || Config.DestructionWindowSeconds <= 0) return false;
        double remaining = Duration - scheduled;
        return remaining <= Config.DestructionWindowSeconds + 0.001 && remaining >= -0.001;
    }
    // Destruction for one tick, in tenths: (alpha, bravo). Only the team with the trade lead gets any.
    public (int alpha, int bravo) DestructionTenths(double scheduled, int conquestAlpha, int conquestBravo, DestructionInput input)
    {
        if (input == null) return (0, 0);
        if (!InDestructionWindow(scheduled)) return (0, 0);
        double lead = input.LostBravo - input.LostAlpha;
        if (!double.IsFinite(lead) || Math.Abs(lead) < 0.5 || !(input.TeamIncome > 0)) return (0, 0);
        double award = (conquestAlpha + conquestBravo) / 2.0 * (Math.Abs(lead) / input.TeamIncome) * Config.DestructionRate;
        int tenths = (int)Math.Round(award * 10, MidpointRounding.AwayFromZero);
        if (tenths <= 0) return (0, 0);
        return lead > 0 ? (tenths, 0) : (0, tenths);
    }
    // Trade lead strip (HUD, Lateralus 18 Dec 2026): the next tick's award as if the destruction window were open, from the same input as the
    // tick. Lead > 0: Alpha is ahead (Bravo lost more). Outside the window the HUD shows it grey; it scores only inside the window.
    public (double lead, int tenths) TradeForecast(TickForecast next, DestructionInput input)
    {
        if (input == null || Finished) return (0, 0);
        double lead = input.LostBravo - input.LostAlpha;
        if (!double.IsFinite(lead) || Math.Abs(lead) < 0.5 || !(input.TeamIncome > 0)) return (0, 0);
        double award = (Alpha + next.Alpha + Bravo + next.Bravo) / 2.0 * (Math.Abs(lead) / input.TeamIncome) * Config.DestructionRate;
        return (lead, (int)Math.Round(award * 10, MidpointRounding.AwayFromZero));
    }
    // Chevrons lit for an award in tenths per tick (Lateralus 18 Dec, C3): 1 under +0.5, 2 from +0.5 to +1.5, 3 over +1.5; any lead shows 1.
    public static int TradeTier(int tenths) => tenths < 5 ? 1 : tenths <= 15 ? 2 : 3;
    // Next tick's destruction for the HUD (tenths): current conquest + the conquest forecast, the current trade lead.
    public (int alpha, int bravo) PendingDestructionTenths(TickForecast next, DestructionInput input) =>
        Finished || NextTick > Duration ? (0, 0) : DestructionTenths(NextTick, Alpha + next.Alpha, Bravo + next.Bravo, input);
    public bool TimeUp => Elapsed >= Duration;
    // At time up: a side at the score limit wins; otherwise the leader wins with at least TimeWinMarginPercent more points
    // than the other side (any lead over 0 points); else a draw (null).
    public int? TimeWinner => !TimeUp ? null : CurrentWinner;
    // The winner if time ran out now (online early end, ModeControls.QueueScoreLimitEnding).
    public int? CurrentWinner => ScoreLimitWinner ?? MarginWinner(TotalAlpha, TotalBravo, Config.TimeWinMarginPercent);
    public static int? MarginWinner(int alpha, int bravo, int percent) => alpha != bravo &&
        (long)Math.Max(alpha, bravo) * 100 >= (long)Math.Min(alpha, bravo) * (100 + percent) ? (alpha > bravo ? 0 : 1) : null;
    bool observed;
    public Ledger(Settings config, string map, double duration)
    {
        config.Validate();
        if (string.IsNullOrWhiteSpace(map)) throw new ArgumentException("Missing native map name");
        if (!double.IsFinite(duration) || duration <= 0 || duration > 86400) throw new ArgumentException("Invalid native match duration");
        Config = config; Map = map; Duration = duration;
        NextTick = config.OpeningDelaySeconds == 0 ? config.TickSeconds : config.OpeningDelaySeconds;
    }
    // Continue a score saved by this PC earlier in the same match (reconnect, Lateralus 28 Nov 2026 "1 + 4 now"). Only before the first
    // sample; ticks between the saved time and now count as missed in Advance (no ownership is invented for them).
    public void Resume(int alpha, int bravo, double nextTick, double elapsed, int destructionAlphaTenths = 0, int destructionBravoTenths = 0)
    {
        if (observed) throw new InvalidOperationException("Resume only before the first sample");
        if (destructionAlphaTenths < 0 || destructionBravoTenths < 0) throw new ArgumentException("Invalid saved destruction score");
        DestructionAlphaTenths = destructionAlphaTenths; DestructionBravoTenths = destructionBravoTenths;
        if (alpha < 0 || bravo < 0 || !double.IsFinite(nextTick) || !double.IsFinite(elapsed) || elapsed < 0 || elapsed > Duration || nextTick <= elapsed - Config.TickSeconds)
            throw new ArgumentException("Invalid saved score");
        Alpha = alpha; Bravo = bravo; NextTick = nextTick; Elapsed = elapsed; observed = true; Resumed = true;
    }
    public bool Resumed { get; private set; }
    public TickForecast Forecast(IReadOnlyList<Zone> zones)
    {
        int a=0,b=0;
        foreach(var z in zones)
        {
            if(z.Contested&&Config.Contested=="exclude")continue;
            if(z.Owner==0)a=checked(a+Config.Weight(Map,z.Uid));
            if(z.Owner==1)b=checked(b+Config.Weight(Map,z.Uid));
        }
        int difference=a-b;
        return Config.Scoring=="advantage"?new(a,b,Math.Max(0,difference),Math.Max(0,-difference)):new(a,b,a,b);
    }
    public List<Award> Advance(double elapsed, IReadOnlyList<Zone> zones, DestructionInput destruction = null)
    {
        if (!double.IsFinite(elapsed) || elapsed < -0.01 || elapsed > Duration + 5) throw new ArgumentException("Invalid combat elapsed time");
        elapsed = Math.Clamp(elapsed, 0, Duration);
        if (observed && elapsed + 0.01 < Elapsed) throw new InvalidOperationException("Clock moved backwards; a new match must start a new ledger");
        // Online, the native clock can already be running when the scenario starts the mode.
        // Ticks keep the same absolute schedule, so every machine scores the same boundaries.
        if (!observed) while (NextTick + 0.00001 < elapsed) { NextTick += Config.TickSeconds; JoinedLate = true; }
        if (zones.Select(z => z.Uid).Distinct().Count() != zones.Count) throw new ArgumentException("Duplicate zone UID");
        if (zones.Any(z => z.Owner is not (0 or 1 or 101))) throw new ArgumentException("Unknown zone owner");
        var awards = new List<Award>();
        if (Finished) return awards;
        elapsed = Math.Max(elapsed, Elapsed);
        if (elapsed + 0.00001 >= NextTick && NextTick <= Duration)
        {
            // Never fabricate historical ownership after a large clock jump or debugger pause.
            if (elapsed - NextTick > Config.MaximumSampleLatenessSeconds || elapsed + 0.00001 >= NextTick + Config.TickSeconds)
            {
                while (NextTick + 0.00001 <= elapsed) { NextTick += Config.TickSeconds; MissedTicks++; }
                Elapsed = elapsed; observed = true; Finished = elapsed >= Duration || ReachedScoreLimit;
                return awards;
            }
            // Sample current eligible ownership at this scheduled tick boundary.
            // Zone weight contributes every tick held; capture/weight edits award nothing immediately.
            // One step per tick, the same order on every PC: 1. conquest, 2. destruction (from the new conquest scores), 3. the score limit
            // check below (Finished), once, on the totals.
            var forecast=Forecast(zones);int a=forecast.Alpha,b=forecast.Bravo;
            int newA = checked(Alpha + a), newB = checked(Bravo + b);
            int da=0,db=0;bool recorded=false;
            if (destruction?.RecordedAlphaTenths is int ra && destruction.RecordedBravoTenths is int rb) { da=Math.Max(0,ra); db=Math.Max(0,rb); recorded=true; }
            else (da, db) = DestructionTenths(NextTick, newA, newB, destruction);
            DestructionAlphaTenths = checked(DestructionAlphaTenths + da); DestructionBravoTenths = checked(DestructionBravoTenths + db);
            awards.Add(new(NextTick, elapsed, a, b, newA, newB, da, db, DestructionAlphaTenths, DestructionBravoTenths,
                destruction == null ? 0 : destruction.LostBravo - destruction.LostAlpha, destruction?.TeamIncome ?? 0, InDestructionWindow(NextTick), recorded));
            Alpha = newA; Bravo = newB; NextTick += Config.TickSeconds;
        }
        Elapsed = elapsed; observed = true; Finished = elapsed >= Duration || ReachedScoreLimit;
        return awards;
    }
}
