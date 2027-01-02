// FA Commander: the numbers of the general's team that the server may set (Osama 27 Dec 2026, 22:08: "I want to keep the general's AI as much on the server side as possible so its easy for us to change without modifications to the
// patches"; Virgil, NOTE141). The answer of the server carries "tune": {name: number}. A name it does not send has today's value, so without "tune" everything plays as before; each number is kept between its two limits.
// "tank_share@9" is the number for bot 9 alone (waves, purchases, health to retreat; the numbers of the general himself are for the whole team). Only the team the general leads reads them: the ordinary bots always play with Today. No game type, tools/ai-sim checks it (tune-test).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace FreedomArrow;

internal static class Tune
{
    internal sealed class Number { public string Name = ""; public float Today, Lo, Hi, Value; internal readonly Dictionary<int, float> Bots = new(); internal float For(int bot) => Led != null && !Led(bot) ? Today : Bots.Count > 0 && Bots.TryGetValue(bot, out float v) ? v : Value; public static implicit operator float(Number n) => n.Value; }
    internal static Func<int, bool> Led;   // does the general lead this bot? Set by the Commander. A bot he does not lead has today's value of every number, also in code that both teams share since 28 Dec 2026 (anti-air places, supply); null in the tests: every bot is his
    internal static readonly List<Number> All = new();
    static Number N(string name, float today, float lo, float hi) { var n = new Number { Name = name, Today = today, Lo = lo, Hi = hi, Value = today }; All.Add(n); return n; }

