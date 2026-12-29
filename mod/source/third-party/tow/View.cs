// What every client shows and does for a tow, read from the game's own synced data — the tow mark in the towed unit's crit
// dictionary (Mod.cs) — so allies, enemies and spectators with the mod see the same as the owner:
//   * a chain icon in the status row of both units' labels and of the selected unit's panel (a copy of the game's own
//     mobility-crit icon object with our sprite, next to the row — the game's icons are not touched);
//   * a chain between the two (Chain.cs; from far away a line as well) — another player's only while both labels are
//     shown, so a pair hidden by the fog of war is not given away;
//   * the list of pairs for the trailer step (Trailer.cs), and the tower's speed limit taken off when a pair ends;
//   * the own vehicles that are selected / cannot move, for the panel button.
// Units are found through their labels: every unit has one LabelView object, named «Unit Label ( Entity world:id.version )»
// (LabelCreator.CreateLabelObject 0x4817D0), destroyed with the unit.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CriticalEffectTypes = Il2CppBrokenArrow.Client.Ecs.BattleSystem.CriticalEffectTypes;
using Entity = Il2CppDefaultEcs.Entity;
using HUDUnitInfo = Il2CppBrokenArrow.Client.Ecs.UI.HUD.HUDUnitInfo;
using LabelScript = Il2CppBrokenArrow.Client.Ecs.UI.Labels.LabelScript;
using LabelView = Il2CppBrokenArrow.Client.Ecs.UI.Labels.LabelView;
using SelectedComponent = Il2CppBrokenArrow.Shared.Ecs.Components.SelectedComponent;

namespace Tow
{
    static class View
    {
        sealed class Rec
        {
            public LabelView Label; public Entity E; public bool Parsed, NotVehicle, Mine, IdFixed, InTow;
            public int Stamp, Id, Level, Marker;
            public CanvasGroup Group; public bool GroupTried;
            public GameObject Chain; public bool ChainTried;
            public bool Limited, Tower;                                        // a tower: its speed is limited (Trailer, every frame)
            public bool Hitching, HitchNow; public float HitchFrom;            // the rope is still being hitched: since when (game time)
            public bool Owned;                                                 // my player's unit (Mine: my client moves it)
            public bool Pick;                                                  // can be taken on a rope by me: immobilised, free, mine or an ally's with leave
            public int State, StateNow;                                        // as the towed unit: 0 free, 1 being hitched, 2 in tow
            public float PopAt;                                                // when a text of ours was last put on its label
            public float TellAt = -100f;                                       // … by this client's own doing (Mod.Tell): the reason was said already
            public bool Offer, Dim;                                            // waits for a tow with its owner's leave: a dim chain icon
            public Image ChainImage;
            public Image Ring; public GameObject RingRoot; public bool RingTried;
        }
        static readonly Dictionary<int, Rec> _recs = new Dictionary<int, Rec>();
        static readonly List<Rec> _vehicles = new List<Rec>();
        static readonly Dictionary<int, Rec> _byId = new Dictionary<int, Rec>();
        static readonly List<(Rec towed, Rec tower)> _links = new List<(Rec, Rec)>();
        static readonly List<Rec> _hitching = new List<Rec>();
        static readonly Dictionary<Entity, Rec> _byEntity = new Dictionary<Entity, Rec>();
        static readonly List<int> _gone = new List<int>();
        static readonly List<Entity> _selected = new List<Entity>(), _stuck = new List<Entity>();
        static readonly Dictionary<int, GameObject> _hudChains = new Dictionary<int, GameObject>();
        static readonly HashSet<string> _said = new HashSet<string>();
        static int _stamp;
        static float _nextScan, _nextSelection;

        static readonly List<LineRenderer> _ropes = new List<LineRenderer>();
        static Material _ropeMat; static bool _ropeTried;
        const int RopePoints = 9;
        const float RopeHeight = 0.9f;                                        // above the hull's origin (the ground), metres

        static bool _idle;
        internal static void Soon() { _nextScan = 0f; _nextSelection = 0f; }

