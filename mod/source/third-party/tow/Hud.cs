// The «Tow» button in the game's order panel (bottom right), the way LoiterFx's launch button is made (LoiterFx/Hud.cs,
// in the game since 0.7.x): a copy of one of the game's own order buttons with its logic taken off, put into a slot the
// game leaves free, our icon in the game's button states (grey — can be pressed, pale + orange glow under the mouse,
// orange while pressed, green glow while towing, red «⊘» when there is nothing to tow), the game's own click and hover
// sounds (the copied button's UiOrderButton._sounds), the text in the game's hint line over the panel (ButtonHints).
// Also here: the icons (embedded PNGs made by art/make_tow_icons.py) and the rope's material.
using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ActionPanelRoot = Il2CppBrokenArrow.Client.Ecs.UI.Orders.ActionPanelRoot;
using BAFmod = Il2CppBrokenArrow.AudioSystem.FmodBridge.BAFmod;
using UiOrderButton = Il2CppBrokenArrow.Client.Ecs.UI.Orders.UiOrderButton;

namespace Tow
{
    static class Hud
    {
        const string ButtonName = "Tow button";
        static ActionPanelRoot _panel;
        static GameObject _button;
        static Image _icon;
        static readonly List<UnityAction> _keep = new List<UnityAction>();
        static float _lookAt;
        static bool _told, _wasHover;
        static int _failed, _placedIn = -2;
        static Transform _opened;
        static string _click, _hover, _hint;
        static readonly HashSet<string> _said = new HashSet<string>();

        internal static void Reset()
        {
            _panel = null; _button = null; _icon = null; _opened = null; _placedIn = -2; _failed = 0; _keep.Clear();
            _wasHover = false; _hint = null; _holder = null; _cursorOn = false; _cursors = null; _chainTried = false;
        }

        static void Once(string what) { if (_said.Add(what)) Mod.Log.Warning("HUD " + what); }

        internal static void Tick(float now)
        {
            var look = Mod.Set.Enabled ? Mod.ButtonLook : Mod.Look.Hidden;
            bool show = look != Mod.Look.Hidden;
            if (_button == null || _button.WasCollected)
            {
                if (!show || now < _lookAt) return;
                _lookAt = now + 1f;
                Build();
                if (_button == null) return;
            }
            if (_button.activeSelf != show) _button.SetActive(show);
            if (!show) { Close(); Hint(null); _wasHover = false; try { Cursor(false); } catch { } return; }
            Fit();

            bool hover = false, down = false;
            try
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                hover = mouse != null && _button.activeInHierarchy && OverButton(mouse.position.ReadValue());
                down = hover && mouse.leftButton.isPressed;
            }
            catch { }
            if (hover && !_wasHover) Play(_hover);
            _wasHover = hover;
            bool pick = look == Mod.Look.Pick;
            try { Hint(hover || pick ? Mod.ButtonText : null); } catch (Exception e) { Once("hint line: " + e.Message); }
            try { Cursor(pick); } catch (Exception e) { Once("cursor: " + e.Message); }

            if (_icon == null) return;
            string want = look == Mod.Look.Off ? "Tow_Off"
                : down ? "Tow_Click"
                : look == Mod.Look.On || pick ? (hover ? "Tow_On_Hover" : "Tow_On")
                : hover ? "Tow_Hover" : "Tow";
            var sp = Sprite(want) ?? Sprite("Tow");
            if (sp != null && _icon.sprite != sp) _icon.sprite = sp;
        }

        static void OnClick()
        {
            Play(_click);
            Mod.ButtonClick();
        }

        // the game's button sound on a hitch / an unhitch too (the right-click way has no button)
        internal static void Sound(bool hitched) { Play(_click); }

        static void Play(string ev)
        {
            if (string.IsNullOrEmpty(ev)) return;
            try { BAFmod.UI?.PlayEvent(ev); } catch (Exception ex) { Once("sound: " + ex.Message); }
        }

