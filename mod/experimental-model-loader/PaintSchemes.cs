using System.Text.Json;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.Client.Ecs.Configs.UserItems;

namespace FAModels;
// 0.3.36 paint schemes (Osama 21 Nov 2026, thread 1572407822849810463: "add variants of all the units we have multiple textures for as a paint
// option ... Mainly for Arsenal", "for our Chinese and new models, remove the default skins", "make sure they're Armory quality").
// 0.3.37 (21 Nov 19:3x, "every model from that one chinese creator should have paint schemes"): 73 units, and every FAModels unit without
// schemes hides the donor's vanilla skins.
// The extra colour sets that came with the model packs are shipped as <texture>@<Scheme>.fat next to the default texture, at the same size.
// paint-schemes.json lists the schemes of each unit. On those units the Arsenal paint menu shows "Default" and the pack schemes instead of
// the donor's vanilla skins (which never showed on our models). The choice is local (paint-choices.json, per unit): it never goes into the
// deck or to the game's server, so a player cannot be refused for an unowned skin. It shows in the Arsenal and in the player's own battles.
public partial class Mod
{
    static Dictionary<string, string[]> paintSchemes = new();
    static Dictionary<string, string> paintChoices = new();
    // ROC 28 Nov 2026 (Shawn: "The paint options doesn't work on CM-33"): unit-variant options (CM-33, CM-34 on the CM-32 card) show the base
    // card's paint buttons, so a choice is saved for the base unit only. paint-groups-<pack>.json (base Name -> variant Names) passes it on.
    static Dictionary<string, string[]> paintGroups = new();
    // 0.3.42 (Osama 23 Nov 2026 18:1x "Z-19G should have its naval skin as default"): paint-defaults.json (unit Name -> scheme) sets the scheme
    // a unit shows until the player picks one; picking "Default" still shows the pack's base colours.
    static Dictionary<string, string> paintDefaults = new();
    static string CurrentPaint(string unit) => paintChoices.TryGetValue(unit, out var c) && c != null ? c : paintDefaults.TryGetValue(unit, out var d) && d != null ? d : "";
    static readonly Dictionary<int, Material> paintOrig = new();        // renderer -> its default (shared) material
    static readonly Dictionary<string, Material> paintMats = new();     // default material + scheme -> scheme copy
    const int PaintIdBase = 970000;                                     // button ids: base + index (0 = Default); never sent anywhere
    static readonly Dictionary<string, string> PaintNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Plain"] = "Plain", ["Dust"] = "Desert", ["DustCamo"] = "Desert camo", ["DustMix"] = "Desert mix", ["Camo"] = "Woodland camo",
        ["Mix"] = "Mixed camo", ["dig"] = "Digital", ["Yellow"] = "Yellow", ["YellowMix"] = "Yellow mix", ["Yellowmix"] = "Yellow mix",
        ["Green"] = "Green", ["Navy"] = "Navy grey", ["Black"] = "Black", ["Army"] = "Army green", ["Grey"] = "Grey", ["GreenMix"] = "Green mix",
        ["Camo1"] = "Camo 1", ["Camo2"] = "Camo 2", ["Mix1"] = "Mix 1", ["Mix2"] = "Mix 2",
        ["GreyCamo"] = "Grey camo",
        ["Greenandblack"] = "Green and black", ["Sandandgreen"] = "Sand and green",   // British and Boxer packs (Osama 29 Dec 2026)
        // Eurofighter: the seller's sheet "RAF" has Italian roundels and serials; "British" is ours (28 Dec 2026)
        ["RAF"] = "Italian Air Force", ["British"] = "Royal Air Force", ["Luftwaffe2"] = "Luftwaffe 30+73",
        ["Mosaic"] = "Mosaic camo",   // ROC CM-34 MAISAIKE set (Shawn 27 Nov 2026)   // ROC Mirage 2000-5 second skin (Shawn 26 Nov 2026)
    };
    static string PaintLabel(string s) => s == "" ? "Default" : PaintNames.TryGetValue(s, out var n) ? n : s;
    static string ChoicesFile => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FAModels-paint-choices.json");

    static void InstallPaintSchemes(HarmonyLib.Harmony h)
    {
        var f = Path.Combine(dir, "paint-schemes.json");
        var extras = Directory.Exists(dir) ? Directory.GetFiles(dir, "paint-schemes-*.json").OrderBy(x => x, StringComparer.Ordinal).ToArray() : new string[0];
        if (!File.Exists(f) && extras.Length == 0) { MelonLogger.Msg("FAMODELS_PAINT off: no paint-schemes.json"); return; }
        if (File.Exists(f)) paintSchemes = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(f)) ?? new();
        // Add-on packs (ROC, 26 Nov 2026) bring their own paint-schemes-<pack>.json. A bad add-on file is skipped alone.
        foreach (var extra in extras)
        {
            try { var add = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(extra)) ?? new(); foreach (var kv in add) paintSchemes[kv.Key] = kv.Value; MelonLogger.Msg($"FAMODELS_PAINT add-on {Path.GetFileName(extra)}: {add.Count} unit(s)"); }
            catch (Exception ex) { MelonLogger.Warning($"FAMODELS_PAINT add-on {Path.GetFileName(extra)} skipped: " + ex.Message); }
        }
        var df = Path.Combine(dir, "paint-defaults.json");
        try { if (File.Exists(df)) paintDefaults = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(df)) ?? new(); }
        catch (Exception ex) { MelonLogger.Warning("FAMODELS_PAINT defaults unreadable, base colours: " + ex.Message); }
        try { if (File.Exists(ChoicesFile)) paintChoices = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ChoicesFile)) ?? new(); }
        catch (Exception ex) { MelonLogger.Warning("FAMODELS_PAINT choices unreadable, all default: " + ex.Message); }
        h.Patch(AccessTools.Method(typeof(UnitInfoCard), "SetUnitSkins"), postfix: new HarmonyMethod(typeof(Mod), nameof(AfterSetUnitSkins)));
        foreach (var g in Directory.Exists(dir) ? Directory.GetFiles(dir, "paint-groups-*.json") : new string[0])
            try { foreach (var kv in JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(g)) ?? new()) paintGroups[kv.Key] = kv.Value; }
            catch (Exception ex) { MelonLogger.Warning($"FAMODELS_PAINT groups {Path.GetFileName(g)} skipped: " + ex.Message); }
        MelonLogger.Msg($"FAMODELS_PAINT ready: {paintSchemes.Count} unit(s) with pack paint schemes, {paintDefaults.Count} default(s), {paintChoices.Count} saved choice(s)");
    }

    // 0.3.64 (Lateralus 21 Dec 2026: "I feel like we lost a lot of the custom paintjobs/skins when we moved to the native models, such as the
    // skins on the F-21 Super Tomcat and F-15 Silent Eagle"). FANative 0.3.0 (13 Dec) puts a unit's Arsenal model in place of its battle levels
    // after the unit is built, so the paint applied in AttachNative was on renderers that are then destroyed, and the Arsenal showed the base
    // colours. FANative calls this (by reflection) right after that swap. Returns 1 when the unit has paint schemes and was painted again, 0 when
    // the model is not one of ours with schemes.
    static int repaintLogs;
    public static int RepaintNative(GameObject root)
    {
        if (root == null) return 0;
        foreach (var (r, u) in live)
            if (r == root)
            {
                int n = ApplyPaint(root, u);
                if (repaintLogs++ < 8) MelonLogger.Msg($"FAMODELS_PAINT {u}: Arsenal model swapped in by FANative, paint '{PaintLabel(CurrentPaint(u))}' applied again ({n} renderer(s) with a scheme sheet)");
                return 1;
            }
        return 0;
    }

    // FANative asks before it lets an Armory model go: the scheme copies (paintMats) point to the textures of that model
    // `live` holds only the units with paints, so every native model says here once, by its name, whether a unit that uses it has some. A name never seen: true, the model stays loaded.
    static readonly Dictionary<string, bool> nativePaints = new();
    static void NoteNative(GameObject root, string unit) { var n = root.name; if (n.StartsWith("FA_", StringComparison.Ordinal)) nativePaints[n] = HasPaint(unit) || nativePaints.TryGetValue(n, out var had) && had; }
    public static bool HasPaintSchemes(GameObject root) => root == null || !nativePaints.TryGetValue(root.name, out var has) || has;

    // Called after a model is built for a unit (Apply) and when the player picks a scheme. Returns the number of renderers that show a scheme
    // sheet (0 for the default scheme).
    static bool HasPaint(string unit) => paintSchemes.TryGetValue(unit, out var l) && l is { Length: > 0 };
    // 0.3.68 (Osama 28 Dec 2026: "mirage 2000 paint schemes dramatically lag the game when swapping"): his log had 0.3 to 3.9 s for the first click on each paint and nothing for the second. The sheet's file was read
    // and unpacked in that frame. Now all sheets of a unit's paints are read on a background thread when its paint panel opens; the click only unpacks (about 0.3 s for a 4K sheet). PickPaint logs what a click cost.
    static readonly Dictionary<string, HashSet<string>> paintSheets = new(); static readonly HashSet<string> paintRead = new();   // unit -> the sheets its models use; units whose paints were read
    static void ReadPaints(string unit)
    {
        if (!paintSchemes.TryGetValue(unit, out var list) || list == null || list.Length == 0 || !paintSheets.TryGetValue(unit, out var sheets) || !paintRead.Add(unit)) return;
        var names = new List<string>(); foreach (var t in sheets) foreach (var x in list) names.Add(Path.ChangeExtension(t, null) + "@" + x + ".png");
        var job = new System.Threading.Thread(new System.Threading.ThreadStart(new PaintReader { names = names }.Run)) { IsBackground = true, Name = "FAModels paints" }; job.Start();
    }
    sealed class PaintReader { public List<string> names = new(); public void Run() { foreach (var n in names) PrefetchTextures(n); } }
    static int ApplyPaint(GameObject root, string unit)
    {
        if (root == null || !HasPaint(unit)) return 0;
        var scheme = CurrentPaint(unit); int painted = 0;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            int id = r.GetInstanceID();
            if (!paintOrig.TryGetValue(id, out var orig))
            {
                var m0 = r.sharedMaterial;
                if (m0 == null || !m0.name.StartsWith("FAM_")) continue;
                paintOrig[id] = orig = m0;
                if (m0.GetTexture("_BaseColorMap") is Texture t0 && t0 != null) { if (!paintSheets.TryGetValue(unit, out var set)) paintSheets[unit] = set = new(); set.Add(t0.name.StartsWith("FAM_") ? t0.name.Substring(4) : t0.name); }
            }
            var m = scheme == "" ? orig : PaintMaterial(orig, scheme);
            r.sharedMaterial = m; if (m != orig) painted++;
        }
        return painted;
    }
    // 0.3.69 (Osama 29 Dec 2026, Bulldog: "make sure the 40mm GL and the 50 cal are swappable weapons", "keep in mind the paint schemes though"): the game loads a unit's turrets after its body, so a weapon station of
    // ours joined the unit after its paint was put on and kept the base colours. A unit with a paint is painted again every 0.25 s in its first 5 s (from LateHide); renderers that have it already stay as they are.
    static readonly Dictionary<int, float> paintLateAt = new(); static bool paintLateOff; static int paintLateLogs;
    static void PaintLate(GameObject root, string unit)
    {
        if (paintLateOff || !HasPaint(unit) || CurrentPaint(unit) == "") return;
        try
        {
            int id = root.GetInstanceID(); float now = Time.realtimeSinceStartup;
            if (paintLateAt.TryGetValue(id, out var t) && now >= t && now - t < 0.25f) return;
            if (paintLateAt.Count > 256) paintLateAt.Clear(); paintLateAt[id] = now;
            int before = paintOrig.Count, n = ApplyPaint(root, unit);
            if (paintOrig.Count > before && paintLateLogs++ < 8) MelonLogger.Msg($"FAMODELS_PAINT {unit}: {paintOrig.Count - before} part(s) loaded after the body got paint '{PaintLabel(CurrentPaint(unit))}' ({n} renderer(s) with a scheme sheet)");
        }
        catch (Exception ex) { paintLateOff = true; MelonLogger.Error("FAMODELS_PAINT late parts first error, turned off: " + ex); }
    }
    static Material PaintMaterial(Material orig, string scheme)
    {
        var t = orig.GetTexture("_BaseColorMap");
        // 0.3.65 (Lateralus 21 Dec 2026, dev.30: "when I load dev.30 I don't see the missing paint jobs"): a texture FAModels loads is named
        // FAM_<file>; the same sheet in a native set bundle keeps its file name without the prefix (m_f14d_static_tex0). 0.3.64 skipped those,
        // so native Arsenal models still showed the base colours. Both names now lead to the <sheet>@<Scheme> file.
        if (t == null || !(t.name.StartsWith("FAM_") || t.name.StartsWith("m_"))) return orig;
        var png = t.name.StartsWith("FAM_") ? t.name.Substring(4) : t.name; var alt = Path.ChangeExtension(png, null) + "@" + scheme + ".png";
        if (!TexExists(alt)) return orig;                 // this part keeps its colours in that scheme
        string key = orig.GetInstanceID() + "@" + scheme;
        if (paintMats.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(orig) { name = orig.name + "@" + scheme };
        m.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        m.SetTexture("_BaseColorMap", Tex(alt, false));
        // 0.3.38 (Abrams X): a scheme may bring its own surface map, <texture>@<Scheme>_mask, when the default's is a custom finish (silver).
        var mask = Path.ChangeExtension(png, null) + "@" + scheme + "_mask.png";
        if (TexExists(mask)) { m.SetTexture("_MaskMap", Tex(mask, true)); m.EnableKeyword("_MASKMAP"); }
        paintMats[key] = m;
        return m;
    }

    // Arsenal unit card: replace the donor's skin buttons with Default + the pack schemes.
    static void AfterSetUnitSkins(UnitInfoCard __instance)
    {
        try
        {
            var unit = __instance._unit; if (unit == null) return;
            paintSchemes.TryGetValue(unit.Name, out var list);
            bool ours = map.ContainsKey(unit.Name);
            // 0.3.67 (Osama 28 Dec 2026: unlock the paint schemes button for dev units): paint-schemes-dev.json, written by dev model builds only, names
            // the dev units on our models. One with no extra paint has an empty list: its button opens and shows "Default" alone.
            bool onlyDefault = list is { Length: 0 };
            if (!ours && list == null) return;          // vanilla model: vanilla skins
            var buttons = __instance._activeSkinButtons;
            foreach (var b in buttons) if (b != null) b.gameObject.SetActive(false);
            buttons.Clear();
            if (list == null)
            {
                // 0.3.37 (Osama 21 Nov: the Z-10 card showed the donor's vanilla skins). Our model with one colour set: the donor's skins never
                // showed on it, so the paint menu is hidden.
                if (__instance._skinMenuButton != null) __instance._skinMenuButton.gameObject.SetActive(false);
                if (__instance._selectedSkinName != null) __instance._selectedSkinName.text = PaintLabel("");
                if (__instance._selectedSkinDescription != null) __instance._selectedSkinDescription.text = "This model came with one paint scheme.";
                return;
            }
            var schemes = new[] { "" }.Concat(list).ToArray();
            var cur = CurrentPaint(unit.Name);
            string name = unit.Name;
            for (int i = 0; i < schemes.Length; i++)
            {
                var b = UnityEngine.Object.Instantiate(__instance._skinItemPrefab, __instance._skinsContainer);
                b.gameObject.SetActive(true);
                int idx = i;
                b.Initialize(PaintIdBase + i, true, schemes[i] == cur,
                    (Il2CppSystem.Action<int>)(System.Action<int>)(_ => PickPaint(__instance, name, schemes[idx])),
                    (Il2CppSystem.Action<int, SkinPackData>)(System.Action<int, SkinPackData>)((_, _) => { if (__instance._selectedSkinName != null) __instance._selectedSkinName.text = PaintLabel(schemes[idx]); }),
                    null, false);
                var thumb = PaintThumb(name, schemes[i]); if (thumb != null && b._preview != null) b._preview.sprite = thumb;
                buttons.Add(b);
            }
            if (__instance._skinMenuButton != null)
            {
                __instance._skinMenuButton.gameObject.SetActive(true);
                LinkSkinMenu(__instance);
                // 0.3.55 (native ROC models, 9 Dec 2026): the game greys the paint button out when the unit's own prefab has no skins, which is
                // the case for native models. FA schemes do not use game skins, so the button is enabled again here.
                if (!__instance._skinMenuButton._interactable) { __instance._skinMenuButton._interactable = true; __instance._skinMenuButton.State = Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Utils.UiElementState.Base; }
            }
            if (__instance._selectedSkinName != null) __instance._selectedSkinName.text = PaintLabel(cur);
            if (__instance._selectedSkinDescription != null) __instance._selectedSkinDescription.text = onlyDefault ? "This model came with one paint scheme." : "Paint scheme from the model pack. Shown in the Arsenal and in your battles.";
            MelonLogger.Msg($"FAMODELS_PAINT card {name}: {schemes.Length} scheme button(s), current '{PaintLabel(cur)}'");
        }
        catch (Exception ex) { MelonLogger.Error("FAMODELS_PAINT card: " + ex); }
    }
    // 0.3.66 (dev.31 on Vengeance, 21 Dec 2026): the paint button of a unit drawn by our models lit up but never opened the scheme panel;
    // vanilla M1A2 opened it. The game links the button (UiButtonSelectable, Selected/Deselected) to UnitInfoCard.OnToggleSkinMenu only for
    // a unit with game skins, so for ours nothing ran. FAModels links it once per card; after the button changes, if the panel does not
    // match the button, it calls the game's own OnToggleSkinMenu. When the game already toggled the panel (vanilla units) this does nothing.
    static readonly HashSet<int> menuLinked = new();
    static int menuLogs;
    static void LinkSkinMenu(UnitInfoCard card)
    {
        var btn = card._skinMenuButton; if (btn == null || !menuLinked.Add(btn.GetInstanceID())) return;
        System.Action<GameObject> sync = go =>
        {
            try
            {
                var unit = card._unit; if (unit == null || !paintSchemes.ContainsKey(unit.Name) || card._skinMenu == null) return;
                bool want = btn.IsSelected();
                if (card._skinMenu.activeSelf == want) return;
                card.OnToggleSkinMenu(btn.gameObject);
                if (want) ReadPaints(unit.Name);
                if (menuLogs++ < 6) MelonLogger.Msg($"FAMODELS_PAINT menu {unit.Name}: scheme panel {(want ? "opened" : "closed")} (now {(card._skinMenu.activeSelf ? "open" : "closed")})");
            }
            catch (Exception ex) { MelonLogger.Warning("FAMODELS_PAINT menu: " + ex.Message); }
        };
        btn.add_SelectedEvent((Il2CppSystem.Action<GameObject>)sync);
        btn.add_DeselectedEvent((Il2CppSystem.Action<GameObject>)sync);
    }
    static void PickPaint(UnitInfoCard card, string unit, string scheme)
    {
        paintChoices[unit] = scheme; var clock = System.Diagnostics.Stopwatch.StartNew(); int made = texMade.Count;
        if (paintGroups.TryGetValue(unit, out var members))
            foreach (var mbr in members)
                if (paintSchemes.TryGetValue(mbr, out var ml) && (scheme == "" || ml.Contains(scheme))) { paintChoices[mbr] = scheme; foreach (var (r2, u2) in live) if (u2 == mbr && r2 != null) ApplyPaint(r2, u2); }
        try { File.WriteAllText(ChoicesFile, JsonSerializer.Serialize(paintChoices)); } catch (Exception ex) { MelonLogger.Warning("FAMODELS_PAINT save: " + ex.Message); }
        foreach (var (root, u) in live) if (u == unit && root != null) ApplyPaint(root, u);
        if (card != null && card._selectedSkinName != null) card._selectedSkinName.text = PaintLabel(scheme);
        MelonLogger.Msg($"FAMODELS_PAINT {unit} -> {PaintLabel(scheme)}: {clock.ElapsedMilliseconds} ms, {texMade.Count - made} new sheet(s)");
    }
    static readonly Dictionary<string, Sprite> paintThumbs = new();
    static Sprite PaintThumb(string unit, string scheme)
    {
        var key = unit + "@" + scheme; if (paintThumbs.TryGetValue(key, out var s) && s != null) return s;
        var f = Path.Combine(dir, "paint", PaintFile(unit) + "@" + (scheme == "" ? "Default" : scheme) + ".png");
        if (!File.Exists(f)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "FAM_paint_" + key }; ImageConversion.LoadImage(t, File.ReadAllBytes(f), true);
        t.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)); s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return paintThumbs[key] = s;
    }
    internal static string PaintFile(string unit) => new string(unit.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
}
