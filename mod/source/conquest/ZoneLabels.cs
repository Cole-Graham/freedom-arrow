using MelonLoader;
using UnityEngine;
using Il2CppTMPro;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppNetworkCommon.Enums;

namespace FreedomArrow.Conquest;
// Zone values as game UI (Lateralus 11 Dec 2026, thread Lateralus UI: "the zone values appear on the top of unit cards when a player is
// hovering over units in the buy menu", "use default/generic Unity font and style", "positioned level with the zone icon (right now they sit
// down and to the right)").
// - Before: IMGUI labels (GUI.Label). IMGUI draws after every uGUI canvas, so they covered the unit card, the shop and every other panel, in
//   Unity's built-in font, at a guessed spot 75 world units above the zone centre.
// - Now: TextMeshProUGUI labels on our own Screen Space Overlay canvas with sortingOrder -30000, so every game canvas (HUD, shop, unit card,
//   menus) draws over them; the font is the game's own Inter TMP font (Inter-SemiBold, else Inter-Bold, else TMP's default).
// - Place: the zone's own icon (ObjectiveZoneScript.LabelInstance, a world-space SpriteRenderer group: _labelBorder / _labelBackground). Its
//   renderer bounds are projected to the screen; the value sits level with the icon's centre, a small gap right of its right edge. Zones
//   whose icon is not found keep the old spot (logged once).
// - Style C, colour fill (Lateralus 11 Dec 17:4x: "Style C, but using color fill instead of color glow. Keep the thin black border on the
//   text", then "grey", "queue it"): Inter ExtraBold, text filled with the owner's colour (own team blue, enemy red; observers and replays:
//   Alpha blue, Bravo red; the game's BAColors, below), neutral grey, thin black TMP outline. Preview: work/zone-values-1211/style_C_fill.png (BA Codex work). Shown only while NativeUi.OnGUI drew them this frame or the last, so every existing gate (menus, match end, guards) still hides
//   them. Logs: first placement per path, the first error (then the IMGUI path's labelsOff handling turns labels off).
static class ZoneLabels
{
    sealed class Label { public RectTransform Root; public TextMeshProUGUI Text; public string Value = ""; public int Frame; public TeamSide? Owner; }
    static Canvas canvas;
    static readonly Dictionary<int, Label> labels = new();
    static int shownFrame = -10;
    static bool saidIcon, saidGuess, saidFont;
    static TMP_FontAsset font;
    static readonly Vector3[] corners = new Vector3[8];

