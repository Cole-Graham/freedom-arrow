// Tow — Broken Arrow (MelonLoader 0.7, IL2CPP). A ground vehicle pulls another vehicle of the same player that cannot move
// (Aurka 13.11: «a tank should be able to pull out another tank… with a red crit», «if the weight allows», «a speed penalty
// while it pulls», «show it with an icon»).
// 0.2.0 (Aurka 13.11, after 0.1.0 in the game: «pretty hacky… both units just get a yellow mobility crit and drive, that does
// not look right… better a separate clickable button on the panel, with sound and colours… you should see the other tank
// on a leash… add a chain icon to the status, in the game's style, instead of handing out yellow… for some reason a tank
// with a yellow crit cannot tow»): no crit level is changed any more.
//
// The game (1.2.2, build 26273833; the recon notes tow_recon_*.md of 13.11 have every RVA):
//   * a red Mobility critical (CriticalEffectComponent.CriticalEffectStatus[Mobility] == 2) makes BuffDebuffSystem write
//     MaxSpeedComponent.MaxSpeedModifier = 0, cancel the unit's move orders and refuse new ones (BaseMoveCommand.IsValid
//     0x76F790) — unless MaxSpeedComponent.IgnoreModifiers is set: then the speed is the terrain's top speed
//     (MaxSpeedComponent.get_Value 0x2B04A0) and IsValid accepts the order. MaxSpeedComponent.MaxSpeedLimit caps the speed.
//     No movement code reads the crit level itself.
//   * every client keeps every vehicle's crit dictionary: whoever changes it sends the whole dictionary as JSON
//     (NetworkUnitService.SendUnitGetCriticalEffect 0x606060, no owner check) and each receiver copies every key it got
//     into its own (RemoteUnitGetCriticalEffect 0x604AE0). Keys the game does not know travel too. The game's code that
//     walks the dictionary: CriticalEffectSystem.Update 0x7EE4B0 (an entry below 2 may be raised by a new crit),
//     RepairSystem.IsNeedRepairing (an entry ≥ 1 = needs repair), the HUD (known keys only).
//   * a unit is moved by its owner's client. There is no follow order and no towing in the game. Nothing checks where
//     a unit is against its speed or its orders (Trailer.cs has what the game does about a unit moved by hand).
//
// How (0.3.0, Aurka 13.11 after 0.2.0: «it is strange when the tank turns… it should be possible to tow in reverse and
// forward… by real physics the towed one should move when pulled… if the towing vehicle stops, the towed one must stop… the
// player should pick whom to tow… better 25 km/h always… only tanks can tow… Booker, Sprut, Thunderbolt… are light, they
// must not tow heavy tanks»; «not a right-click after the panel button or the key, but a left-click. The cursor should even
// show a chain»):
//   * the tow mark: one more entry in the TOWED unit's crit dictionary, key 77, value 1000 + the tower's net id × 4 +
//     which ends the rope is on (Mark; always ≥ 2, so the crit roll never touches it; 2 = «let go»). Written and sent by the owner the game's own way, so every
//     client with this mod knows who tows whom — no network messages of our own. The towed unit stays RED.
//   * every client (View.cs), for a unit with the mark and its tower: a chain icon in the label's and the unit panel's
//     status row and a rope between the two hulls' ends.
//   * hitching takes HitchSeconds, both standing (the mark carries «still hitching»: every client shows a ring filling
//     round the chain icon, nothing is pulled yet);
//   * every client (Trailer.cs), every frame: the tower is slowed (TowSlowdown, TowSpeedKmh), and the towed unit is pulled along on
//     the rope like a trailer — no orders, no speed of its own; it moves only while the rope is taut and stands when the
//     tower stands. 0.2.0 drove it with move orders (it steered by itself and looked odd in turns).
//   * who may tow: Units.Role in TowerRoles (tanks) and heavy enough for the towed unit (MinWeightRatio).
//   * the order: the «Tow» button of the order panel (Hud.cs; shown while an own vehicle is selected) or the key
//     (Tow.cfg, Key), then a LEFT click on the own vehicle with a red Mobility crit to take (the cursor shows a chain);
//     the tower drives up and hitches. The button or the key again lets go. Nothing else starts a tow: 0.4.1 (Aurka
//     19.11: «it should work only through the button and the key, not every time you click an allied tank») took out the
//     right-click on an immobilised vehicle, which 0.1.0–0.4.0 also read as «tow it» — a right-click is the game's own
//     «drive there» again, and the mod patches no game method any more.
//   * unhitched: the button, the key or the same click again, the rope's ends further apart than BreakMeters, the tower
//     immobilised, a repair of the towed unit, a death.
//   * rules (who, weights, rope, speed) are in UserData/MLDatabaseMod/<folder>/_tow.json among the database's json, which
//     ArrowQueue's build key hashes (Game.DbHash) — with MLDatabaseMod as the loader; ArrowDb's hash skips «_» files.
//     Without the file the mod does nothing. The file is read at the start and re-read only in the hangar, never
//     during a battle (the key is checked when a match is made, not during it).
// 0.1.0 (crit levels: towed red → yellow, tower → yellow) worked in the game offline (Aurka 13.11). 0.2.0 and 0.3.0 NOT TESTED.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Il2CppInterop.Runtime;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using CriticalEffectTypes = Il2CppBrokenArrow.Client.Ecs.BattleSystem.CriticalEffectTypes;
using DeadComponent = Il2CppBrokenArrow.Shared.Ecs.Components.DeadComponent;
using DeathComponent = Il2CppBrokenArrow.Shared.Ecs.Components.DeathComponent;
using Entity = Il2CppDefaultEcs.Entity;
using ICommand = Il2CppBrokenArrow.Shared.Ecs.Commands.ICommand;
using MoveToPositionCommand = Il2CppBrokenArrow.Client.Ecs.Commands.MoveToPositionCommand;
using NetworkUnitRemoteComponent = Il2CppBrokenArrow.Client.Ecs.GNetwork.Components.Ownership.NetworkUnitRemoteComponent;
using NetworkUnitService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.NetworkUnitService;
using AddedNewCommandComponent = Il2CppBrokenArrow.Client.Ecs.Commands.Components.AddedNewCommandComponent;

[assembly: MelonInfo(typeof(Tow.Mod), "Tow", Tow.Mod.Version, "Aurka")]
[assembly: MelonGame(null, null)]

namespace Tow
{
    public class Mod : MelonMod
    {
        internal const string Version = "0.4.6-test";
        internal const string FileName = "_tow.json";
        internal const int None = 0, Yellow = 1, Red = 2;                      // CriticalEffectStatus levels
        // the tow mark in the towed unit's crit dictionary (see the head of the file)
        internal static readonly CriticalEffectTypes MarkKey = (CriticalEffectTypes)77;
        internal const int Loose = 2, MarkBase = 1000;
        // the mark's value: 1000 + the tower's number × 4 + the rope's ends (bit 0: on the tower's front, bit 1: on the
        // towed unit's front) — the owner's choice of ends, so every client turns the hull the same way
        // 0.3.5: × 8, and + 4 while the rope is still being hitched (HitchSeconds) — every client shows the progress and
        // nothing is pulled yet
        internal static int Mark(int id, int ends, bool hitching = false) => MarkBase + id * 8 + (ends & 3) + (hitching ? 4 : 0);
        internal static int MarkId(int mark) => (mark - MarkBase) >> 3;
        internal static int MarkEnds(int mark) => (mark - MarkBase) & 3;
        internal static bool MarkHitching(int mark) => mark >= MarkBase && ((mark - MarkBase) & 4) != 0;

        // the game's own time since the battle began to be watched (stands on a pause, runs faster with the speed buttons)
        internal static float GameTime { get; private set; }
        const float TickSeconds = 0.25f;
        const float HitchSlack = 3f;                                           // a standing tower hitches when the ends are within the rope + this (metres); the rope is then taken in
        const string Hangar = "Hangar_Scene";                                  // Constants.HANGAR_SCENE_NAME (il2cpp_consts.csv)
        static bool _inBattle;                                                 // a scene other than the hangar is loaded

        internal static MelonLogger.Instance Log;
        static MelonPreferences_Entry<bool> _showMessages, _logTow, _nearest;
        static MelonPreferences_Entry<string> _keyName, _ropeLook, _popupLang, _allies;
        internal static string RopeLook => _ropeLook == null ? "cable" : (_ropeLook.Value ?? "").Trim();