        internal static void Reset()
        {
            _recs.Clear(); _vehicles.Clear(); _byId.Clear(); _links.Clear(); _hitching.Clear(); _byEntity.Clear(); _selected.Clear(); _stuck.Clear(); _hudChains.Clear();
            foreach (var l in _ropes) try { if (l != null && !l.WasCollected) UnityEngine.Object.Destroy(l.gameObject); } catch { }
            _ropes.Clear(); _ropeMat = null; _ropeTried = false; _nextScan = _nextSelection = 0f;
            _parents.Clear(); _parentIds.Clear(); _byChild.Clear(); _walk = false; _nextSearch = 0f; _firstScan = -1f; _nextParents = 0f;
            _huds.Clear(); _nextHuds = 0f; _chainShown = false;
            Chain.Reset();
        }

        static void Once(string what) { if (_said.Add(what)) Mod.Log.Msg(what); }

        internal static void Tick(float now)
        {
            if (_hitching.Count > 0)
                try { Rings(); } catch (Exception e) { Mod.Error("the hitching ring", e); }
            if (now >= _nextScan)
            {
                Scan(now);
                // a scan asks the game a dozen things about every vehicle (2–3 ms with 250 of them): with no pair on, no
                // vehicle immobilised and no tow mark anywhere there is nothing to keep up with — once in 2 s then
                _nextScan = now + (_links.Count > 0 ? 0.5f : _idle ? 2f : 1f);
            }
            if (now >= _nextSelection)
            {
                _nextSelection = now + 0.2f;
                _selected.Clear(); _stuck.Clear();
                foreach (var r in _vehicles)
                {
                    if (!r.E.IsAlive) continue;
                    if (r.Pick) _stuck.Add(r.E);
                    if (r.Owned && r.E.Has<SelectedComponent>()) _selected.Add(r.E);
                }
                Mod.Selection(_selected, _stuck);
            }
        }

        static void Parse(Rec r)
        {
            // «Unit Label ( Entity 1:131.0 )»
            try
            {
                string n = r.Label.gameObject.name;
                int at = n == null ? -1 : n.IndexOf("Entity ", StringComparison.Ordinal);
                if (at < 0) return;
                int colon = n.IndexOf(':', at), dot = colon < 0 ? -1 : n.IndexOf('.', colon), end = dot < 0 ? -1 : n.IndexOf(' ', dot);
                if (colon < 0 || dot < 0) return;
                if (end < 0) end = n.Length;
                if (!short.TryParse(n.Substring(at + 7, colon - at - 7), out short world) || !int.TryParse(n.Substring(colon + 1, dot - colon - 1), out int id)
                    || !short.TryParse(n.Substring(dot + 1, end - dot - 1), out short version)) return;
                r.E = Raw.Make(world, id, version);
                r.Parsed = true;
            }
            catch { }
        }

        // The game keeps its unit labels as children of a container or two. A look over the whole scene for them takes
        // 5–8 ms in a battle, so it is made once in 20 s (every 5 s in a battle's first minute); in between only the
        // children of the containers seen then are walked: a new label is found within a second, a gone one is dropped.
        // Should the labels turn out to have many parents, every scan is the whole look, as before.
        const int MaxParents = 6;
        static readonly List<Transform> _parents = new List<Transform>();
        static readonly HashSet<int> _parentIds = new HashSet<int>();
        static readonly Dictionary<int, Rec> _byChild = new Dictionary<int, Rec>();   // a container's child → its record (null: not a label)
        static float _nextSearch, _firstScan = -1f, _nextParents;
        static bool _walk;

