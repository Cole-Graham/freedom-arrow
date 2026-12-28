using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.UI.Labels.Systems;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow.Conquest;
// Zone values as part of the game's own zone icon. Lateralus 27 Dec 2026 (thread Lateralus3): "I don't like how the zone values are displayed, they kind of
// float around and feel detached from the zones themselves", then "I like C [a tab from the ring], but it needs a bit more padding on the right side of the
// zone value number" and "Yes keep them bigger when zoomed out".
// - The icon (prefab ObjectiveZoneLabel) is a group of SpriteRenderers in the world. ObjectiveZoneLabelSystem turns it to the camera and scales it every frame.
//   The tab is three more sprites under the same parent (LabelBody), so it moves, turns, scales and hides behind hills with the icon, without work per frame.
// - Materials are copies of the icon's own letter material (ObjZone_Icon, HDRP/Unlit). As in ObjectiveZoneLabel.SetZoneIcon the picture goes into the
//   material's main texture too; the shader takes the colour from the material, not from the renderer.
// - The outline has the colour of the icon's ring, read from its material four times a second: owner, neutral, observers and the game's colour settings.
// - Pictures: icons/zone-values.png, made by tools/zone-values/make_sheet.py (+1 to +20).
// Until then: text on a screen overlay that followed the icon. It sat 50 px too low (anchored to the bottom of a 100 px box) and was measured from the
// icon's glow, and the game font was never found ("Inter-ExtraBold SDF" is its name).
static class ZoneLabels
{
    const int CW = 460, CH = 260, TW = 368, TH = 128, Width = 1840, Height = 772;   // the sheet: make_sheet.py
    const float TabX = 3.2f; static readonly float[] NumberX = { 2.502f, 2.95f };    // from the centre of the ring; one digit, two digits
    static readonly Color Dark = new(10 / 255f, 14 / 255f, 18 / 255f, 0.94f);
    sealed class Tag { public GameObject Root; public SpriteRenderer Fill, Line, Number; public Material LineColor; public int Value; public Color Color; }
    static readonly Dictionary<int, Tag> tags = new();
    static readonly Dictionary<(int, int), Sprite> sprites = new();
    static Texture2D sheet; static Material dark, white; static float next; static int placed; static bool saidPlaced, saidNoIcon, saidValue;

    static bool Alive(UnityEngine.Object o) => o != null && !o.WasCollected;
    static T Keep<T>(T o) where T : UnityEngine.Object { o.hideFlags = HideFlags.DontUnloadUnusedAsset; return o; }
    static Texture2D Sheet()
    {
        if (Alive(sheet)) return sheet;
        using var s = typeof(ZoneLabels).Assembly.GetManifestResourceStream("FreedomArrow.icons.zone-values.png") ?? throw new InvalidOperationException("zone-values.png is not in the DLL");
        using var m = new MemoryStream(); s.CopyTo(m); sprites.Clear();
        var t = Keep(new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "FA_ZoneValues", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 });
        if (!ImageConversion.LoadImage(t, (Il2CppStructArray<byte>)m.ToArray(), true) || t.width != Width || t.height != Height) throw new InvalidOperationException($"zone-values.png is {t.width}x{t.height}, not {Width}x{Height}");
        return sheet = t;
    }
    // row 0: tab filled, outline, the same for two digits; row 1: the numbers from +1
    static Sprite Picture(int row, int i)
    {
        var t = Sheet(); if (sprites.TryGetValue((row, i), out var s) && Alive(s)) return s;
        var r = row == 0 ? new Rect(CW * i, Height - CH, CW, CH) : new Rect(TW * (i % 5), Height - CH - TH * (i / 5 + 1), TW, TH);   // from the bottom left
        return sprites[(row, i)] = Keep(Sprite.Create(t, r, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect));
    }
    static Material Copy(SpriteRenderer icon, Color c) { var m = Keep(new Material(icon.sharedMaterial)); m.mainTexture = Sheet(); m.color = c; return m; }
    static SpriteRenderer Part(GameObject root, SpriteRenderer icon, string name, int order, Material m)
    {
        var go = new GameObject(name) { layer = icon.gameObject.layer }; go.transform.SetParent(root.transform, false);
        var r = go.AddComponent<SpriteRenderer>(); r.sharedMaterial = m; r.sortingLayerID = icon.sortingLayerID; r.sortingOrder = order; r.renderingLayerMask = icon.renderingLayerMask; return r;
    }
    static Tag Make(int uid, ObjectiveZoneLabel label)
    {
        var icon = label._labelCenterIcon; if (tags.Remove(uid, out var old) && Alive(old.LineColor)) UnityEngine.Object.Destroy(old.LineColor);
        if (!Alive(dark)) dark = Copy(icon, Dark); if (!Alive(white)) white = Copy(icon, Color.white);
        var root = new GameObject("FA_ZoneValue") { layer = icon.gameObject.layer }; root.transform.SetParent(icon.transform.parent, false);
        root.transform.localPosition = icon.transform.localPosition; root.transform.localRotation = icon.transform.localRotation;   // the letter is turned round to face the camera, so +x is right on the screen
        var t = new Tag { Root = root, LineColor = Copy(icon, Color.white), Color = Color.white };
        t.Fill = Part(root, icon, "Tab", 5, dark); t.Line = Part(root, icon, "Outline", 6, t.LineColor); t.Number = Part(root, icon, "Value", 7, white);
        t.Fill.transform.localPosition = t.Line.transform.localPosition = new Vector3(TabX, 0f, 0f);
        return tags[uid] = t;
    }
    // From NativeUi.OnGUI (repaint) while the values may show; four times a second is enough for a new owner. Returns the number of zones with a value.
    public static int Place(IEnumerable<(ObjectiveZoneScript zone, int value)> zones)
    {
        if (Time.unscaledTime < next) return placed; next = Time.unscaledTime + 0.25f; placed = 0;
        foreach (var (zone, value) in zones)
        {
            var label = zone.LabelInstance; int uid = zone.Data.UID;
            if (!Alive(label) || !Alive(label._labelCenterIcon) || !Alive(label._labelBorder)) { if (!saidNoIcon) { saidNoIcon = true; MelonLogger.Msg($"FREEDOM_ARROW_ZONE_LABELS zone {uid}: no icon object yet"); } continue; }
            if (value < 1 || value > 20) { if (!saidValue) { saidValue = true; MelonLogger.Error($"FREEDOM_ARROW_ZONE_LABELS zone {uid}: value {value} has no picture (1 to 20, tools/zone-values/make_sheet.py)"); } continue; }
            if (!tags.TryGetValue(uid, out var t) || !Alive(t.Root)) t = Make(uid, label);
            if (t.Value != value)
            {
                t.Value = value; int wide = value > 9 ? 1 : 0; t.Fill.sprite = Picture(0, 2 * wide); t.Line.sprite = Picture(0, 2 * wide + 1); t.Number.sprite = Picture(1, value - 1);
                t.Number.transform.localPosition = new Vector3(NumberX[wide], 0f, 0f);
            }
            var c = label._labelBorder.sharedMaterial.color; if (c != t.Color) t.LineColor.color = t.Color = c;
            if (!t.Root.activeSelf) t.Root.SetActive(true);
            placed++;
            if (!saidPlaced) { saidPlaced = true; MelonLogger.Msg($"FREEDOM_ARROW_ZONE_LABELS zone {uid}: +{value} is part of its icon (material {label._labelCenterIcon.sharedMaterial.name}, layer {t.Root.layer}, ring colour {c.r:0.##} {c.g:0.##} {c.b:0.##})"); }
        }
        return placed;
    }
    // match end, leaving, the developer's overlay switch, a fault: the icons stay as the game has them
    public static void Hide() { next = 0f; foreach (var t in tags.Values) if (Alive(t.Root)) t.Root.SetActive(false); }
}