    // how a wave is formed (AiOps.Plan). Known: the enemy known at the zone. Ready: gathered at the muster point or nearer to the zone
    internal static readonly Number
        WaveTogetherPoints = N("wave_together_points", 500f, 0f, 5000f), WaveTogetherShare = N("wave_together_share", 0.6f, 0f, 1f),   // "together": so many points, or this share of all that is not in the wave
        WaveSomePoints = N("wave_some_points", 300f, 0f, 5000f), WaveSomeShare = N("wave_some_share", 0.5f, 0f, 1f),                    // "some": the same for a smaller part
        WaveDefend = N("wave_defend", 0.8f, 0f, 10f),     // some, for a zone of ours: strength against the known enemy
        WavePower = N("wave_power", 1f, 0f, 10f),         // together, or after 60 s of waiting
        WaveJoin = N("wave_join", 0.9f, 0f, 10f),         // some more, to a wave that is out already
        WaveLate = N("wave_late", 0.75f, 0f, 10f),        // after 120 s of waiting
        WavePush = N("wave_push", 0.7f, 0f, 10f),         // some, when the general ordered the attack
        WaveLeast = N("wave_least", 0f, 0f, 1f),          // new: least share of what the group can move that a first wave against a zone not ours must have; 0 = no such rule. Not in the opening race, and not after 120 s of waiting
        AllIn = N("all_in", 0f, 0f, 5000f),              // an attack takes everything of the group within so many units of the zone (squads on foot 1,150 at most), at the gathering point or not, also squads left behind in houses; a second group for the same zone goes at the same moment; 0 = no such rule. 1 = 2 m
        AloneCompany = N("alone_company", 0f, 0f, 5000f),   // nobody attacks alone; squads of the group that hold a house within so many units of the zone are company; 0 = they are not
        AloneWorth = N("alone_worth", 0f, 0f, 2000f),       // a unit worth so many points sets out alone after 60 s; 0 = never
        FriendsOut = N("friends_out", 0f, 0f, 1f),          // 1: of the other groups at the zone only a wave that is out counts as strength, not what still gathers there
        WaveClock = N("wave_clock", 0f, 0f, 1f),            // 1: a unit that joins a wave does not set back the time after which the wave goes in (all_in has it too)
        FetchBehind = N("fetch_behind", 300f, -3000f, 3000f),   // a ride fetches a squad left behind when it is so much further from the enemy's spawn than the gathering point; below 0 also one beside the group or a little ahead
        UnknownEnemy = N("unknown_enemy", 250f, 0f, 5000f), // an enemy zone where nothing is known
        KnownFactor = N("known_factor", 1f, 0.1f, 10f),   // new: the known enemy counts so many times when a wave is measured against it (27 Dec 2026, 20 matches: the real one was 2.3 times the known one where 300 or more was known)
        FallBackAt = N("fallback_at", 0.6f, 0f, 1f), FallBackAgainst = N("fallback_against", 1.5f, 0f, 20f),   // beaten: the wave is down to this share of its best and faces so many times its strength
        CommitNow = N("commit_now", 0.35f, 0f, 10f), CommitAfter30 = N("commit_30s", 1.6f, 0f, 20f), CommitAfter90 = N("commit_90s", 1.2f, 0f, 20f),   // from firing range into the zone: the known enemy is at most this share of ours; ours is so many times his
        PushAfter20 = N("push_20s", 1.2f, 0f, 20f), PushAfter50 = N("push_50s", 1f, 0f, 20f);   // the same when the general ordered the attack
    // "vs AI ChatGPT" maps only: the flat income of each bot on the general's side, so many times the normal one (Osama 28 Dec 2026, 20:30: "Can we tune how much income the llm gets without doing a patch"). Counts from the next answer on; what he is told
    // (our_income_factor) follows it. Commander.GptIncome, read by FlatEconomy.cs. For the whole team: "@bot" does nothing. From the first second on when the host's lobby got it (StartNumbers.cs)
    internal static readonly Number IncomeFactor = N("income_factor", 1.5f, 0.5f, 3f);
    // the same maps: the starting points of each bot on his side. Paid once at battle load, so it counts for the next match only; the host's lobby asks for it (StartNumbers.cs)
    internal static readonly Number StartFactor = N("start_factor", 1.5f, 0.5f, 3f);
    // money (AiBuy)
    // Osama 29 Dec 2026, 22:05: "he spends 25% of his income on planes, it's hard locked to planes" (Virgil V384). This share of what comes in from the first second on, and all that planes bring back, lies in a purse for planes: no cap, no way out, no word of the general
    // opens it. 0: the plane fund as until then (plane_share, plane_cap), which his list could use up: 7 % of the money went to planes in match 10361354
    internal static readonly Number AirShare = N("air_share", 0.25f, 0f, 0.6f);
    internal static readonly Number
        PlaneShare = N("plane_share", 0.25f, 0f, 1f), PlaneCap = N("plane_cap", 900f, 0f, 5000f), PlaneCapNoStrike = N("plane_cap_no_strike", 400f, 0f, 5000f),   // the plane fund: share of the income, most it holds; the second one for a deck without a strike plane or without its SEAD plane
        WishShare = N("wish_share", 0.5f, 0f, 1f), WishCap = N("wish_cap", 600f, 0f, 5000f),   // the general's own fund
        HisBuysFirst = N("his_buys_first", 0f, 0f, 1f),       // after the opening this share of all the money a bot has, the plane fund too, is kept for the general's list while something is on it, and his list is bought before what the staff must have; 0: his fund (wish_share)
        HisBuysAlways = N("his_buys_always", 0f, 0f, 1f),   // 1: every line of his list is bought, planes, artillery, supply and AA too, from all the money and before the staff buys anything; the bot saves for the first line; only what is not in the deck is refused; 0: the rules of AiBuy.Allowed
        DirectShare = N("direct_share", 0.65f, 0f, 1f), TankShare = N("tank_share", 0.25f, 0f, 1f),   // least share of tanks, IFVs, squads and anti-tank teams before more support is bought; tanks in the ground army
        LightTankCap = N("light_tank_cap", 2f, 0f, 20f), LightIsTank = N("light_is_tank", 0f, 0f, 1f),   // light tanks (AiClass.Light) the staff buys for one group at most, the general's own wishes are not counted against it; 1 = they count and are bought as tanks and have no cap, as until 27 Dec 2026
        GuardFree = N("guard_free", 0f, 0f, 1f),   // 1: the guard of a long-range SAM that stands is bought also while direct_share holds back other support; 0: it waits like all other support, only the first guard is free
        TankPick = N("tank_pick", 1f, 0f, 1f),   // for the tank share: 1 = the heaviest class of the deck, with an active protection system first; 0 = any one up to 100 points above the cheapest, as until 27 Dec 2026
        FloatCap = N("float_cap", 0f, 0f, 20000f),        // a bot does not hold more than this unless it saves for a flight (Osama 27 Dec 2026, 22:40: "Bot should never be floating (anything more than 400 pts) unless he's saving for a plane train"); 0 = no such rule
        FlightSave = N("flight_save", 120f, 0f, 1200f),   // so many seconds a bot saves for a flight of SEAD planes, then it takes as many as it can pay
        OpenFighter = N("open_fighter", 0f, 0f, 1f), OpenFighterMax = N("open_fighter_max", 600f, 0f, 5000f),   // 1: the fighter of the opening is the best one of the deck up to this price (stealth first, then the longest missiles), and it fires from as far as they reach; 0: the cheapest with 6 missiles and drop tanks, from 4,000
        StrikeBehindMate = N("strike_behind_mate", 0f, 0f, 1f),   // 1: a bot that has no SEAD plane, or none left, may buy a strike plane while one of another bot of its team is up; 0: it buys none (AiBuy.MateLeads)
        SeadTwoAt = N("sead_two_at", 600f, 0f, 7200f), SeadThreeAt = N("sead_three_at", 1500f, 0f, 7200f),   // the general's SEAD planes start in groups by match time: one before the first number, two, from the second on three; the first 0: always one (Osama 30 Dec 2026, 02:21)
        BuysPerAnswer = N("buys_per_answer", 3f, 1f, 16f);
    internal static readonly Number RetreatHealth = N("retreat_health", 0.6f, 0f, 0.94f);   // Commander.Retreats: smoke and back to repair at this share of health; back in action is at 95 %
    // planes (CommanderPlanes, CommanderBomb)
    internal static readonly Number
        PlaneHomeHealth = N("plane_home_health", 0.985f, 0f, 1f),   // a plane under this share of health goes home, but for a strike plane that is about to release
        StrikeCommit = N("strike_commit", 2500f, 0f, 20000f),       // this far from its target and nearer a strike plane finishes its run, hit or not (1 = 2 m)
        StrikeNeedsSamDown = N("strike_needs_sam_down", 0f, 0f, 1f),   // 1: no strike plane is bought or sent while a long-range SAM is known alive within its reach of the target or of the way there, and SEAD planes go for that SAM first; 0: no such rule
        SamReach = N("sam_reach", 1500f, 0f, 10000f),              // that reach (HQ-9C 1,425, HQ-9B and Patriot PAC-2 1,300)
        ClimbBombs = N("climb_bombs", 3000f, 0f, 20000f),               // a plane with bombs is ordered high this far from its aim (it is out of the low band after about 250 at 150 a second, at 400 after 600)
        ClimbMissilesMargin = N("climb_missiles_margin", 1200f, -4000f, 20000f),   // a plane with missiles or rockets: its reach and so much more
        ClimbSeadMargin = N("climb_sead_margin", 800f, -6000f, 20000f), // a SEAD plane: the reach of its missile (3,000 at least) and so much more to the SAM
        ClimbFighter = N("climb_fighter", 5000f, 0f, 20000f),           // a fighter: this near to an enemy plane
        SeadPostLow = N("sead_post_low", 0f, 0f, 1f),                   // 1: a SEAD plane at its post stays low while no SAM is known within that distance; 0: high at its post
        BombOrderAt = N("bomb_order_at", 0f, 0f, 20000f),               // the bombing order is given this far from the aim, until then the plane flies there low; 0: at once. The game itself takes a plane high the moment it has a bombing order
        HomeAfterRound = N("home_after_round", 0f, 0f, 10f), HomeTurn = N("home_turn", 3f, 0f, 10f),   // a strike plane goes home so many seconds after its last round, at once when none is left, by the clean order home; first it turns away from the known AA for home_turn seconds (0: straight home). home_after_round 0: as until 30 Dec 2026
        SeadWait = N("sead_wait", 40f, 0f, 600f),                   // so long a strike plane waits for its SEAD plane, then it goes home
        SeadFireFar = N("sead_fire_far", 0f, 0f, 10000f),          // a SEAD plane stays this far from every long-range SAM we know, 200 inside the reach of its own missile at most, and turns back when it is 300 nearer; 0: 2,500, behind a strike 1,800 from its target
        // the fighters fight (Osama 28 Dec 2026: "if they get engaged by enemy planes they turn to engage?", "they just get shot at and don't react", "honestly it should be a bit more aggressive on the opener planes"; Virgil, NOTE193 and NOTE194)
        FighterFightsBack = N("fighter_fights_back", 0f, 0f, 1f),   // 1: a fighter that an enemy plane aims at, or that is within that plane's reach, flies at it at once and fires from as far as its own missiles go; not sent home for its health in that fight while it has missiles; 0: it goes on to its post
        FighterHomeHealth = N("fighter_home_health", 0.985f, 0f, 1f),   // a fighter under this share of health goes home, but not in such a fight, and under 0.985 never within 8 s after its last missile, which may still be in the air
        OpenFighterHold = N("open_fighter_hold", 1500f, -1000f, 5000f), OpenFighterChase = N("open_fighter_chase", -700f, -3000f, 5000f),   // the fighter of the opening, for 240 s or until an enemy long-range SAM is known: its post is so far behind the front line; it follows an enemy plane so far past it (below 0: short of it), never nearer to the enemy's spawn than open_heli_spawn_keep
        OpenFighterAttack = N("open_fighter_attack", 0f, 0f, 1f),   // 1: in that time it flies at every enemy plane it sees within 500 of its own reach; 0: only the radius of its post, 4,000
        FighterCruise = N("fighter_cruise", 0f, 0f, 1f),   // 1: a fighter flies out and waits without the afterburner, switches it on for a fight and for the way home, and goes home by the fuel it needs without it; 0: the afterburner is on out and home until a quarter of the tank
        FighterFightKeep = N("fighter_fight_keep", 0f, 0f, 10000f),   // in a fight that has begun a fighter of the opening, or one that dives, may come this near to the enemy's spawn, in place of open_heli_spawn_keep; 0: the same line as without a fight (PlaneRules.FightLine)
        // Osama 2 Jan 2027, 01:11 to 01:18: "he needs to be the one buying it DIRECTLY, not insisting", "actually we want to allocate half his money to direct buys and the other to the old system", "maybe that's a good starting balance" (Virgil V1111, V1118). Not his_buys_first: that one takes its share of what is
        // LEFT at every look, so 0.5 came to nearly all the ground money and most of the plane purse (28 and 29 Dec 2026: 7 % for planes), and it begins at second 60
        HisHalf = N("his_half", 0f, 0f, 1f),             // this share of every point that comes in, the opening money too, is the general's: his list first, in his order, nobody borrows from it (but his_half_lends_sam); the plane purse comes out of the staff's part. 0: as before
        HisHelped = N("his_half_helped", 1f, 0f, 1f),    // with his_half: 1 = the staff also buys from his list when its must-haves are done, as before (he ends with more than his share); 0 = the staff buys only its own things
        HisLendsSam = N("his_half_lends_sam", 0f, 0f, 1f),   // with his_half: 1 = for a long-range SAM that was lost the staff may borrow from his half, and his list waits until it is there, as without his_half; the first SAM, its escort and all else borrow nothing. 0 = nobody borrows (Virgil V1122: in 665b16d2 they beat him with helicopters on exactly that SAM)
        HisFirstNow = N("his_first_now", 0f, 0f, 1f),   // without his_half: 1 = what stands first on his list is what he buys next; 0 = as in 1.0.1: an older order that is still on the list is saved for first, up to 45 s (Virgil V1134, 1). With his_half it is always so
        NoBuyStaff = N("no_buy_staff", 0f, 0f, 1f),   // 1: no bot of the general buys a unit of AiBuy.NoBuy (Object 787 Gadyuka), not the staff and not from his list; 0: as before. bridge.py takes it out of the deck text he reads with its own number, no_buy
        LossesTold = N("losses_told", 0f, 0f, 1f),   // 1: the state says which of our units was killed by which of his in the last 90 s ("lost_to", LossBook); 0: it does not
        StaffLynx = N("staff_lynx_stopgap", 0f, 0f, 2f),   // 1: the Lynx AA vehicle and launcher of China count for nothing the staff must have (short-range AA with a group, a big gun) and the staff does not buy them for it; 2: the Lynx mortars too. His own lines stay. 0: as before (Osama 2 Jan 2027, AiCard.Lynx)
        FighterDive = N("fighter_dive", 0f, 0f, 2f),                // a fighter with a missile for planes flies at the nearest enemy plane the team sees, from any distance, up to open_fighter_chase past the front line, instead of waiting at its post. 0: no; 1: in that time of the opening; 2: the whole match
        OpenHeliHunt = N("open_heli_hunt", 0f, 0f, 1f), OpenHeliSpawnKeep = N("open_heli_spawn_keep", 4500f, 0f, 10000f),   // 1: in the first 150 s a fighter with a missile that locks helicopters goes for one, both at least so far from the enemy's spawn
        FighterSamKeep = N("fighter_sam_keep", 0f, 0f, 10000f);    // the place of a fighter is so far from every long-range SAM we know, and it breaks off when it gets 400 nearer; 0: no such rule. With its radar on such a SAM reaches 3 times its table range high, 2 times low
    // helicopters, and long-range SAMs that drive (Virgil, NOTE157 and NOTE162)
    internal static readonly Number
        AimReach = N("aim_reach", 1f, 1f, 3f),                     // "who aims at a plane": a long-range SAM counts up to so many times its table range. With its radar on it reaches 3 times high, 2 times low; 1 drops those that aim from further away
        HeliKeep = N("heli_keep", 700f, 0f, 5000f),                // a helicopter with air-to-air missiles: no nearer to a known ground enemy (900 at least to a short-range SAM), away at once when one is 150 nearer
        ScoutHeliMax = N("scout_heli_max", 100f, 0f, 100f),        // so many scout helicopters the staff buys for the team in a match; the general's own orders are not counted against it; 100: no limit
        BackLegSeconds = N("back_leg_seconds", 5f, 0f, 120f), BackLegFast = N("back_leg_fast_reverse", 30f, 0f, 200f),   // a damaged vehicle slower than so many km/h in reverse backs only for so many seconds, till its smoke is out, then turns and drives; a faster one 350 as before; 0 s: all 350
        SamSpace = N("sam_space", 0f, 0f, 3000f),                // LONG-RANGE SAMs only (AiUnit.LRSAM), never MANPADS, short-range missiles or SPAAGs: a new place is at least so far from every other long-range SAM of the team; 0: no such rule (CommanderSamSpace.cs)
        SamTurn = N("sam_turn", 0f, 0f, 5000f);                    // a long-range SAM on the road gets a new place at once when a known ground enemy is within so many units of its way or of its place, and does not set out for such a place; 0: no such rule
    // short-range AA that goes for a helicopter (CommanderScout.HuntHelo). 1 = 2 m
    internal static readonly Number
        HuntReachShare = N("hunt_reach_share", 0.85f, 0f, 1.5f),   // it stays where it is when the helicopter is within this share of its reach
        AaKeepVehicle = N("aa_keep_vehicle", 700f, 0f, 3000f), AaKeepFoot = N("aa_keep_foot", 450f, 0f, 3000f),   // no nearer to a known ground enemy than this
        HuntQuiet = N("hunt_quiet", 0f, 0f, 600f),                 // it goes back to its place when no helicopter was seen for so many seconds; 0: no such rule
        AaBehindVehicle = N("aa_behind_vehicle", 250f, 0f, 3000f), AaBehindFoot = N("aa_behind_foot", 120f, 0f, 3000f);   // its place: so far behind the middle of its group
    // light tanks are fire support, "not a proper tank" (Osama 27 Dec 2026, 23:1x; Virgil, NOTE150). Both 0 = like any tank
    internal static readonly Number
        LightSupport = N("light_support", 0f, 0f, 1f),             // 1: in an attack a light tank fires from 350 short of the zone, as IFVs behind tanks do, does not drive in, and does not make the IFVs stay back
        LightBacksOff = N("light_backs_off", 0f, 0f, 1f);          // 1: under fire that can kill it with the next hits it backs off as an IFV does; a tank above 70 % health fights on against one opponent
    // squads in buildings
    internal static readonly Number
        WatchCap = N("watch_cap", 0f, 0f, 50f),                    // no more anti-tank teams than this take a post on watch at one zone, all groups of the team together; those already there stay; 0: no cap
        ReconWithGroup = N("recon_with_group", 0f, 0f, 2f),       // so many recon squads of each group go with it, up to 150 behind its first line, instead of to a post on watch (CommanderRecon.cs); 0: all go to posts, as before
        LeaveInfantry = N("leave_infantry", 1f, 0f, 12f),       // so many units stay on a middle zone at the front when the group goes on, at most half of its squads: anti-tank teams first, then squads, also those that sit in its houses; 1: one unit, the cheapest squad on foot
        GoNow = N("go_now", 0f, 0f, 1f),   // 1: the word "go" in a "take" job counts: "now" = everything the group can move sets out at once, nothing is waited for and the code does not take it back; "gather" = it gathers until he says now; a number = so many seconds, then it goes. No word: as before
        HisWordRules = N("his_word_rules", 0f, 0f, 1f),   // 1: a job of his counts for any group at any time, and he may set a rule of the staff aside ("rules", AiWord.cs) and give direct orders by kind; for the whole team; 0: as before
        GeneralFirst = N("general_first", 0f, 0f, 60f),        // before the code takes a group off his order it asks him, and waits so many seconds for the answer; 0: it acts at once and tells him afterwards
        HoldStays = N("hold_stays", 0f, 0f, 1f),                 // 1: on a zone of ours the squads on foot stay and fight, whatever stands against them: no "beaten" for them, no waiting outside, and infantry left behind has no end at three times its strength; only "fall_back" of the general takes them out. 0: they fall back with the wave
        HoldHeal = N("hold_heal", 0f, 0f, 1f),                 // 1: hurt squads of a group that holds a zone of ours do not leave for a dump further off; a loaded truck is sent to their zone and they heal there; 0: they leave at retreat_health as all squads
        GuardStays = N("guard_stays", 0f, 0f, 1f),               // 1 (with leave_infantry 2 and more): that infantry does not go back to its group when its zone is no longer at the front, only when the group is there or on the zone nearest to it; 0: it follows its group wherever that is
        OwnZonesTold = N("own_zones_told", 0f, 0f, 1f),          // 1: his state says for every zone what of his groups stands within 250 units (500 m) of it (our_points_here) and which zone of his no group has as its job
        UnknownTold = N("unknown_told", 0f, 0f, 1f),             // 1: a zone that is not his, that nobody has looked at for 90 s and where nothing is known reads "unknown", not 0
        GuardWorth = N("guard_worth", 0f, 0f, 1000f),            // a group B, C or D on a quiet middle zone of ours leaves squads worth so much there, all others join the other group of its bot (CommanderGuard.cs); 0: counted only, with 150
        GuardReturns = N("guard_returns", 0f, 0f, 1f),           // 1 (with leave_infantry 2 and more): a hurt squad of that infantry goes back to its zone after the supply dump, by ride when it is over 1,000 away; 0: to its group
        GuardTime = N("guard_time", 180f, 0f, 3600f);              // a squad left behind keeps its building, or the way to it, this long before it is sent again
    // the general's questions, shells and groups (AiGeneral)
    internal static readonly Number
        ShellWait = N("shell_wait", 15f, 0f, 120f), FireWait = N("fire_wait", 60f, 0f, 600f), OneWait = N("one_wait", 180f, 0f, 3600f),
        // the attack goes by the shells (AiAdvance.cs, CommanderAdvance.cs). 1: the staff orders shells on the known enemy of a zone while a group of his drives to it, and a wave that is not out yet waits in cover for the impact, advance_wait seconds at
        // most, only when a gun can really fire in that time; 0: counted and logged, no order and no wait. advance_smoke 1: a mortar with smoke shells covers the last stretch, after the shells. advance_sight: so near to a known enemy counts as in sight
        AdvanceFire = N("advance_fire", 0f, 0f, 1f), AdvanceSmoke = N("advance_smoke", 0f, 0f, 1f), AdvanceWait = N("advance_wait", 90f, 0f, 180f), AdvanceSight = N("advance_sight", 500f, 100f, 1500f),
        // the smoke jobs of the mortars (CommanderSmoke.cs); both 0: only counted. little smoke: one short salvo for a job; push_wall 1: before an attack the same salvo may lie as a wall over two or more known positions (AiAdvance.Wall), 0 = one cloud and the wall is only counted; smoke_rounds: the salvo is cut after so many shells (0 = never): 3 is the short salvo of all but the CS-SM8 with 4; smoke_most salvos a minute for a bot (not the smoke before an attack); smoke_back_worth: vehicles under so many points get no cloud on their way back, 0 = all tanks and IFVs, the last smoke_keep shells of a mortar only for vehicles that go back
        RetreatMortarSmoke = N("retreat_mortar_smoke", 0f, 0f, 1f), AtgmSmoke = N("atgm_smoke", 0f, 0f, 1f), SmokeHit = N("smoke_hit", 0f, 0f, 1f),   // smoke_hit 1: smoke on a tank or IFV that an anti-tank missile has just hit, at once (CommanderHitSmoke.cs, Virgil V927)
        SmokeMost = N("smoke_most", 1f, 0f, 20f), SmokeRoundsEach = N("smoke_rounds", 3f, 0f, 10f), PushWall = N("push_wall", 0f, 0f, 1f), SmokeKeep = N("smoke_keep", 3f, 0f, 20f), SmokeBackWorth = N("smoke_back_worth", 0f, 0f, 1000f),
        StrongRatio = N("ask_strong", 2f, 0.1f, 20f), StuckAfter = N("ask_stuck", 120f, 10f, 3600f),   // he is asked when the enemy at a zone is so many times ours; when a group gathers for so many seconds
        OpenGroup = N("open_group", 0f, 0f, 5000f),        // until open_until a bot may have two to four groups of so many points each, also from the first answer on, before anything is bought; 0 = one group, and later ones by group_worth
        OpenUntil = N("open_until", 300f, 0f, 3600f),
        EvenTold = N("even_told", 1f, 0f, 1f),             // 0: no event "uneven: ..." and no even_share in the state (one main effort in place of even shares, Osama 28 Dec 2026)
        BuyWeak = N("buy_weak", 1f, 0f, 2f),               // units nobody asked for join, when the bot has more than one group: 1 its group on the poorest contested zone; 2 its group on the zone most of the team goes to; 0 always A
        GuardRefused = N("guard_refused", 0f, 0f, 10f),     // so many times in a row A stays on its middle zone, and he is asked again, when the guard he orders for it is refused in the same answer; 0: A goes on and the zone is empty
        GuardJob = N("guard_job", 0f, 0f, 1f),             // 1: a group without tanks and IFVs that holds a middle zone of ours gets no other job than "hold" there, or "hold" on the nearest zone that is not on our side while another group of ours has a job on its own; 0: any job
        TankThreatBack = N("tank_threat_back", 0f, 0f, 1f),    // 1: a tank or IFV under tank_threat_health, or hit in the last 10 s, smokes and backs into cover as soon as a weapon that goes through its armour aims at it, and starts its way to the repair into cover too; 0: only when it is outgunned, and 350 straight back
        TankThreatHealth = N("tank_threat_health", 0.7f, 0f, 1f),
        UnitLimits = N("unit_limits", 1f, 0f, 2f),       // on (Osama 29 Dec 2026, 23:04: "can we just,.... add this please"; match 466b8ee6 had 21 kinds of units over the limit). 1: the general's bots bring of one unit no more than a deck holds (CommanderLimits.cs); 2: the ordinary bots too; 0: nobody
        SightRepair = N("sight_repair", 1f, 0f, 1f),   // 1: a side that is blind is mended (SightWatch.cs), in every bot match
        CapHome = N("cap_home", 0f, 0f, 1f),               // 1: a unit leaves at once for each zone on our side that is nobody's, the dearest zone first; a vehicle before a squad on foot, also a ride with its squad; one that gets no nearer is replaced; he is told when nobody goes. 0: as before 28 Dec 2026
        LaneJoin = N("lane_join", 0f, 0f, 1f),             // 1: a tank or IFV the staff bought, or that comes back from the repair, joins the group of its bot whose zone is in the lane where it stands; no such group: as today. Never out of B, C or D, which have the units he named, never into a small guard of his, and not when he bought it himself
        LaneRepair = N("lane_repair", 0f, 0f, 1f),         // 1: repair at the nearest dump of its own lane when that is at most 2 km further than the nearest of all; else the nearest, as today
        LanesTold = N("lanes_told", 0f, 0f, 1f),           // 1: "lane" and "lane_order" of each zone and "lane" of each group in the state (AiOps.Lanes). The bridge must know the fields first
        ScoreTold = N("score_told", 0f, 0f, 1f),           // 1: "score" in the state: both scores, the round, the seconds to the next payout, what the zones pay. The bridge must know the field first
        RefundRate = N("refund_rate", 0f, 0f, 1f),         // 1: refund_per_minute in the state of each bot, the points a minute that sold planes bring now (Lateralus 28 Dec 2026); 0: only refund_coming, the sum still to come. The bridge must know the field first
        SplitMoves = N("split_moves", 0f, 0f, 1f),         // 1: a new group is counted by the units that can really change group now (no teams on watch, nobody in a fight or in repair), and what A keeps includes its squads in houses; 0: all units of A at their mean price
        SplitWatch = N("split_watch", 0f, 0f, 1f),         // 1: anti-tank teams on watch at the zone a new group is for may join it, they stay in their houses; 0: teams on watch never change group
        GroupWorth = N("group_worth", 500f, 0f, 5000f), GroupWeak = N("group_weak", 300f, 0f, 5000f), GroupWeakFor = N("group_weak_for", 60f, 0f, 3600f);   // a second group

