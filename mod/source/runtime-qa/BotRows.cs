// Bots in the Tab players list (Lateralus 17 Dec 2026, thread Lateralus2: "I didn't see the bots in the tab menu", then "add the bot rows on our
// side?"). The game's list (PlayersListPanel) makes one row per connected client (AddPlayerLine(ClientInfo)) and fills it from the server's
// match statistics; bots are no clients, so they get no row. While the list is open, this adds a row for each bot that plays: a copy of a real
// row of the list, with the copy's own scripts switched off (so it never follows the real player's statistics), the AI picture, the name
// "AI · <team> <slot>" and dashes for the statistics. A bot plays when it has units (so the empty slots of a vs AI map, which come into the
// match as bots without units, get no row), or when this PC's FA Commander plays it. No Harmony patches; nothing when the list is closed.
using Il2CppBrokenArrow.Client.Ecs.UI.HUD;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.Tabs.Scores;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

internal static class BotRows
{
    static float next; static int said, errs; static PlayersListPanel panel;
    const string CloneName = "FA_BotLine";

    internal static void Tick()
    {
        if (!PlayersListPanel.IsOpened) return;
        float now = Time.unscaledTime; if (now < next) return; next = now + 0.5f;
        try
        {
            if (panel == null || panel.WasCollected) panel = UnityEngine.Object.FindObjectOfType<PlayersListPanel>();
            if (panel == null || !panel.isActiveAndEnabled) return;
            GameServices.TryGetService<ScenarioController>(out var sc, false);
            var session = sc?._gameSession; var bus = sc?._eventBus; var me = session?.CurrentPlayer;
            if (session == null || bus == null || me == null) return;
            PlayerRows();
            foreach (var kv in session._players)
            {
                var p = kv.Value; if (p == null || !p.IsBot) continue;
                if (!Plays(p, bus)) continue;
                bool friendly = p.TeamSide == me.TeamSide;
                var box = friendly ? panel._friendlyPlayersContainer : panel._enemyPlayersContainer;
                if (box == null) continue;
                string name = $"{CloneName}_{p.UID}";
                var have = box.Find(name);
                if (have != null) { Numbers(have.GetComponent<PlayerLine>(), p.UID); continue; }
                var template = Template(friendly) ?? Template(!friendly); if (template == null) return;   // no real row yet (rows come in async)
                var go = UnityEngine.Object.Instantiate(template.gameObject, box, false); go.name = name; go.transform.SetAsLastSibling();
                Fill(go, p.TeamSide.ToString(), p.PlayerName ?? "", p.UID);
                if (said++ < 6) MelonLogger.Msg($"FREEDOM_ARROW_BOT_ROWS row added for bot {p.PlayerName} (uid {p.UID}, {(friendly ? "friendly" : "enemy")} list)");
            }
        }
        catch (System.Exception e) { if (errs++ < 3) MelonLogger.Warning("FREEDOM_ARROW_BOT_ROWS: " + e.Message); }
    }

    static bool Plays(Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo p, EcsEventBus bus)
    {
        if (Commander.Plays(p.UID)) return true;
        var q = new CountUnitsData { WithPlayerUID = p.UID, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true };
        var r = bus.Gameplay.CountUnits.Invoke(ref q);
        return r != null && r.Count > 0;
    }

