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
//       +2.4             the next tick of both together, under the total (Lateralus 28 Dec 2026, thread Lateralus UI: "1. C 2. Sum with a decimal")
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
    static TextMeshProUGUI[] stackTicks;   // under the totals: 0 left, 1 right
    // C3 trade lead strip (Lateralus 18 Dec 2026, thread Lateralus UI: "I like C3 the most because it makes it clear is specifically about the
    // destruction tick"; "keep the tiers, and use grey strip before round 3"): outside the skull row of the team ahead on traded value, the
    // value lead and 3 chevron slots lit by the next tick's points (Ledger.TradeTier). Grey before the destruction window, team colour in it.
    sealed class LeadStrip { public GameObject Go; public Image Bg; public TextMeshProUGUI Lead; public Image[] Chev; }
    static LeadStrip[] leadStrips;   // 0 left (local team), 1 right
    static Sprite chevSprite; static bool leadSaid;
    // Wider centre, one spacing, /300 bars as tall as the rows (Lateralus 20 Dec 2026, thread Lateralus UI: "A + Light green", "increase the
    // font size of the pending ticks by one size up", "make the /300 bars the same height as the other bars, and make sure all the bars and
    // central rectangles use the same spacing between them"). Native layout (HUD Canvas prefab, War Goals): Time 122 x 26, Phase 122 x 28 and
    // Victory points 122 x 38 (two 60-wide halves, 2 apart) in the centre; team portraits and the goals bars (282 wide, 16-high bars) 2
    // outside it. Every native piece FA resizes or moves is put back by RemoveStack (stackUndo).
    const float HalfScale = 1.2f;                                         // 60 -> 72 units per half (proposal A)
    static readonly Color PendingGreen = new(0.49f, 0.95f, 0.6f, 1f);     // light green: readable on the red rows too
    static readonly List<Action> stackUndo = new();
    static void SetSize(RectTransform rt, Vector2 size)
    {
        var old = rt.sizeDelta; if ((old - size).sqrMagnitude < 0.0001f) return;
        rt.sizeDelta = size; stackUndo.Add(() => { if (rt != null && !rt.WasCollected) rt.sizeDelta = old; });
    }
    static void MoveBy(RectTransform rt, Vector3 delta)
    {
        if (delta.sqrMagnitude < 0.0001f) return;
        var old = rt.localPosition; rt.localPosition = old + delta; stackUndo.Add(() => { if (rt != null && !rt.WasCollected) rt.localPosition = old; });
    }
    static bool PointX(RectTransform rt) => Mathf.Abs(rt.anchorMin.x - rt.anchorMax.x) < 0.001f;
    // The centre column gets 2 * extra wider and everything beside it moves extra outward. Pieces are found by where they are, not by name:
    // a direct child of the panel that is centred on the score box and as wide as it is a centre piece; one that lies wholly left or right
    // of the box is a side piece. Returns what it did, for the log.
    static List<string> WidenCentre(Transform space, RectTransform victory, float boxMinX, float boxMaxX, float extra)
    {
        var done = new List<string>(); float cx = (boxMinX + boxMaxX) / 2, w = boxMaxX - boxMinX;
        for (int i = 0; i < space.childCount; i++)
        {
            var rt = space.GetChild(i).GetComponent<RectTransform>(); if (rt == null || rt.name.StartsWith("FA_", StringComparison.Ordinal) || !PointX(rt)) continue;
            var (min, max) = RectIn(rt, space); float mid = (min.x + max.x) / 2, rw = max.x - min.x;
            if (Mathf.Abs(mid - cx) < 1f && Mathf.Abs(rw - w) < 2.5f)
            {
                if (rt.GetComponent<LayoutGroup>() == null)   // no layout group: fixed-width parts that span it (phase label, phase progress strip) widen too
                    for (int k = 0; k < rt.childCount; k++)
                    {
                        var c = rt.GetChild(k).GetComponent<RectTransform>(); if (c == null || !PointX(c)) continue;
                        if (c.rect.width >= w * 0.9f && c.rect.width <= w + 0.5f) { SetSize(c, c.sizeDelta + new Vector2(2 * extra, 0)); done.Add("wide " + rt.name + "/" + c.name); }
                    }
                SetSize(rt, rt.sizeDelta + new Vector2(2 * extra, 0)); done.Add("wide " + rt.name);
            }
            else if (max.x <= boxMinX + 0.5f) { MoveBy(rt, new Vector3(-extra, 0, 0)); done.Add("left " + rt.name); }
            else if (min.x >= boxMaxX - 0.5f) { MoveBy(rt, new Vector3(extra, 0, 0)); done.Add("right " + rt.name); }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(victory);
        return done;
    }
    // A conquest bar ("/300" box + progress bar): as tall as a row, its two parts `gap` apart, its top on the flag row's top and its inner
    // end `gap` from the score box. The bar's own layout group (middle right, children keep their size) does the rest.
    static string FitBar(GoalsBar bar, Transform space, float rowH, float gap, float top, float boxMinX, float boxMaxX)
    {
        var rt = bar.GetComponent<RectTransform>(); if (rt == null) return "no rect";
        var hlg = rt.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null)
        {
            float sp = hlg.spacing; bool fe = hlg.childForceExpandWidth;
            hlg.spacing = gap; hlg.childForceExpandWidth = false; stackUndo.Add(() => { if (hlg != null && !hlg.WasCollected) { hlg.spacing = sp; hlg.childForceExpandWidth = fe; } });
        }
        float content = 0; int parts = 0;
        for (int k = 0; k < rt.childCount; k++)
        {
            var c = rt.GetChild(k).GetComponent<RectTransform>(); if (c == null || !c.gameObject.activeSelf || c.name.StartsWith("FA_", StringComparison.Ordinal)) continue;
            if (Mathf.Abs(c.anchorMin.y - c.anchorMax.y) < 0.001f) SetSize(c, new Vector2(c.sizeDelta.x, rowH));
            content += c.rect.width; parts++;
        }
        SetSize(rt, new Vector2(hlg != null && parts > 0 ? content + gap * (parts - 1) : rt.sizeDelta.x, rowH));
        LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        var (min, max) = RectIn(rt, space); bool left = (min.x + max.x) / 2 < (boxMinX + boxMaxX) / 2;
        MoveBy(rt, new Vector3(left ? boxMinX - gap - max.x : boxMaxX + gap - min.x, top - max.y, 0));
        return $"{rt.name}: {(left ? "left" : "right")}, {parts} parts, {max.x - min.x:0.#} x {rowH:0.#}";
    }
    static Image stackGoldLeft, stackGoldRight, stackLineLeft, stackLineRight, stackTeamLeft, stackTeamRight;
    static Sprite stackFadeLeft, stackFadeRight;
    static float stackBannerDrop;
    static readonly Color SkullGold = new(1f, 0.82f, 0.05f, 1f);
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
        irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f); irt.pivot = new Vector2(0, 0.5f); irt.sizeDelta = new Vector2(h * 0.62f, h * 0.62f); irt.anchoredPosition = new Vector2(pad, 0);
        var im = ig.AddComponent<Image>(); im.sprite = icon; im.preserveAspect = true; im.raycastTarget = false;
        var pending = StackText(font, rt, "Pending", h * 0.52f, TextAlignmentOptions.MidlineLeft, PendingGreen);   // 0.46 until 20 Dec ("one size up"), light green
        var prt = pending.rectTransform; prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0, 0.5f);
        prt.offsetMin = new Vector2(pad + h * 0.78f, 0); prt.offsetMax = new Vector2(-pad, 0);
        var value = StackText(font, rt, "Value", h * 0.64f, TextAlignmentOptions.MidlineRight, Color.white);
        var vrt = value.rectTransform; vrt.anchorMin = new Vector2(0, 0); vrt.anchorMax = new Vector2(1, 1); vrt.pivot = new Vector2(1, 0.5f);
        vrt.offsetMin = new Vector2(pad + h * 0.8f, 0); vrt.offsetMax = new Vector2(-pad, 0);
        return new StackRow { Go = go, Bg = bg, Icon = im, Pending = pending, Value = value };
    }
    // A chevron pointing right, drawn once (the left strip mirrors it).
    // A chevron pointing left or right, drawn once each (no mirrored transforms: the 19 Dec dev.17 test showed a flipped chevron
    // drawn outside the strip, because the flip turned around the wrong edge).
    static Sprite chevSpriteR;
    static Sprite ChevronSprite(bool pointLeft)
    {
        if (pointLeft ? chevSprite != null : chevSpriteR != null) return pointLeft ? chevSprite : chevSpriteR;
        const int N = 32; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float u = (x + 0.5f) / N, v = (y + 0.5f) / N; if (pointLeft) u = 1f - u;   // drawn pointing right
            float left = 0.12f + 0.5f * (1f - Math.Abs(2f * v - 1f));
            float a = Mathf.Clamp01(Math.Min(u - left, left + 0.34f - u) * N + 0.5f) * Mathf.Clamp01(Math.Min(v, 1f - v) * N * 2f);
            tex.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        if (pointLeft) chevSprite = sp; else chevSpriteR = sp;
        return sp;
    }
    // Design A (Lateralus 19 Dec 2026, "queue A"; "make sure the red side also has good design"): the strip uses the skull row's own
    // colour and fade, strong next to the row and lighter toward the outside; the chevrons sit evenly spaced at the inner end and point
    // outward, toward the team ahead; the lead fills the rest without being cut off. The red strip is the exact mirror of the blue one.
    static LeadStrip LeadStripAt(Transform parent, Vector2 topLeft, Vector2 size, bool left, TextMeshProUGUI font)
    {
        var go = new GameObject(left ? "FA_TradeLeadL" : "FA_TradeLeadR"); var rt = go.AddComponent<RectTransform>(); rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0, 1); rt.sizeDelta = size; rt.localPosition = new Vector3(topLeft.x, topLeft.y, 0);
        var bg = go.AddComponent<Image>(); bg.sprite = left ? stackFadeLeft : stackFadeRight; bg.raycastTarget = false;
        float h = size.y, pad = h * 0.2f, c = h * 0.5f, step = c * 0.82f;
        var chev = new Image[3];
        for (int i = 0; i < 3; i++)
        {   // slot 0 is next to the skull row
            var cg = new GameObject("Chevron" + i); var crt = cg.AddComponent<RectTransform>(); crt.SetParent(rt, false);
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(left ? 1 : 0, 0.5f); crt.sizeDelta = new Vector2(c, c);
            crt.anchoredPosition = new Vector2(left ? -pad - i * step : pad + i * step, 0);
            var ci = cg.AddComponent<Image>(); ci.sprite = ChevronSprite(left); ci.raycastTarget = false; chev[i] = ci;
        }
        var lead = StackText(font, rt, "Lead", h * 0.5f, left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight, Color.white);
        lead.enableWordWrapping = false; lead.overflowMode = TextOverflowModes.Overflow;   // dev.17 cut "+2.3k" to "+2...."
        var lrt = lead.rectTransform; lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 1); lrt.pivot = new Vector2(0.5f, 0.5f);
        float room = pad + 2 * step + c + pad * 0.5f;
        lrt.offsetMin = new Vector2(left ? pad : room, 0); lrt.offsetMax = new Vector2(left ? -room : -pad, 0);
        go.SetActive(false);
        return new LeadStrip { Go = go, Bg = bg, Lead = lead, Chev = chev };
    }
    static string LeadText(double v)
    {
        v = Math.Abs(v); var ci = System.Globalization.CultureInfo.InvariantCulture;
        return "+" + (v < 1000 ? Math.Round(v).ToString("0", ci) : (Math.Round(v / 100) / 10).ToString("0.0", ci) + "k");
    }
    static void ShowLeadStrips(View candidate, bool bravo)
    {
        if (leadStrips == null) return;
        var (lead, tenths, known) = TradeNow(candidate);
        bool show = Math.Abs(lead) >= 0.5 && ledger != null && !ledger.Finished;
        bool leftAhead = bravo ? lead < 0 : lead > 0;
        bool scoring = ledger != null && ledger.InDestructionWindow(ledger.NextTick);
        for (int s = 0; s < 2; s++)
        {
            var st = leadStrips[s]; if (st?.Go == null || st.Go.WasCollected) continue;
            bool on = show && (s == 0) == leftAhead;
            if (st.Go.activeSelf != on) st.Go.SetActive(on);
            if (!on) continue;
            bool blue = s == 0;   // the left half is the local team, drawn blue (as the rows)
            // the rows' own colours (BuildStack): blue 0.16/0.43/0.66, red 0.62/0.19/0.16, both at 0.92 under the same fade sprite
            st.Bg.color = !scoring ? new Color(0.3f, 0.31f, 0.33f, 0.92f) : blue ? new Color(0.16f, 0.43f, 0.66f, 0.92f) : new Color(0.62f, 0.19f, 0.16f, 0.92f);
            Color lit = !scoring ? new Color(0.85f, 0.85f, 0.85f) : blue ? new Color(0.62f, 0.83f, 1f) : new Color(1f, 0.72f, 0.64f);
            Color off = !scoring ? new Color(0.2f, 0.21f, 0.22f) : blue ? new Color(0.09f, 0.26f, 0.41f) : new Color(0.38f, 0.11f, 0.09f);
            int n = Ledger.TradeTier(tenths);
            for (int i = 0; i < 3; i++) st.Chev[i].color = i < n ? lit : off;
            var t = known ? LeadText(lead) : ""; if (st.Lead.text != t) st.Lead.text = t;
            st.Lead.color = scoring ? Color.white : new Color(0.65f, 0.66f, 0.66f);
            if (!leadSaid) { leadSaid = true; Log("trade_strip_first", new { lead, tenths, tier = n, scoring, known, side = s == 0 ? "left" : "right" }); }
        }
    }
    static Sprite solidSprite;
    static Sprite SolidSprite()
    {
        if (solidSprite != null) return solidSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) tex.SetPixel(x, y, Color.white);
        tex.Apply();
        return solidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
    }
    static Image StackFill(GoalsBar bar, string name, Color color)
    {
        var fill = bar._progress; if (fill == null) return null;
        var go = UnityEngine.Object.Instantiate(fill.gameObject, fill.transform.parent); go.name = name;
        // Solid colour: the native fill sprite fades, so a red layer over gold showed orange (11 Dec test). A plain white sprite, not none:
        // a filled Image without a sprite ignores fillAmount and draws the whole bar (11 Dec, fourth DLL).
        var img = go.GetComponent<Image>(); img.sprite = SolidSprite(); img.type = Image.Type.Filled; img.color = color; img.raycastTarget = false;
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
    // The native total is one centred 18-unit line in a box 38 high. It moves up, and the next tick stands under it, as large as the ticks in the rows.
    static TextMeshProUGUI TotalTick(TextMeshProUGUI total, RectTransform box, float boxH, float size, TextMeshProUGUI font)
    {
        MoveBy(total.rectTransform, new Vector3(0, boxH * 0.145f, 0));
        var t = StackText(font, box, "FA_TotalTick", size, TextAlignmentOptions.Center, PendingGreen);
        t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Overflow;
        var rt = t.rectTransform; rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(1, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0, size * 1.4f); rt.anchoredPosition = new Vector2(0, -boxH * 0.25f);
        return t;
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
        float nativeHalf = aMax.x - aMin.x, nativeMinX = aMin.x, nativeMaxX = bMax.x, extra = Mathf.Round(nativeHalf * (HalfScale - 1f));
        var shaped = new List<string>();
        // the pieces right above the score box (round label, timer): the rows start one gap under the lowest of them
        float above = float.NaN;
        for (int i = 0; i < space.childCount; i++)
        {
            var rt = space.GetChild(i).GetComponent<RectTransform>(); if (rt == null || rt.Pointer == lca.Pointer || !PointX(rt)) continue;
            var (min, max) = RectIn(rt, space);
            if (Mathf.Abs((min.x + max.x) / 2 - (aMin.x + bMax.x) / 2) < 1f && Mathf.Abs(max.x - min.x - (bMax.x - aMin.x)) < 2.5f && min.y >= aMax.y - 0.5f) above = float.IsNaN(above) ? min.y : Mathf.Min(above, min.y);
        }
        if (extra >= 1f) { shaped = WidenCentre(space, lca, aMin.x, bMax.x, extra); (aMin, aMax) = RectIn(aBox, space); (bMin, bMax) = RectIn(bBox, space); }
        float boxH = aMax.y - aMin.y, rowH = boxH * 0.49f, gap = bMin.x - aMax.x;
        if (!(gap >= 1f && gap <= 4f)) gap = 2f;                                  // the native gap between the two halves: the one spacing used everywhere
        float top = float.IsNaN(above) || above - gap < aMax.y || above - gap > aMax.y + 2 * gap ? aMax.y : above - gap;
        float shift = 2 * (rowH + gap) - (top - aMax.y);
        stackFadeLeft ??= FadeSprite(true); stackFadeRight ??= FadeSprite(false);
        var font = panel._alphaConquestBar._progressText;
        // Vanilla's centre box colours (sampled from the score panel; the native box image is white and takes its colour from the sprite).
        Color blue = new(0.16f, 0.43f, 0.66f), red = new(0.62f, 0.19f, 0.16f);
        var flagSprite = panel._alphaConquestBar._goalSprite; var skullSprite = panel._alphaDestructionBar._goalSprite;
        // The left half is the local team (the panel swaps sides itself); fades run toward the outside.
        stackRows = new[]
        {
            StackRowAt(space, new Vector2(aMin.x, top), new Vector2(aMax.x - aMin.x, rowH), blue, true, flagSprite, font, "FA_StackFlagL", true),
            StackRowAt(space, new Vector2(aMin.x, top - rowH - gap), new Vector2(aMax.x - aMin.x, rowH), blue, true, skullSprite, font, "FA_StackSkullL", true),
            StackRowAt(space, new Vector2(bMin.x, top), new Vector2(bMax.x - bMin.x, rowH), red, false, flagSprite, font, "FA_StackFlagR", false),
            StackRowAt(space, new Vector2(bMin.x, top - rowH - gap), new Vector2(bMax.x - bMin.x, rowH), red, false, skullSprite, font, "FA_StackSkullR", false),
        };
        {   // trade lead strips beside the skull rows, outside the box, same height; they keep the native half width
            float w = nativeHalf, ry = top - rowH - gap;
            leadStrips = new[] { LeadStripAt(space, new Vector2(aMin.x - gap - w, ry), new Vector2(w, rowH), true, font),
                                 LeadStripAt(space, new Vector2(bMax.x + gap, ry), new Vector2(w, rowH), false, font) };
        }
        foreach (var bar in new[] { panel._alphaConquestBar, panel._bravoConquestBar })
            try { shaped.Add(FitBar(bar, space, rowH, gap, top, aMin.x, bMax.x)); } catch (Exception e) { shaped.Add("bar not fitted: " + e.Message); }
        stackMoved.Clear();
        foreach (var rt in move.Concat(zoneMoves)) { stackMoved.Add((rt, rt.localPosition)); rt.localPosition -= new Vector3(0, shift, 0); }
        stackBannerDrop = Math.Abs(space.TransformVector(new Vector3(0, shift, 0)).y);   // screen pixels: the FA round banner moves down with the dots
        stackLineLeft = StackLine(aBox, Math.Max(1f, gap * 0.7f)); stackLineRight = StackLine(bBox, Math.Max(1f, gap * 0.7f));
        stackTicks = new[] { TotalTick(panel._alphaVictoryPointsText, aBox, boxH, rowH * 0.52f, font), TotalTick(panel._bravoVictoryPointsText, bBox, boxH, rowH * 0.52f, font) };
        // 11 Dec test: the native fill did not show under a copy, so both layers are ours: gold = total (behind), team colour = conquest (front).
        stackGoldLeft = StackFill(panel._alphaConquestBar, "FA_DestructionFill", StackGoldColor); stackGoldRight = StackFill(panel._bravoConquestBar, "FA_DestructionFill", StackGoldColor);
        stackTeamLeft = StackFill(panel._alphaConquestBar, "FA_ConquestFill", new Color(0.29f, 0.6f, 0.86f)); stackTeamRight = StackFill(panel._bravoConquestBar, "FA_ConquestFill", new Color(0.85f, 0.33f, 0.27f));
        BuildRoundBanner(panel, space, new Vector2(nativeMinX, aMin.y), new Vector2(nativeMaxX, bMax.y), boxH, shift);   // the banner keeps its size
        if (alphaNextTick != null) alphaNextTick.gameObject.SetActive(false);
        if (bravoNextTick != null) bravoNextTick.gameObject.SetActive(false);
        Log("score_stack_layout", new { root = lca.name, space = space.name, moved = stackMoved.Select(m => m.rt.name).ToArray(), boxH, rowH, gap, shift, bravoLocal,
            half = aMax.x - aMin.x, nativeHalf, extra, top, boxTop = aMax.y, shaped,
            flag = flagSprite?.name, skull = skullSprite?.name, gold = stackGoldLeft != null });
    }
    // Round announcements as a HUD strip under the zone dots, in the game's font, on a dark band that fades out at both ends with thin light
    // lines above and below (vanilla-style), instead of the plain IMGUI label. The deployment countdown keeps the IMGUI banner (the HUD panel
    // is hidden then).
    static GameObject roundBanner; static TextMeshProUGUI roundBannerText; static Sprite bannerFade;
    static Sprite BannerSprite()
    {
        if (bannerFade != null) return bannerFade;
        var tex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int x = 0; x < 128; x++) { float t = x / 127f, e = Mathf.Min(t, 1 - t); tex.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.Clamp01(e * 3.2f)))); }
        tex.Apply();
        return bannerFade = Sprite.Create(tex, new Rect(0, 0, 128, 1), new Vector2(0.5f, 0.5f));
    }
    static void BuildRoundBanner(WarGoalsPanel panel, Transform space, Vector2 aMin, Vector2 bMax, float boxH, float shift)
    {
        float w = (bMax.x - aMin.x) * 3.2f, h = boxH * 0.92f, cx = (aMin.x + bMax.x) / 2, top = aMin.y - shift - boxH * 1.15f;
        roundBanner = new GameObject("FA_RoundBanner"); var rt = roundBanner.AddComponent<RectTransform>(); rt.SetParent(space, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(w, h); rt.localPosition = new Vector3(cx, top, 0);
        var bg = roundBanner.AddComponent<Image>(); bg.sprite = BannerSprite(); bg.color = new Color(0.04f, 0.05f, 0.06f, 0.82f); bg.raycastTarget = false;
        foreach (var (y, name) in new[] { (0f, "LineTop"), (-h, "LineBottom") })
        {
            var lg = new GameObject(name); var lrt = lg.AddComponent<RectTransform>(); lrt.SetParent(rt, false);
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1); lrt.pivot = new Vector2(0.5f, 0.5f); lrt.sizeDelta = new Vector2(w * 0.86f, Math.Max(1f, boxH * 0.045f)); lrt.anchoredPosition = new Vector2(0, y);
            var li = lg.AddComponent<Image>(); li.sprite = BannerSprite(); li.color = new Color(1f, 1f, 1f, 0.55f); li.raycastTarget = false;
        }
        roundBannerText = StackText(panel._alphaConquestBar._progressText, rt, "Text", h * 0.52f, TextAlignmentOptions.Center, Color.white);
        var trt = roundBannerText.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        roundBannerText.characterSpacing = 8; roundBannerText.fontStyle = FontStyles.Bold;
        roundBanner.SetActive(false);
    }
    // true when the HUD strip shows the round text (then the IMGUI banner stays off)
    static bool RoundBannerUi => roundBanner != null && !stackOff;
    static void UpdateRoundBanner()
    {
        if (roundBanner == null || roundBanner.WasCollected) return;
        bool deploying = setupEnds >= 0 || view != null && view.Service._isOnline && (DeployPanelShown || OnlineSetupLeft() != null);
        string text = deploying ? null : config.RoundAnnouncement(ShownElapsed(), ledger.Duration);
        if (text == null) { if (roundBanner.activeSelf) roundBanner.SetActive(false); return; }
        if (roundBannerText.text != text) roundBannerText.text = text;
        if (!roundBanner.activeSelf) roundBanner.SetActive(true);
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
            bool window = ledger.InDestructionWindow(ledger.NextTick) || ledger.DestructionAlphaTenths + ledger.DestructionBravoTenths > 0;
            int lc = bravo ? ledger.Bravo : ledger.Alpha, rc = bravo ? ledger.Alpha : ledger.Bravo;
            int ld = bravo ? ledger.DestructionBravo : ledger.DestructionAlpha, rd = bravo ? ledger.DestructionAlpha : ledger.DestructionBravo;
            int lnc = next == null ? 0 : bravo ? next.Bravo : next.Alpha, rnc = next == null ? 0 : bravo ? next.Alpha : next.Bravo;
            int lnd = bravo ? pb : pa, rnd = bravo ? pa : pb;
            ShowStackRow(stackRows[0], lc, lnc > 0 ? Settings.NextTickLabel(lnc) : null, false);
            ShowStackRow(stackRows[1], ld, lnd > 0 ? Tenths1(lnd) : null, ld == 0 && lnd == 0);
            ShowStackRow(stackRows[2], rc, rnc > 0 ? Settings.NextTickLabel(rnc) : null, false);
            ShowStackRow(stackRows[3], rd, rnd > 0 ? Tenths1(rnd) : null, rd == 0 && rnd == 0);
            stackTicks[0].text = Settings.TotalTickLabel(lnc, lnd); stackTicks[1].text = Settings.TotalTickLabel(rnc, rnd);
            var grey = panel._alphaDestructionBar._goalGraySprite; var skull = panel._alphaDestructionBar._goalSprite;
            // Lateralus 11 Dec: "make the skulls the same gold color as the flag icon": always the gold skull (the grey 0 shows it is not active yet).
            // The game's skull sprite is already the flag's gold; the grey one (no gold sprite) gets the gold tint. A gold tint on the gold sprite
            // turned it orange (11 Dec test, third DLL).
            stackRows[1].Icon.sprite = stackRows[3].Icon.sprite = skull ?? grey;
            stackRows[1].Icon.color = stackRows[3].Icon.color = skull != null ? Color.white : SkullGold;
            if (alphaNextTick != null && alphaNextTick.gameObject.activeSelf) alphaNextTick.gameObject.SetActive(false);
            if (bravoNextTick != null && bravoNextTick.gameObject.activeSelf) bravoNextTick.gameObject.SetActive(false);
            ShowLeadStrips(candidate, bravo);
            UpdateRoundBanner();
            UpdateTips(panel, candidate, bravo, next);
            if (!stackFirst) { stackFirst = true; Log("score_stack_first", new { lc, ld, lnc, lnd, rc, rd, rnc, rnd, tickL = stackTicks[0].text, tickR = stackTicks[1].text, window, total = ledger.TotalAlpha + ":" + ledger.TotalBravo }); }
        }
        catch (Exception e)
        {
            stackOff = true; MelonLogger.Error("FREEDOM_ARROW_SCORE_STACK: " + e.Message + " (plain score box for this session; scoring unaffected)");
            try { RemoveStack(); } catch { }
        }
    }
    // Bar fill: conquest in the team colour, the destruction part solid gold behind it; the label shows "/300".
    static void ShowStackBar(GoalsBar bar, Image gold, Image team, int conquest, int total)
    {
        bar._progress.fillAmount = Mathf.Clamp01(conquest / (float)ledger.ScoreLimit);
        if (gold != null) { gold.fillAmount = Mathf.Clamp01(total / (float)ledger.ScoreLimit); if (!gold.gameObject.activeSelf) gold.gameObject.SetActive(true); }
        if (team != null) { team.fillAmount = Mathf.Clamp01(conquest / (float)ledger.ScoreLimit); team.transform.SetAsLastSibling(); }
        bar._progressText.text = "/" + ledger.ScoreLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    static void RemoveStack()
    {
        RemoveTips();
        foreach (var (rt, pos) in stackMoved) if (rt != null && !rt.WasCollected) rt.localPosition = pos;
        stackMoved.Clear();
        for (int i = stackUndo.Count - 1; i >= 0; i--) try { stackUndo[i](); } catch { }
        stackUndo.Clear();
        if (stackRows != null) foreach (var r in stackRows) if (r?.Go != null && !r.Go.WasCollected) UnityEngine.Object.Destroy(r.Go);
        foreach (var i in new[] { stackGoldLeft, stackGoldRight, stackLineLeft, stackLineRight, stackTeamLeft, stackTeamRight }) if (i != null && !i.WasCollected) UnityEngine.Object.Destroy(i.gameObject);
        if (leadStrips != null) foreach (var l in leadStrips) if (l?.Go != null && !l.Go.WasCollected) UnityEngine.Object.Destroy(l.Go);
        if (stackTicks != null) foreach (var t in stackTicks) if (t != null && !t.WasCollected) UnityEngine.Object.Destroy(t.gameObject);
        stackTicks = null; leadStrips = null; leadSaid = false;
        if (roundBanner != null && !roundBanner.WasCollected) UnityEngine.Object.Destroy(roundBanner);
        roundBanner = null; roundBannerText = null;
        stackBannerDrop = 0; stackRows = null; stackGoldLeft = stackGoldRight = stackLineLeft = stackLineRight = stackTeamLeft = stackTeamRight = null; stackPanel = null; stackFirst = false;
    }
}