        static void Labels(float now)
        {
            _stamp++;
            bool walk = _walk && now < _nextSearch && _parents.Count > 0;
            if (walk)
                foreach (var p in _parents)
                    if (p == null || p.WasCollected || p.m_CachedPtr == IntPtr.Zero) { walk = false; break; }
            if (walk)
            {
                foreach (var p in _parents)
                {
                    int n = p.childCount;
                    for (int i = 0; i < n; i++)
                    {
                        var c = p.GetChild(i);
                        if (c == null) continue;
                        int id = c.GetInstanceID();
                        if (!_byChild.TryGetValue(id, out var r))
                        {
                            var v = c.GetComponent<LabelView>();
                            if (v != null)
                            {
                                int k = v.GetInstanceID();
                                if (!_recs.TryGetValue(k, out r)) { r = new Rec { Label = v }; Parse(r); _recs[k] = r; }
                            }
                            _byChild[id] = r;
                        }
                        if (r != null) r.Stamp = _stamp;
                    }
                }
                return;
            }
            if (_firstScan < 0f) _firstScan = now;
            // a look over the whole scene is a 9 to 22 ms frame. While the labels' containers are known (the game puts
            // every unit's label under one canvas) new labels are found by walking them, and the whole look is only
            // for a new container: 5 s, 20 s and 50 s into a battle, then once a minute. Without a known container
            // every scan looks over the whole scene, as before (the walk above needs one).
            float since = now - _firstScan;
            _nextSearch = now + (since < 4f ? 5f : since < 19f ? 15f : since < 49f ? 30f : 60f);
            bool parents = now >= _nextParents;                                // (not asked again for a minute once they proved many)
            if (parents) { _parents.Clear(); _parentIds.Clear(); _byChild.Clear(); _walk = true; }
            var all = UnityEngine.Object.FindObjectsByType<LabelView>(FindObjectsInactive.Include, FindObjectsSortMode.None);   // unsorted: the order is not used
            foreach (var v in all)
            {
                if (v == null) continue;
                int k = v.GetInstanceID();
                if (!_recs.TryGetValue(k, out var r)) { r = new Rec { Label = v }; Parse(r); _recs[k] = r; }
                r.Stamp = _stamp;
                if (!parents || !_walk) continue;
                var tr = v.transform;
                var par = tr.parent;
                if (par == null) { _walk = false; continue; }
                _byChild[tr.GetInstanceID()] = r;
                if (_parentIds.Add(par.GetInstanceID()))
                {
                    if (_parentIds.Count > MaxParents) _walk = false;
                    else _parents.Add(par);
                }
            }
            if (parents && !_walk) { _parents.Clear(); _parentIds.Clear(); _byChild.Clear(); _nextParents = now + 60f; Once("Unit labels: many parents, the whole scene is looked over with every scan."); }
            else if (parents && _parents.Count > 0) Once($"Unit labels: {_parents.Count} container(s), walked between the looks over the scene.");
        }