    // End screen (dev.10 test: "post game screen doesn't show the bots or game stats for player"): the server sends no statistics for a vs AI
    // match, so its Scores tab (ScoresTab, the same PlayerLine rows) shows 0 for the players and no bots. While it is open after a vs AI match,
    // the players' rows get the FA tally's kills / losses / K/D and each bot gets a row, as in the Tab list. Damage columns stay as they are.
    // The rows belong to one match (Virgil 27 Dec 2026, NOTE116): the tally keeps the last vs AI match until the next one starts, and Replays -> OPEN FIGHT RESULT opens this same screen for any match. So a replay's
    // screen (BattleEndScreenModel.IsReplay) gets rows and numbers only if its Replay.Id is the tally's fight id; a live end screen is always the match just played, whose session the tally follows.
    static float nextEnd; static Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.BattleEndScreen endScreen; static int endSaid; static long otherSaid;
    internal static void EndTick()
    {
        if (!FaTally.Active) return;
        bool up = false; try { up = Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.BattleEndScreen.Active; } catch { }
        if (!up) { endScreen = null; dashed.Clear(); FaTally.EndCheck(false); return; }   // only while the game's end screen is up: no scene search during the battle
        float now = Time.unscaledTime; if (now < nextEnd) return; nextEnd = now + 0.5f;
        try
        {
            if (endScreen == null || endScreen.WasCollected) endScreen = UnityEngine.Object.FindObjectOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.BattleEndScreen>();
            var model = endScreen?._model; if (model == null) return;
            if (model.IsReplay && (model.Replay?.Id ?? 0) is var shown && (shown == 0 || shown != FaTally.Fight))
            {
                dashed.Clear(); if (otherSaid != shown) { otherSaid = shown; MelonLogger.Msg($"FREEDOM_ARROW_BOT_ROWS end screen of match {shown}, the tally is of match {FaTally.Fight}: left as it is"); }
                return;
            }
            FaTally.EndCheck(true);
            var endTab = endScreen._scoresTab; if (endTab == null || !endTab.isActiveAndEnabled) return;
            var fb = endTab._friendlyForcesContainer; var eb = endTab._enemyForcesContainer; if (fb == null || eb == null) return;
            PlayerLine tpl = null;
            foreach (var box in new[] { fb, eb })
                foreach (var line in box.GetComponentsInChildren<PlayerLine>(true))
                {
                    if (line == null || line.gameObject.name.StartsWith(CloneName)) continue;
                    tpl ??= line;
                    HumanRow(line, "end screen");
                }
            if (tpl == null) return;
            foreach (var p in FaTally.Players)
            {
                if (!p.Bot || !p.Played || !FaTally.Stats(p.Uid, out _, out _)) continue;   // empty slots of the twin map never played
                var box = p.Side == FaTally.LocalSide ? fb : eb; string name = $"{CloneName}_{p.Uid}";
                if (box.Find(name) != null) continue;
                var go = UnityEngine.Object.Instantiate(tpl.gameObject, box, false); go.name = name; go.transform.SetAsLastSibling();
                Fill(go, p.Side.ToString(), p.Name, p.Uid);
                if (endSaid++ < 10) MelonLogger.Msg($"FREEDOM_ARROW_BOT_ROWS end screen row added for bot {p.Name} (uid {p.Uid})");
            }
            DamageColumns(endTab, fb, eb);
        }
        catch (System.Exception e) { if (errs++ < 3) MelonLogger.Warning("FREEDOM_ARROW_BOT_ROWS end: " + e.Message); }
    }