        static void Build()
        {
            string step = "panel";
            GameObject go = null;
            try
            {
                if (_panel == null || _panel.WasCollected) _panel = UnityEngine.Object.FindObjectOfType<ActionPanelRoot>();
                if (_panel == null) return;
                UiOrderButton tpl = null;
                foreach (var b in _panel.GetComponentsInChildren<UiOrderButton>(true)) { if (b != null) { tpl = b; if (b.gameObject.activeInHierarchy) break; } }
                if (tpl == null) { if (!_told) { _told = true; Mod.Log.Warning("Order panel: no order button of the game to copy — no tow button (the right-click still tows)."); } return; }

                step = "parts";
                string backPath = Path(tpl._usageBackground?.transform, tpl.transform), coolPath = Path(tpl._cooldownBackground?.transform, tpl.transform);
                string coolTextPath = Path(tpl._cooldownTextField?.transform, tpl.transform);
                string iconPath = Path(tpl._defaultIconSetObject?.transform, tpl.transform), altPath = Path(tpl._altIconSetObject?.transform, tpl.transform);
                try { var snd = tpl._sounds?.Base; _click = snd?.Click; _hover = snd?.Hover; } catch { }

                // copied under an inactive holder, so none of the game's code on the copy wakes up; then every behaviour of
                // the game goes but what draws and the button itself
                step = "copy";
                go = UnityEngine.Object.Instantiate(tpl.gameObject, Holder(), false);
                go.name = ButtonName;
                go.SetActive(false);
                step = "strip";
                foreach (var ob in go.GetComponentsInChildren<UiOrderButton>(true)) UnityEngine.Object.DestroyImmediate(ob);
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || mb.TryCast<Graphic>() != null || mb.TryCast<Selectable>() != null || mb.TryCast<LayoutGroup>() != null
                        || mb.TryCast<ContentSizeFitter>() != null || mb.TryCast<LayoutElement>() != null || mb.TryCast<Mask>() != null
                        || mb.TryCast<RectMask2D>() != null || mb.TryCast<BaseMeshEffect>() != null) continue;
                    UnityEngine.Object.DestroyImmediate(mb);
                }
                step = "button";
                var img = go.GetComponent<Image>() ?? go.GetComponentInChildren<Image>(true);
                var btn = go.GetComponent<UnityEngine.UI.Button>();
                if (btn == null) btn = go.AddComponent<UnityEngine.UI.Button>();
                if (btn.targetGraphic == null) btn.targetGraphic = img;
                btn.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();     // the game's own listeners go
                btn.interactable = true; btn.enabled = true;
                var ua = DelegateSupport.ConvertDelegate<UnityAction>((Action)OnClick);
                _keep.Add(ua);
                btn.onClick.AddListener(ua);