        static void Scan(float now)
        {
            Labels(now);
            _gone.Clear();
            foreach (var kv in _recs) if (kv.Value.Stamp != _stamp) _gone.Add(kv.Key);
            foreach (int k in _gone) _recs.Remove(k);

            _vehicles.Clear(); _byId.Clear(); _links.Clear(); _byEntity.Clear();
            bool net = false;
            // the game's layouts are looked at only once a unit's label is there (a battle is on), never in a menu
            bool any = false;
            foreach (var r in _recs.Values) if (r.Parsed) { any = true; break; }
            if (!any || !Mod.Ready()) return;
            foreach (var r in _recs.Values)
            {
                if (!r.Parsed || r.NotVehicle || !r.E.IsAlive) continue;
                var d = Raw.Crits(r.E);
                if (d == null) { r.NotVehicle = true; continue; }               // only ground vehicles have crits (UnitBuilder)
                r.Level = d[CriticalEffectTypes.Mobility];
                r.Marker = d.ContainsKey(Mod.MarkKey) ? d[Mod.MarkKey] : 0;
                r.Mine = Mod.Local(r.E);                                        // asked every time: a leaver's units go to another player
                r.Owned = Team.Owned(r.E);
                if (!r.IdFixed) { int n = Raw.NetId(r.E); if (n >= 0) { r.Id = n; r.IdFixed = true; } else r.Id = r.E.EntityId; }
                net |= r.IdFixed;
                // my immobilised vehicle: may allies tow it (the entry is mine to keep right)
                if (r.Owned && r.Level == Mod.Red) Mod.KeepPermit(r.E, now);
                r.Tower = false; r.InTow = false; r.HitchNow = false; r.StateNow = 0;
                _vehicles.Add(r);
                _byEntity[r.E] = r;
            }
            // a tow mark names the tower by its net number. In a network battle a unit that has none yet (just spawned)
            // is left out: its stand-in number could be another unit's net number
            foreach (var r in _vehicles) if (r.IdFixed || !net) _byId[r.Id] = r;

            // marks that mean nothing any more. A unit of mine that I do not tow: told «let go» to everyone
            // (Mod.OwnStray) — unless an ally tows it with my leave (0.4.0): his mark stands. Another player's unit:
            // just dropped from our copy («let go», or the unit was repaired: the repair's message carries no keys at
            // all, so the mark would stay in every other client's copy for ever)
            foreach (var r in _vehicles)
            {
                if (r.Marker == 0) continue;
                if (r.Owned)
                {
                    if (r.Marker < Mod.MarkBase) Mod.NotTowed(r.E);
                    if (Mod.Towing(r.E)) continue;
                    if (r.Marker >= Mod.MarkBase && r.Level == Mod.Red && _byId.TryGetValue(Mod.MarkId(r.Marker), out var by) && by != r && Mod.AllyTows(r.E, by.E)) continue;
                    Mod.OwnStray(r.E, r.Marker, now); r.Marker = 0;
                }
                else if (r.Marker < Mod.MarkBase || r.Level != Mod.Red)
                {
                    var d = Raw.Crits(r.E);
                    if (d != null) d.Remove(Mod.MarkKey);
                    r.Marker = 0;
                }
            }

            _links.Clear();
            foreach (var g in _vehicles)
            {
                if (g.Marker < Mod.MarkBase || g.Level != Mod.Red) continue;
                if (!_byId.TryGetValue(Mod.MarkId(g.Marker), out var t) || t == g) continue;
                if (!Team.SameTeam(g.E, t.E)) continue;                        // a mark that names another team's unit is no pair
                // … and one that names a tower of mine, of a pair I do not keep, neither: let go (Mod.Orphan has when)
                if (t.Owned && t.Mine && !Mod.HasPair(t.E, g.E)) { Mod.Orphan(g.E, now); continue; }
                _links.Add((g, t));
                g.InTow = t.InTow = true;
                if (Mod.MarkHitching(g.Marker))
                {
                    // since when: an own pair's start is known; another player's is taken as «when it was first seen here»
                    if (!g.Hitching) g.HitchFrom = Mod.GameTime;
                    if (g.Mine && Mod.HitchingSince(g.E, out float from)) g.HitchFrom = from;
                    t.HitchFrom = g.HitchFrom;
                    g.HitchNow = t.HitchNow = true;
                    g.StateNow = 1;
                }
                else { t.Tower = true; g.StateNow = 2; }
            }
            _hitching.Clear();
            foreach (var r in _vehicles)
            {
                if (r.Limited && !r.Tower) Mod.FreeSpeed(r.E);
                r.Limited = r.Tower;
                r.Hitching = r.HitchNow;
                bool free = r.Level == Mod.Red && !r.InTow && r.Marker < Mod.MarkBase;
                bool ally = free && !r.Owned && Team.SideOf(r.E) == Side.Ally;
                bool leave = free && Mod.Permit(r.E) == Mod.Allowed;
                r.Pick = free && (r.Owned || (ally && (Team.Bot(r.E) ? r.Mine : leave)));
                r.Offer = leave && (r.Owned || ally);                           // its owner lets allies tow it: they (and he) see a dim chain
                // what happened to it, on its label the way the game shows a critical hit — on every client
                if (r.StateNow != r.State)
                {
                    try
                    {
                        if (r.StateNow == 1) Pop(r, "hitching", false);
                        else if (r.StateNow == 2) Pop(r, "towed", false);
                        else if (Time.time - r.TellAt > 1.5f) Pop(r, "unhitched", false);   // (on the tower's owner's client the reason was said already)
                    }
                    catch (Exception e) { Mod.Error("the text over a unit", e); }
                    r.State = r.StateNow;
                }
                try { LabelChain(r); } catch (Exception e) { Mod.Error("the label's chain icon", e); }
                if (r.Hitching) _hitching.Add(r);
                else if (r.RingRoot != null && !r.RingRoot.WasCollected && r.RingRoot.activeSelf) r.RingRoot.SetActive(false);
            }
            bool idle = _links.Count == 0 && _hitching.Count == 0;
            if (idle) foreach (var r in _vehicles) if (r.Level == Mod.Red || r.Marker != 0) { idle = false; break; }
            _idle = idle;
            if (_links.Count > 0 || _chainShown)
                try { PanelChain(); } catch (Exception e) { Mod.Error("the panel's chain icon", e); }
        }