// Lateralus 27 Dec 2026: "Yes keep them bigger when zoomed out". The game grows an icon with its distance from the camera (UiConfig: scale 2 at 50 to 20 at 2,000), so it
// keeps its size on the screen; past 2,000 the scale stays and the icon shrinks (14 px at 1440p for the far zones of his 20 Dec screenshot). Zone icons now grow
// along the same line to 3,550. The distances are shared with the spawn and mission markers, so only the zone icons' system gets a copy of the settings.
// Hook: ObjectiveZoneLabelSystem's constructor (postfix, once per match, called by EcsLoader.InitUiSequentialSystem). Nothing runs per frame.
static class ZoneIconScale
{
    const float Far = 3550f; static UiConfig copy; static bool off; static int said;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Constructor(typeof(ObjectiveZoneLabelSystem), new[] { typeof(IGameController) }) ?? throw new MissingMethodException("ObjectiveZoneLabelSystem..ctor(IGameController)"), postfix: new HarmonyMethod(typeof(ZoneIconScale), nameof(Made)));
        MelonLogger.Msg("FREEDOM_ARROW_ZONE_ICON_SCALE installed: ObjectiveZoneLabelSystem constructor (once per match)");
    }
    static void Made(ObjectiveZoneLabelSystem __instance)
    {
        if (off) return;
        try
        {
            var c = __instance._config; if (c == null) throw new InvalidOperationException("no UiConfig");
            float near = c.LabelsMinScaleDistance, end = c.LabelsMaxScaleDistance, small = c.ObjectiveLabelMinScale, big = c.ObjectiveLabelMaxScale;
            if (!(near > 0f && end > near && big > small && small > 0f)) throw new InvalidOperationException($"unexpected scale settings {near} {end} {small} {big}");
            if (end >= Far) return;   // the game does it by itself
            if (copy == null || copy.WasCollected) { copy = UnityEngine.Object.Instantiate(c); copy.hideFlags = HideFlags.DontUnloadUnusedAsset; }
            copy.LabelsMinScaleDistance = near; copy.ObjectiveLabelMinScale = small; copy.LabelsMaxScaleDistance = Far; copy.ObjectiveLabelMaxScale = small + (big - small) * (Far - near) / (end - near);
            __instance._config = copy;
            if (said++ < 3) MelonLogger.Msg($"FREEDOM_ARROW_ZONE_ICON_SCALE applied: zone icons grow to {copy.ObjectiveLabelMaxScale:0.#} at {Far:0} (game: {big:0.#} at {end:0})");
        }
        catch (Exception e) { off = true; MelonLogger.Error("FREEDOM_ARROW_ZONE_ICON_SCALE_FAILED: off for this session, zone icons as in the game. " + e.Message); }
    }
}