        internal sealed class Settings
        {
            public bool Enabled;                                               // true only with a file
            public float MinWeightRatio = 0.7f;                                // the tower weighs at least this × the towed unit
            public float Rope = 6f, Break = 40f;                               // between the hulls' ends, world units = the hulls' own metres (Units.Length)
            public float Button = 75f;                                         // world units (the file has the cards' range metres = × 2)
            public float TowSpeedKmh = 0f;                                     // a cap on the pair's speed, km/h as on the unit cards; 0 = none (0.3.6, Aurka: «let's go without, it hardly matters anyway»)
            // How much slower the tower drives than it would alone on this ground: Slowdown × (1 + WeightDrag × the towed
            // unit's weight / its own). 0.4.0 (Aurka 18.11: «a T-90 with a weak engine would struggle to pull, say, an
            // Armata, that is twice the weight»): the same engine now moves both weights, so with WeightDrag 1 an equal weight halves the speed
            // (T-90M 48 t with a T-14 55 t: 2.15 times slower; an Abrams 63 t with a Booker 40 t: 1.6 times)
            public float Slowdown = 1f, WeightDrag = 1f;
            public float HitchSeconds = 5f;                                    // how long hitching takes, both standing (0 = at once)
            public HashSet<int> TowerRoles = new HashSet<int> { 11 };          // Units.Role of units that may tow (UnitRole.Tank = 11); empty = any vehicle
        }
        static Settings _set = new Settings();
        internal static Settings Set => _set;
        static string _stamp;
        static long _nextCheck;

        sealed class Approach { public Entity Tower, Target; public ICommand Command; public float Since; public bool Seen; }
        internal sealed class Pair
        {
            public Entity Tower, Towed;
            public float LastFix; public int Fixes, Retries;
            public bool Hitching; public float HitchFrom; public Vector3 TowerFrom;   // the rope is being hitched since (game time), the tower stood there
            public int NoLeave;                                                // an ally's unit: steps in a row without its owner's leave
        }
        static readonly List<Approach> _approaches = new List<Approach>();
        static readonly List<Pair> _pairs = new List<Pair>();
        static readonly Dictionary<Entity, float> _looseAt = new Dictionary<Entity, float>();   // own units we marked «let go»
        static float _nextTick;
        static bool _ready, _readyTried;

        static string _toast; static float _toastUntil;
        static GUIStyle _toastStyle;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            var cat = MelonPreferences.CreateCategory("Tow");
            cat.SetFilePath("UserData/FreedomArrow/ThirdParty/Tow.cfg");   // FA: third-party settings live in UserData/FreedomArrow/ThirdParty
            _showMessages = cat.CreateEntry("TopMessages", false, description: "Also show the mod's messages as a line at the top of the screen (0.4.0: they are shown over the unit, the way the game shows «IMMOBILIZED»)");
            _popupLang = cat.CreateEntry("PopupText", "en", description: "The language of the texts over a unit (HITCHING, IN TOW, UNHITCHED…): en — as the game's own, which are English in every language; ru — Russian");
            _allies = cat.CreateEntry("AlliesMayTow", "always", description: "May allies tow my immobilised vehicles: always (any of them; the default; cutting an ally's rope with the button forbids that vehicle until I allow it again), ask (only a vehicle I allowed with the tow button on it), never");
            // FA (Osama 29 Dec 2026, 22:57: "by default it is on, you can tow anyones vehicles"): the default was "ask" until 1.0.0 and stands in every player's file. It becomes "always" once; who sets "ask" after that keeps it
            var allies2 = cat.CreateEntry("AlliesMayTowDefault", 1, description: "Which default of AlliesMayTow this file has seen; 2 = always (1.0.1). Not a setting");
            if (allies2.Value < 2)
            {
                bool old = (_allies.Value ?? "").Trim().ToLowerInvariant() == "ask"; if (old) _allies.Value = "always"; allies2.Value = 2;
                try { cat.SaveToFile(false); } catch (Exception ex) { LoggerInstance.Warning("Tow.cfg not saved: " + ex.Message); }
                LoggerInstance.Msg("AlliesMayTow: " + (old ? "was the old default \"ask\", now \"always\": allies may tow my immobilised vehicles" : _allies.Value));
            }
            _logTow = cat.CreateEntry("LogTow", false, description: "Write every towing step into MelonLoader's log (for testing; the rules are in UserData/MLDatabaseMod/<folder>/" + FileName + ")");
            _keyName = cat.CreateEntry("Key", "auto", description: "The key that does what the panel button does. auto = the mod takes the first key the game does not use itself (K, U, Y, L…) and shows it in the button's hint; a keyboard key name (K, T, F7…) = that key, if the game does not use it; none = no key");
            _ropeLook = cat.CreateEntry("Rope", "cable", description: "What the tow rope looks like: cable (a steel wire rope with cast eyes, as tanks carry) or chain. Looks only; read when the game starts");
            _nearest = cat.CreateEntry("ButtonTakesNearest", false, description: "The panel button takes the nearest own immobilised vehicle by itself instead of waiting for a left click on the one to tow");
            Load(true);
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            _inBattle = sceneName != Hangar;
            _keyStale = true;
            // another scene: the battle's entities are normally gone; whatever is still alive is let go first
            try { foreach (var p in _pairs.ToArray()) Unhitch(p, null); } catch { }
            _approaches.Clear(); _pairs.Clear(); _looseAt.Clear();
            _allowedByMe.Clear(); _deniedByMe.Clear(); _permitAt.Clear(); _towedBy.Clear(); _orphanAt.Clear(); Bots.Towers.Clear(); Team.Reset();
            try { View.Reset(); Hud.Reset(); Trailer.Reset(); } catch { }
        }

        public override void OnUpdate()
        {
            long ms = Environment.TickCount64;
            if (ms >= _nextCheck) { _nextCheck = ms + 2000; if (!_inBattle) Load(false); }   // never while a battle is on
            if (!_set.Enabled || !_inBattle) return;
            float now = Time.time;
            GameTime += Time.deltaTime * Trailer.Clock();
            try
            {
                if (now >= _nextTick)
                {
                    _nextTick = now + TickSeconds;
                    for (int i = _approaches.Count - 1; i >= 0; i--) if (!Step(_approaches[i], now)) _approaches.RemoveAt(i);
                    for (int i = _pairs.Count - 1; i >= 0; i--) Step(_pairs[i], now);
                }
            }
            catch (Exception e)
            {
                // something unexpected: let every pair go rather than leave units changed (a pair that cannot be let go
                // stays in the list and is tried again)
                Error("the towing step: " + e.GetType().Name, e);
                foreach (var p in _pairs.ToArray()) Unhitch(p, null);
                _approaches.Clear();
            }
            try { View.Tick(now); } catch (Exception e) { Error("the tow marks", e); }
            try { if (Ready()) Trailer.Tick(now, Time.deltaTime); } catch (Exception e) { Error("the trailer step", e); }
            try { Hud.Tick(now); } catch (Exception e) { Error("the panel button", e); }
            try { Input(now); } catch (Exception e) { Error("the pick", e); }
        }

        public override void OnLateUpdate()
        {
            if (!_set.Enabled || !_inBattle) return;
            try { View.Late(); } catch (Exception e) { Error("the rope", e); }
            try { HoldBlock(true); } catch (Exception e) { Error("the order mark", e); }
        }