    // DAMAGE DEALT / DAMAGE TAKEN are HudQuick's: it takes the empty SCORE and AWARDS columns and fills them from the server's statistics, which are 0 for everyone in a vs AI match. A PC knows the dealer of its own shots only,
    // so there is no true number: a dash in every row (Virgil 27 Dec 2026, NOTE116). Only after HudQuick has renamed the headers (its label below exists then); it writes its 0 again twice a second, Dashes runs in LateUpdate, before the frame is drawn.
    static readonly List<Il2CppTMPro.TextMeshProUGUI> dashed = new();
    static void DamageColumns(ScoresTab tab, Transform friendly, Transform enemy)
    {
        bool renamed = false; foreach (var t in tab.GetComponentsInChildren<Il2CppTMPro.TextMeshProUGUI>(true)) if (t != null && t.gameObject.name == "FlatIncomeMod_HQ_HeadTaken") { renamed = true; break; }
        dashed.Clear(); if (!renamed) return;
        const string Taken = "FlatIncomeMod_HQ_EndTaken"; Transform from = null; var bots = new List<PlayerLine>();
        foreach (var box in new[] { friendly, enemy })
            foreach (var line in box.GetComponentsInChildren<PlayerLine>(true))
            {
                if (line == null) continue; if (line._score != null) dashed.Add(line._score);
                if (line.gameObject.name.StartsWith(CloneName)) { bots.Add(line); continue; }
                var own = line.transform.Find(Taken); if (own == null) continue;
                if (own.gameObject.activeSelf) from ??= own; if (own.GetComponent<Il2CppTMPro.TextMeshProUGUI>() is { } t) dashed.Add(t);
            }
        if (from != null) foreach (var line in bots)   // a bot's row is a copy of a player's row, made before or after HudQuick put its label there
        {
            var own = line.transform.Find(Taken); if (own == null) { own = UnityEngine.Object.Instantiate(from.gameObject, line.transform, false).transform; own.gameObject.name = Taken; }
            own.localPosition = from.localPosition; own.gameObject.SetActive(true); if (own.GetComponent<Il2CppTMPro.TextMeshProUGUI>() is { } t) dashed.Add(t);
        }
        Dashes();
    }
    internal static void Dashes() { try { foreach (var t in dashed) if (t != null && !t.WasCollected && t.text != "–") t.text = "–"; } catch (System.Exception e) { dashed.Clear(); if (errs++ < 3) MelonLogger.Warning("FREEDOM_ARROW_BOT_ROWS damage columns: " + e.Message); } }

    static PlayerLine Template(bool friendly)
    {
        var box = friendly ? panel._friendlyPlayersContainer : panel._enemyPlayersContainer; if (box == null) return null;
        foreach (var l in box.GetComponentsInChildren<PlayerLine>(true)) if (l != null && !l.gameObject.name.StartsWith(CloneName)) return l;
        return null;
    }

