// FA Commander: which behaviour which team has. Two teams run the same Commander: the ordinary Freedom Arrow bots, and the team an LLM leads (BattleGroup.Plus). They think apart (zones, push or hold, what to buy), their units
// should act the same. Until 28 Dec 2026 one switch, Plus, stood for every difference in 200 places. Lateralus: "propose a way to standardize the components/behaviors/logic we share", "in the long term we should always be checking
// for bringing LLM mode behaviors into the Freedom Arrow AI, and vice-versa".
// So: a new behaviour gets a line here and asks AiRules.Name.On(plus). Both teams get it unless there is a reason, which goes into its text. To bring one across: read its places, turn it on here, one small batch at a time, and look at a match.
// Plus itself is only asked for what cannot be without an LLM: his orders, his purchases, his groups, the numbers his server sends (AiTune.cs). tools/ai-sim/rules.py prints this list, and package.py stops a build when a place asks Plus for a behaviour.
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class AiRule
{
    public string Name = "", What = ""; public bool Regular, Llm; public string[] Needs = System.Array.Empty<string>();   // Needs: does nothing, or the wrong thing, without these
    internal bool On(bool llm) => llm ? Llm : Regular;
}
internal static class AiRules
{
    internal static readonly List<AiRule> All = new();
    static AiRule Llm(string name, string what, params string[] needs) => Add(name, what, false, true, needs);
    static AiRule Regular(string name, string what, params string[] needs) => Add(name, what, true, false, needs);
    static AiRule Both(string name, string what, params string[] needs) => Add(name, what, true, true, needs);
    static AiRule Off(string name, string what, params string[] needs) => Add(name, what, false, false, needs);
    static AiRule Add(string name, string what, bool regular, bool llm, string[] needs) { var r = new AiRule { Name = name, What = what, Regular = regular, Llm = llm, Needs = needs }; All.Add(r); return r; }

    // Osama 28 Dec 2026, "Yes just change it": supply and AA places of the ordinary bots for the LLM's team too; home spawn, AA alert, smoke and repair of the LLM's team for the ordinary bots too

    // ---- the plan of a battle group (AiOps) ----
    internal static readonly AiRule
        PushTogether = Regular("PushTogether", "two bots that took a zone together gather and attack the deeper one together; the LLM's groups have their own rule for two pushes on one zone"),
        HoldMiddle = Llm("HoldMiddle", "a middle zone of ours in danger comes before a new one, and the last group on it stays"),
        LeaveGuard = Llm("LeaveGuard", "one unit stays on a middle zone when the group goes on"),
        GuardIsInfantry = Llm("GuardIsInfantry", "that guard is infantry, anti-tank teams first, as many as the server says (leave_infantry), and it does not follow its group across the map (guard_stays); the ordinary bots have no guard at all yet", "LeaveGuard"),
        SmallGuard = Llm("SmallGuard", "a group on a quiet zone of ours leaves a small guard of squads, the others join the group that attacks; off until the server says guard_worth, before that it only counts; the ordinary bots have no second group"),
        GeneralFirst = Llm("GeneralFirst", "a group is asked about before the code takes it off its order: \"the commander listens to the general\"; off until the server says general_first; without a general there is nobody to ask"),
        HisFirstSaved = Llm("HisFirstSaved", "the first thing on the general's list is saved for longer, with the staff's free money; off until the server says his_save_for; without a general there is no list"),
        HisBuysFirst = Llm("HisBuysFirst", "the general's purchases come before the staff's, as far as the server says (his_buys_first); without a general there is no list"),
        NoBuyList = Llm("NoBuyList", "units that only look like tanks are not bought, neither by the staff nor from the general's list (AiBuy.NoBuy: Object 787 Gadyuka); off until the server says no_buy_staff; the ordinary bots buy them as before"),
        HisHalf = Llm("HisHalf", "a share of every point the bot gets, from the first second on, is the general's own: his list is bought from it at once, in his order; the rest is the staff's; off until the server says his_half; without a general there is no list"),
        HisBuysAlways = Llm("HisBuysAlways", "what the general names is bought, from all the money and before anything the staff wants, no rule of the staff refuses it; off until the server says his_buys_always 1; without a general there is no list", "HisBuysFirst"),
        HisWordGo = Llm("HisWordGo", "a job with the word go: now, or gather, is carried out as he says, not weighed; off until the server says go_now 1; the ordinary bots have nobody who could say it", "GeneralFirst"),
        HisWordRules = Llm("HisWordRules", "a rule of the staff that the general sets aside does not act on the units he names, for the time he says (AiWord.cs); off until the server says his_word_rules 1; the ordinary bots have nobody who could say it"),
        HoldersHealThere = Llm("HoldersHealThere", "squads that hold a zone of ours heal in it, a supply truck comes to them; off until the server says hold_heal 1. For the ordinary bots Lateralus decides"),
        HoldersStay = Llm("HoldersStay", "squads on foot hold a zone of ours to the end, the vehicles still fall back behind it; off until the server says hold_stays 1. For the ordinary bots Lateralus decides"),
        OneGroupPerIntruder = Llm("OneGroupPerIntruder", "a small intruder at home gets one group, not two"),
        OwnSides = Llm("OwnSides", "two groups on one zone attack it from different sides"),
        EnemyOfThisZone = Llm("EnemyOfThisZone", "an enemy nearer to another zone does not count against this one"),
        CampOnZone = Llm("CampOnZone", "a group gathers on a zone of ours near its target"),
        NobodyAlone = Llm("NobodyAlone", "no unit attacks alone, the last one of a wave goes back"),
        OpeningRace = Llm("OpeningRace", "in the first minutes nobody waits for the group on the way to a free zone"),
        TanksWaitForSquads = Llm("TanksWaitForSquads", "tanks do not attack without their squads, and fire from range while the squads go in"),
        SpreadOut = Llm("SpreadOut", "every unit has its own place at the gathering point, vehicles attack in a line");

