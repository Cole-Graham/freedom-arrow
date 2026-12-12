using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppTMPro;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD.GameModes.WarGoals;

namespace FreedomArrow.Conquest;
// Score box "A, vanilla style" (Lateralus 11 Dec 2026, thread Lateralus2: "go on this design", preview work/trade-score-1211/ui/A-vanilla-style.png):
//   [flag]  +2   118     flag row: conquest; "+2" = next conquest tick (light team colour)
//   [skull] +0.4   9     skull row: destruction (rounded); "+0.4" = next destruction tick, white, 1 decimal
//   -------------        sum line
//        127   *         the native centre box, moved down two rows: the total (conquest + destruction)
// - Each block has its own background with a gap between, fading toward the outside like vanilla's side boxes. The native centre box keeps its
//   own vanilla downward fade, star and number; the zone dots move down with it.
// - The conquest bar label reads "/300" (the total is in the box). Bar fill: team colour = conquest, solid gold = destruction.
// - Icons: the bars' own vanilla sprites (conquest bar = flag, destruction bar = skull; the grey skull before the destruction window).
// - Local team on the left, as the native panel (LocalIsBravo).
// Logs: score_stack_layout once (hierarchy and sizes), score_stack_first once; FREEDOM_ARROW_SCORE_STACK first error, then the box goes back to
// the plain layout (scoring is not affected).
public sealed partial class Prototype
{
    sealed class StackRow { public GameObject Go; public Image Bg; public Image Icon; public TextMeshProUGUI Pending; public TextMeshProUGUI Value; }
    static bool stackOff, stackFirst;
    static WarGoalsPanel stackPanel;
    static readonly List<(RectTransform rt, Vector3 pos)> stackMoved = new();
    static StackRow[] stackRows;   // 0 left flag, 1 left skull, 2 right flag, 3 right skull
    static Image stackGoldLeft, stackGoldRight, stackLineLeft, stackLineRight;
    static Sprite stackFadeLeft, stackFadeRight;
    static readonly Color StackGoldColor = new(1f, 0.835f, 0.0f, 1f);
    static Sprite FadeSprite(bool fadeToLeft)
    {
        var tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int x = 0; x < 64; x++) { float t = x / 63f; float a = fadeToLeft ? 0.38f + 0.62f * t : 1f - 0.62f * t; tex.SetPixel(x, 0, new Color(1, 1, 1, a)); }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
    }
    static RectTransform CommonParent(Transform a, Transform b)
    {
        var up = new HashSet<IntPtr>();
        for (var t = a; t != null; t = t.parent) up.Add(t.Pointer);
        for (var t = b; t != null; t = t.parent) if (up.Contains(t.Pointer)) return t.GetComponent<RectTransform>();
        return null;
    }
    static bool IsUnder(Transform child, Transform parent) { for (var t = child; t != null; t = t.parent) if (t.Pointer == parent.Pointer) return true; return false; }
    static (Vector2 min, Vector2 max) RectIn(RectTransform rt, Transform space)
    {
        var c = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4); rt.GetWorldCorners(c);
        Vector2 a = space.InverseTransformPoint(c[0]), b = space.InverseTransformPoint(c[2]);
        return (Vector2.Min(a, b), Vector2.Max(a, b));
    }
    static TextMeshProUGUI StackText(TextMeshProUGUI source, Transform parent, string name, float size, TextAlignmentOptions align, Color color)
    {
        var go = UnityEngine.Object.Instantiate(source.gameObject, parent); go.name = name;
        var t = go.GetComponent<TextMeshProUGUI>(); t.enableAutoSizing = false; t.fontSize = size; t.alignment = align; t.color = color; t.text = "";
        t.raycastTarget = false;
        return t;
    }
    static StackRow StackRowAt(Transform parent, Vector2 topLeft, Vector2 size, Color team, bool fadeToLeft, Sprite icon, TextMeshProUGUI font, string name, bool left)
    {
        var go = new GameObject(name); var rt = go.AddComponent<RectTransform>(); rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0, 1); rt.sizeDelta = size; rt.localPosition = new Vector3(topLeft.x, topLeft.y, 0);
        var bg = go.AddComponent<Image>(); bg.sprite = fadeToLeft ? stackFadeLeft : stackFadeRight; bg.color = new Color(team.r, team.g, team.b, 0.92f); bg.raycastTarget = false;
        float h = size.y, pad = h * 0.18f;
        var ig = new GameObject("Icon"); var irt = ig.AddComponent<RectTransform>(); irt.SetParent(rt, false);
        irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f); irt.pivot = new Vector2(0, 0.5f); irt.sizeDelta = new Vector2(h * 0.78f, h * 0.78f); irt.anchoredPosition = new Vector2(pad, 0);
        var im = ig.AddComponent<Image>(); im.sprite = icon; im.preserveAspect = true; im.raycastTarget = false;
        var pending = StackText(font, rt, "Pending", h * 0.55f, TextAlignmentOptions.MidlineLeft, Color.white);
        var prt = pending.rectTransform; prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0, 0.5f);
        prt.offsetMin = new Vector2(pad + h * 0.95f, 0); prt.offsetMax = new Vector2(-pad, 0);
        var value = StackText(font, rt, "Value", h * 0.78f, TextAlignmentOptions.MidlineRight, Color.white);
        var vrt = value.rectTransform; vrt.anchorMin = new Vector2(0, 0); vrt.anchorMax = new Vector2(1, 1); vrt.pivot = new Vector2(1, 0.5f);
        vrt.offsetMin = new Vector2(pad + h, 0); vrt.offsetMax = new Vector2(-pad, 0);
        return new StackRow { Go = go, Bg = bg, Icon = im, Pending = pending, Value = value };
    }
    static Image StackGold(GoalsBar bar)
    {
        var fill = bar._progress; if (fill == null) return null;
        var go = UnityEngine.Object.Instantiate(fill.gameObject, fill.transform.parent); go.name = "FA_DestructionFill";
        go.transform.SetSiblingIndex(fill.transform.GetSiblingIndex());   // behind the conquest fill, so gold shows past it
        var img = go.GetComponent<Image>(); img.color = StackGoldColor; img.raycastTarget = false;
        for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(go.transform.GetChild(i).gameObject);
        return img;
    }
    static Image StackLine(RectTransform box, float h)
    {
        var go = new GameObject("FA_SumLine"); var rt = go.AddComponent<RectTransform>(); rt.SetParent(box, false);
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
        rt.offsetMin = new Vector2(box.rect.width * 0.07f, -h); rt.offsetMax = new Vector2(-box.rect.width * 0.07f, 0); rt.anchoredPosition = new Vector2(0, -h * 0.6f);
        var img = go.AddComponent<Image>(); img.color = new Color(1, 1, 1, 0.85f); img.raycastTarget = false;
        return img;
    }
    static void BuildStack(WarGoalsPanel panel)
    {
        stackPanel = panel;
        var aBox = panel._alphaVictoryPointsText.transform.parent.GetComponent<RectTransform>();
        var bBox = panel._bravoVictoryPointsText.transform.parent.GetComponent<RectTransform>();
        var lca = CommonParent(aBox, bBox) ?? throw new InvalidOperationException("score boxes have no common parent");
        var space = lca.parent ?? throw new InvalidOperationException("score box root has no parent");
        // What moves down: the centre box (both halves and the star). If its common parent also holds the bars, move only its children
        // that hold the score boxes or are not bars.
        var bars = new[] { panel._alphaConquestBar.transform, panel._bravoConquestBar.transform, panel._alphaDestructionBar.transform, panel._bravoDestructionBar.transform };
        var move = new List<RectTransform>();
        if (!bars.Any(b => IsUnder(b, lca))) move.Add(lca);
        else for (int i = 0; i < lca.childCount; i++) { var c = lca.GetChild(i); if (!bars.Any(b => IsUnder(b, c))) { var rt = c.GetComponent<RectTransform>(); if (rt != null) move.Add(rt); } }
        var zonesRoot = CommonParent(panel._zonesAlphaContainer, panel._zonesBravoContainer);
        var zoneMoves = new List<RectTransform>();
        if (zonesRoot != null && !IsUnder(panel._alphaVictoryPointsText.transform, zonesRoot) && !bars.Any(b => IsUnder(b, zonesRoot))) zoneMoves.Add(zonesRoot);
        else foreach (var z in new[] { panel._zonesAlphaContainer, panel._zonesNeutralContainer, panel._zonesBravoContainer }) if (z != null && z.GetComponent<RectTransform>() is RectTransform zr) zoneMoves.Add(zr);
        bool bravoLocal = LocalIsBravo(panel);
        var (aMin, aMax) = RectIn(aBox, space); var (bMin, bMax) = RectIn(bBox, space);
        float boxH = aMax.y - aMin.y, rowH = boxH * 0.49f, gap = Math.Max(1f, boxH * 0.065f), shift = 2 * (rowH + gap);
        stackFadeLeft ??= FadeSprite(true); stackFadeRight ??= FadeSprite(false);
        var font = panel._alphaConquestBar._progressText;
        Color Team(RectTransform box, Color fallback) { var i = box.GetComponent<Image>(); return i != null ? i.color : fallback; }
        Color blue = Team(aBox, new Color(0.11f, 0.37f, 0.58f)), red = Team(bBox, new Color(0.58f, 0.16f, 0.12f));
        var flagSprite = panel._alphaConquestBar._goalSprite; var skullSprite = panel._alphaDestructionBar._goalSprite;
        // The left half is the local team (the panel swaps sides itself); fades run toward the outside.
        stackRows = new[]
        {
            StackRowAt(space, new Vector2(aMin.x, aMax.y), new Vector2(aMax.x - aMin.x, rowH), blue, true, flagSprite, font, "FA_StackFlagL", true),
            StackRowAt(space, new Vector2(aMin.x, aMax.y - rowH - gap), new Vector2(aMax.x - aMin.x, rowH), blue, true, skullSprite, font, "FA_StackSkullL", true),
            StackRowAt(space, new Vector2(bMin.x, bMax.y), new Vector2(bMax.x - bMin.x, rowH), red, false, flagSprite, font, "FA_StackFlagR", false),
            StackRowAt(space, new Vector2(bMin.x, bMax.y - rowH - gap), new Vector2(bMax.x - bMin.x, rowH), red, false, skullSprite, font, "FA_StackSkullR", false),
        };
        stackMoved.Clear();
        foreach (var rt in move.Concat(zoneMoves)) { stackMoved.Add((rt, rt.localPosition)); rt.localPosition -= new Vector3(0, shift, 0); }
        stackLineLeft = StackLine(aBox, Math.Max(1f, gap * 0.7f)); stackLineRight = StackLine(bBox, Math.Max(1f, gap * 0.7f));
        stackGoldLeft = StackGold(panel._alphaConquestBar); stackGoldRight = StackGold(panel._bravoConquestBar);
        if (alphaNextTick != null) alphaNextTick.gameObject.SetActive(false);
        if (bravoNextTick != null) bravoNextTick.gameObject.SetActive(false);
        Log("score_stack_layout", new { root = lca.name, space = space.name, moved = stackMoved.Select(m => m.rt.name).ToArray(), boxH, rowH, gap, shift, bravoLocal,
            flag = flagSprite?.name, skull = skullSprite?.name, gold = stackGoldLeft != null });
    }
    static string Tenths1(int tenths) => "+" + (tenths / 10).ToString(System.Globalization.CultureInfo.InvariantCulture) + "." + (tenths % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
    static void ShowStackRow(StackRow r, int value, string pending, bool grey)
    {
        r.Value.text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        r.Value.color = grey ? new Color(0.62f, 0.62f, 0.6f) : Color.white;
        r.Pending.text = pending ?? "";
    }
    // Every HUD frame, after the bars (UpdateNativeUi).
    static void UpdateStack(WarGoalsPanel panel, View candidate)
    {
        if (stackOff || ledger == null || ledger.ScoreLimit <= 0) return;
        try
        {
            if (stackPanel == null || stackPanel.Pointer != panel.Pointer || stackRows == null) { RemoveStack(); BuildStack(panel); }
            bool bravo = LocalIsBravo(panel);
            var next = zones != null ? ledger.Forecast(zones) : null;
            var (pa, pb) = PendingDestruction(candidate);
            bool window = ledger.DestructionRamp(ledger.NextTick) > 0 || ledger.DestructionAlphaTenths + ledger.DestructionBravoTenths > 0;
            int lc = bravo ? ledger.Bravo : ledger.Alpha, rc = bravo ? ledger.Alpha : ledger.Bravo;
            int ld = bravo ? ledger.DestructionBravo : ledger.DestructionAlpha, rd = bravo ? ledger.DestructionAlpha : ledger.DestructionBravo;
            int lnc = next == null ? 0 : bravo ? next.Bravo : next.Alpha, rnc = next == null ? 0 : bravo ? next.Alpha : next.Bravo;
            int lnd = bravo ? pb : pa, rnd = bravo ? pa : pb;
            ShowStackRow(stackRows[0], lc, lnc > 0 ? Settings.NextTickLabel(lnc) : null, false);
            ShowStackRow(stackRows[1], ld, lnd > 0 ? Tenths1(lnd) : null, ld == 0 && lnd == 0);
            ShowStackRow(stackRows[2], rc, rnc > 0 ? Settings.NextTickLabel(rnc) : null, false);
            ShowStackRow(stackRows[3], rd, rnd > 0 ? Tenths1(rnd) : null, rd == 0 && rnd == 0);
            stackRows[0].Pending.color = new Color(0.8f, 0.9f, 1f); stackRows[2].Pending.color = new Color(1f, 0.86f, 0.82f);
            var grey = panel._alphaDestructionBar._goalGraySprite; var skull = panel._alphaDestructionBar._goalSprite;
            stackRows[1].Icon.sprite = stackRows[3].Icon.sprite = window || grey == null ? skull : grey;
            if (alphaNextTick != null && alphaNextTick.gameObject.activeSelf) alphaNextTick.gameObject.SetActive(false);
            if (bravoNextTick != null && bravoNextTick.gameObject.activeSelf) bravoNextTick.gameObject.SetActive(false);
            if (!stackFirst) { stackFirst = true; Log("score_stack_first", new { lc, ld, lnc, lnd, rc, rd, rnc, rnd, window, total = ledger.TotalAlpha + ":" + ledger.TotalBravo }); }
        }
        catch (Exception e)
        {
            stackOff = true; MelonLogger.Error("FREEDOM_ARROW_SCORE_STACK: " + e.Message + " (plain score box for this session; scoring unaffected)");
            try { RemoveStack(); } catch { }
        }
    }
    // Bar fill: conquest in the team colour, the destruction part solid gold behind it; the label shows "/300".
    static void ShowStackBar(GoalsBar bar, Image gold, int conquest, int total)
    {
        bar._progress.fillAmount = Mathf.Clamp01(conquest / (float)ledger.ScoreLimit);
        if (gold != null) { gold.fillAmount = Mathf.Clamp01(total / (float)ledger.ScoreLimit); if (!gold.gameObject.activeSelf) gold.gameObject.SetActive(true); }
        bar._progressText.text = "/" + ledger.ScoreLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    static void RemoveStack()
    {
        foreach (var (rt, pos) in stackMoved) if (rt != null && !rt.WasCollected) rt.localPosition = pos;
        stackMoved.Clear();
        if (stackRows != null) foreach (var r in stackRows) if (r?.Go != null && !r.Go.WasCollected) UnityEngine.Object.Destroy(r.Go);
        foreach (var i in new[] { stackGoldLeft, stackGoldRight, stackLineLeft, stackLineRight }) if (i != null && !i.WasCollected) UnityEngine.Object.Destroy(i.gameObject);
        stackRows = null; stackGoldLeft = stackGoldRight = stackLineLeft = stackLineRight = null; stackPanel = null; stackFirst = false;
    }
}
