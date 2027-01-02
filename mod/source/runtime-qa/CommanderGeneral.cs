// FA Commander: the LLM general in a real match (Osama 22 Dec 2026). The brain: AiGeneral.cs. Only on a "vs AI ChatGPT" map (the side
// without players) or in an offline test match (flag file UserData/FACommander-offline-test.flag, no network) whose flag file names the side: "llm=Alpha". When the server does not answer, the groups decide for themselves.
// Online it asks our matchmaking server (hub Program.cs /ai/general -> tools/ai-general/bridge.py --public); an offline test asks the bridge through an SSH tunnel on this
// PC's port 8977. No key and no model is in the mod.
using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Client.Ecs.AI;
using Il2CppBrokenArrow.Client.Ecs.AI.Systems;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.ScriptEngine.Nodes.Spawn;
using Il2CppBrokenArrow.MissionEditor.Inspector;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.SpawnPoint;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Role = FreedomArrow.AiRole;
using System.Net.Http;
namespace FreedomArrow;

internal static partial class Commander
{
    // "enemy_income=1.5" in the flag file of an offline test: every bot of the side the general does NOT play gets that many times the flat income (Osama 25 Dec 2026 11:52: "I want him to fight AI that has 1.5x income. He should be able
    // to beat it"). Starting points and K/D income stay. Read by FlatEconomy.cs; 1 on every map and in every build for players
    static float enemyIncome = 1f; static string enemyIncomeSide = "";
    internal static float TestIncome(Il2CppNetworkCommon.Enums.TeamSide side, bool bot) => enemyIncome != 1f && offlineTest && bot && side.ToString() == enemyIncomeSide ? enemyIncome : 1f;
    // the income factor of the general's side on a "vs AI ChatGPT" map: the server's number (Tune.IncomeFactor) on the PC that asks the general, in that match only; VsAiLobby.GptIncome on every other PC. The bots buy with the points of the host's PC,
    // points of a bot are never sent (10347271: 0 on the host, 6,640 for each bot on the guests), so the PCs do not have to agree
    internal static bool Pays(IntPtr session) => llm != null && gptSession != IntPtr.Zero && gptSession == session;   // this PC asks the general and pays his bots
    static IntPtr gptSession; internal static float GptIncome(IntPtr session) => llm != null && gptSession != IntPtr.Zero && gptSession == session ? Tune.IncomeFactor.Value : VsAiLobby.GptIncome;
    static List<EnemyUnit> samsKnown = new();   // the long-range SAMs the general's side knows of, with their last place (CommanderPlanes.SamHolds)
    static AiGeneral llm; static string llmSide = "", llmMatch = ""; static float llmAt; static int llmErrors; static bool llmScored, llmOver; static HttpClient llmHttp;
    internal static string AiRoot => (RankedMenu.TestHub ? RankedMenu.TestHubRoot : FaSite.Root + "/hubs") + "/ai";   // Osama 23 Dec 2026: any host; the key stays on the server
    // flag: the offline test's flag file; gptSide: the side ChatGPT plays on a "vs AI ChatGPT" map, "" on every other map
    static void GeneralReset(string flag, string gptSide, IntPtr session)
    {
        llm = null; gptSession = gptSide != "" ? session : IntPtr.Zero; askAi = null; Tune.Reset(); samsKnown = new(); samHeld.Clear(); DirectReset(); askDirect = null; SpotsReset(); newPicture = !(offlineTest && (flag ?? "").Contains(", old picture")); OfficersReset(flag); readyDone = false; autoReady = (flag ?? "").Contains("ready"); llmErrors = 0; llmScored = llmOver = false; llmAt = 0f; if (Runtime.BuildCommit != "") MelonLoader.MelonLogger.Msg($"FA_BUILD {Runtime.BuildCommit}"); var m = System.Text.RegularExpressions.Regex.Match(flag ?? "", @"llm=(\w+)"); llmSide = gptSide != "" ? gptSide : offlineTest && m.Success ? m.Groups[1].Value : "";
        enemyIncome = 1f; enemyIncomeSide = ""; var income = System.Text.RegularExpressions.Regex.Match(flag ?? "", @"enemy_income=(\d+(?:\.\d+)?)");
        if (offlineTest && llmSide != "" && income.Success && float.TryParse(income.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float times) && times is >= 0.5f and <= 5f)
        {
            enemyIncome = times; enemyIncomeSide = llmSide == "Alpha" ? "Bravo" : "Alpha";
            MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FA_TEST_INCOME offline test: every bot of {enemyIncomeSide} gets {enemyIncome} x the flat income, {llmSide} (the general) 1 x; starting points and K/D income as always"));
        }
        if (llmSide == "") return; llmMatch = "game-" + (offlineTest ? DateTime.Now.ToString("yyyyMMdd-HHmmss") : Guid.NewGuid().ToString()); llmHttp ??= FaSite.Http(TimeSpan.FromSeconds(130));
        var http = llmHttp; string match = llmMatch;
        Func<string> root = () => offlineTest ? "http://127.0.0.1:8977" : AiRoot;   // asked each time: the address can change in a match (FaSite)
        if (gptSide != "") Tune.Begin(Tune.IncomeFactor, StartNumbers.Income);
        askAi = async (level, state) =>
        {
            var a = await http.PostAsync($"{root()}/{level}/{match}", new StringContent(state)).ConfigureAwait(false); string t = await a.Content.ReadAsStringAsync().ConfigureAwait(false);
            return a.IsSuccessStatusCode ? t : throw new Exception(t);
        };
        // the short question of the direct orders: 2 s, then it is dropped and never asked again
        askDirect = async body =>
        {
            using var stop = new System.Threading.CancellationTokenSource(2000); var a = await http.PostAsync($"{root()}/direct/{match}", new StringContent(body), stop.Token).ConfigureAwait(false); string t = await a.Content.ReadAsStringAsync(stop.Token).ConfigureAwait(false); return a.IsSuccessStatusCode ? t : throw new Exception(t);
        };
        if (AiGeneral.Build == 0) try { using var file = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "UserData", "FreedomArrow", "pla-build.json"))); AiGeneral.Build = file.RootElement.GetProperty("build").GetInt32(); } catch (Exception x) { Log("build number not readable, the server is not told: " + x.Message); }
        llm = new AiGeneral(askAi, s => MelonLoader.MelonLogger.Msg("FA_GENERAL " + s)) { Income = gptSide != "" ? Tune.IncomeFactor.Value * FreedomArrow.Conquest.Prototype.TeamBonus(gptSide) : 1f, IncomeNow = gptSide != "" ? () => GptIncome(session) * FreedomArrow.Conquest.Prototype.TeamBonus(gptSide) : null, Start = gptSide != "" ? FreedomArrow.Conquest.Prototype.GptStartPaid * FreedomArrow.Conquest.Prototype.TeamBonus(gptSide) : 1f, Unlooked = offlineTest && (flag ?? "").Contains(", unknown zones"), OwnZones = offlineTest && (flag ?? "").Contains(", own zones"), EnemyIncome = enemyIncome, Split = !offlineTest || (flag ?? "").Contains(", split rule"), Free = !(offlineTest && (flag ?? "").Contains(", locks")) };   // the general decides, in every match; the locks only when an offline test asks for them (Osama's dev build of 24 Dec 2026; played in 25 test matches since g78, the locks once)
        MelonLoader.MelonLogger.Msg($"FA_GENERAL on for {llmSide} ({(gptSide != "" ? "vs AI DeepSeek map" : "offline test")}), up to four groups per bot, {(llm.Free ? "the general decides" : "with the locks")}, match {llmMatch}, {(llm.Unlooked ? "a zone nobody has looked at is unknown, " : "")}{(llm.OwnZones ? "what stands in a zone of ours is told, " : "")}{(newPicture ? "with the memory of what was spotted" : "old picture: the last 75 s")}{(llm.Split ? ", one group a bot until it is strong enough for two" : "")}");
    }
    // Ready check (Osama 22 Dec 2026: "just add a ready check to skip deployment phase"): in a watched test match (flag file with "ready") the deployment
    // ends as soon as the general has sent its opening orders, as the online READY button does it (DeployReady.cs: the session's pause is released; the script's
    // own unpause at 3:00 then does nothing). Offline LLM tests only.
    static bool readyDone, autoReady;
    static void ReadyCheck(GameSessionContext session)
    {
        if (llm == null || !offlineTest || !llm.Ready || !autoReady) return;
        if (!readyDone) { readyDone = true; Log("ready check: the general has its opening plan, deployment ends now"); }
        FreedomArrow.Conquest.Prototype.SkipSetup(); session.IsPaused = false;   // every second until the battle runs
    }
    // the bot's planes out now: with a job, and on their way home
    static Dictionary<string, int> InTheAir(Bot b)
    {
        var up = b.Units.Where(k => k.Value == Role.Air).Select(k => k.Key).ToList(); var home = b.Forces.Where(f => f.Home).SelectMany(f => f.Units).ToHashSet(); int N(HashSet<int> of) => up.Count(u => of.Contains(u) && !home.Contains(u));
        return new() { ["SEAD"] = N(b.SeadPlanes), ["strike"] = N(b.StrikePlanes), ["fighter"] = N(b.CoverPlanes), ["going_home"] = up.Count(home.Contains) };
    }
    static string KindName(Seen e) => e.Role switch { AiUnit.Tank => "tank", AiUnit.IFV => "IFV", AiUnit.APC or AiUnit.LSV or AiUnit.CargoTruck => "transport", AiUnit.LRSAM => "long-range SAM", AiUnit.SRSAM or AiUnit.AAInf => "AA", AiUnit.ATGMInf => "anti-tank team", AiUnit.MLRS or AiUnit.Mortar or AiUnit.Artillery => "artillery", _ => e.Type == 2 ? "infantry" : e.Type == 8 ? "helicopter" : "vehicle" };
    // age below 0: the deployment pause
    static void General(EcsEventBus bus, float now, float age)
    {
        if (llm == null || llmErrors > 5 || now - llmAt < 1f || zones == null || zones.Length == 0) return; llmAt = now;
        // The match is decided: he is not asked any more. A host stayed in a won match and the server answered 219 questions there in 43 minutes (Virgil V623, 31 Dec 2026). Only after the score of THIS match was seen
        // running: his first question comes in the deployment, before the match has a score of its own, and a finished one of the match before could still be there (Virgil V625)
        if (!llmScored) llmScored = Conquest.Prototype.ScoreNow() != null;
        else if (Conquest.Prototype.ScoringOver) { if (!llmOver) { llmOver = true; MelonLoader.MelonLogger.Msg($"FA_GENERAL {llmSide}: the match is over, no more questions ({llm.Calls} asked)"); } return; }
        try
        {
            var team = bots.Where(b => b.Side == llmSide).ToList(); if (team.Count == 0) return; var a = team[0]; var groups = Groups(a); var oz = OpsZones(a, zones, zones.Where(z => RearZone(a, z, groups)).ToList());
            foreach (var z in oz) { var o = zones.First(q => q != null && q.Data != null && q.Data.UID == z.Id); (z.Forest, z.Town) = GroundOf(o); if (newPicture) z.Radius = RadiusOf(o); }
            var names = zones.Where(z => z != null && z.Data != null).ToDictionary(z => z.Data.UID, z => z.Data.HUDText ?? z.Data.UID.ToString());
            var l = team.Select(b =>
            {
                var g = new GeneralBot { Bot = b.Uid, DeckName = b.Deck, Specs = b.Specs, Refund = PlaneSale.Coming(b.Uid), RefundRate = PlaneSale.PerMinute(b.P), Air = InTheAir(b), Army = b.Army, Money = bus.Gameplay.GetMoney.Invoke(b.Uid), Buy = b.Plan, Deck = age < 20f ? AiGeneral.DeckText(b.Cards, newPicture, LimitsOn(b) ? u => LimitOf(b, u).most : null) : "" };
                var ground = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).SelectMany(f => f.Units).ToHashSet(); var escorts = new Dictionary<int, int>(); foreach (var f in b.Forces) if (f.Front && f.Escorts >= 0) foreach (var u in f.Units) if (b.Units.GetValueOrDefault(u) == Role.AA) escorts[u] = f.Escorts;
                foreach (var (u, r) in b.Units) { if (r is Role.Transport or Role.Supply or Role.Other) continue; var p = b.LastPos.GetValueOrDefault(Aboard(u) && aboard.TryGetValue(u, out int c) && c != 0 ? c : u, b.Spawn); g.Units.Add(new GeneralUnit { Group = b.Army.Of(u), Kind = r, X = p.x, Z = p.z, Value = b.Value.GetValueOrDefault(u), Fights = ground.Contains(u), Escorts = escorts.GetValueOrDefault(u, -1) }); }
                return g;
            }).ToList();
            llm.Spawn = (a.Spawn.x, a.Spawn.z); llm.EnemySpawn = (a.EnemySpawn.x, a.EnemySpawn.z);
            float lost = -1f, killed = -1f; if (FaTally.Active) { lost = killed = 0f; foreach (var (side, v) in FaTally.TeamLosses()) if (side.ToString() == llmSide) lost += v; else killed += v; }
            if (lost >= 0f) { lost += FaTally.PlaneLosses(true, llmSide); killed += FaTally.PlaneLosses(false, llmSide); }   // the scoreboard leaves out the bots' planes, the general must know what he lost
            string Name(int id) => names.GetValueOrDefault(id, "?"); EnemyPicture pic = null; if (newPicture) try { pic = PictureFor(oz, now, age); } catch (Exception x) { SpotError("spots picture", x); }
            var known = pic != null ? pic.Known() : Known2(a).Select(e => new OpsEnemy { X = e.At.x, Z = e.At.z, Value = e.Cost, Age = now - e.T, Kind = KindName(e) }).ToList(); int asked = llm.Calls; llm.Picture = pic; samsKnown = pic?.Sams() ?? new();
            llm.Running ??= Running; llm.Targets = TargetsOn(a) ? () => TargetsNow(a, Time.unscaledTime) : null; llm.UnitList = () => DirectUnits(bus, now); Looked(a, oz, now); foreach (var z in oz) z.Taker = TakerOf(team, z); llm.Score = () => ScoreFor(oz); llm.WorthRatio = WorthRatio; llm.Tick(age, l, oz, Name, known, lost, killed, now); foreach (var (rule, n) in llm.Words.Given) { S(a, "his_rule_off", n); S(a, "his_rule_off_" + rule, n); } llm.Words.Given.Clear();
            if (llm.Calls > asked && age > 0f) WorthLog(age);
            if (llm.Calls > asked && age > 0f && !spotsBroken) PictureLog(age, pic != null ? pic.Units.Select(u => (u.Class, u.Value)) : known.Select(e => (e.Kind, e.Value)), llm.Estimate);
        }
        catch (Exception e) { llmErrors++; Err("general", e); }
    }
}
