// FA Commander: the LLM general and officer in a real match (Osama 22 Dec 2026). The brain: AiGeneral.cs. Only on a "vs AI ChatGPT" map (dev builds; the side
// without players) or in an offline test match (flag file UserData/FACommander-offline-test.flag, no network) whose flag file names the side: "llm=Alpha", with "officer" when the
// second model plays too. When the server does not answer, the groups decide for themselves.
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
    static AiGeneral llm; static string llmSide = "", llmMatch = ""; static float llmAt; static int llmErrors; static HttpClient llmHttp; static bool llmOfficer;
    // flag: the offline test's flag file; gptSide: the side ChatGPT plays on a "vs AI ChatGPT" map, "" on every other map
    static void GeneralReset(string flag, string gptSide)
    {
        llm = null; readyDone = false; autoReady = (flag ?? "").Contains("ready"); llmErrors = 0; llmAt = 0f; var m = System.Text.RegularExpressions.Regex.Match(flag ?? "", @"llm=(\w+)"); llmSide = gptSide != "" ? gptSide : offlineTest && m.Success ? m.Groups[1].Value : ""; llmOfficer = (flag ?? "").Contains("officer");
        if (llmSide == "") return; llmMatch = "game-" + (offlineTest ? DateTime.Now.ToString("yyyyMMdd-HHmmss") : Guid.NewGuid().ToString()); llmHttp ??= new HttpClient { Timeout = TimeSpan.FromSeconds(130) };
        var http = llmHttp; string match = llmMatch;
        string root = offlineTest ? "http://127.0.0.1:8977" : (RankedMenu.TestHub ? RankedMenu.TestHubRoot : "https://freedomarrow.app/hubs") + "/ai";   // Osama 23 Dec 2026: any host; the key stays on the server
        llm = new AiGeneral(async (level, state) =>
        {
            var a = await http.PostAsync($"{root}/{level}/{match}", new StringContent(state)).ConfigureAwait(false); string t = await a.Content.ReadAsStringAsync().ConfigureAwait(false);
            return a.IsSuccessStatusCode ? t : throw new Exception(t);
        }, s => MelonLoader.MelonLogger.Msg("FA_GENERAL " + s), llmOfficer) { Income = gptSide != "" ? VsAiLobby.GptIncome : 1f };
        MelonLoader.MelonLogger.Msg($"FA_GENERAL on for {llmSide} ({(gptSide != "" ? "vs AI ChatGPT map" : "offline test")}), {(llmOfficer ? "general and officer" : "general only")}, match {llmMatch}");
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
    // age below 0: the deployment pause
    static void General(EcsEventBus bus, float now, float age)
    {
        if (llm == null || llmErrors > 5 || now - llmAt < 1f || zones == null || zones.Length == 0) return; llmAt = now;
        try
        {
            var team = bots.Where(b => b.Side == llmSide).ToList(); if (team.Count == 0) return; var a = team[0]; var groups = Groups(a); var oz = OpsZones(a, zones, zones.Where(z => RearZone(a, z, groups)).ToList());
            var names = zones.Where(z => z != null && z.Data != null).ToDictionary(z => z.Data.UID, z => z.Data.HUDText ?? z.Data.UID.ToString());
            var l = team.Select(b =>
            {
                float v = 0f, x = 0f, z = 0f; foreach (var u in b.Units.Keys) if (b.LastPos.TryGetValue(u, out var p)) { float w = Math.Max(1f, b.Value.GetValueOrDefault(u)); v += w; x += p.x * w; z += p.z * w; }
                return new GeneralGroup { G = b.Group, X = v > 0f ? x / v : b.Spawn.x, Z = v > 0f ? z / v : b.Spawn.z, Money = bus.Gameplay.GetMoney.Invoke(b.Uid), Buy = b.Plan,
                    Army = string.Join(", ", b.Units.GroupBy(k => k.Value).Select(g => $"{g.Key} {g.Sum(k => b.Value.GetValueOrDefault(k.Key)):0}")),
                    Deck = string.Join("; ", b.Cards.GroupBy(c => c.R).Select(g => $"{g.Key}: {string.Join(", ", g.Select(c => c.U.Name).Distinct().Take(5))}")) };
            }).ToList();
            float lost = -1f, killed = -1f; if (FaTally.Active) { lost = killed = 0f; foreach (var (side, v) in FaTally.TeamLosses()) if (side.ToString() == llmSide) lost += v; else killed += v; }
            llm.Tick(age, l, oz, id => names.GetValueOrDefault(id, "?"), Known(a, now), lost, killed, now);
        }
        catch (Exception e) { llmErrors++; Err("general", e); }
    }
}