    // kills and losses by value, from the game's death records (FaTally.cs, every PC, vs AI matches). The same numbers go on the players' own
    // rows there, because the server counts nothing in a vs AI match (dev.9 test: "It didn't track any of my kills/deaths").
    static void Numbers(PlayerLine line, int uid)
    {
        if (line == null || !FaTally.Stats(uid, out var k, out var l)) return;
        if (line._kills != null) line._kills.text = k.ToString("0");
        if (line._deaths != null) line._deaths.text = l.ToString("0");
        if (line._kd != null) line._kd.text = l > 0 ? (k / l).ToString("0.00") : k > 0 ? "∞" : "–";
    }
    // Osama 27 Dec 2026: "Also could we fix the scoreboard so everyone can see their score", "nobody can see what's going on". The rows were matched to the tally by the shown name, and on a guest's PC the game can
    // leave the other players' PlayerInfo without a name (it copies ClientInfo.Name once, when the match loads): their rows stayed 0 / 0 / 0.00. A row holds the client it was made for (PlayerLine.Init(ClientInfo));
    // the game itself finds the player of a client with GetPlayerByNetID(ClientInfo.Id) (SpectatorPlayerInfo), and a client id belongs to one player, whatever the names are.
    // When no player of the tally has the row's client id, or the row has no client, the row is matched by its shown name as before 27 Dec, only if exactly one human has that name: never worse than 0.9.16b.
    static readonly HashSet<(string, long, int, bool)> rowsSaid = new(); static readonly Dictionary<(string, long, int), int> rowMisses = new(); static int rowLogs, rowWarnings;
    static void HumanRow(PlayerLine line, string where)
    {
        var c = line._clientInfo; string by = "client id of the row"; if (c == null) { c = line._playerCard?._clientInfo; by = "client id of its player card"; }
        if (c != null && c.TeamSide is not (Il2CppNetworkCommon.Enums.TeamSide.Alpha or Il2CppNetworkCommon.Enums.TeamSide.Bravo)) return;   // an observer has no numbers
        string shown = line._playerCard?._playerName?.text ?? "", client = c == null ? "no client" : $"client {c.Id}"; int id = c?.Id ?? line.GetInstanceID();
        var p = c == null ? null : FaTally.ByClient(c.Id); bool byId = p != null;
        if (!byId) { p = FaTally.ByName(shown); by = "name"; }
        if (p != null)
        {
            Numbers(line, p.Uid);
            if (rowsSaid.Add((where, MatchLog.FightId, id, byId)) && rowLogs++ < 12) MelonLogger.Msg($"FREEDOM_ARROW_BOT_ROWS {where}: row '{shown}' = uid {p.Uid} (matched by {by}, {client})");
            return;
        }
        var key = (where, MatchLog.FightId, id); int misses = rowMisses[key] = rowMisses.GetValueOrDefault(key) + 1;   // a new row gets its client and its name a moment later (Init is async)
        if (misses == 10 && rowWarnings++ < 8) MelonLogger.Warning($"FREEDOM_ARROW_BOT_ROWS {where}: row '{shown}' ({client}) has no player in the tally by client id or name: its numbers stay the game's");
    }
    static void PlayerRows()
    {
        if (!FaTally.Active) return;
        foreach (var box in new[] { panel._friendlyPlayersContainer, panel._enemyPlayersContainer })
        {
            if (box == null) continue;
            foreach (var line in box.GetComponentsInChildren<PlayerLine>(true))
            {
                if (line == null || line.gameObject.name.StartsWith(CloneName)) continue;
                HumanRow(line, "Tab list");
            }
        }
    }
    static void Fill(GameObject go, string sideName, string pn, int uid)
    {
        var line = go.GetComponent<PlayerLine>();
        var card = line?._playerCard;
        // the copy is a picture only: its scripts stay off so they never read the template player's data or statistics
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null && (mb.TryCast<PlayerLine>() != null || mb.TryCast<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.PlayerCard>() != null)) mb.enabled = false;
        if (line != null)
        {
            foreach (var g in new[] { line._toolsContent, line._addFriendPlayer, line._statusObj, line._awardsContainer, line._deserterContainer, line._kdStar })
                if (g != null) g.SetActive(false);
            foreach (var t in new[] { line._zones, line._kills, line._deaths, line._kd, line._score }) if (t != null) t.text = "–";
            // other columns the copy brought from the template row (dev.20 end screen: every bot showed the player's "4 SEAD 4" missiles
            // intercepted): any text outside the player card and the columns above is cleared
            var known = new HashSet<IntPtr>(); foreach (var t in new[] { line._zones, line._kills, line._deaths, line._kd, line._score }) if (t != null) known.Add(t.Pointer);
            var cardRoot = card?.transform;
            foreach (var t in go.GetComponentsInChildren<Il2CppTMPro.TextMeshProUGUI>(true))
                if (t != null && !known.Contains(t.Pointer) && (cardRoot == null || !t.transform.IsChildOf(cardRoot))) t.text = "";
            Numbers(line, uid);
            if (line._localPlayerBackground != null) line._localPlayerBackground.enabled = false;
            if (line._nonLocalPlayerBackground != null) line._nonLocalPlayerBackground.enabled = true;
        }
        if (card != null)
        {
            // the name the bot had in the lobby (VsAiLobby.BotNames, read on every PC in the lobby); else "AI · Bravo 2"
            string side = sideName; int n = 0;
            string fallback = "AI · " + pn.Replace(" Player ", " ");
            if (pn.StartsWith(side + " Player ") && int.TryParse(pn[(side.Length + 8)..], out n)) fallback = VsAiLobby.BotName(side, n - 1, fallback);
            if (card._playerName != null) card._playerName.text = fallback;
            foreach (var t in new[] { card._playerLevel, card._playerRating, card._playerRatingDiff, card._playerRankName }) if (t != null) t.text = "";
            foreach (var i in new[] { card._avatar, card._patch, card._patchIcon, card._country, card._spec1, card._spec2, card._epaulet, card._epauletLevel }) if (i != null) i.enabled = false;
            if (card._aiSlotImage != null) { card._aiSlotImage.enabled = true; card._aiSlotImage.gameObject.SetActive(true); }
            if (card._loader != null) card._loader.SetActive(false);
        }
    }
}