    // ---- buying (AiBuy, AiDeck) ----
    internal static readonly AiRule
        BuyingLean = Regular("BuyingLean", "more tanks and IFVs in attack, more infantry in defence; the LLM sets his own mix"),
        BuyingPicture = Llm("BuyingPicture", "what the buying rules know about targets, guns and planes of the team"),
        SpecialLoadouts = Llm("SpecialLoadouts", "loadouts made for the LLM's team: air-to-air missiles, guided bombs, tank variants"),
        ArmourDecks = Llm("ArmourDecks", "decks with heavy tanks are drawn more often"),
        TankShare = Llm("TankShare", "at least a quarter of the ground army is tanks"),
        LightTanksSupport = Llm("LightTanksSupport", "light tanks count as fire support, not as tanks"),
        SquadShare = Llm("SquadShare", "two squads for a tank, riflemen before engineers and weapon teams"),
        UnitLimits = Llm("UnitLimits", "of one unit no more than a player's deck holds, what comes home is free again (Osama 29 Dec 2026); the ordinary bots are limited only by their points (Lateralus 17 Dec 2026) until the server says unit_limits 2"),
        CannonRides = Llm("CannonRides", "squads ride vehicles with an autocannon"),
        AtTeamPerZone = Llm("AtTeamPerZone", "an anti-tank team for each zone a group goes to", "BuyingPicture"),
        ScoutsAhead = Llm("ScoutsAhead", "a recon vehicle and a recon helicopter are bought and drive ahead", "BuyingPicture"),
        LookZone = Llm("LookZone", "one recon vehicle of the team drives to a zone nobody has looked at for 10 minutes and no group goes to, when another scout stays with the groups (AiLook.cs); off until the server says look_zone 1. For the ordinary bots Lateralus decides", "ScoutsAhead"),
        AaHelis = Llm("AaHelis", "a helicopter with air-to-air missiles from the start"),
        FrontAa = Llm("FrontAa", "short-range AA and MANPADS go with the groups"),
        SamGuard = Llm("SamGuard", "every long-range SAM gets a guard, also in a deck without AA that stops missiles"),
        SupportAfterOpener = Llm("SupportAfterOpener", "supply, SAM guard and short-range AA after the opener, a truck at once when nothing is left"),
        MustHavesFirst = Llm("MustHavesFirst", "what a bot must have goes before what it saves for"),
        Gunships = Llm("Gunships", "an attack helicopter against a mass of armour", "BuyingPicture"),
        Artillery = Llm("Artillery", "a mortar for each bot, guns against masses, fire missions", "BuyingPicture"),
        GunsApart = Llm("GunsApart", "launchers and howitzers of the team stand apart, change their place after firing and do not share a supply dump (AiGuns.cs); off until the server says gun_apart, gun_salvos, gun_missions, gun_dump. The ordinary bots place their artillery by the rule of their lane", "Artillery"),
        WatchStands = Llm("WatchStands", "a vehicle or squad on its way to the repair has arrived when it stands near the dump, and the 60 s without any repair run only while it stands; until then a gun that started beside its dump was sent back empty while it still reversed away from it. Off until the server says watch_stands 1. For the ordinary bots Lateralus decides"),
        AirPurse = Llm("AirPurse", "a fixed share of the income (air_share) and all refunds of planes can only be spent on planes (Osama 29 Dec 2026)", "PlaneBudget"),
        PlaneBudget = Llm("PlaneBudget", "planes from a budget of their own, better ones, one fighter for the team", "BuyingPicture", "PlaneRuns"),
        FighterFights = Llm("FighterFights", "a fighter turns on the enemy plane that shoots at it; off until the server says fighter_fights_back 1; with fighter_dive it flies at every enemy plane the team sees. The fighters of the ordinary bots attack within the radius of their patrol order", "PlaneRuns"),
        FighterCruise = Llm("FighterCruise", "a fighter flies out and waits without the afterburner and switches it on for a fight; off until the server says fighter_cruise 1. The ordinary bots' patrols switch it off at half a tank", "PlaneRuns"),
        BoldOpening = Llm("BoldOpening", "the fighter of the opening holds further forward, follows further and attacks on sight, by the numbers of the server; the ordinary bots buy no fighter in the opening", "PlaneRuns"),
        OpeningHeliHunt = Llm("OpeningHeliHunt", "in the opening a fighter with a missile for helicopters hunts one, away from the enemy's spawn; off until the server says open_heli_hunt 1", "PlaneRuns"),
        BestOpeningFighter = Llm("BestOpeningFighter", "the fighter of the opening is a stealth plane or one with the longest missiles, and fires from as far as they reach; off until the server says open_fighter 1. The ordinary bots buy no fighter in the opening", "PlaneBudget");

