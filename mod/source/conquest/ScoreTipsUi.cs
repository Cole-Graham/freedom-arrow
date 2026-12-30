using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD.GameModes.WarGoals;

namespace FreedomArrow.Conquest;
// Tooltips on the score box (Lateralus 27 Dec 2026, thread Lateralus UI: "I want B"; texts in ScoreTips.cs).
// - One transparent plate with the game's own tooltip over each part: clock, round bar, flag rows, skull rows, trade lead strip, total, /300 bars
//   and zone dots. The plates lie on top, so the game's own texts there (they state the vanilla rules: "The battle ends at the end of the third
//   phase") do not show. A plate is a copy of the game's "Zones (tooltip)" object. That one stays at the dots' old place under our rows, so it
//   is switched off while the score box is up.
// - Once a match second: plate places and texts. The game writes a tooltip's text only when it opens, so the open one is written here too.
// No hook of its own: UpdateStack calls it (the War Goals panel update). A plate catches the mouse: no map click through the score box.
// Logs: score_tips_made once a match (places and titles), score_tips_live at the first rewrite of an open tooltip, FREEDOM_ARROW_SCORE_TIPS at the
// first error; then the tooltips are off for the session and the score box stays.
public sealed partial class Prototype
{
    sealed class TipPlate { public GameObject Go; public RectTransform Rt; public UiTooltip Tip; public string Title, Text; }
    static TipPlate[] tipPlates; static GameObject tipNativeZones; static bool tipsOff, tipsSaid, tipsLiveSaid; static int tipsSecond = -1;
    static RectTransform Rt(Component c) => c == null ? null : c.GetComponent<RectTransform>();
    // the HUD pieces a tooltip covers; empty = not on screen now
    static List<RectTransform> TipParts(ScoreTip tip, WarGoalsPanel panel)
    {
        var parts = new List<RectTransform>();
        void Add(RectTransform rt) { if (rt != null && rt.gameObject.activeInHierarchy) parts.Add(rt); }
        switch (tip)
        {
            case ScoreTip.Clock: Add(Rt(panel._timeText.transform.parent)); break;
            case ScoreTip.Round: if (panel._phaseText.gameObject.activeInHierarchy) Add(Rt(panel._phaseText.transform.parent)); break;
            case ScoreTip.FlagL: Add(Rt(stackRows[0].Go.transform)); break;
            case ScoreTip.SkullL: Add(Rt(stackRows[1].Go.transform)); break;
            case ScoreTip.FlagR: Add(Rt(stackRows[2].Go.transform)); break;
            case ScoreTip.SkullR: Add(Rt(stackRows[3].Go.transform)); break;
            case ScoreTip.LeadL: Add(Rt(leadStrips[0].Go.transform)); break;
            case ScoreTip.LeadR: Add(Rt(leadStrips[1].Go.transform)); break;
            case ScoreTip.Total: Add(Rt(panel._alphaVictoryPointsText.transform.parent)); Add(Rt(panel._bravoVictoryPointsText.transform.parent)); break;
            case ScoreTip.BarL: Add(Rt(panel._alphaConquestBar)); break;
            case ScoreTip.BarR: Add(Rt(panel._bravoConquestBar)); break;
            default: foreach (var box in new[] { panel._zonesAlphaContainer, panel._zonesNeutralContainer, panel._zonesBravoContainer }) for (int i = 0; i < box.childCount; i++) Add(Rt(box.GetChild(i))); break;
        }
        return parts;
    }
    static void MakeTips(WarGoalsPanel panel, Transform space)
    {
        UiTooltip zonesTip = null;
        foreach (var t in panel.GetComponentsInChildren<UiTooltip>(true)) if (t.Data.TitleLocKey == "ui_wargoal_objective_zones") { zonesTip = t; break; }
        var plates = new TipPlate[Enum.GetValues<ScoreTip>().Length]; tipPlates = plates;
        for (int i = 0; i < plates.Length; i++)
        {
            GameObject go;
            if (zonesTip != null) go = UnityEngine.Object.Instantiate(zonesTip.gameObject, space);
            else { go = new GameObject(); go.AddComponent<RectTransform>().SetParent(space, false); go.AddComponent<Image>().color = Color.clear; }
            go.name = "FA_Tip" + (ScoreTip)i; plates[i] = new TipPlate { Go = go, Rt = go.GetComponent<RectTransform>() };
            plates[i].Tip = (zonesTip != null ? go.GetComponent<UiTooltip>() : FreedomArrow.KdIncomeHud.MakeTip(go)) ?? throw new InvalidOperationException("no game tooltip to copy");
            var im = go.GetComponent<Image>(); if (im != null) im.raycastTarget = true;
            var rt = plates[i].Rt; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0, 1); rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            go.SetActive(false);
        }
        if (zonesTip != null && zonesTip.gameObject.activeSelf) { tipNativeZones = zonesTip.gameObject; tipNativeZones.SetActive(false); }
    }
    static void UpdateTips(WarGoalsPanel panel, View candidate, bool bravo, TickForecast next)
    {
        if (tipsOff) return;
        double shown = ShownElapsed(); int second = (int)Math.Floor(shown);
        if (tipPlates != null && second == tipsSecond) return;
        tipsSecond = second;
        try
        {
            var space = stackRows[0].Go.transform.parent;
            if (tipPlates == null) MakeTips(panel, space);
            var (lead, tenths, known) = TradeNow(candidate);
            var state = new ScoreTipState { Ledger = ledger, Shown = shown, BravoLeft = bravo, Observer = FreedomArrow.ObserverRuler.Observer(), Zh = FreedomArrow.FaUi.Chinese(),
                Zones = zones ?? new List<Zone>(), Next = next, Lead = lead, LeadTenths = tenths, LeadKnown = known, Input = DestructionForTick(candidate) };
            TipPlate changed = null; TooltipService service = null; IntPtr open = IntPtr.Zero;
            if (GameServices.TryGetService<TooltipService>(out service) && service._hoverShown && service._hoverOwner != null) open = service._hoverOwner.Pointer;
            for (int i = 0; i < tipPlates.Length; i++)
            {
                var p = tipPlates[i]; var parts = TipParts((ScoreTip)i, panel); bool on = parts.Count > 0;
                if (p.Go.activeSelf != on) p.Go.SetActive(on);
                if (!on) continue;
                Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
                foreach (var rt in parts) { var (a, b) = RectIn(rt, space); min = Vector2.Min(min, a); max = Vector2.Max(max, b); }
                var at = new Vector3(min.x, max.y, 0); if ((p.Rt.localPosition - at).sqrMagnitude > 0.01f) p.Rt.localPosition = at;
                if ((p.Rt.sizeDelta - (max - min)).sqrMagnitude > 0.01f) p.Rt.sizeDelta = max - min;
                var (title, text) = ScoreTips.Build((ScoreTip)i, state);
                if (title == p.Title && text == p.Text) continue;
                p.Title = title; p.Text = text; var d = p.Tip.Data; d.TitleLocKey = title; d.TextLocKey = text; d.FollowCursor = true; FreedomArrow.TipText.Put(p.Tip, d);
                if (open != IntPtr.Zero && p.Tip.Pointer == open) changed = p;
            }
            if (changed != null && service._hoverTooltip is UiTooltipPrefab box && box._title != null && box._text != null)
            {
                box._title.text = changed.Title; box._text.text = changed.Text;
                if (!tipsLiveSaid) { tipsLiveSaid = true; Log("score_tips_live", new { changed.Go.name, changed.Title }); }
            }
            if (!tipsSaid)
            {
                tipsSaid = true;
                Log("score_tips_made", new { service = service != null, nativeZonesOff = tipNativeZones != null, state.Observer, state.Zh,
                    plates = tipPlates.Select(p => new { p.Go.name, on = p.Go.activeSelf, x = p.Rt.localPosition.x, y = p.Rt.localPosition.y, w = p.Rt.sizeDelta.x, h = p.Rt.sizeDelta.y, p.Title }).ToArray() });
                MelonLogger.Msg($"FREEDOM_ARROW_SCORE_TIPS on: {tipPlates.Length} tooltips on the score box (no hook of its own; drawn with the score rows)");
            }
        }
        catch (Exception e)
        {
            tipsOff = true; MelonLogger.Error("FREEDOM_ARROW_SCORE_TIPS: " + e.Message + " (no score box tooltips this session; the score box stays)");
            Log("score_tips_failed", new { error = e.ToString() }); try { RemoveTips(); } catch { }
        }
    }
    static void RemoveTips()
    {
        if (tipPlates != null) foreach (var p in tipPlates) if (p?.Go != null && !p.Go.WasCollected) UnityEngine.Object.Destroy(p.Go);
        if (tipNativeZones != null && !tipNativeZones.WasCollected) tipNativeZones.SetActive(true);
        tipPlates = null; tipNativeZones = null; tipsSaid = false; tipsSecond = -1;
    }
}