                step = "icon";
                var back = Find(go.transform, backPath); if (back != null) back.gameObject.SetActive(false);        // no count
                var cool = Find(go.transform, coolPath); if (cool != null) cool.gameObject.SetActive(false);        // no cooldown
                var coolText = Find(go.transform, coolTextPath); if (coolText != null) coolText.gameObject.SetActive(false);
                var alt = Find(go.transform, altPath);
                if (alt != null) alt.gameObject.SetActive(false);
                var iconSet = Find(go.transform, iconPath);
                if (iconSet != null) iconSet.gameObject.SetActive(true);
                _icon = null; float area = 0f;
                foreach (var im in (iconSet ?? go.transform).GetComponentsInChildren<Image>(iconSet != null))   // the game's icon, else the biggest shown image
                {
                    if (im == img || (cool != null && im.transform.IsChildOf(cool)) || (back != null && im.transform.IsChildOf(back))) continue;
                    var r = im.rectTransform.rect; float a = r.width * r.height;
                    if (a > area) { area = a; _icon = im; }
                }
                var sprite = Sprite("Tow");
                if (_icon != null && sprite != null) { _icon.sprite = sprite; _icon.preserveAspect = true; _icon.color = Color.white; _icon.enabled = true; }
                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.text = "";
                _button = go;
                Mod.Log.Msg($"Order panel: tow button made from «{tpl.gameObject.name}» (icon {(_icon != null ? _icon.gameObject.name : "none")}, sounds {(string.IsNullOrEmpty(_click) ? "none" : "the game's")}).");
            }
            catch (Exception e)
            {
                if (go != null) UnityEngine.Object.Destroy(go);                 // no half-made copies left behind
                _button = null;
                if (_failed++ < 3) Mod.Log.Error($"tow button ({step}): {e}");
            }
        }

        static GameObject _holder;
        static Transform Holder()
        {
            if (_holder == null || _holder.WasCollected) { _holder = new GameObject("Tow hud holder"); _holder.SetActive(false); }
            return _holder.transform;
        }

        // the text in the game's own hint line over the order panel, while the mouse is on our button
        static void Hint(string text)
        {
            if (text == null && _hint == null) return;
            if (_panel == null || _panel.WasCollected) return;
            var h = _panel._hintsScript;
            if (h == null) return;
            if (text == null) { h.SetHintsState(false, false); _hint = null; return; }
            // the game's own hover puts its text there too: ours again whenever it isn't
            bool ours = h._titleText != null && h._titleText.text != null && h._titleText.text.EndsWith(text) && h._titleObject != null && h._titleObject.activeInHierarchy;
            if (_hint == text && ours) return;
            // as the game's own «[F] Fast move»: the key, then the text (an empty key: no brackets — ButtonHints.SetTitleInternal)
            h.SetTitle(Mod.KeyLabel, text);
            h.SetHintsState(true, false);
            _hint = text;
        }

        // while a unit to tow is being picked: a pointer with a chain (Aurka: «the cursor should show a chain»), our own
        // picture in the size of the game's cursors; if it cannot be made — the game's own «linking» cursor
        // (CursorConfig.ObjectsLinking). Set again now and then, because the game sets its own on every change.
        static Il2CppBrokenArrow.Client.Ecs.Configs.CursorConfig _cursors;
        static Texture2D _chainCursor; static bool _chainTried;
        static bool _cursorOn; static float _cursorAt;
        static void Cursor(bool on)
        {
            if (on)
            {
                if (Time.unscaledTime < _cursorAt) return;
                _cursorAt = Time.unscaledTime + 0.2f;
                if (_cursors == null || _cursors.WasCollected)
                    foreach (var c in Resources.FindObjectsOfTypeAll<Il2CppBrokenArrow.Client.Ecs.Configs.CursorConfig>()) if (c != null) { _cursors = c; break; }
                var mode = _cursors != null ? _cursors.CursorMode : CursorMode.Auto;
                if (!_chainTried || (_chainCursor != null && _chainCursor.WasCollected))
                {
                    _chainTried = true;
                    var game = _cursors?.Default ?? _cursors?.Attack;
                    _chainCursor = CursorTexture(game != null && game.width > 40 ? "Tow_Cursor64" : "Tow_Cursor32");
                    Mod.Log.Msg($"Pick cursor: {(_chainCursor != null ? "our chain pointer " + _chainCursor.width + " px" : "the game's linking cursor")} (the game's own cursor: {(game != null ? game.width + " px" : "not found")}, mode {mode}).");
                }
                if (_chainCursor != null) UnityEngine.Cursor.SetCursor(_chainCursor, new Vector2(_chainCursor.width * 0.06f, _chainCursor.height * 0.06f), mode);
                else
                {
                    var tex = _cursors?.ObjectsLinking ?? _cursors?.LoadIn;
                    if (tex == null) { Once("cursor: the game's cursor set not found"); return; }
                    UnityEngine.Cursor.SetCursor(tex, new Vector2(tex.width * 0.5f, tex.height * 0.5f), mode);
                }
                _cursorOn = true;
            }
            else if (_cursorOn)
            {
                _cursorOn = false;
                bool have = _cursors != null && !_cursors.WasCollected;
                UnityEngine.Cursor.SetCursor(have ? _cursors.Default : null, Vector2.zero, have ? _cursors.CursorMode : CursorMode.Auto);
            }
        }

        // a cursor picture must be RGBA32, readable, without mip maps; a PNG is loaded as ARGB32 — copied into such a one
        static Texture2D CursorTexture(string name)
        {
            try
            {
                using var st = typeof(Hud).Assembly.GetManifestResourceStream("Tow.icons." + name + ".png");
                if (st == null) return null;
                using var ms = new MemoryStream();
                st.CopyTo(ms);
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(src, ms.ToArray())) return null;
                var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = "Tow cursor" };
                tex.SetPixels32(src.GetPixels32());
                tex.Apply(false, false);
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                UnityEngine.Object.Destroy(src);
                return tex;
            }
            catch (Exception e) { Once("cursor picture: " + e.Message); return null; }
        }

        internal static bool OverOurs(Vector2 m)
        {
            try { return _button != null && !_button.WasCollected && _button.activeInHierarchy && OverButton(m); } catch { return false; }
        }

        static bool OverButton(Vector2 m)
        {
            var canvas = _button.GetComponentInParent<Canvas>();
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(_button.GetComponent<RectTransform>(), m, cam);
        }

        static bool Taken(Il2CppBrokenArrow.Client.Ecs.UI.Orders.ActionPanelSlot s)
        {
            var item = s.BindedItem;
            if (item != null && item.gameObject.activeInHierarchy) return true;
            foreach (var ob in s.GetComponentsInChildren<UiOrderButton>(false)) if (ob != null) return true;
            // another mod's button (LoiterFx puts its own into a free slot the same way)
            foreach (var b in s.GetComponentsInChildren<UnityEngine.UI.Button>(false)) if (b != null && b.gameObject != _button) return true;
            return false;
        }

        // a slot of the panel the game has no button in (LoiterFx's Fit)
        static void Fit()
        {
            if (_panel == null || _panel.WasCollected) return;
            var slots = _panel._rawButtonSlots;
            if (slots == null) return;
            Transform shown = null, hidden = null, mine = _button.transform.parent;
            int shownAt = -1, hiddenAt = -1;
            // ours first: while the slot our button sits in is still free, no other slot has to be looked at (every frame)
            if (_placedIn >= 0 && _placedIn < slots.Length)
            {
                var own = slots[_placedIn];
                if (own != null && own.transform == mine && !Taken(own))
                {
                    if (!own.gameObject.activeSelf) { own.gameObject.SetActive(true); _opened = own.transform; }
                    return;
                }
            }
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s == null) continue;
                if (Taken(s)) continue;
                if (s.transform == mine)
                {
                    if (!s.gameObject.activeSelf) { s.gameObject.SetActive(true); _opened = s.transform; }
                    return;                                                   // ours is still free
                }
                if (s.gameObject.activeInHierarchy) { if (shown == null) { shown = s.transform; shownAt = i; } }
                else if (hidden == null) { hidden = s.transform; hiddenAt = i; }
            }
            var free = shown ?? hidden;
            int at = shown != null ? shownAt : hiddenAt;
            if (_placedIn != at) { _placedIn = at; Mod.Log.Msg(free == null ? $"Order panel: no free slot of {slots.Length} for the tow button." : $"Order panel: tow button in slot {at} of {slots.Length}{(shown == null ? " (a hidden slot, shown)" : "")}."); }
            if (free == null) return;
            Close();
            if (!free.gameObject.activeSelf) { free.gameObject.SetActive(true); _opened = free; }
            _button.transform.SetParent(free, false);
            var rt = _button.GetComponent<RectTransform>();
            if (rt != null) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one; }
        }

        // the hidden slot we showed goes back as it was
        static void Close()
        {
            if (_opened != null && !_opened.WasCollected && _opened.gameObject.activeSelf) _opened.gameObject.SetActive(false);
            _opened = null;
        }

        // ---- the icons ----
        static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        internal static Sprite Sprite(string name)
        {
            if (_sprites.TryGetValue(name, out var s)) { if (s == null) return null; if (!s.WasCollected) return s; }
            s = null;
            try
            {
                using var st = typeof(Hud).Assembly.GetManifestResourceStream("Tow.icons." + name + ".png");
                if (st != null)
                {
                    using var ms = new MemoryStream();
                    st.CopyTo(ms);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Tow " + name };
                    if (ImageConversion.LoadImage(tex, ms.ToArray()))
                    {
                        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    }
                }
                if (s == null) Once("icon «" + name + "» could not be made");
            }
            catch (Exception e) { Once("icon «" + name + "»: " + e.Message); }
            return _sprites[name] = s;
        }

        // a copy of one of the game's own unlit materials (a new HDRP material made from its shader alone may not draw)
        internal static Material Unlit(Color col, string name)
        {
            Material src = null;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                if (m != null && m.shader != null && m.shader.name == "HDRP/Unlit") { src = m; break; }
            if (src == null) return null;
            var mat = new Material(src) { name = name };
            if (mat.HasProperty("_UnlitColorMap")) mat.SetTexture("_UnlitColorMap", null);
            if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            Mod.Log.Msg($"«{name}»: a copy of the game's material «{src.name}».");
            return mat;
        }

        static string Path(Transform t, Transform root)
        {
            if (t == null) return null;
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        static Transform Find(Transform root, string path) => string.IsNullOrEmpty(path) ? null : root.Find(path);
    }
}