    // ---- anti-air ----
    internal static readonly AiRule
        EscortInFront = Both("EscortInFront", "the SPAAG stands 160 m in front of the long-range SAM"),
        AaClearOfBuildings = Both("AaClearOfBuildings", "parked AA stands 150 m from every building"),
        SamBehindArmy = Llm("SamBehindArmy", "a long-range SAM stands behind a group, not behind the front line"),
        SamSpace = Llm("SamSpace", "a long-range SAM stands sam_space from the others of the team, along the front, and one that no group needs covers the guns, the dump or a zone of ours behind the front; off until the server says sam_space. For the ordinary bots Lateralus decides", "SamBehindArmy"),
        DumpBehindSam = Llm("DumpBehindSam", "the supply dump is right behind the long-range SAM", "SamBehindArmy"),
        AirAlert = Both("AirAlert", "AA on the road stops and sets up when an enemy plane is seen; MANPADS squads get out of their ride only where FrontAa takes them on again"),
        AaRearm = Llm("AaRearm", "MANPADS and AA without a radar go to re-arm");

    // ---- supply, repair, cover for vehicles ----
    internal static readonly AiRule
        SupplyByNeed = Both("SupplyByNeed", "vehicles with supply go to anti-tank teams out of missiles, then damaged squads, then others"),
        RideBehindBuilding = Off("RideBehindBuilding", "a squad's own ride parks behind its building; SupplyByNeed took its place on 28 Dec 2026, never both for one team"),
        SmokeAndRepair = Both("SmokeAndRepair", "smoke and back to repair at 60 % health, squads get out first"),
        BackLeg = Both("BackLeg", "a damaged vehicle that is slow in reverse backs only 5 s, till its smoke is out, then turns and drives to the dump; one with 30 km/h or more backs 350 as before (back_leg_seconds, back_leg_fast_reverse)"),
        RepairWatch = Both("RepairWatch", "a damaged vehicle on its way to the repair that comes nearer to an enemy and not to its dump gets all orders taken and a plain drive to the dump; no backward leg into water"),
        DepotTrips = Llm("DepotTrips", "a unit that stands still on its way to the dump is sent again, to a dump that has enough"),
        SaveVehicles = Llm("SaveVehicles", "a vehicle under deadly fire backs into cover"),
        KeepTanks = Llm("KeepTanks", "vehicles keep out of the reach of known anti-tank weapons; test switch, off", "SaveVehicles");