    // limits that stood in the code as they are until 29 Dec 2026 (Virgil, V292); each default is that number. Seconds, or units (1 = 2 m)
    internal static readonly Number
        StandOffAt = N("stand_off_at", 950f, 300f, 2000f), WalkMost = N("walk_most", 1200f, 300f, 6000f), DismountAt = N("dismount_at", 1000f, 0f, 3000f),   // a group gathers so far from a zone with the enemy in it; a squad on foot walks so far to the zone; squads get out when an enemy is so near
        GroupWait = N("group_wait", 60f, 0f, 600f), SquadsWait = N("squads_wait", 60f, 0f, 600f), TanksRange = N("tanks_range_for", 150f, 0f, 600f),   // so long: a group waits for a second one, tanks for their squads, tanks fire from range while the squads go in
        TowBroken = N("tow_broken", 1f, 0f, 1f), TowWorth = N("tow_worth", 80f, 0f, 1000f), TowReach = N("tow_reach", 1500f, 100f, 6000f), TowFar = N("tow_far", 2500f, 100f, 9000f), TowClear = N("tow_clear", 900f, 0f, 4000f), TowFor = N("tow_for", 420f, 60f, 1800f), TowMost = N("tow_most", 1f, 0f, 5f),   // a free tank tows a vehicle with a red engine to the supply (dev builds, FATow.dll). On since it is there (Osama 29 Dec 2026: "towing should just be a feature that's just on all the time", "it's not something virgil needs to toggle"); 0 only if it goes wrong; the vehicle's least price, the tank's and the dump's greatest distance from it, no known enemy so near, seconds for all of it, so many at once for one bot
        SquadWatchWay = N("squad_watch_way", 0f, 0f, 1f), SquadForward = N("squad_forward", 0f, 0f, 200f), SquadOtherWay = N("squad_other_way", 0f, 0f, 600f), SquadKeepHouse = N("squad_keep_house", 0f, 0f, 1f),   // squads that run to and fro (AiSquad.cs, SquadNumbers): 1: a way to a post it was called back on is not taken again for 10 min; in an attack under fire the house nearest to the goal of those so much further than the nearest; so many seconds no leg the same way after one that was called back; it stays in its house in an attack till it lost this share of its health there. To try: 1, 30, 60, 0.15
        TellSentBack = N("tell_sent_back", 0f, 0f, 60f),   // he is told when so many different squads of a group that attacks were sent back by fire within 2 min, once every 2 min; 0: never
        SeenStays = N("seen_stays", 0f, 0f, 300f),   // squads seen in an attacked zone stay marks for the shells for so many seconds, and the whole group in the area goes in; they are never a reason to wait; 0: 75 s as before
        QuickMortarDeck = N("quick_mortar_deck", 0f, 0f, 1f),   // 1: a deck drawn for a bot of the general has a mortar with smoke shells that aims in 6 s or less, else it is drawn again. Counts only from the host's lobby on (StartNumbers.cs)
        TanksClockFirst = N("tanks_clock_first", 0f, 0f, 1f),   // 1: the 90 and 150 s that tanks stand at firing range run from the start of the wave, or from the order to this zone; 0: from its last reinforcement
        HisSaveFor = N("his_save_for", 0f, 0f, 300f),   // so many seconds the first thing on his list is saved for, from 45 s on with the staff's free money, never the plane purse; 0: 45 s and his own money only
        FiresMost = N("fires_per_answer", 3f, 0f, 8f),   // so many zones for shells in one answer; above 3 the bridge must let them through first, in the answer and in the state
        AnswerWait = N("answer_wait", 45f, 5f, 600f),   // a group decides for itself after so many seconds without an answer
        RepairedAt = N("repaired_at", 0.95f, 0.1f, 1f), HeliRetreat = N("heli_retreat_health", 0.5f, 0f, 0.94f), AaHeliRetreat = N("aa_heli_health", 0.85f, 0f, 1f), RearmAt = N("rearm_at", 30f, 0f, 90f), AaRearmAt = N("aa_rearm_at", 25f, 0f, 90f),   // back from the repair; helicopters to the repair; % of ammunition at which vehicles and MANPADS go back for more
        FightOver = N("fight_over", 8f, 1f, 600f), FighterIdle = N("fighter_idle", 75f, 5f, 600f), SeadTime = N("sead_time", 90f, 5f, 600f), PlaneIdle = N("plane_idle", 3f, 1f, 600f),   // home after so many seconds: a fighter after its fight, one that sees no enemy plane, a SEAD plane, a plane without a target
        StrikeEvery = N("strike_every", 100f, 0f, 3600f), FighterEvery = N("fighter_every", 240f, 0f, 3600f), FirstBombers = N("first_bombers", 180f, 0f, 3600f), FirstGuns = N("first_guns", 300f, 0f, 3600f),   // what the staff buys: a strike, a fighter for the team at most every so many seconds; no bombers, no big guns before
        SecondSam = N("second_sam", 600f, 0f, 7200f), ThirdSam = N("third_sam", 1200f, 0f, 7200f), SquadsMost = N("squads_most", 13f, 0f, 60f), SquadsPerTank = N("squads_per_tank", 2f, 0f, 10f), TruckEvery = N("truck_every", 45f, 5f, 3600f),
        GunApart = N("gun_apart", 0f, 0f, 1000f), GunSalvos = N("gun_salvos", 0f, 0f, 20f), GunMissions = N("gun_missions", 0f, 0f, 20f), GunDump = N("gun_dump", 0f, 0f, 1f),GunBack = N("gun_back", 0f, -1f, 1200f), WatchStands = N("watch_stands", 0f, 0f, 1f),   // gun_back (V970): a launcher or howitzer reverses on its way to the dump only when a known enemy is within so many units, -1 never, 0 as every vehicle (1,200). watch_stands 1: a trip has arrived, and the 60 s without repair run, only while it stands
        // where the guns stand (AiGuns.cs, Virgil V956): units between two launchers or howitzers of the team; a launcher, a howitzer changes its place after so many missions once the enemy has shown artillery; 1: one gun at a supply dump. 0: as until 1 Jan 2027
        LookZone = N("look_zone", 0f, 0f, 1f),   // 1: one scout of the team drives to a zone nobody has looked at (AiLook.cs, Virgil V920); 0: scouts drive only ahead of the groups
        ScoutKeep = N("scout_keep", 750f, 0f, 4000f), ScoutHeliKeep = N("scout_heli_keep", 950f, 0f, 4000f), AlertAt = N("air_alert_at", 2500f, 0f, 9000f), GunEvery = N("gun_every", 45f, 5f, 600f), MortarEvery = N("mortar_every", 25f, 5f, 600f), MissileWorth = N("missile_worth", 0f, 0f, 10f), LaunchSeen = N("launch_seen", 0f, 0f, 60f), GuessFor = N("guess_for", 0f, 0f, 600f), AtgmAnswer = N("atgm_answer", 0f, 0f, 1f), TargetIds = N("target_ids", 0f, 0f, 1f);   // the last four: CommanderMissiles.cs; missile_worth: an enemy missile squad counts so many times its points for guns and mortars, 0 and 1 = as before (AiMissiles.cs); a scout stays so far from known enemies; AA on the road sets up when a plane is so near; a gun, a mortar fires every so many seconds
    // Osama 29 Dec 2026, 00:16: "I do want to be able to tune it more server side" (Virgil, V292): every rule of the staff has a switch, rule_<name> (AiWord.cs has the names): 1 = as today, 0 = off for the general's team, "rule_repair@9" for bot 9 alone
    internal static readonly Dictionary<string, Number> Rules = WordRules.All.ToDictionary(r => r.name, r => N("rule_" + r.name, 1f, 0f, 1f));
    static readonly HashSet<string> told = new();
    internal static void Reset() { foreach (var n in All) { n.Value = n.Today; n.Bots.Clear(); } told.Clear(); }
    // no answer for 180 s (Virgil V472, 30 Dec 2026): a server that is gone must not leave a brake on, for example strike_every 3600. Every number has today's value until the next answer
    internal const float Silent = 180f;
    internal static void Drop(Action<string> log)
    {
        var l = All.Where(n => n.Value != n.Today || n.Bots.Count > 0).ToList(); if (l.Count == 0) return; foreach (var n in l) { n.Value = n.Today; n.Bots.Clear(); }
        log($"no answer for {Silent:0} s, back to today's values: " + string.Join(", ", l.Select(n => n.Name)));
    }
    // one number of an answer {"tune": {...}}, within its limits; null: no answer, not JSON, or the number is not in it
    internal static float? One(string answer, Number n)
    {
        if (string.IsNullOrEmpty(answer)) return null;
        try { using var d = JsonDocument.Parse(answer); return d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("tune", out var t) && t.ValueKind == JsonValueKind.Object && t.TryGetProperty(n.Name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double x) && double.IsFinite(x) ? (float)Math.Clamp(x, n.Lo, n.Hi) : null; }
        catch (JsonException) { return null; }
    }
    // a number known before the first answer; an answer without it puts today's value back, as in Read
    internal static void Begin(Number n, float value) { n.Value = value; if (value != n.Today) told.Add(n.Name); }
    // the "tune" of an answer. What came is the whole list: a name that is not in it has today's value, so an answer without "tune" puts all of them back. Logs a name when it comes for the first time and when its value changes
    internal static void Read(JsonElement answer, Action<string> log)
    {
        bool any = answer.TryGetProperty("tune", out var t) && t.ValueKind == JsonValueKind.Object; if (!any && told.Count == 0) return; var came = new Dictionary<string, float>(); var own = new Dictionary<(string name, int bot), float>(); var bad = new List<string>();
        if (any) foreach (var p in t.EnumerateObject())
        {
            int at = p.Name.IndexOf('@'), bot = 0; string name = at < 0 ? p.Name : p.Name[..at]; var n = All.FirstOrDefault(n => n.Name == name); if (n == null || at >= 0 && !int.TryParse(p.Name[(at + 1)..], out bot) || p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetDouble(out double v) || !double.IsFinite(v)) { if (told.Add("bad " + p.Name)) bad.Add(p.Name); continue; }
            float got = (float)Math.Clamp(v, n.Lo, n.Hi); if (at < 0) came[n.Name] = got; else own[(n.Name, bot)] = got; if (got != (float)v && told.Add("limit " + p.Name)) bad.Add(FormattableString.Invariant($"{p.Name} {v} is beyond its limits, {got} taken"));
        }
        var now = new List<string>(); foreach (var n in All) { float v = came.TryGetValue(n.Name, out float c) ? c : n.Today; bool first = came.ContainsKey(n.Name) && told.Add(n.Name); if (v != n.Value || first) now.Add(FormattableString.Invariant($"{n.Name}={v} (today {n.Today})")); n.Value = v;
            foreach (int b in n.Bots.Keys.Where(b => !own.ContainsKey((n.Name, b))).ToList()) { n.Bots.Remove(b); now.Add(FormattableString.Invariant($"{n.Name}@{b} as the others")); }
            foreach (var (k, o) in own.Where(o => o.Key.name == n.Name)) { if (n.Bots.TryGetValue(k.bot, out float had) && had == o) continue; n.Bots[k.bot] = o; now.Add(FormattableString.Invariant($"{n.Name}@{k.bot}={o} (today {n.Today})")); } }
        if (now.Count > 0) log("tune from the server: " + string.Join(", ", now)); if (bad.Count > 0) log("tune not taken as sent: " + string.Join("; ", bad));
    }
}
