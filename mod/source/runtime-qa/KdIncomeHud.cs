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
//    (title "Comeback income +N/min", text "Team K/D x · full +20 at 0.60 · none at 1.00"; Chinese when the game is in Chinese).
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
    public static void SceneChanged() { tag = null; tagOwner = null; tip = null; lastTag = null; titleBase.Clear(); }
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
                d.TextLocKey = Zh() ? $"团队K/D {st.kd:0.00} · 0.60时满额+20 · 1.00时为0" : $"Team K/D {st.kd:0.00} · full +20 at 0.60 · none at 1.00";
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
            TeamSide mine = me.TeamSide, other = mine == TeamSide.Alpha ? TeamSide.Bravo : TeamSide.Alpha;
            Title(__instance._friendlyPlayersTitle, mine); Title(__instance._enemyPlayersTitle, other);
        }
        catch (Exception e) { Fail(e); }
    }
    static void Title(TextMeshProUGUI t, TeamSide side)
    {
        if (t == null) return;
        if (!titleBase.TryGetValue(t.Pointer, out var b) || !t.text.StartsWith(b)) { b = t.text; titleBase[t.Pointer] = b; }
        string add = "";
        if (KdState.KdState.TryGetValue(side, out var st))
        {
            int n = Mathf.RoundToInt(st.bonus);
            add = n >= 1 ? $"   <color={Hex(Amber)}>K/D {st.kd:0.00}   +{n}{(Zh() ? "/分钟" : "/min")}</color>" : $"   <color={Hex(Grey)}>K/D {st.kd:0.00}</color>";
        }
        if (t.text != b + add) t.text = b + add;
        if (!saidTitle && add.Length > 0) { saidTitle = true; DiagnosticLog.Write("kd_hud_title", new { side = side.ToString(), title = b + add }); }
    }
    static void Fail(Exception e)
    {
        if (broken) return;
        broken = true;
        try { if (tag != null) tag.gameObject.SetActive(false); } catch { }
        MelonLogger.Error("FREEDOM_ARROW_KD_HUD_FAILED: K/D income display off for this session. " + e.Message);
    }
}