    // ---- squads and their rides ----
    internal static readonly AiRule
        SquadMinds = Llm("SquadMinds", "every move of a squad is decided in one place, from cover to cover (AiSquad.cs)", "RealCover", "LeaveGroupDrive"),
        RealCover = Llm("RealCover", "only buildings with room and real woods count as cover"),
        LeaveGroupDrive = Llm("LeaveGroupDrive", "a unit with a new order leaves the group drive it was in"),
        TellSentBack = Llm("TellSentBack", "the general is told when many squads of an attack are sent back by fire, how near the enemy is and whether a tank is with them; off until the server says tell_sent_back; without a general there is nobody to tell", "SquadMinds"),
        SquadWays = Llm("SquadWays", "a squad does not run to and fro before a zone: no way twice, cover nearer to the goal, it stays in its house in an attack; off until the server says squad_watch_way, squad_forward, squad_other_way, squad_keep_house", "SquadMinds"),
        CreepForward = Llm("CreepForward", "squads go ahead of the gathering group and look, squads left behind move up", "SquadMinds"),
        WatchPosts = Llm("WatchPosts", "anti-tank teams choose the building by what they see from it", "SquadMinds"),
        ReconWithGroup = Llm("ReconWithGroup", "one or two recon squads of each group stay close behind its first line and move with it; how many is a number, recon_with_group, 0 at first (Virgil V458); recon squads of the ordinary bots go to a post on watch", "SquadMinds"),
        GarrisonStays = Llm("GarrisonStays", "a squad left behind keeps its building for 3 minutes"),
        HoldLine = Llm("HoldLine", "units that hold a zone stand in a line towards the enemy", "SquadMinds"),
        Press = Llm("Press", "squads push on into the buildings of an enemy position", "SquadMinds"),
        EarlyDismount = Llm("EarlyDismount", "squads get out before contact, not under fire"),
        RidesFollowWave = Llm("RidesFollowWave", "empty rides follow the wave"),
        RideBack = Llm("RideBack", "rides fetch squads left behind, spare rides are sold"),
        Raids = Llm("Raids", "a raid without its ride ends when it is too far to walk, its squads stay there");