        // A short text on the unit's label, the game's own way (Raw.PopupStart has how): only while the label is shown —
        // for a hidden one the game's clock stands still and the text would come up stale later.
        static readonly Color PopOrange = new Color(0.9647059f, 0.41960785f, 0.023529412f, 1f), PopRed = new Color(0.9098039f, 0f, 0f, 1f);   // BAColors.Orange / Red
        static bool Pop(Rec r, string key, bool bad)
        {
            string text = Mod.PopText(key);
            if (text.Length == 0) return false;
            var v = r.Label;
            if (v == null || v.WasCollected || !Shown(r)) return false;
            var t = v.PopupText;
            if (t == null || t.WasCollected) return false;
            if (!Raw.PopupStart(r.E)) return false;                            // nobody would hide it
            t.color = bad ? PopRed : PopOrange;
            t.text = text;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            r.PopAt = Time.time;
            return true;
        }

        // from Mod (this client's own news about a unit); false: not shown — no such unit here, or its label is hidden
        internal static bool Pop(Entity e, string key, bool bad)
        {
            if (!_byEntity.TryGetValue(e, out var r)) return false;
            r.TellAt = Time.time;
            return Pop(r, key, bad);
        }

        // the pairs as of the last look, for the trailer step
        internal static void Links(List<(Entity towed, Entity tower, int towerId)> into)
        {
            into.Clear();
            foreach (var (g, t) in _links) into.Add((g.E, t.E, t.Id));
            Mod.BotLinks(into);
        }

        // ---- the chain icon ----
        static void LabelChain(Rec r)
        {
            bool show = r.InTow || r.Offer;
            if (!show)
            {
                if (r.Chain != null && !r.Chain.WasCollected && r.Chain.activeSelf) r.Chain.SetActive(false);
                return;
            }
            if (r.Chain == null || r.Chain.WasCollected)
            {
                if (r.ChainTried || r.Label == null || r.Label.WasCollected) return;
                r.ChainTried = true;
                var v = r.Label;
                r.Chain = MakeChain(v.CriticalMobilityImage, new[] { v.CriticalOpticsImage, v.CriticalMobilityImage, v.CriticalTargetingImage, v.CriticalLoadingImage }, "Unit label");
                r.ChainImage = r.Chain == null ? null : r.Chain.GetComponent<Image>();
                r.Dim = false;
            }
            if (r.Chain == null) return;
            if (!r.Chain.activeSelf) r.Chain.SetActive(true);
            // in tow: the icon in full; only waiting for a tow: dim
            bool dim = !r.InTow;
            if (dim != r.Dim && r.ChainImage != null && !r.ChainImage.WasCollected)
            {
                r.Dim = dim;
                r.ChainImage.color = new Color(1f, 1f, 1f, dim ? 0.45f : 1f);
            }
        }