        public override void OnGUI()
        {
            if (_toast == null) return;
            try
            {
                if (Time.time > _toastUntil) { _toast = null; return; }
                _toastStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };   // our own copy
                var r = new Rect(Screen.width / 2f - 400f, Screen.height * 0.16f, 800f, 30f);
                var c = GUI.color;
                GUI.color = Color.black; GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), _toast, _toastStyle);
                GUI.color = new Color(1f, 0.85f, 0.3f); GUI.Label(r, _toast, _toastStyle);
                GUI.color = c;
            }
            catch { _toast = null; }
        }

        internal static void Trace(string text) { if (_logTow != null && _logTow.Value) Log.Msg(text); }

        // ---- what the player is told: a short text on the unit's label, the way the game shows «IMMOBILIZED» (0.4.0, Aurka
        // 18.11: «remove the text that pops up when hitching, it looks out of place. But a similar text can be added…
        // like when something gets a crit»). key → the text (English as the game's own; Russian with Tow.cfg PopupText = ru)
        static readonly Dictionary<string, (string en, string ru)> Texts = new Dictionary<string, (string, string)>
        {
            ["hitching"] = ("HITCHING", "СЦЕПКА"),
            ["towed"] = ("IN TOW", "НА БУКСИРЕ"),
            ["unhitched"] = ("UNHITCHED", "ОТЦЕПЛЕН"),
            ["repaired"] = ("UNHITCHED", "ОТЦЕПЛЕН"),
            ["off"] = ("UNHITCHED", "ОТЦЕПЛЕН"),
            ["lost"] = ("", ""),
            ["towerStuck"] = ("TOWER IMMOBILIZED", "ТЯГАЧ ОБЕЗДВИЖЕН"),
            ["notHolding"] = ("HITCH FAILED", "СЦЕПКА СОРВАЛАСЬ"),
            ["cancelled"] = ("HITCH CANCELLED", "СЦЕПКА ПРЕРВАНА"),
            ["broken"] = ("ROPE BROKEN", "ТРОС ПОРВАН"),
            ["allyCut"] = ("UNHITCHED BY ALLY", "СОЮЗНИК ОТЦЕПИЛ"),
            ["noPermit"] = ("NO PERMISSION", "НЕТ РАЗРЕШЕНИЯ"),
            ["tooLight"] = ("TOO LIGHT", "СЛИШКОМ ЛЁГКИЙ"),
            ["notTower"] = ("CANNOT TOW", "НЕ ТЯГАЧ"),
            ["stuck"] = ("CANNOT MOVE", "НЕ НА ХОДУ"),
            ["inTow"] = ("ALREADY IN TOW", "УЖЕ В СЦЕПКЕ"),
            ["notReached"] = ("CANNOT REACH", "НЕ ДОЕХАЛ"),
            ["allowed"] = ("TOW ALLOWED", "БУКСИР РАЗРЕШЁН"),
            ["denied"] = ("TOW FORBIDDEN", "БУКСИР ЗАПРЕЩЁН"),
        };
        static readonly HashSet<string> BadNews = new HashSet<string> { "towerStuck", "notHolding", "cancelled", "broken", "allyCut", "noPermit", "tooLight", "notTower", "stuck", "inTow", "notReached", "denied" };
        static string _whyKey = "";                                            // the last refusal's key (WhyNot, CanTow)

        internal static string PopText(string key)
        {
            if (key == null || !Texts.TryGetValue(key, out var t)) return "";
            return _popupLang != null && string.Equals((_popupLang.Value ?? "").Trim(), "ru", StringComparison.OrdinalIgnoreCase) ? t.ru : t.en;
        }

        // over the unit, and into the log. When the unit's label is not on the screen the text cannot be seen there:
        // then it is shown as the line at the top (which is otherwise off unless Tow.cfg TopMessages asks for it)
        internal static void Tell(Entity unit, string key, string log = null)
        {
            if (Bots.Tower(unit)) { if (log != null) Trace(log); return; }
            bool seen = false;
            try { seen = View.Pop(unit, key, BadNews.Contains(key)); } catch (Exception e) { Error("the text over a unit", e); }
            string ru = Texts.TryGetValue(key, out var t) && t.ru.Length > 0 ? $"{Name(unit)}: {t.ru.ToLowerInvariant()}" : null;
            if (ru != null || log != null) Say(ru ?? log, log ?? ru, !seen && ru != null);
        }

        // a refusal (WhyNot / CanTow): over the unit that was to tow
        static void Refuse(Entity tower, string why, string key = null)
        {
            if (string.IsNullOrEmpty(why) || Bots.Tower(tower)) return;
            key ??= _whyKey;
            bool seen = false;
            if (key.Length > 0) try { seen = View.Pop(tower, key, true); } catch (Exception e) { Error("the text over a unit", e); }
            Say(why, null, !seen);
        }

        internal static void Say(string text, string log = null, bool force = false)
        {
            if (force || (_showMessages != null && _showMessages.Value)) { _toast = "Tow: " + text; _toastUntil = Time.time + 4f; }
            if (_logTow != null && _logTow.Value) Log.Msg(log ?? text);
        }

        // ---------------------------------------------------------------- the file

        static string Root => Path.Combine(MelonEnvironment.UserDataDirectory, "FreedomArrow", "Tow");   // FA (Osama 9 Dec 2026): FA has no MLDatabaseMod folder; rules ship as UserData/FreedomArrow/Tow/fa/_tow.json

        // UserData/MLDatabaseMod/<folder>/_tow.json, folders in MLDatabaseMod's order (no «_»/«.» folders, by name; a later one
        // wins key by key). MLDatabaseMod and ArrowDb skip json files whose name starts with «_».
        static List<string> Files()
        {
            var list = new List<string>();
            if (!Directory.Exists(Root)) return list;
            foreach (var d in Directory.GetDirectories(Root)
                         .Where(d => { var n = Path.GetFileName(d); return !n.StartsWith("_") && !n.StartsWith("."); })
                         .OrderBy(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase))
            {
                string f = Path.Combine(d, FileName);
                if (File.Exists(f)) list.Add(f);
            }
            return list;
        }

        static string Rel(string f) => Path.GetRelativePath(MelonEnvironment.GameRootDirectory, f).Replace('\\', '/');
        static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        void Load(bool start)
        {
            List<string> files;
            string stamp;
            try
            {
                files = Files();
                stamp = string.Join("|", files.Select(f => { var i = new FileInfo(f); return f + ":" + i.Length + ":" + i.LastWriteTimeUtc.Ticks; }));
            }
            catch (Exception e) { Error("the file list", e); return; }
            if (!start && stamp == _stamp) return;
            _stamp = stamp;

            var s = new Settings { Enabled = files.Count > 0 };
            var errors = new List<string>();
            bool broken = false;
            foreach (var f in files)
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(f, Encoding.UTF8),
                        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) { errors.Add($"{Rel(f)}: must be {{ ... }}"); broken = true; continue; }
                    foreach (var p in doc.RootElement.EnumerateObject())
                    {
                        if (p.Name.StartsWith("_")) continue;                  // notes
                        bool Num(float min, float max, out float v)
                        {
                            v = 0;
                            if (p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetDouble(out double d) || double.IsNaN(d))
                            { errors.Add($"{Rel(f)}: {p.Name}: must be a number"); return false; }
                            if (d < min || d > max) { errors.Add($"{Rel(f)}: {p.Name}: must be from {N(min)} to {N(max)}"); return false; }
                            v = (float)d; return true;
                        }
                        switch (p.Name.ToLowerInvariant())
                        {
                            case "enabled":
                                if (p.Value.ValueKind == JsonValueKind.True) s.Enabled = true;
                                else if (p.Value.ValueKind == JsonValueKind.False) s.Enabled = false;
                                else errors.Add($"{Rel(f)}: Enabled: must be true or false");
                                break;
                            case "minweightratio": if (Num(0f, 10f, out float w)) s.MinWeightRatio = w; break;
                            case "ropemeters": if (Num(2f, 40f, out float ro)) s.Rope = ro; break;
                            case "breakmeters": if (Num(10f, 400f, out float b)) s.Break = b; break;
                            case "hitchmeters": case "followmeters": case "towspeed":
                                errors.Add($"{Rel(f)}: {p.Name} is not used since 0.3.0 (the rope is RopeMeters, the speed is TowSpeedKmh)"); break;
                            case "buttonmeters": if (Num(20f, 1000f, out float bu)) s.Button = bu / 2f; break;
                            case "towspeedkmh": if (Num(0f, 150f, out float ts)) s.TowSpeedKmh = ts; break;
                            case "towslowdown": if (Num(1f, 10f, out float sl)) s.Slowdown = sl; break;
                            case "towweightdrag": if (Num(0f, 5f, out float wd)) s.WeightDrag = wd; break;
                            case "hitchseconds": if (Num(0f, 120f, out float hs)) s.HitchSeconds = hs; break;
                            case "towerroles":
                                if (p.Value.ValueKind != JsonValueKind.Array) { errors.Add($"{Rel(f)}: TowerRoles: must be a list of numbers, e.g. [11]"); break; }
                                var roles = new HashSet<int>(); bool bad = false;
                                foreach (var x in p.Value.EnumerateArray())
                                    if (x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out int role) && role >= 0 && role <= 255) roles.Add(role); else bad = true;
                                if (bad) errors.Add($"{Rel(f)}: TowerRoles: must be a list of numbers 0–255 (Units.Role; 11 = tank)"); else s.TowerRoles = roles;
                                break;
                            default: errors.Add($"{Rel(f)}: unknown key «{p.Name}» (known: Enabled, TowerRoles, MinWeightRatio, TowSlowdown, TowWeightDrag, TowSpeedKmh, HitchSeconds, RopeMeters, BreakMeters, ButtonMeters; notes start with _)"); break;
                        }
                    }
                }
                catch (Exception e) { errors.Add($"{Rel(f)}: {e.Message}"); broken = true; }
            }
            if (s.Break < s.Rope * 2f + 4f) { errors.Add($"BreakMeters is too small for this RopeMeters: taken as {N(s.Rope * 2f + 4f)}"); s.Break = s.Rope * 2f + 4f; }
            foreach (var e in errors) Log.Warning(e);
            if (broken && !start)
            {
                Log.Warning("The file could not be read: the rules stay as they were.");
                return;
            }
            if (broken) { s = new Settings(); Log.Warning("The file could not be read: towing is off."); }
            _set = s;

            if (s.Enabled) Repair.Install();
            if (files.Count == 0) Log.Msg($"No {FileName} in UserData/MLDatabaseMod/<folder>: towing is off.");
            else
                Log.Msg($"{(start ? "Loaded" : "Reloaded")} {string.Join(", ", files.Select(Rel))}: towing {(s.Enabled ? "ON" : "off")} — the tower weighs at least × {N(s.MinWeightRatio)} of the towed unit, may tow: {(s.TowerRoles.Count == 0 ? "any vehicle" : "roles " + string.Join(",", s.TowerRoles))}, slower × {N(s.Slowdown)} × (1 + {N(s.WeightDrag)} × towed weight / own weight){(s.TowSpeedKmh > 0f ? $" and at most {N(s.TowSpeedKmh)} km/h" : "")}, hitching takes {N(s.HitchSeconds)} s, rope {N(s.Rope)} m, break beyond {N(s.Break)} m, the button looks {N(s.Button * 2)} m around.");
        }

        internal static bool Ready()
        {
            if (!_readyTried) { _readyTried = true; try { _ready = Raw.Ready(); } catch (Exception e) { _ready = false; Error("the layouts", e); } }
            return _ready;
        }

        internal static bool Alive(Entity e)
        {
            return e.IsAlive && !e.Has<DeathComponent>() && !e.Has<DeadComponent>();
        }

        internal static bool Local(Entity e) => !e.Has<NetworkUnitRemoteComponent>();

        internal static int LevelOf(Entity e) => Level(e);
        // FA: this client keeps the pairs of this tower: my own unit, or a bot's that the FA Commander has set to tow (Bots.cs)
        static bool Keeps(Entity tower) => Local(tower) && (Team.Owned(tower) || Bots.Tower(tower));
        internal static int StateOf(Entity tower)
        {
            foreach (var p in _pairs) if (p.Tower.Equals(tower)) return p.Hitching ? 2 : 3;
            foreach (var a in _approaches) if (a.Tower.Equals(tower)) return 1;
            return 0;
        }
        internal static void StopTow(Entity tower)
        {
            _approaches.RemoveAll(a => a.Tower.Equals(tower));
            foreach (var p in _pairs.ToArray()) if (p.Tower.Equals(tower)) Unhitch(p, null);
        }

        static int Level(Entity e)
        {
            var d = Raw.Crits(e);
            return d == null ? -1 : d[CriticalEffectTypes.Mobility];
        }

        // the number the tow mark names a unit by: its net id; offline — its entity id
        internal static int Id(Entity e) { int id = Raw.NetId(e); return id >= 0 ? id : e.EntityId; }

        internal static string Name(Entity e) { var u = Raw.Data(e); return u == null ? "?" : (u.HUDName ?? u.Name ?? "?"); }

        // null: this unit may tow that one. "" = no, and nothing to tell the player (not our case at all)
        internal static string WhyNot(Entity tower, Entity target)
        {
            _whyKey = "";
            if (!Keeps(tower)) return "";
            bool bots = Bots.Tower(tower);
            var a = Raw.Data(tower); var b = Raw.Data(target);
            if (a == null || b == null) return "";
            int level = Level(tower);
            if (level < 0) return "";                                                   // not a ground vehicle
            // first what is wrong with the tower itself, then with the unit to tow
            if (level == Red) { _whyKey = "stuck"; return $"{Name(tower)} cannot move itself"; }              // 0.2.0: a yellow one may tow
            // 0.3.0 (Aurka: «only tanks can tow»)
            if (_set.TowerRoles.Count > 0 && !_set.TowerRoles.Contains((int)a._Role_k__BackingField)) { _whyKey = "notTower"; return $"{Name(tower)} is not a tank and cannot tow"; }
            if (_pairs.Any(p => p.Tower.Equals(tower) || p.Towed.Equals(tower))) { _whyKey = "inTow"; return $"{Name(tower)} is already in a tow"; }
            // whose the unit to tow is: an own one, or (0.4.0) an ally's with its owner's leave. A bot gives no leave
            // and needs none — but its unit must be one that this client moves (the host's; offline everybody's):
            // somebody has to set it in place for all
            var side = bots ? Side.Unknown : Team.SideOf(target);
            if (bots) { if (!Bots.Pair(tower, target)) return ""; }
            else if (side != Side.Mine && side != Side.Ally) return "";
            if (side == Side.Ally)
            {
                if (Team.Bot(target)) { if (!Local(target)) return ""; }
                else if (Permit(target) != Allowed) { _whyKey = "noPermit"; return $"the ally has not allowed towing {Name(target)}"; }
            }
            if (_pairs.Any(p => p.Towed.Equals(target) || p.Tower.Equals(target)) || Marker(target) >= MarkBase) { _whyKey = "inTow"; return $"{Name(target)} is already in a tow"; }
            float wa = a._Weight_k__BackingField, wb = b._Weight_k__BackingField;
            if (wb > 0 && wa < wb * _set.MinWeightRatio) { _whyKey = "tooLight"; return $"{Name(tower)} ({N(wa / 1000f)} t) is too light for {Name(target)} ({N(wb / 1000f)} t)"; }
            return null;
        }

        // an ally's immobilised vehicle that may be taken (for the pick): its owner allows it, or is a bot
        internal static bool AllyOk(Entity target) => Team.SideOf(target) == Side.Ally && (Team.Bot(target) ? Local(target) : Permit(target) == Allowed);

        // false: the approach is over (hitched or dropped)
        static bool Step(Approach a, float now)
        {
            if (!_set.Enabled || !Alive(a.Tower) || !Alive(a.Target) || Level(a.Target) != Red) return false;
            var cc = Raw.Commands(a.Tower);
            var cur = cc == null ? null : cc._currentCommand;
            bool current = cur != null && a.Command != null && cur.Pointer == a.Command.Pointer;
            if (current) a.Seen = true;
            // the order never became the tower's current one (a Shift-queue, a hover, a refused order)
            if (!a.Seen)
            {
                if (now - a.Since < 1.5f) return true;
                Tell(a.Tower, "notReached", $"{Name(a.Tower)}: the order to drive up to {Name(a.Target)} never started: not hitched.");
                return false;
            }
            float gap = Trailer.Gap(a.Tower, a.Target);
            if (gap == float.MaxValue) return false;                           // no transform: gone
            // on its way: hitched as soon as the rope reaches (it stays slack: nothing is pulled) — but when hitching takes
            // time, only once it has stopped. Stopped short or askew: within a few metres more it is hitched all the
            // same and the rope is taken in
            if (current ? _set.HitchSeconds <= 0f && gap <= _set.Rope : gap <= _set.Rope + HitchSlack)
            {
                string why = WhyNot(a.Tower, a.Target);
                if (why != null) { Refuse(a.Tower, why); return false; }
                Hitch(a.Tower, a.Target, now);
                return false;
            }
            if (current && now - a.Since < 300f) return true;                  // still on its way
            Tell(a.Tower, "notReached", $"{Name(a.Tower)} stopped with {N(gap)} m between the hulls' ends ({Name(a.Target)}): not hitched.");
            return false;
        }

        internal static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        // ---------------------------------------------------------------- the panel button

        internal enum Look { Hidden, Off, Ready, Pick, On }
        static Look _look = Look.Hidden;
        static string _lookText = "";
        static Entity _btnTower, _btnTarget;
        static bool _picking; static float _pickUntil;
        static readonly List<Entity> _btnSelected = new List<Entity>();
        internal static Look ButtonLook => _look;
        internal static string ButtonText => _lookText;
        internal static bool Picking => _picking;
        const string PickText = "Tow: click an own or allied vehicle with a red mobility crit";
        // what the button does now: the tow itself; an own unit on an ally's rope lets go; an own immobilised unit — may
        // allies tow it
        enum Mode { Tow, Leave, Permit }
        static Mode _btnMode;
        static Entity _btnUnit;
        static string _lookKey = "";

        // from View, a few times a second: the own vehicles that are selected, and every own vehicle that cannot move.
        // 0.3.0 (Aurka: «the player should pick whom to tow»): the button starts a pick — the player right-clicks the unit
        // to tow; with ButtonTakesNearest in Tow.cfg it takes the nearest one by itself, as 0.2.0 did.
        internal static void Selection(List<Entity> selected, List<Entity> stuck)
        {
            _btnSelected.Clear(); _btnSelected.AddRange(selected);
            if (selected.Count == 0) { _look = Look.Hidden; _picking = false; return; }
            _btnMode = Mode.Tow; _lookKey = "";
            foreach (var e in selected)
                if (_pairs.Any(p => p.Tower.Equals(e) || p.Towed.Equals(e)) || _approaches.Any(a => a.Tower.Equals(e)))
                { _look = Look.On; _lookText = "Tow: unhitch"; _picking = false; return; }
            // an own unit on an ally's rope (his pair, not ours): the owner can always cut it
            foreach (var e in selected)
                if (Marker(e) >= MarkBase && !Towing(e))
                { _btnMode = Mode.Leave; _btnUnit = e; _look = Look.On; _lookText = "Tow: unhitch (an ally is towing)"; _picking = false; return; }
            if (_picking && Time.time > _pickUntil) _picking = false;

            // who of the selected may tow at all, and (for «nearest») whom
            float best = float.MaxValue; string why = null; bool tower = false;
            foreach (var t in selected)
            {
                string w0 = CanTow(t);
                if (w0 != null) { if (w0.Length > 0 && why == null) { why = w0; _lookKey = _whyKey; } continue; }
                tower = true;
                if (!Raw.Position(t, out var pt)) continue;
                foreach (var g in stuck)
                {
                    if (g.Equals(t) || !Raw.Position(g, out var pg)) continue;
                    float d = Flat(pt, pg);
                    if (d > _set.Button || d >= best) continue;
                    string w = WhyNot(t, g);
                    if (w == null) { best = d; _btnTower = t; _btnTarget = g; }
                    else if (w.Length > 0 && why == null) { why = w; _lookKey = _whyKey; }
                }
            }
            bool nearest = _nearest.Value;
            if (!tower)
            {
                _picking = false;
                // an own immobilised vehicle: the button says whether allies may tow it
                foreach (var e in selected)
                {
                    if (Level(e) != Red) continue;
                    _btnMode = Mode.Permit; _btnUnit = e;
                    if (AlliesMode == "never") { _look = Look.Off; _lookText = "Tow: allies may not tow my vehicles (Tow.cfg, AlliesMayTow)"; }
                    else if (Wanted(e) == Allowed) { _look = Look.On; _lookText = "Tow: allies may tow this vehicle — click to forbid"; }
                    else { _look = Look.Ready; _lookText = "Tow: let allies tow this vehicle"; }
                    return;
                }
                _look = Look.Off; _lookText = "Tow: " + (why ?? "this vehicle cannot tow");
            }
            else if (_picking) { _look = Look.Pick; _lookText = PickText; }
            else if (nearest && best == float.MaxValue) { _look = Look.Off; _lookText = "Tow: " + (why ?? $"no own vehicle with a red mobility crit within {N(_set.Button * 2)} m"); }
            else if (nearest) { _look = Look.Ready; _lookText = $"Tow: take {Name(_btnTarget)} on the rope ({N(best * 2)} m)"; }
            else { _look = Look.Ready; _lookText = "Tow: pick a vehicle to tow"; }
        }

        // ---- the key, and the pick: after the button or the key the next LEFT click on an own immobilised vehicle (its
        // model or its label) takes it (0.3.0, Aurka: «not a right-click after the panel button or the key, but a left-click»). Esc, a right
        // click or the button again ends the pick.
        // 0.3.1 (Aurka 15.11: J opens the game's «ranges of all weapons»): the key is never one the game itself uses.
        // Tow.cfg Key: «auto» (the default) = the first free one of AutoKeys; a key name = that key, unless the game
        // has it — then a free one is taken instead and the log says so; «none» or empty = no key. The game's keys are
        // read from its own table (HotkeySettings: every order, marker, camera and debug key as the player has them
        // set) once a battle, so a rebind in the game's settings is respected.
        static readonly UnityEngine.InputSystem.Key[] AutoKeys =
        {
            // (not L: the helicopter landing mod's key; not V: a usual voice key)
            UnityEngine.InputSystem.Key.K, UnityEngine.InputSystem.Key.U, UnityEngine.InputSystem.Key.Y, UnityEngine.InputSystem.Key.O,
            UnityEngine.InputSystem.Key.P, UnityEngine.InputSystem.Key.I, UnityEngine.InputSystem.Key.N, UnityEngine.InputSystem.Key.M,
            UnityEngine.InputSystem.Key.B, UnityEngine.InputSystem.Key.H, UnityEngine.InputSystem.Key.G, UnityEngine.InputSystem.Key.J,
        };
        static float _keyRetryAt; static string _keySaid;
        internal static string KeyLabel => _keyControl != null ? _keyShown : "";
        static UnityEngine.InputSystem.Controls.KeyControl _keyControl; static string _keyFor, _keyShown = "";
        static bool _keyStale = true;                                          // a new battle: the game's keys are looked at again

        // the game's own keys: key → what it does there
        static Dictionary<UnityEngine.InputSystem.Key, string> GameKeys()
        {
            var used = new Dictionary<UnityEngine.InputSystem.Key, string>();
            void Add(Il2CppBrokenArrow.Client.Ecs.Input.Hotkey h, string what)
            {
                if (h == null) return;
                foreach (var k in new[] { h.PrimaryKeyCode, h.SecondaryKeyCode })
                    if (k != UnityEngine.InputSystem.Key.None && !used.ContainsKey(k)) used[k] = what;
            }
            try
            {
                foreach (var p in typeof(Il2CppBrokenArrow.Client.Ecs.Input.HotkeySettings).GetProperties(BindingFlags.Public | BindingFlags.Static))
                {
                    try
                    {
                        if (p.PropertyType == typeof(Il2CppBrokenArrow.Client.Ecs.Input.Hotkey)) Add(p.GetValue(null) as Il2CppBrokenArrow.Client.Ecs.Input.Hotkey, p.Name);
                        else if (p.GetValue(null) is Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppBrokenArrow.Client.Ecs.Input.Hotkey> many)
                            for (int i = 0; i < many.Length; i++) Add(many[i], p.Name);
                    }
                    catch { }
                }
            }
            catch (Exception e) { Error("reading the game's keys", e); }
            return used;
        }

        static UnityEngine.InputSystem.Controls.KeyControl KeyOf(UnityEngine.InputSystem.Keyboard kb)
        {
            string name = (_keyName.Value ?? "").Trim();
            // looked at again every few seconds: the player may rebind a game key in the middle of a battle
            if (!_keyStale && Time.time >= _keyRetryAt) { _keyStale = true; }
            if (!_keyStale && _keyFor == name && (_keyControl == null || !_keyControl.WasCollected)) return _keyControl;
            _keyStale = false; _keyFor = name; _keyRetryAt = Time.time + 5f;
            if (name.Length == 0 || name.Equals("none", StringComparison.OrdinalIgnoreCase)) { _keyControl = null; _keyShown = ""; return null; }
            try
            {
                var used = GameKeys();
                // the game has not set its order keys up yet (SettingsService.Initialize fills them; the debug keys and
                // the groups are there from the start) or its table could not be read: looked at again in a moment, no
                // key until then — rather none than one of the game's
                bool filled = false;
                try { filled = Il2CppBrokenArrow.Client.Ecs.Input.HotkeySettings.OrderStop != null; } catch { }
                if (!filled || used.Count == 0) { _keyControl = null; _keyShown = ""; _keyRetryAt = Time.time + 2f; return null; }
                var key = UnityEngine.InputSystem.Key.None;
                string why = null;
                if (!name.Equals("auto", StringComparison.OrdinalIgnoreCase))
                {
                    if (!Enum.TryParse(name, true, out key) || key == UnityEngine.InputSystem.Key.None || !Enum.IsDefined(typeof(UnityEngine.InputSystem.Key), key))
                    { why = $"«{name}» is no key of the keyboard"; key = UnityEngine.InputSystem.Key.None; }
                    else if (used.TryGetValue(key, out string what)) { why = $"{key} is the game's own key ({what})"; key = UnityEngine.InputSystem.Key.None; }
                }
                if (key == UnityEngine.InputSystem.Key.None)
                    foreach (var k in AutoKeys) if (!used.ContainsKey(k)) { key = k; break; }
                string said;
                if (key == UnityEngine.InputSystem.Key.None) { _keyControl = null; _keyShown = ""; said = $"Tow key: {(why != null ? why + "; " : "")}no free key found — only the button works (UserData/Tow.cfg, Key)."; }
                else
                {
                    _keyControl = kb[key];
                    _keyShown = _keyControl == null ? "" : key.ToString().ToUpperInvariant();
                    said = _keyControl == null ? $"Tow key: this keyboard has no {key} — only the button works."
                        : $"Tow key: {key}{(why != null ? $" (taken by itself: {why}; UserData/Tow.cfg, Key)" : name.Equals("auto", StringComparison.OrdinalIgnoreCase) ? $" (the first free one; the game uses {used.Count} keys; UserData/Tow.cfg, Key)" : "")}.";
                }
                if (said != _keySaid) { _keySaid = said; Log.Msg(said); }                // only when it changes
            }
            catch (Exception e) { Log.Warning($"Tow key «{name}»: {e.Message}"); _keyControl = null; }
            return _keyControl;
        }

        static bool Typing()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var go = es == null ? null : es.currentSelectedGameObject;
            return go != null && go.GetComponent<Il2CppTMPro.TMP_InputField>() != null;
        }

        static void Input(float now)
        {
            HoldBlock(false);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (kb == null || mouse == null) return;
            var key = KeyOf(kb);
            if (key != null && key.wasPressedThisFrame && _look != Look.Hidden && !Typing()) { Hud.Sound(true); ButtonClick(); return; }
            if (!_picking) return;
            if (kb.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) { _picking = false; _look = Look.Ready; return; }
            if (!mouse.leftButton.wasPressedThisFrame) return;
            var m = mouse.position.ReadValue();
            if (Hud.OverOurs(m)) return;                                       // the button itself: its own click ends the pick
            BlockSelection();                                                  // the click picks a unit to tow, it selects nothing
            if (!View.StuckUnder(m, out var target)) return;                   // not a vehicle that can be taken: the pick goes on
            Entity tower = default, whyUnit = default; bool found = false; string why = "", whyKey = "";
            foreach (var t in _btnSelected)
            {
                if (!Alive(t) || CanTow(t) != null) continue;
                string w = WhyNot(t, target);
                if (w == null) { tower = t; found = true; break; }
                if (w.Length > 0 && why.Length == 0) { why = w; whyKey = _whyKey; whyUnit = t; }   // said over the unit it is about
            }
            if (!found) { if (why.Length > 0) Refuse(whyUnit, why, whyKey); return; }
            _picking = false;
            StartTow(tower, target, now);
            View.Soon();
        }

        // the game's own mark of a new order in the world (AddedNewCommandComponent, as BaseCommandSystem sets it): its
        // selection skips the click (SelectionSystem.Update) — from the click until the button is let go (the game picks
        // on the release), set again after the game's own cleanup each frame (UserInputCleanupSystem removes it).
        // LoiterFx's way (Own.cs BlockSelection, in the game since 0.10).
        static bool _blockHeld; static int _blockFrames;
        static void BlockSelection() { _blockHeld = true; _blockFrames = 2; SetOrderMark(); }

        static void HoldBlock(bool late)
        {
            if (!_blockHeld && _blockFrames <= 0) return;
            SetOrderMark();
            if (late) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed) _blockHeld = false;
            if (!_blockHeld) _blockFrames--;
        }

        static void SetOrderMark()
        {
            Il2CppDefaultEcs.World w = null;
            foreach (var e in _btnSelected) if (e.IsAlive) { w = e.World; break; }
            if (w == null) return;
            var mark = new AddedNewCommandComponent();                         // its Type: Unknown (0)
            w.Set(ref mark);
        }

        // the tower goes to the unit and hitches (at once when it is next to it)
        internal static void StartTow(Entity tower, Entity target, float now)
        {
            if (!Raw.Position(tower, out var pa) || !Raw.Position(target, out var pb)) return;
            if (!Trailer.Nearest(tower, target, out _, out float gap, out var eye)) return;
            if (gap <= _set.Rope + HitchSlack) { Hitch(tower, target, now); return; }
            // drive up to it: stop with the tower's nose a little more than half a rope from the towed unit's nearer END
            // (not its middle: a long hull standing side-on would be out of the rope's reach), on the line from that end
            // to the tower. The rope is slack then: nothing moves until the tower drives off
            var cc = Raw.Commands(tower);
            if (cc == null) return;
            Vector3 away = pa - eye; away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
            var stop = eye + away.normalized * (Trailer.Half(tower) + _set.Rope * 0.6f);
            stop.y = pa.y;
            CancelOrders(tower, cc);
            var cmd = new MoveToPositionCommand(stop, new Il2CppSystem.Nullable<float>(), false);
            cc.Commands.Enqueue(cmd.Cast<ICommand>());
            _approaches.RemoveAll(a => a.Tower.Equals(tower) || a.Target.Equals(target));
            _approaches.Add(new Approach { Tower = tower, Target = target, Command = cmd.Cast<ICommand>(), Since = now });
            Trace($"{Name(tower)} is sent to tow {Name(target)}.");
        }

        // null: this unit may be a tower. "" = not a vehicle of ours
        static string CanTow(Entity tower)
        {
            _whyKey = "";
            if (!Local(tower) || !Team.Owned(tower)) return "";
            var a = Raw.Data(tower);
            int level = Level(tower);
            if (a == null || level < 0) return "";
            if (level == Red) { _whyKey = "stuck"; return $"{Name(tower)} cannot move itself"; }
            if (_set.TowerRoles.Count > 0 && !_set.TowerRoles.Contains((int)a._Role_k__BackingField)) { _whyKey = "notTower"; return $"{Name(tower)} is not a tank and cannot tow"; }
            return null;
        }

        // the button's click (from Unity's UI event)
        internal static void ButtonClick()
        {
            try
            {
                if (!_set.Enabled || !Ready()) return;
                float now = Time.time;
                if (_btnMode == Mode.Leave)
                {
                    // my unit on an ally's rope: let go, and no more towing of it until I allow it again
                    if (Alive(_btnUnit) && Team.Owned(_btnUnit))
                    {
                        SetMarker(_btnUnit, Loose); _looseAt[_btnUnit] = now;
                        Allow(_btnUnit, false, now);
                        Tell(_btnUnit, "unhitched", $"{Name(_btnUnit)}: its owner cut the ally's rope.");
                    }
                    View.Soon();
                    return;
                }
                if (_btnMode == Mode.Permit)
                {
                    if (Alive(_btnUnit) && Team.Owned(_btnUnit) && AlliesMode == "never") Tell(_btnUnit, "denied");
                    else if (Alive(_btnUnit) && Team.Owned(_btnUnit))
                    {
                        bool allow = Wanted(_btnUnit) != Allowed;
                        Allow(_btnUnit, allow, now);
                        Tell(_btnUnit, allow ? "allowed" : "denied", $"{Name(_btnUnit)}: allies {(allow ? "may" : "may not")} tow it.");
                    }
                    View.Soon();
                    return;
                }
                if (_look == Look.On)
                {
                    foreach (var e in _btnSelected)
                    {
                        foreach (var p in _pairs.Where(p => p.Tower.Equals(e) || p.Towed.Equals(e)).ToArray()) Unhitch(p, "unhitched");
                        if (_approaches.RemoveAll(a => a.Tower.Equals(e)) > 0) Trace($"{Name(e)}: the approach is called off.");
                    }
                }
                else if (_look == Look.Pick) { _picking = false; _look = Look.Ready; }
                else if (_look == Look.Ready && !_nearest.Value)
                {
                    _picking = true; _pickUntil = now + 30f; _look = Look.Pick; _lookText = PickText;
                }
                else if (_look == Look.Ready && Alive(_btnTower) && Alive(_btnTarget))
                {
                    Entity tower = _btnTower, target = _btnTarget;
                    string why = WhyNot(tower, target);
                    if (Level(target) != Red) why = "";
                    if (why != null) { Refuse(tower, why); return; }
                    StartTow(tower, target, now);
                }
                else
                {
                    // cannot: why — over the selected unit
                    foreach (var e in _btnSelected) if (Alive(e)) { Refuse(e, _lookText.StartsWith("Tow: ") ? _lookText.Substring(5) : _lookText, _lookKey.Length > 0 ? _lookKey : "notTower"); break; }
                }
                View.Soon();
            }
            catch (Exception e) { Error("the button's click", e); }
        }

        // ---------------------------------------------------------------- the pair

        internal static int Marker(Entity e)
        {
            var d = Raw.Crits(e);
            return d == null || !d.ContainsKey(MarkKey) ? 0 : d[MarkKey];
        }

        // The tow mark, the game's own way for crit changes: the dictionary, then the message to the other clients.
        internal static bool SetMarker(Entity e, int value) => SetValue(e, MarkKey, value);

        static bool SetValue(Entity e, CriticalEffectTypes key, int value)
        {
            var d = Raw.Crits(e);
            if (d == null) return false;
            d[key] = value;
            NetworkUnitService net = null;
            // game 1.3.0: Session.GetService is gone, the service comes from the game's containers (BaCompat); offline there is none
            try { var o = BaCompat.BaCompatCore.GetService(Il2CppType.Of<NetworkUnitService>()); net = o == null ? null : o.TryCast<NetworkUnitService>(); }
            catch { }
            if (net != null)
                try { net.SendUnitGetCriticalEffect(ref e); }
                catch (Exception ex) { Error("sending the tow mark", ex); }
            return true;
        }

        // ---- may allies tow this unit of mine (0.4.0, Aurka 18.11: «being able to hitch allied ones, but some way is needed
        // to decide whether to allow it»). One more entry in the unit's crit dictionary, key 78, written and sent only by the
        // unit's OWNER (each of our keys has one client that keeps it right): 3 = allowed, 2 = not (never 0: a zero does
        // not travel). The tower's owner reads it before hitching and while towing; the owner's own client is the one
        // that really decides — it lets an ally's mark stand only on a unit it allows (View.Scan), else it answers
        // «let go». Tow.cfg AlliesMayTow: ask (the default until FA 1.0.1, now always) — only the vehicles I allowed with the button on them (allies
        // then see a dim chain icon on them); always — every immobilised vehicle of mine, and cutting an ally's rope with
        // the button forbids that vehicle until I allow it again; never.
        internal static readonly CriticalEffectTypes PermitKey = (CriticalEffectTypes)78;
        internal const int Allowed = 3, Denied = 2;
        static readonly HashSet<Entity> _allowedByMe = new HashSet<Entity>(), _deniedByMe = new HashSet<Entity>();
        static readonly Dictionary<Entity, float> _permitAt = new Dictionary<Entity, float>();

        static string AlliesMode
        {
            get
            {
                string m = _allies == null ? "always" : (_allies.Value ?? "").Trim().ToLowerInvariant();
                return m == "ask" || m == "never" ? m : "always";
            }
        }

        internal static int Permit(Entity e)
        {
            var d = Raw.Crits(e);
            return d == null || !d.ContainsKey(PermitKey) ? 0 : d[PermitKey];
        }

        // what I want for my unit
        internal static int Wanted(Entity e)
        {
            string m = AlliesMode;
            if (m == "never") return Denied;
            return m == "ask" ? (_allowedByMe.Contains(e) ? Allowed : Denied) : (_deniedByMe.Contains(e) ? Denied : Allowed);
        }

        static void Allow(Entity e, bool allow, float now)
        {
            if (allow) { _deniedByMe.Remove(e); _allowedByMe.Add(e); }
            else { _allowedByMe.Remove(e); _deniedByMe.Add(e); }
            _permitAt.Remove(e);
            KeepPermit(e, now);
        }

        // from View, for each immobilised vehicle of mine: the entry kept as I want it (sent only when it differs, and
        // «not allowed» is not sent to a unit that never had the entry)
        internal static void KeepPermit(Entity e, float now)
        {
            int want = Wanted(e), have = Permit(e);
            if (have == want || (want == Denied && have == 0)) return;
            if (_permitAt.TryGetValue(e, out float at) && now - at < 2f) return;
            _permitAt[e] = now;
            SetValue(e, PermitKey, want);
        }

        // My unit carries an ally's tow mark: does it stand (View.Scan asks; else the unit is told «let go»). The mark
        // is the business of the tower's owner at the time it was set: when the tower changes hands (its owner left
        // and the game gave it to a team-mate, who keeps no such pair) the mark goes.
        static readonly Dictionary<Entity, IntPtr> _towedBy = new Dictionary<Entity, IntPtr>();
        internal static bool AllyTows(Entity unit, Entity tower)
        {
            if (!Alive(tower) || Team.Owned(tower) || !Team.SameTeam(tower, unit) || Wanted(unit) != Allowed) { _towedBy.Remove(unit); return false; }
            IntPtr owner = Raw.Owner(tower);
            if (!_towedBy.TryGetValue(unit, out var was)) { _towedBy[unit] = owner; return true; }
            if (was == owner) return true;
            _towedBy.Remove(unit);
            return false;
        }

        // (from View: my unit carries no tow mark now)
        internal static void NotTowed(Entity unit) { if (_towedBy.Count > 0) _towedBy.Remove(unit); }

        internal static bool HasPair(Entity tower, Entity towed) => _pairs.Any(p => p.Tower.Equals(tower) && p.Towed.Equals(towed));

        // A mark that names a tower of MINE while I keep no such pair — I came back into the battle (the pairs are in
        // this client's memory only), the tower was handed to me, a late message from another client brought an old mark
        // back, or somebody wrote it on purpose: nothing is pulled or slowed for it here, and it is told «let go».
        static readonly Dictionary<Entity, float> _orphanAt = new Dictionary<Entity, float>();
        internal static void Orphan(Entity towed, float now)
        {
            if (_orphanAt.TryGetValue(towed, out float at) && now - at < 2f) return;
            _orphanAt[towed] = now;
            Trace($"{Name(towed)} carries a tow mark of a pair this client does not keep: told to let go.");
            SetMarker(towed, Loose);
        }

        // An own unit that is not towed by us but carries a mark (a message built from an older copy brought it back, or
        // we could not take it off): told «let go» to everyone, and a little later the entry itself is dropped here.
        internal static void OwnStray(Entity e, int marker, float now)
        {
            if (_pairs.Any(p => p.Towed.Equals(e))) return;
            if (marker >= MarkBase) { SetMarker(e, Loose); _looseAt[e] = now; }
            else if (!_looseAt.TryGetValue(e, out float at) || now - at > 3f)
            {
                var d = Raw.Crits(e);
                if (d != null) d.Remove(MarkKey);
                _looseAt.Remove(e);
            }
        }

        // The tower's speed while it tows (every client, every frame, Trailer.Tick): slower than it would drive alone on
        // this ground by Slowdown × (1 + WeightDrag × towed weight / own weight) (Settings has why), not above TowSpeedKmh
        // if that is set, and not above its order's own limit (a group's common speed). The game writes MaxSpeedLimit
        // itself when a move order starts and ends (InitMovement 0x76F070, FinishMovement) and, on a copy, when the
        // owner's value comes — hence every frame.
        // MaxSpeedComponent holds metres per second: the cards' km/h × 0.2777778 (Units.get_MaxSpeedRoad 0x2A3820); its
        // CurrentValue is the unit's top speed on the ground under it (reverse gear counted), kept up while it drives.
        internal const float KmhToSpeed = 0.2777778f;
        internal static float Slow(Entity tower, Entity towed)
        {
            float slow = Mathf.Max(1f, _set.Slowdown);
            if (_set.WeightDrag > 0f)
            {
                var a = Raw.Data(tower); var b = Raw.Data(towed);
                float wa = a == null ? 0f : a._Weight_k__BackingField, wb = b == null ? 0f : b._Weight_k__BackingField;
                if (wa > 0f && wb > 0f) slow *= 1f + _set.WeightDrag * Mathf.Min(wb / wa, 10f);
            }
            return slow;
        }

        internal static float TowSpeed(Entity tower, Entity towed)
        {
            float limit = _set.TowSpeedKmh > 0f ? _set.TowSpeedKmh * KmhToSpeed : float.MaxValue;
            float slow = Slow(tower, towed);
            if (slow > 1f && Raw.Speed(tower, out _, out float alone) && alone > 0.1f) limit = Mathf.Min(limit, alone / slow);
            float order = Local(tower) ? Raw.OrderLimit(tower) : -1f;
            if (order >= 0f && order < limit) limit = order;
            if (limit == float.MaxValue) limit = -1f;                          // no limit at all
            Raw.SetSpeed(tower, null, limit);
            return limit;
        }

        // the tow limit off: back to the order's own limit, if it has one
        internal static void FreeSpeed(Entity e)
        {
            if (e.IsAlive) Raw.SetSpeed(e, null, Local(e) ? Raw.OrderLimit(e) : -1f);
        }

        // Takes the unit's orders away the way EntitiesHelper.CancelCommand (0x2F23B0) does.
        static void CancelOrders(Entity e, Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent cc)
        {
            var cur = cc._currentCommand;
            if (cur != null) cur.Cancel(ref e, false, true);
            cc.Commands.Clear();
            cc._currentCommand = null;
        }

        static void Hitch(Entity tower, Entity towed, float now)
        {
            // the towed unit keeps its orders (a red one has none that move it; it goes on firing)
            Trailer.Nearest(tower, towed, out int ends, out _, out _);
            // 0.3.5 (Aurka 15.11: «hitching time 10 seconds»): first the rope is hitched, both standing — the mark says
            // so and nothing is pulled; Step(Pair) ends it
            bool takesTime = _set.HitchSeconds > 0f;
            int mark = Mark(Id(tower), ends, takesTime);
            if (!SetMarker(towed, mark)) return;
            _looseAt.Remove(towed);
            var p = new Pair { Tower = tower, Towed = towed, LastFix = now, Hitching = takesTime, HitchFrom = GameTime };
            Raw.Position(tower, out p.TowerFrom);
            _pairs.Add(p);
            View.Soon();
            if (!Bots.Tower(tower)) Hud.Sound(true);
            // (what is shown over the units comes from the mark, on every client: View.Scan)
            if (takesTime) Trace($"{Name(tower)} is hitching {Name(towed)} (mark {mark}, {N(_set.HitchSeconds)} s).");
            else { TowSpeed(tower, towed); Trace($"{Name(tower)} tows {Name(towed)} (mark {mark})."); }
        }

        // an own pair that is still being hitched: since when (game time)
        internal static bool HitchingSince(Entity towed, out float from)
        {
            foreach (var p in _pairs) if (p.Hitching && p.Towed.Equals(towed)) { from = p.HitchFrom; return true; }
            from = 0f; return false;
        }

        // why: a key of Texts, shown over the towed unit; null: quietly
        static void Unhitch(Pair p, string why)
        {
            string names = "?";
            try
            {
                names = $"{Name(p.Tower)} / {Name(p.Towed)}";
                // repaired meanwhile: the game put a new dictionary there, without the mark — nothing to take off
                if (Alive(p.Towed) && Marker(p.Towed) >= MarkBase) { SetMarker(p.Towed, Loose); _looseAt[p.Towed] = Time.time; }
                Trailer.Released(p.Towed, Time.time);
                FreeSpeed(p.Tower);
            }
            catch (Exception e)
            {
                Error("unhitching", e);
                if (++p.Retries <= 5) return;                                  // tried again on the next step
            }
            _pairs.Remove(p);
            View.Soon();
            if (Bots.Tower(p.Tower)) { if (why != null) Trace($"{names}: unhitched ({why})."); return; }   // nobody here is to know of it
            if (why != null) { Hud.Sound(false); Tell(p.Towed, why, $"{names}: unhitched ({why})."); }
        }

        // the owner's client, a few times a second: is the pair still a pair (the movement itself is Trailer.cs, every
        // client, every frame)
        static void Step(Pair p, float now)
        {
            if (!_set.Enabled) { Unhitch(p, "off"); return; }
            if (!Alive(p.Tower) || !Alive(p.Towed)) { Unhitch(p, "lost"); return; }
            // the pair is kept by the tower's owner. A player left and the game gave the tower to somebody else: that
            // client cannot keep our pair
            if (!Keeps(p.Tower)) { Unhitch(p, null); return; }
            bool bots = Bots.Tower(p.Tower);
            // the towed unit: mine, or an ally's whose owner allows it (asked at every step — he can take the leave back,
            // and a unit can change hands); a bot's needs no leave
            var side = bots ? Side.Unknown : Team.SideOf(p.Towed);
            if (bots) { if (!Bots.Pair(p.Tower, p.Towed)) { Unhitch(p, null); return; } }
            else if (side != Side.Mine && side != Side.Ally) { Unhitch(p, null); return; }
            if (side == Side.Ally && !Team.Bot(p.Towed))
            {
                if (Marker(p.Towed) == Loose) { Unhitch(p, "allyCut"); return; }           // its owner cut the rope
                if (Permit(p.Towed) != Allowed) { if (++p.NoLeave > 4) { Unhitch(p, "noPermit"); return; } }
                else p.NoLeave = 0;
            }
            int lt = Level(p.Tower), lg = Level(p.Towed);
            // (a supply repairs the towed unit only while the pair stands — Repair.cs; the game takes a vehicle's critical
            // hits off the moment its health is full, so a unit given a crit at full health, e.g. by the scenario editor,
            // is «repaired» at the first tick after the pair has stopped)
            if (lg != Red) { Unhitch(p, "repaired"); return; }
            if (lt == Red || lt < 0) { Unhitch(p, "towerStuck"); return; }
            // the mark: a crit message built from an older copy of the dictionary can bring an old value back
            // (which ends the rope is on is kept up by Trailer, in the same mark)
            int have = Marker(p.Towed), id = Id(p.Tower);
            if ((have < MarkBase || MarkId(have) != id || MarkHitching(have) != p.Hitching) && now - p.LastFix > 2f)
            {
                if (now - p.LastFix > 30f) p.Fixes = 0;
                if (++p.Fixes > 8) { Unhitch(p, "notHolding"); return; }
                p.LastFix = now;
                int ends = Trailer.EndsOf(p.Towed);
                if (ends < 0) Trailer.Nearest(p.Tower, p.Towed, out ends, out _, out _);
                SetMarker(p.Towed, Mark(id, ends, p.Hitching));
            }
            if (p.Hitching)
            {
                // both stand while the rope is hitched: a tower that drives off (the player's order) gives it up
                if (!Raw.Position(p.Tower, out var at) || Flat(at, p.TowerFrom) > 1.5f || Trailer.Gap(p.Tower, p.Towed) > _set.Rope + HitchSlack + 0.5f)
                { Unhitch(p, "cancelled"); return; }
                if (GameTime - p.HitchFrom < _set.HitchSeconds) return;
                p.Hitching = false; p.LastFix = now;
                Trailer.Nearest(p.Tower, p.Towed, out int e2, out _, out _);
                SetMarker(p.Towed, Mark(id, e2));
                TowSpeed(p.Tower, p.Towed);
                View.Soon();
                if (!bots) Hud.Sound(true);
                Trace($"{Name(p.Tower)} tows {Name(p.Towed)} (mark {Mark(id, e2)}).");
                return;
            }
            float gap = Trailer.Ends(p.Towed, out _, out _, out float g) ? g : Trailer.Gap(p.Tower, p.Towed);
            if (gap > _set.Break) { Unhitch(p, "broken"); return; }
        }

        // the bots' pairs of this client: they are pulled also while no label of them is there (View.Links)
        internal static void BotLinks(List<(Entity towed, Entity tower, int towerId)> into)
        {
            if (Bots.Towers.Count == 0) return;
            foreach (var p in _pairs) if (Bots.Tower(p.Tower) && !into.Any(l => l.towed.Equals(p.Towed))) into.Add((p.Towed, p.Tower, Id(p.Tower)));
        }
        internal static bool Towing(Entity towed) => _pairs.Any(p => p.Towed.Equals(towed));

        // each kind in full the first time, then only how often (at 100, 1000, 10000…)
        static readonly Dictionary<string, int> _errors = new Dictionary<string, int>();
        internal static void Error(string where, Exception e)
        {
            try
            {
                _errors.TryGetValue(where, out int n);
                _errors[where] = ++n;
                if (n == 1) Log.Error($"{where} (each kind shown in full once per start): {e}");
                else if (n == 100 || n == 1000 || n == 10000 || n == 100000) Log.Error($"{where}: {n} times by now ({e.GetType().Name}: {e.Message}).");
            }
            catch { }
        }
    }
}