    // ---- the rest ----
    internal static readonly AiRule
        PlaneHomeClean = Llm("PlaneHomeClean", "a plane sent home loses every order it holds and gets a move home with radius 0 before the return, and it holds its fire on the way, ordered again after 5 s when it fired or came no nearer (Virgil V444); the ordinary bots have the move with radius 0, the rest is Lateralus's decision", "PlaneRuns"),
        StrikeBehindMate = Llm("StrikeBehindMate", "a bot without a SEAD plane buys a strike plane while one of another bot is up; off until the server says so, strike_behind_mate (Virgil V493); the ordinary bots buy none then", "AirPurse"),
        SeadGroups = Llm("SeadGroups", "SEAD planes start in groups by match time, one, from 10:00 two, from 25:00 three (sead_two_at, sead_three_at), never fewer for lack of money, the strike plane behind them; the ordinary bots buy one", "AirPurse"),
        PlaneRuns = Llm("PlaneRuns", "planes fly one attack and go home, at the first damage too (CommanderPlanes.cs)"),
        StrikeNoTargetHome = Regular("StrikeNoTargetHome", "a strike plane without a target for 10 s goes home and is sold, but never during an attack, fighters and SEAD planes stay on patrol; the LLM's team has it in PlaneRuns, after 6 s"),
        HurtBomberDrops = Both("HurtBomberDrops", "a plane under 70 % health on a bombing run drops before it goes home, however long the way; in the LLM's team only once it is near enough to finish (strike_commit), before that the first damage sends it home"),
        GroundHome = Both("GroundHome", "home is a ground spawn; without it a bot takes the first spawn point of the file, for Alpha on 3v3 Dam and 3v3 Baltiisk the one for planes"),
        SpawnNearGroup = Llm("SpawnNearGroup", "a unit spawns near the zone of the group it is bought for"),
        SquadsKnown = Llm("SquadsKnown", "a purchase is taken over when the vehicle and all its squads are there, a squad that was missed is taken in"),
        TankThreatBack = Llm("TankThreatBack", "a hurt tank or IFV backs into cover, with smoke, when a weapon that can kill it aims at it; off until the server says tank_threat_back 1. For the ordinary bots Lateralus decides", "SaveVehicles"),
        MortarSmoke = Llm("MortarSmoke", "a mortar lays smoke on the enemy that can hurt a vehicle going back, or on that vehicle, and on known anti-tank teams; off until the server says retreat_mortar_smoke 1 and atgm_smoke 1, before that it only counts. For the ordinary bots Lateralus decides", "Artillery"),
        HitSmoke = Llm("HitSmoke", "a mortar lays smoke on a tank or IFV that an anti-tank missile has just hit, also where it died when others of ours are near (AiHitSmoke.cs); off until the server says smoke_hit 1, before that it only counts. For the ordinary bots Lateralus decides", "MortarSmoke"),
        TanksClockFirst = Llm("TanksClockFirst", "tanks stand at firing range 150 s from the start of the wave, not from its last reinforcement; off until the server says tanks_clock_first", "TanksWaitForSquads"),
        QuickMortarDeck = Llm("QuickMortarDeck", "a deck drawn for a bot has a quick mortar with smoke shells, else it is drawn again; off until the server says quick_mortar_deck. For the ordinary bots Lateralus decides"),
        MissileWorth = Llm("MissileWorth", "an enemy missile squad counts several times its points when guns and mortars choose a target, and a mortar takes one that has a vehicle of ours in its reach first; off until the server says missile_worth, before that it only counts. For the ordinary bots Lateralus decides", "Artillery"),
        LaunchSeen = Llm("LaunchSeen", "an enemy squad that fires an anti-tank missile at us counts as seen for some seconds, for the tubes, the smoke and the picture, then its place is a guess; off until the server says launch_seen and guess_for, before that it only counts. For the ordinary bots Lateralus decides"),
        AtgmAnswer = Llm("AtgmAnswer", "every known enemy missile squad gets smoke on it and explosive shells at once, from two tubes when two are loaded; off until the server says atgm_answer 1, before that it only counts. For the ordinary bots Lateralus decides", "MortarSmoke"),
        LossesTold = Llm("LossesTold", "the general is told what killed each of our units in the last 90 s, by name, from how far; off until the server says losses_told 1 (only the general reads it)"),
        LynxStopgap = Llm("LynxStopgap", "the Chinese Lynx vehicles do not count as the short-range AA, the big gun or the mortar a bot must have; off until the server says staff_lynx_stopgap 1 (AA and launcher) or 2 (the mortars too)"),
        TargetIds = Llm("TargetIds", "the general is told up to eight known enemy places by name, missile squads first, with their reach and his vehicles inside it, and may send the guns to one of them; off until the server says target_ids 1 (only the general gives such orders)"),
        SeenStays = Llm("SeenStays", "squads seen in a zone stay marks for the shells after they are out of sight, and the whole group in the area goes in; off until the server says seen_stays", "Artillery"),
        ShellsFirst = Llm("ShellsFirst", "an attack is prepared: shells while the group drives, smoke on the last stretch, the wave waits for the impact only; off until the server says advance_fire 1, before that it only counts. For the ordinary bots Lateralus decides", "Artillery"),
        OwnLane = Llm("OwnLane", "new and repaired tanks and IFVs join the group in their own lane, and units repair in it, as far as the server says (lane_join, lane_repair); an order of the general always wins"),
        TowBroken = Llm("TowBroken", "a tank tows a vehicle with a red engine to the supply, always on, dev builds only. For the ordinary bots Lateralus decides"),
        CapHome = Llm("CapHome", "every empty zone on our side gets a unit at once, the dearest first, no squad on foot across the map; off until the server says cap_home 1. For the ordinary bots Lateralus decides", "RearZoneCaps"),
        RearZoneCaps = Llm("RearZoneCaps", "the nearest vehicle of the team takes a zone at home, and is told again when it stands still");

    internal static string Line(bool llm) => string.Join(", ", All.Where(r => r.On(llm)).Select(r => r.Name));
}
