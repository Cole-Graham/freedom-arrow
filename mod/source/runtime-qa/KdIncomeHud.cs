using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Shop.UI;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppNetworkCommon.Enums;
using Il2CppTMPro;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using MelonLoader;
using UnityEngine;
using KdState = FreedomArrow.Conquest.Prototype;
namespace FreedomArrow;
// K/D comeback income on screen (Lateralus 10 Dec 2026 01:0x PST, thread Lateralus3: "ok queue it up" on mock-up A + C, work/kd-ui-mock/options.png).
// A: an amber "+N" right of the shop button's income text while the player's team gets the bonus (KdIncome.cs), with a game tooltip on hover
//    (title "Comeback income +N/min", text "Team K/D x · full +30 at 0.60 · none at 1.00", numbers from KdIncome.cs; Chinese when the game is in Chinese).
// C: the Tab player list (PlayersListPanel) team titles get "K/D x" (grey, or amber with "+N/min" while that team gets the bonus).
// Display only: reads Prototype.KdState, written by the economy update. Hooks: MainShopButtonUI.GameUpdate postfix (also used by PlaneSale),
// PlayersListPanel.Show and OnReceiveShortStatistic postfixes. One install line, the first shown tag and title, first error once, then off.
static class KdIncomeHud
{
    static bool broken, saidTag, saidTitle;
    static TextMeshProUGUI tag; static MainShopButtonUI tagOwner; static UiTooltip tip; static string lastTag;
    static readonly Dictionary<IntPtr, string> titleBase = new();
    static readonly Color Amber = new(1f, 0.65f, 0.19f), Grey = new(0.59f, 0.61f, 0.64f);
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(MainShopButtonUI), "GameUpdate") ?? throw new MissingMethodException("MainShopButtonUI.GameUpdate"),
            postfix: new HarmonyMethod(typeof(KdIncomeHud), nameof(ShopAfter)));
        h.Patch(AccessTools.Method(typeof(PlayersListPanel), "Show") ?? throw new MissingMethodException("PlayersListPanel.Show"),
            postfix: new HarmonyMethod(typeof(KdIncomeHud), nameof(ListAfter)));
        h.Patch(AccessTools.Method(typeof(PlayersListPanel), "OnReceiveShortStatistic") ?? throw new MissingMethodException("PlayersListPanel.OnReceiveShortStatistic"),
            postfix: new HarmonyMethod(typeof(KdIncomeHud), nameof(ListAfter)));
        MelonLogger.Msg("FREEDOM_ARROW_KD_HUD installed: shop button '+N' tag with tooltip (MainShopButtonUI.GameUpdate postfix), team K/D in the Tab list titles (PlayersListPanel.Show / OnReceiveShortStatistic postfixes)");
    }
    public static void SceneChanged() { tag = null; tagOwner = null; tip = null; lastTag = null; titleBase.Clear(); titleTags.Clear(); }
    static bool Zh() => FaUi.Chinese();
    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    static void ShopAfter(MainShopButtonUI __instance, PlayerInfo __0)
    {
        if (broken || __instance == null || __0 == null) return;
        try
        {
            var inc = __instance._incomeText; if (inc == null) return;
            float bonus = KdState.KdState.TryGetValue(__0.TeamSide, out var st) ? st.bonus : 0f;
            int n = Mathf.RoundToInt(bonus);
            if (tag == null || tagOwner == null || tagOwner.Pointer != __instance.Pointer)
            {
                var go = UnityEngine.Object.Instantiate(inc.gameObject, inc.transform.parent); go.name = "FA_KdIncome";
                tag = go.GetComponent<TextMeshProUGUI>(); tagOwner = __instance; lastTag = null; tag.color = Amber; tag.raycastTarget = true;
                tip = MakeTip(go);
                go.SetActive(false);
            }
            bool show = n >= 1;
            if (tag.gameObject.activeSelf != show) tag.gameObject.SetActive(show);
            if (!show) return;
            string text = "+" + n;
            string key = text + "|" + st.kd.ToString("0.00") + "|" + Zh();
            if (key == lastTag) return;
            lastTag = key; tag.text = text;
            inc.ForceMeshUpdate(); tag.ForceMeshUpdate();
            var ir = inc.rectTransform; var tr = tag.rectTransform; var p = ir.localPosition;
            p.x += (inc.textBounds.max.x - tag.textBounds.min.x + inc.fontSize * 0.35f) * ir.localScale.x; tr.localPosition = p;
            if (tip != null)
            {
                var d = tip.Data;
                d.TitleLocKey = Zh() ? $"劣势补贴 +{n}/分钟" : $"Comeback income +{n}/min";
                d.TextLocKey = Zh() ? $"团队K/D {st.kd:0.00} · {KdState.KdFull:0.00}时满额+{KdState.KdBonusMax:0} · {KdState.KdNone:0.00}时为0" : $"Team K/D {st.kd:0.00} · full +{KdState.KdBonusMax:0} at {KdState.KdFull:0.00} · none at {KdState.KdNone:0.00}";
                tip.Data = d;
            }
            if (!saidTag) { saidTag = true; DiagnosticLog.Write("kd_hud_tag", new { text, kd = st.kd, team = __0.TeamSide.ToString(), tooltip = tip != null }); }
        }
        catch (Exception e) { Fail(e); }
    }
    // A game tooltip on the tag, with the look (prefab type, delay, fades) of an existing HUD tooltip; none if the scene has no tooltip to copy.
    static UiTooltip MakeTip(GameObject go)
    {
        UiTooltip template = null;
        foreach (var t in UnityEngine.Object.FindObjectsOfType<UiTooltip>(true)) if (t != null && t.gameObject != go) { template = t; break; }
        if (template == null) { DiagnosticLog.Write("kd_hud_no_tooltip", new { reason = "no UiTooltip in the scene to copy" }); return null; }
        var tip = go.GetComponent<UiTooltip>() ?? go.AddComponent<UiTooltip>();
        var d = template.Data; d.Payload = null; d.FollowCursor = true; tip.Data = d;
        return tip;
    }
    static void ListAfter(PlayersListPanel __instance)
    {
        if (broken || __instance == null) return;
        try
        {
            var game = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance;
            var me = game?.GameSession?.CurrentPlayer; if (me == null) return;
            // A replay viewer or spectator is on neither side; the list then shows Alpha on the left (friendly) and Bravo on the right (Lateralus 10 Dec
            // 18:2x replay screenshot: Alpha's K/D was drawn on Bravo's title).
            TeamSide mine = me.TeamSide == TeamSide.Bravo ? TeamSide.Bravo : TeamSide.Alpha, other = mine == TeamSide.Alpha ? TeamSide.Bravo : TeamSide.Alpha;
            Title(__instance._friendlyPlayersTitle, mine); Title(__instance._enemyPlayersTitle, other);
        }
        catch (Exception e) { Fail(e); }
    }
    // 0.9.13-dev.2 (Lateralus 10 Dec: "the text ... in the team banner in tab menu seems to be bugged, it looks like the beginning of a color code"):
    // the team title has rich text off and a fixed width, so an appended "<color=...>" showed as "<COLO...". The K/D now goes in its own label,
    // a copy of the title (text component only) placed right after the title's text, coloured directly.
    static readonly Dictionary<IntPtr, TextMeshProUGUI> titleTags = new();
    static void Title(TextMeshProUGUI t, TeamSide side)
    {
        if (t == null) return;
        if (!titleBase.TryGetValue(t.Pointer, out var b)) { b = t.text; int k = b.IndexOf("   <color=", StringComparison.Ordinal); if (k >= 0) b = b[..k]; titleBase[t.Pointer] = b; }
        if (t.text != b && t.text.StartsWith(b + "   <color=", StringComparison.Ordinal)) t.text = b;
        else if (t.text != b) { b = t.text; titleBase[t.Pointer] = b; }
        titleTags.TryGetValue(t.Pointer, out var tag);
        if (!KdState.KdState.TryGetValue(side, out var st)) { if (tag != null && tag.gameObject.activeSelf) tag.gameObject.SetActive(false); return; }
        if (tag == null || tag.WasCollected)
        {
            var go = UnityEngine.Object.Instantiate(t.gameObject, t.transform.parent); go.name = "FA_KdTitle";
            foreach (var c in go.GetComponents<Component>())
                if (c != null && !(c.TryCast<RectTransform>() != null || c.TryCast<TextMeshProUGUI>() != null || c.TryCast<CanvasRenderer>() != null)) UnityEngine.Object.Destroy(c);
            for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(go.transform.GetChild(i).gameObject);
            tag = go.GetComponent<TextMeshProUGUI>(); tag.richText = false; tag.enableWordWrapping = false; tag.overflowMode = TextOverflowModes.Overflow;
            tag.raycastTarget = false; titleTags[t.Pointer] = tag;
        }
        int n = Mathf.RoundToInt(st.bonus);
        string text = n >= 1 ? $"K/D {st.kd:0.00}   +{n}{(Zh() ? "/分钟" : "/min")}" : $"K/D {st.kd:0.00}";
        tag.color = n >= 1 ? Amber : Grey;
        if (!tag.gameObject.activeSelf) tag.gameObject.SetActive(true);
        if (tag.text != text) tag.text = text;
        t.ForceMeshUpdate();
        var tr = tag.rectTransform; var r = t.rectTransform;
        tr.pivot = new Vector2(0f, r.pivot.y); tr.sizeDelta = new Vector2(400f, r.sizeDelta.y);
        var p = r.localPosition; p.x += (t.textBounds.max.x + t.fontSize * 1.2f) * r.localScale.x; tr.localPosition = p;
        if (!saidTitle) { saidTitle = true; DiagnosticLog.Write("kd_hud_title", new { side = side.ToString(), title = b, tag = text }); }
    }
    static void Fail(Exception e)
    {
        if (broken) return;
        broken = true;
        try { if (tag != null) tag.gameObject.SetActive(false); } catch { }
        MelonLogger.Error("FREEDOM_ARROW_KD_HUD_FAILED: K/D income display off for this session. " + e.Message);
    }
}
