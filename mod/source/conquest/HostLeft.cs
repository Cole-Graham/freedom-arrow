using MelonLoader;
using UnityEngine;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.ScriptEngine.Network;

namespace FreedomArrow.Conquest;
// The host of a vs AI match leaves (Lateralus 28 Dec 2026 21:06, thread Lateralus2: "Show a message that bots have stopped, but preferably just end the game and explain what happened to the remaining players").
// - The bots are played by the commander on the host's PC. The room gives the host role to another PC, but no commander starts there, so the bots stand still for the rest of the match.
// - Every remaining PC checks once a second. The host (RoomState.HostId, which stays the same) was here and is offline for 10 s: a panel says what happened and counts 20 s down. Then the PC that has the host role now sends the
//   end of the match the way the score limit does (NetworkRoomService.SendEndGame), and the server ends it for everyone. The result is the one of a match whose time runs out: a lead of TimeWinMarginPercent wins, else a draw.
//   The panel stays 45 s over the result, on each PC.
// - vs AI maps with bots only. A host who never got into the battle counts as gone after 2 min. No end within 30 s after the count: with the host back the panel goes away and the match goes on, else it says that the match could not be ended.
// No hook. Logs: the host is gone, the end that is sent, no end came, the first error (then off for the session).
public sealed partial class Prototype
{
    const float HostGoneAfter = 10f, HostEndAfter = 20f, HostEndWait = 30f, HostNoteStays = 45f, HostNeverAfter = 120f;
    static long hostFight, serverEndedFight;   // serverEndedFight: Mod.cs ServerEndGame, the game's own end message
    static bool hostSeen, hostSent, hostOver, hostStuck, hostLeftFailed; static float hostNext, hostSince, hostOffAt, hostLeftAt = -1f, hostNoteUntil; static string hostName = "";
    static GUIStyle hostTitle, hostText;
    static void HostLeftFrame()
    {
        float now = Time.unscaledTime; if (hostLeftFailed || now < hostNext) return; hostNext = now + 1f;
        try
        {
            var room = CurrentRoom(); var state = room?.State;
            if (hostLeftAt >= 0f && !hostOver && (state == null || state.FightId != hostFight || state.Status != RoomStatus.InProcess || serverEndedFight == hostFight)) { hostOver = true; hostNoteUntil = now + HostNoteStays; }   // the match has ended: leave the panel up for a while
            if (state == null || room.IsReplay || state.FightId == 0 || !FreedomArrow.Runtime.InBattle) return;
            if (state.FightId != hostFight) { hostFight = state.FightId; hostSeen = hostSent = hostOver = hostStuck = false; hostLeftAt = -1f; hostOffAt = -1f; hostSince = now; hostNoteUntil = 0f; }
            if (state.Status != RoomStatus.InProcess) hostSince = now;
            if (state.Status != RoomStatus.InProcess || hostOver || serverEndedFight == hostFight || !FreedomArrow.VsAiLobby.IsTwin(RoomMap(room))) return;
            if (hostLeftAt < 0f)
            {
                int host = state.HostId; if (host <= 0 || host == FreedomArrow.RankedMenu.MyClientId() || state.AllClientsWithBots == null) return;
                bool online = false; foreach (var kv in state.AllClientsWithBots) if (kv.Value is { } c && c.Id == host) { online = c.Online; hostName = c.Name ?? ""; break; }
                if (online) { hostSeen = true; hostOffAt = -1f; return; }
                if (hostOffAt < 0f) hostOffAt = now;
                if (hostSeen ? now - hostOffAt < HostGoneAfter : now - hostSince < HostNeverAfter) return;
                if (saved.Bots.Length == 0 && !FreedomArrow.FaTally.Players.Any(p => p.Bot && p.Played)) return;   // no bots in this match
                hostLeftAt = now; hostNoteUntil = now + HostEndAfter + HostEndWait;
                MelonLogger.Warning($"FREEDOM_ARROW_HOST_LEFT fight {hostFight}: the host '{hostName}' (client {host}) is {(hostSeen ? "gone" : "not here")}, the bots have stopped; this PC has the host role now: {NetworkScenarioStorage.IsScenarioHost}; the match ends in {HostEndAfter:0} s");
                return;
            }
            if (now < hostLeftAt + HostEndAfter) return;
            if (!hostSent && NetworkScenarioStorage.IsScenarioHost && !terminalStarted)
            {
                hostSent = true; var winner = ledger?.CurrentWinner is int side ? (TeamSide)side : TeamSide.Neutral;
                MelonLogger.Msg($"FREEDOM_ARROW_HOST_LEFT fight {hostFight}: this PC ends the match, score {ledger?.TotalAlpha ?? 0} to {ledger?.TotalBravo ?? 0}, result {winner}");
                if (view != null) { terminalStarted = true; pendingEnding = null; endingModePointer = view.Pointer; Publish(); }
                Log("host_left_end", new { winner = winner.ToString(), ledger?.TotalAlpha, ledger?.TotalBravo, ledger?.Elapsed });
                room.SendEndGame(winner);
            }
            if (now > hostLeftAt + HostEndAfter + HostEndWait)
            {
                bool back = false; foreach (var kv in state.AllClientsWithBots) if (kv.Value is { } c && c.Id == state.HostId) back = c.Online;
                hostOver = hostStuck = true; hostNoteUntil = back ? 0f : now + HostNoteStays; MelonLogger.Warning($"FREEDOM_ARROW_HOST_LEFT fight {hostFight}: no end of the match came within {HostEndWait:0} s, the host is {(back ? "back, the match goes on" : "still gone")}");
            }
        }
        catch (Exception e) { hostLeftFailed = true; hostNoteUntil = 0f; MelonLogger.Error("FREEDOM_ARROW_HOST_LEFT: " + e.Message + " (off for this session)"); }
    }
    // over everything, the result screen and the menu too
    static void DrawHostLeft()
    {
        float now = Time.unscaledTime; if (hostLeftFailed || now >= hostNoteUntil || Event.current.type != EventType.Repaint) return;
        bool zh = FreedomArrow.FaUi.Chinese(); int left = Mathf.CeilToInt(hostLeftAt + HostEndAfter - now); string who = hostName.Length == 0 ? "" : zh ? $"（{hostName}）" : $" ({hostName})";
        string title = hostOver && !hostStuck ? zh ? "比赛已结束：房主离开了" : "Match ended: the host left" : zh ? "房主离开了比赛" : "The host has left the match";
        string text = zh ? $"AI 玩家在房主{who}的电脑上运行，因此已经停止行动。\n" + (hostStuck ? "无法自动结束比赛，你可以离开。" : hostOver ? "比赛按房主离开后的当前比分结算。" : left > 0 ? $"比赛将在 {left} 秒后结束，按当前比分结算。" : "正在结束比赛……")
            : $"The AI players run on the host's PC{who}, so they have stopped.\n" + (hostStuck ? "The match could not be ended. You can leave." : hostOver ? "The current score decided the result." : left > 0 ? $"The match ends in {left} s. The current score decides the result." : "Ending the match...");
        DrawNote(title, text);
    }
    // A player comes back to a match he played with another Freedom Arrow version: he updated in between (Lateralus 1 Jan 2027, version check of the 1.0.1 review). Mod.cs TryResume sets it; 30 s, then it is gone.
    static string updatedFrom = ""; static float updatedUntil;
    static void DrawUpdated()
    {
        if (Time.unscaledTime >= updatedUntil || Event.current.type != EventType.Repaint) return; bool zh = FreedomArrow.FaUi.Chinese(); string now = FreedomArrow.Runtime.DiagnosticPackageVersion;
        DrawNote(zh ? "你在比赛期间更新了 Freedom Arrow" : "You updated Freedom Arrow during this match", zh ? $"比赛以 {updatedFrom} 开始，你现在的版本是 {now}。\n单位数据可能不同：部分单位和射击可能无法显示。下一场比赛会恢复正常。"
            : $"The match started with {updatedFrom}, you now have {now}.\nUnit data can differ: some units and shots may not show. Your next match is fine again.");
    }
    static void DrawNote(string title, string text)
    {
        int big = Math.Max(18, Screen.height / 36), small = Math.Max(13, Screen.height / 58);
        if (hostTitle == null || hostTitle.fontSize != big)
        {
            hostTitle = new GUIStyle(GUI.skin.label) { fontSize = big, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            hostText = new GUIStyle(GUI.skin.label) { fontSize = small, alignment = TextAnchor.UpperCenter, wordWrap = true };
        }
        float w = Math.Min(Screen.width * 0.9f, small * 44f), h = big * 2f + small * 5f, x = (Screen.width - w) / 2f, y = Screen.height * 0.2f; var color = GUI.color; var content = GUI.contentColor;
        GUI.color = new Color(0.05f, 0.06f, 0.07f, 0.92f); GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        GUI.color = new Color(0.95f, 0.62f, 0.2f); GUI.DrawTexture(new Rect(x, y, w, 3f), Texture2D.whiteTexture); GUI.color = Color.white; GUI.contentColor = Color.white;
        GUI.Label(new Rect(x, y + big * 0.3f, w, big * 1.6f), title, hostTitle); GUI.Label(new Rect(x + small, y + big * 2f, w - 2 * small, small * 4.6f), text, hostText);
        GUI.color = color; GUI.contentColor = content;
    }
}