        // While the rope is being hitched: a ring round the chain icon of both units' labels, filling clockwise from the
        // top over HitchSeconds (0.3.5, Aurka 15.11: «a ring round the chain (the icons on the units), a hitching progress of sorts»).
        // Every frame, for the few units that are hitching.
        static void Rings()
        {
            float all = Mathf.Max(0.1f, Mod.Set.HitchSeconds);
            float nowT = Time.time;
            foreach (var r in _hitching)
            {
                // «HITCHING» stays on the towed unit's label for as long as it lasts: the game's clock is set back before it
                // runs out; a text of the game's own that came meanwhile is left alone
                if (r.State == 1 && nowT - r.PopAt > 1.2f)
                {
                    int shown = Raw.PopupNow(r.E);
                    if (shown == Raw.PopupOurs) { Raw.PopupStart(r.E); r.PopAt = nowT; }
                    else if (shown == 0) Pop(r, "hitching", false);
                    else r.PopAt = nowT;
                }
                if (r.Chain == null || r.Chain.WasCollected) continue;
                if (r.Ring == null || r.Ring.WasCollected)
                {
                    if (r.RingTried) continue;
                    r.RingTried = true;
                    var sp = Hud.Sprite("Tow_Ring");
                    var host = r.Chain.GetComponent<RectTransform>();
                    if (sp == null || host == null) continue;
                    float side = Mathf.Max(host.rect.width, host.rect.height);
                    if (side < 4f) side = 20f;
                    Image Make(string name, Color color, bool filled)
                    {
                        var go = new GameObject(name);
                        go.layer = r.Chain.layer;
                        var rt = go.AddComponent<RectTransform>();
                        rt.SetParent(filled ? r.RingRoot.transform : host, false);
                        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                        rt.anchoredPosition = Vector2.zero;
                        rt.sizeDelta = filled ? Vector2.zero : new Vector2(side * 1.75f, side * 1.75f);
                        if (filled) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; }
                        var img = go.AddComponent<Image>();
                        img.sprite = sp; img.color = color; img.raycastTarget = false;
                        if (filled)
                        {
                            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360;
                            img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = true; img.fillAmount = 0f;
                        }
                        return img;
                    }
                    // a faint whole ring, and the bright one that fills over it
                    r.RingRoot = Make("Tow hitching ring", new Color(0f, 0f, 0f, 0.45f), false).gameObject;
                    r.Ring = Make("Tow hitching progress", new Color(1f, 0.82f, 0.25f, 1f), true);
                    Once($"Unit label: hitching ring {side * 1.75f:0} px round the chain icon.");
                }
                if (!r.RingRoot.activeSelf) r.RingRoot.SetActive(true);
                float part = Mathf.Clamp01((Mod.GameTime - r.HitchFrom) / all);
                if (Mathf.Abs(r.Ring.fillAmount - part) > 0.002f) r.Ring.fillAmount = part;
            }
        }