    static TMP_FontAsset Font()
    {
        if (font != null && !font.WasCollected) return font;
        TMP_FontAsset extra = null, bold = null, semi = null;
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (f == null) continue;
            if (f.name == "Inter-ExtraBold") extra = f;
            else if (f.name == "Inter-Bold") bold = f;
            else if (f.name == "Inter-SemiBold") semi = f;
        }
        font = extra ?? bold ?? semi;
        if (!saidFont) { saidFont = true; MelonLogger.Msg($"FREEDOM_ARROW_ZONE_LABELS font {(font != null ? font.name : "TMP default")}"); }
        return font;
    }
    static void Ensure()
    {
        if (canvas != null && !canvas.WasCollected) return;
        labels.Clear();
        var go = new GameObject("FA_ZoneLabels");
        UnityEngine.Object.DontDestroyOnLoad(go);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -30000;   // under every game canvas
        MelonLogger.Msg("FREEDOM_ARROW_ZONE_LABELS canvas made: Screen Space Overlay, sortingOrder -30000 (game UI draws over the values)");
    }
    static TextMeshProUGUI Text(Transform parent, string name, Color color)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        var f = Font(); if (f != null) t.font = f;
        t.color = color; t.raycastTarget = false; t.richText = false; t.enableWordWrapping = false;
        t.alignment = TextAlignmentOptions.MidlineLeft; t.overflowMode = TextOverflowModes.Overflow;
        var r = t.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0f, 0.5f);
        return t;
    }
    static Label Get(int uid)
    {
        if (labels.TryGetValue(uid, out var l) && l.Root != null && !l.Root.WasCollected) return l;
        var go = new GameObject("FA_ZoneValue_" + uid); go.transform.SetParent(canvas.transform, false);
        var root = go.AddComponent<RectTransform>(); root.anchorMin = root.anchorMax = Vector2.zero; root.pivot = new Vector2(0f, 0.5f);
        l = new Label { Root = root, Text = Text(go.transform, "Value", Neutral) };
        l.Text.outlineWidth = 0.2f; l.Text.outlineColor = new Color32(0, 0, 0, 235);   // thin black border (per-label material instance)
        labels[uid] = l;
        return l;
    }
    // The icon's screen box from its renderers; false if the zone has no visible icon object.
    static bool IconRect(ObjectiveZoneScript zone, Camera cam, out Rect r)
    {
        r = default;
        var li = zone.LabelInstance;
        if (li == null || !li.gameObject.activeInHierarchy) return false;
        SpriteRenderer sr = li._labelBorder;
        if (sr == null || !sr.enabled) sr = li._labelBackground;
        if (sr == null || !sr.enabled) return false;
        var b = sr.bounds; var c = b.center; var e = b.extents;
        int n = 0;
        for (int i = 0; i < 8; i++) corners[n++] = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var s = cam.WorldToScreenPoint(corners[i]); if (s.z <= 0) return false;
            x0 = Math.Min(x0, s.x); x1 = Math.Max(x1, s.x); y0 = Math.Min(y0, s.y); y1 = Math.Max(y1, s.y);
        }
        r = Rect.MinMaxRect(x0, y0, x1, y1);   // screen pixels, y up
        return true;
    }
    // From View.DrawWeights during NativeUi.OnGUI (repaint). guessY: the old spot (screen pixels, y up) used when the icon is not found.
    // The game's own zone colours (Lateralus 11 Dec 17:4x: "can't you find out the exact colors the game actually uses for the zones?").
    // ObjectiveZoneScript.SetColor(TeamSide) (0x2AF530) -> GetObjectiveColor (0x2AEC00): own team BAColors.Player (+0x110, default #1990E7),
    // enemy BAColors.Enemy (= EnemyColors[0], default #E52C23), no owner BAColors.White; a spectator sees Alpha as Player and Bravo as Enemy.
    // Read at run time, so any change the game makes to them is followed. Neutral: BAColors.Gray (#B9AEAE), grey as Lateralus picked.
    static Color Neutral => Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Gray;
    static Color OwnerColor(TeamSide owner)
    {
        if (owner != TeamSide.Alpha && owner != TeamSide.Bravo) return Neutral;
        var Blue = Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Player; var Red = Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Enemy;
        TeamSide me = TeamSide.Spectators;
        try { me = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer?.TeamSide ?? TeamSide.Spectators; } catch { }
        bool mine = me == TeamSide.Alpha || me == TeamSide.Bravo ? owner == me : owner == TeamSide.Alpha;
        return mine ? Blue : Red;
    }
    public static void Place(ObjectiveZoneScript zone, Camera cam, string value, float size, Vector2 guess, TeamSide owner)
    {
        Ensure();
        shownFrame = Time.frameCount;
        if (!canvas.enabled) canvas.enabled = true;
        var l = Get(zone.Data.UID);
        l.Frame = Time.frameCount;
        Vector2 at;
        if (IconRect(zone, cam, out var icon))
        {
            at = new Vector2(icon.xMax + size * 0.3f, icon.center.y);
            if (!saidIcon) { saidIcon = true; MelonLogger.Msg($"FREEDOM_ARROW_ZONE_LABELS zone {zone.Data.UID}: level with its icon ({icon.width:0}x{icon.height:0} px at {icon.center.x:0},{icon.center.y:0})"); }
        }
        else
        {
            at = guess;
            if (!saidGuess) { saidGuess = true; MelonLogger.Msg($"FREEDOM_ARROW_ZONE_LABELS zone {zone.Data.UID}: icon not found, old spot used"); }
        }
        if (l.Value != value) { l.Value = value; l.Text.SetText(value); }
        if (l.Owner != owner) { l.Owner = owner; l.Text.color = OwnerColor(owner); }
        if (Math.Abs(l.Text.fontSize - size) > 0.1f) l.Text.fontSize = size;
        l.Root.anchoredPosition = at;
        if (!l.Root.gameObject.activeSelf) l.Root.gameObject.SetActive(true);
    }
    // Hides a zone that was not placed this frame (off screen, behind the camera).
    public static void Skip(ObjectiveZoneScript zone)
    {
        if (zone?.Data != null && labels.TryGetValue(zone.Data.UID, out var l) && l.Root != null && !l.Root.WasCollected && l.Root.gameObject.activeSelf)
            l.Root.gameObject.SetActive(false);
    }
    // Prototype.OnUpdate, every frame: hide all when OnGUI did not place them this frame or the last (a gate closed, or the battle ended).
    public static void Frame()
    {
        if (canvas == null || canvas.WasCollected || !canvas.enabled) return;
        if (Time.frameCount - shownFrame > 1) { canvas.enabled = false; return; }
        foreach (var l in labels.Values)   // zones not placed in the last drawn frame (another map, off screen)
            if (l.Frame < shownFrame && l.Root != null && !l.Root.WasCollected && l.Root.gameObject.activeSelf) l.Root.gameObject.SetActive(false);
    }
}