        // the selected unit's panel (HUDUnitInfo): its status row has the same four crit icons
        // The panels are the battle HUD's own and live as long as it does: looked for when none is known or one is gone
        // (once in 10 s then), not over the whole scene with every scan; and not at all while no pair is on and no
        // chain icon is shown.
        static readonly List<HUDUnitInfo> _huds = new List<HUDUnitInfo>();
        static float _nextHuds;
        static bool _chainShown;
        static void PanelChain()
        {
            bool stale = _huds.Count == 0;
            foreach (var h in _huds) if (h == null || h.WasCollected || h.m_CachedPtr == IntPtr.Zero) { stale = true; break; }
            if (stale && Time.unscaledTime >= _nextHuds)
            {
                _nextHuds = Time.unscaledTime + 10f;
                _huds.Clear();
                foreach (var h in UnityEngine.Object.FindObjectsByType<HUDUnitInfo>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (h != null) _huds.Add(h);
            }
            bool shown = false;
            foreach (var hud in _huds)
            {
                if (hud == null || hud.WasCollected || hud.m_CachedPtr == IntPtr.Zero) continue;
                bool on = false;
                var unit = hud.Unit;
                if (unit != null)
                    foreach (var (g, t) in _links)
                    {
                        foreach (var r in new[] { g, t })
                        {
                            if (!r.E.IsAlive || !r.E.Has<SelectedComponent>()) continue;
                            var data = Raw.Data(r.E);
                            if (data != null && data.Pointer == unit.Pointer) { on = true; break; }
                        }
                        if (on) break;
                    }
                int k = hud.GetInstanceID();
                _hudChains.TryGetValue(k, out var chain);
                if (chain != null && chain.WasCollected) { chain = null; _hudChains.Remove(k); }
                if (on && chain == null && !_hudChains.ContainsKey(k))
                {
                    chain = MakeChain(hud._criticalMobility, new[] { hud._criticalOptics, hud._criticalMobility, hud._criticalTargeting, hud._criticalLoading }, "Unit panel");
                    _hudChains[k] = chain;                                     // null too: tried once
                }
                if (chain != null && chain.activeSelf != on) chain.SetActive(on);
                shown |= on && chain != null;
            }
            _chainShown = shown;
        }

        // a copy of the game's mobility-crit icon object (same size, material, layer) with our sprite, after the row's last icon
        static GameObject MakeChain(Image src, Image[] row, string what)
        {
            var sp = Hud.Sprite("Tow_Mark");
            if (src == null || sp == null) return null;
            var parent = src.transform.parent;
            var go = UnityEngine.Object.Instantiate(src.gameObject, parent, false);
            go.name = "Tow chain";
            var img = go.GetComponent<Image>();
            if (img == null) { UnityEngine.Object.Destroy(go); return null; }
            img.sprite = sp; img.color = Color.white; img.raycastTarget = false; img.enabled = true; img.preserveAspect = true;
            string where;
            if (parent != null && parent.GetComponent<LayoutGroup>() != null) { go.transform.SetAsLastSibling(); where = "in the row's layout"; }
            else
            {
                var srcRt = src.rectTransform; var rt = go.GetComponent<RectTransform>();
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                int n = 0;
                foreach (var im in row)
                {
                    if (im == null || im.transform.parent != parent) continue;
                    var p = im.rectTransform.anchoredPosition;
                    min = Vector2.Min(min, p); max = Vector2.Max(max, p); n++;
                }
                Vector2 step = n > 1 ? (max - min) / (n - 1) : Vector2.zero;
                if (step.magnitude < 1f) step = new Vector2(srcRt.rect.width * 1.1f, 0f);     // one place for all four, or unknown
                if (Mathf.Abs(step.x) >= Mathf.Abs(step.y)) rt.anchoredPosition = new Vector2((n > 0 ? max.x : srcRt.anchoredPosition.x) + Mathf.Abs(step.x), srcRt.anchoredPosition.y);
                else rt.anchoredPosition = new Vector2(srcRt.anchoredPosition.x, (n > 0 ? min.y : srcRt.anchoredPosition.y) - Mathf.Abs(step.y));
                where = $"placed at {rt.anchoredPosition} (the row: {n} icons, step {step})";
            }
            go.SetActive(false);
            Once($"{what}: chain icon {where}.");
            return go;
        }

        // the own immobilised vehicle under the mouse: its label, else its model (within 45 px of its middle on the screen)
        internal static bool StuckUnder(Vector2 m, out Entity target)
        {
            target = default;
            var cam = Camera.main;
            float best = 45f * Mathf.Max(1f, Screen.height / 1080f); bool found = false;
            foreach (var r in _vehicles)
            {
                if (!r.Pick || !r.E.IsAlive) continue;
                try
                {
                    if (Shown(r))
                    {
                        var rt = r.Label.GetComponent<RectTransform>();
                        var canvas = r.Label.GetComponentInParent<Canvas>();
                        var uiCam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                        if (rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, m, uiCam)) { target = r.E; return true; }
                    }
                    if (cam == null || !Raw.Position(r.E, out var at)) continue;
                    var sp = cam.WorldToScreenPoint(at + Vector3.up * 0.6f);
                    if (sp.z <= 0f) continue;
                    float d = Vector2.Distance(new Vector2(sp.x, sp.y), m);
                    if (d < best) { best = d; target = r.E; found = true; }
                }
                catch { }
            }
            return found;
        }

        // ---- the rope ----
        static bool Shown(Rec r)
        {
            var v = r.Label;
            if (v == null || v.WasCollected || !v.gameObject.activeInHierarchy) return false;
            if (!r.GroupTried)
            {
                r.GroupTried = true;
                var s = v.GetComponent<LabelScript>();
                r.Group = s != null ? s._canvasGroup : null;
                if (r.Group == null) r.Group = v.GetComponent<CanvasGroup>();
            }
            return r.Group == null || r.Group.WasCollected || r.Group.alpha > 0.05f;
        }

        // The rope of every pair whose two labels are shown: the chain (Chain.cs), and from far away, where its links are
        // too small to see, the line as well — or the line alone when the chain cannot be drawn.
        const float LineFrom = 140f, ChainUpTo = 450f;                        // the camera's distance, metres
        internal static void Late()
        {
            int n = 0;
            Chain.Begin();
            if (_links.Count > 0)
            {
                var cam = Camera.main;
                float now = Time.time;
                bool chains = Chain.Ready(now);
                float dt = Time.deltaTime * Trailer.Clock();
                foreach (var (g, t) in _links)
                {
                    // another player's pair only while both labels are shown (the fog of war); an own one always — also
                    // with the game's interface hidden
                    if (!g.E.IsAlive || !t.E.IsAlive || ((!g.Mine || Team.SideOf(g.E) == Side.Enemy) && (!Shown(g) || !Shown(t)))) continue;   // FA: the enemy's bots are this PC's too
                    if (Mod.MarkHitching(Mod.Marker(g.E))) continue;          // still being hitched: no rope yet
                    Vector3 p0, p1; float g0, g1;
                    if (Trailer.Ends(g.E, out var hook, out var eye, out _)) { p0 = eye; p1 = hook; }
                    else
                    {
                        if (!Raw.Position(g.E, out var a) || !Raw.Position(t.E, out var b)) continue;
                        Vector3 flat = b - a; flat.y = 0f;
                        float far = flat.magnitude;
                        if (far < 0.5f) continue;
                        float inset = Mathf.Min(3f, far * 0.3f);               // from the hulls' ends, not their middles
                        p0 = a + flat / far * inset; p1 = b - flat / far * inset;
                    }
                    g0 = p0.y; g1 = p1.y;                                      // the units stand on the ground
                    p0.y += RopeHeight; p1.y += RopeHeight;
                    float away = cam != null ? (cam.transform.position - (p0 + p1) * 0.5f).magnitude : 0f;
                    bool chain = false;
                    if (chains && away < ChainUpTo)
                        try { chain = Chain.Draw(g.E, p0, p1, g0, g1, Mod.Set.Rope, dt); }
                        catch (Exception e) { Mod.Error("the chain", e); }
                    if (chain && away < LineFrom) continue;

                    var l = Rope(n);
                    if (l == null) break;
                    float len = (p1 - p0).magnitude;
                    // a slack rope hangs lower
                    float spare = Mathf.Max(0f, Mod.Set.Rope - len);
                    float sag = Mathf.Min(RopeHeight - 0.1f, len * 0.02f + spare * 0.25f);
                    for (int i = 0; i < RopePoints; i++)
                    {
                        float k = i / (float)(RopePoints - 1);
                        var p = Vector3.Lerp(p0, p1, k);
                        p.y -= sag * 4f * k * (1f - k);
                        l.SetPosition(i, p);
                    }
                    float w = cam != null ? Mathf.Clamp(away * 0.0018f, 0.1f, 1.6f) : 0.3f;
                    l.startWidth = w; l.endWidth = w;
                    if (!l.gameObject.activeSelf) l.gameObject.SetActive(true);
                    n++;
                }
            }
            Chain.End();
            for (int i = n; i < _ropes.Count; i++)
            {
                var l = _ropes[i];
                if (l != null && !l.WasCollected && l.gameObject.activeSelf) l.gameObject.SetActive(false);
            }
        }

        static LineRenderer Rope(int i)
        {
            if (i < _ropes.Count && _ropes[i] != null && !_ropes[i].WasCollected) return _ropes[i];
            if (_ropeMat == null || _ropeMat.WasCollected)
            {
                if (_ropeTried && _ropeMat == null) return null;
                _ropeTried = true;
                // 0.3.3 (Aurka 15.11: «from afar it is still yellow»): the far line has the chain's own steel colour
                _ropeMat = Hud.Unlit(new Color(0.25f, 0.245f, 0.24f, 1f), "Tow rope");
                if (_ropeMat == null) { Once("Rope: no unlit material of the game loaded — no rope is drawn."); return null; }
            }
            var go = new GameObject("Tow rope");
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.loop = false; l.positionCount = RopePoints;
            l.material = _ropeMat; l.numCornerVertices = 2; l.numCapVertices = 2;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
            if (i < _ropes.Count) _ropes[i] = l; else _ropes.Add(l);
            return l;
        }
    }
}
