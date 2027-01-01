// FANative: Freedom Arrow models loaded the vanilla way (Osama 9 Dec 2026: "can we start trying out to load models natively like vanilla?",
// "in the next dev build, lets try to do it with the Taiwan units"). The models are Unity prefabs in our own Addressables catalog
// (built with Unity 6000.3.24f1 + Addressables 2.9.1, the game's versions; source in tools/native-models). Each unit row's ModelFileName
// names our address, and the game loads, draws and frees the model itself through UnitModelBuilder.GetObjectReference.
// 0.2.0 (Lateralus 11 Dec 2026: "Let's ship option 1 for the open beta"): nothing is loaded at startup any more (0.1.x loaded all 350
// models and 370 vanilla stand-ins and kept them: 12 GB in the menu). At the main menu this mod registers our catalogs and loads the few
// vanilla effects our models borrow, by name (effects.tsv). When the game makes a unit from one of our models, one Harmony postfix on
// UnitModelBuilder.InjectWeaponSettings (called on every new unit model, right after it is made and before its effects and animations
// are set up) gives our materials the game's HDRP/Lit shader (once per material) and fills the model's effect links by name.
// 0.3.0 (Osama 13 Dec 2026: "remove armory from battle lods ... don't touch the Armory models as they are displayed in the Armory"): a
// unit's battle address holds only its battle levels; a unit with its own Armory model also has <address>_armory (addresses.txt). In the
// menu scene (Hangar_Scene: Armory, army builder) the hook below loads that Armory model and puts it in place of the new model's battle
// levels. In battle nothing is loaded or changed, so no Armory model or texture is in memory there. (A prefix on
// UnitModelBuilder.GetObjectReference never ran on 13 Dec: the call is compiled into its caller.)
// Map mode (build tooling only, UserData/FreedomArrow/Native/make-effect-map.txt present): the 0.1.x startup load, plus effects.tsv
// written from the stand-ins. Logs: install, each catalog, effects, the hook's first 5 actions, first error (then it stops), "FANATIVE".
using HarmonyLib;
using MelonLoader;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

[assembly: MelonInfo(typeof(FANative.Mod), "FANative", "0.4.3", "Freedom Arrow")]
[assembly: MelonGame(null, "BrokenArrow")]

namespace FANative;

public partial class Mod : MelonMod
{
    // <game>/UserData/FreedomArrow/Native/<set>/catalog_fa_<set>.bin; each set is one Addressables build.
    static string NativeDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "Native");
    static string EffectsFile => Path.Combine(NativeDir, "effects.tsv");
    enum Step { Wait, Catalogs, Effects, Prefabs, StandIns, Done, Off }
    Step step = Step.Wait;
    float startAt; bool mapMode;
    readonly List<(string set, AsyncOperationHandle<UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator> h)> catalogs = new();

    // Normal play: model name -> (link path -> effect name), and effect name -> loaded effect prefab (held for the session).
    static readonly Dictionary<string, Dictionary<string, string>> links = new();
    static readonly Dictionary<string, GameObject> effects = new();

    // Map mode only.
    readonly List<(string key, AsyncOperationHandle<GameObject> h)> prefabs = new();
    readonly List<(string key, GameObject ours, AsyncOperationHandle<GameObject> h)> standins = new();

    static MelonLogger.Instance log = null!;
    static bool hookOff; static int hookActs; static Shader lit;
    static readonly HashSet<int> litDone = new();
    // Test only (UserData/FreedomArrow/Native/diag-effects.txt present): every 30 s, count live copies of the borrowed vanilla effects in
    // the scene, to show in a battle log that death and fire effects really spawn (Lateralus 11 Dec: "run a full 5v5 with kills").
    float diagAt; bool diag; int diagMax; readonly HashSet<int> diagSeen = new(); readonly Dictionary<string, int> diagByName = new();
    void Diag()
    {
        if (!diag || effects.Count == 0 || Time.realtimeSinceStartup < diagAt) return;
        diagAt = Time.realtimeSinceStartup + 30f; int live = 0;
        foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (g == null || !g.scene.IsValid() || g.transform.parent != null && g.transform.parent.name.StartsWith(g.name)) continue;
            var n = g.name.EndsWith("(Clone)") ? g.name[..^7] : g.name;
            if (!effects.ContainsKey(n)) continue;
            if (g.activeInHierarchy) live++;
            if (diagSeen.Add(g.GetInstanceID())) diagByName[n] = diagByName.TryGetValue(n, out var c) ? c + 1 : 1;
        }
        if (live > diagMax) diagMax = live;
        log.Msg($"FANATIVE diag: {live} borrowed effect(s) live now (max {diagMax}), {diagSeen.Count} seen so far: " + string.Join(", ", diagByName.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key} {k.Value}")));
    }

    public override void OnInitializeMelon()
    {
        log = LoggerInstance;
        if (!Directory.Exists(NativeDir)) { log.Msg($"FANATIVE installed: no {NativeDir}; nothing to load"); step = Step.Off; return; }
        Measure.Start(NativeDir, log);
        mapMode = File.Exists(Path.Combine(NativeDir, "make-effect-map.txt"));
        diag = File.Exists(Path.Combine(NativeDir, "diag-effects.txt"));
        if (mapMode) { log.Msg($"FANATIVE installed 0.2.0 MAP MODE: loads every model and stand-in at the menu and writes {EffectsFile}; no hook"); return; }
        var m = AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.Spawn.UnitModelBuilder), "InjectWeaponSettings");
        if (m == null) { log.Error("FANATIVE hook FAILED: UnitModelBuilder.InjectWeaponSettings not found; models keep the build's shader and have no effects"); return; }
        try
        {
            HarmonyInstance.Patch(m, postfix: new HarmonyMethod(typeof(Mod).GetMethod(nameof(AfterInject), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            log.Msg("FANATIVE installed 0.4.1 (native soldiers): catalogs + effects by name at the menu; hook installed: postfix on " +
                    "BrokenArrow.Client.Ecs.Spawn.UnitModelBuilder.InjectWeaponSettings(GameObject, SettingsService) (runs for every new unit model; acts only on FA native models)");
        }
        catch (Exception ex) { log.Error($"FANATIVE hook FAILED on UnitModelBuilder.InjectWeaponSettings: {ex.Message}"); }
        log.Msg("FANATIVE Armory swap: in Hangar_Scene only, from the InjectWeaponSettings postfix; units with an _armory address get their Armory model (battle: never); a vehicle with a rig of its own gets the mesh and sheets of it, part by part (OwnRig.cs, no hook)");
        // 0.3.4 (Lateralus 13 Dec 2026, rc.3 test: ZTQ-15 / ZTZ-85-II turrets static; rc.3 log: a prefix on InitAnimations never ran for our units,
        // and FAModels' own attach at the end of InitView found the turret only sometimes): the game loads a separate turret model asynchronously.
        // The gun parts now leave FAM_holder at once (into FAN_pending, so FAModels does not take them) and are attached every frame as their
        // bones appear, for up to 10 s; parts whose bone never appears stay where they are (static, as in 0.9.13). Logs one line per unit type.
        log.Msg("FANATIVE gun attach: from the InjectWeaponSettings postfix, native units only: gun parts still in FAM_holder wait in FAN_pending and go onto the game's turret/gun bones as soon as those exist (up to 10 s)");
        probe = File.Exists(Path.Combine(NativeDir, "no-probe.txt")) == false;
        // 0.3.1 track guard (Lateralus 13 Dec 2026: "go on ... tracks.move guard"; 0.9.13 user log: NullReferenceException at Tracks.cs:34 about
        // once a frame, battle clock frozen up to 159 s). The game's track animation scrolls the material of the renderer on each track object.
        // A unit whose track object has no renderer gets its track scrolling skipped instead of an error every frame; every other unit runs the
        // game's code unchanged.
        var tm = AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.Animations.Tracks), "Move");
        if (tm == null) log.Error("FANATIVE track guard FAILED: Tracks.Move not found");
        else
            try
            {
                HarmonyInstance.Patch(tm, prefix: new HarmonyMethod(typeof(Mod).GetMethod(nameof(TracksPrefix), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
                log.Msg("FANATIVE track guard installed: prefix on BrokenArrow.Client.Ecs.Animations.Tracks.Move(float, float, float, float) (runs for every moving tracked unit, vanilla included; skips only a unit whose track object has no renderer)");
            }
            catch (Exception ex) { log.Error($"FANATIVE track guard FAILED on Tracks.Move: {ex.Message}"); }
    }

    // Track guard state per Tracks object: can its track objects be animated; re-checked every 5 s (objects can be replaced).
    static readonly Dictionary<IntPtr, (bool ok, float at)> trackState = new();
    static bool tracksOff; static int trackChecks, trackSkips;
    static bool TrackOk(Transform t) => t == null || t.GetComponent<Renderer>() != null;
    static bool TracksPrefix(Il2CppBrokenArrow.Client.Ecs.Animations.Tracks __instance) { if (!Measure.On) return TrackGuard(__instance); long t = System.Diagnostics.Stopwatch.GetTimestamp(); var ok = TrackGuard(__instance); Measure.Track(t); return ok; }
    static bool TrackGuard(Il2CppBrokenArrow.Client.Ecs.Animations.Tracks __instance)
    {
        if (tracksOff || __instance == null) return true;
        try
        {
            var now = Time.realtimeSinceStartup; var key = __instance.Pointer;
            if (trackState.TryGetValue(key, out var st) && now - st.at < 5f) return st.ok;
            var l = __instance.Left; var r = __instance.Right;
            bool ok = TrackOk(l) && TrackOk(r) && TrackOk(__instance.Extra1) && TrackOk(__instance.Extra2);
            if (trackState.Count > 4096) trackState.Clear();
            trackState[key] = (ok, now);
            var unit = l != null ? l.root.name : r != null ? r.root.name : "unknown unit";
            if (++trackChecks <= 3) log.Msg($"FANATIVE track guard: checked {unit}: track objects {(ok ? "ok" : "without renderer")}");
            if (!ok && ++trackSkips <= 20)
                log.Warning($"FANATIVE track guard: {unit}: track object without renderer (Left {(l == null ? "none" : l.name + (TrackOk(l) ? "" : " NO RENDERER"))}, " +
                            $"Right {(r == null ? "none" : r.name + (TrackOk(r) ? "" : " NO RENDERER"))}): track scrolling skipped");
            return ok;
        }
        catch (Exception ex) { tracksOff = true; log.Error($"FANATIVE track guard first error, turned off (the game's track code runs unguarded): {ex}"); return true; }
    }

    // Addressables is set up by the game during its first scene; start a few seconds after the main menu scene is up.
    public override void OnSceneWasInitialized(int buildIndex, string sceneName)
    {
        if (step == Step.Wait && startAt == 0 && sceneName.Contains("Hangar")) startAt = Time.realtimeSinceStartup + 5f;
        // Leaving the menu: free the Armory models (their copies went with the menu scene), so none stays in memory in battle.
        if (!sceneName.Contains("Hangar") && armoryLoads.Count > 0)
        {
            int n = armoryLoads.Count; armoryPending.Clear(); ClearRigs();
            foreach (var h in armoryLoads.Values) if (h.IsValid()) Addressables.Release(h);
            armoryLoads.Clear(); armoryUsed.Clear(); armoryShown.Clear(); armoryMats.Clear(); painted.Clear(); log.Msg($"FANATIVE Armory swap: scene {sceneName}: {n} Armory model(s) released");
        }
    }

    // BuildRocNative keeps disabled track renderers for Tracks.Move. The deployment
    // outline reads even disabled renderers before GhostLabel.SetUnit. A null mesh
    // throws in GetSubmeshCount, whereas zero submeshes simply add no outline targets.
    static Mesh emptyTrackMesh;
    static bool trackMeshOff;
    static int trackMeshRepairs;
    static void PrepareTrackMesh(SkinnedMeshRenderer track, string model)
    {
        if (trackMeshOff) return;
        try
        {
            if (track.enabled) return;
            string part = track.name;
            if (!part.Contains("track", StringComparison.OrdinalIgnoreCase) &&
                !part.Contains("tanktrak", StringComparison.OrdinalIgnoreCase)) return;
            if (emptyTrackMesh == null)
                emptyTrackMesh = new Mesh { name = "FA_EmptyTrack", subMeshCount = 0, hideFlags = HideFlags.HideAndDontSave };
            track.sharedMesh = emptyTrackMesh;
            if (++trackMeshRepairs <= 5)
                log.Msg($"FANATIVE deployment outline: {model}/{part} hidden, {track.sharedMesh.subMeshCount} submeshes");
        }
        catch (Exception ex)
        {
            trackMeshOff = true;
            log.Error($"FANATIVE deployment outline: disabled empty track mesh fix on {model}: {ex}");
        }
    }

    // 0.3.9 (Osama 21 Dec 2026, white J-20 canopy: "please try to fix it"): the game ships several copies of HDRP/Lit, each with only the
    // programs its own content uses. Shader.Find returns the main game file's copy: 32 see-through programs, none with the canopy film and
    // coat, so the game drew our glass with the nearest wrong one (white inside). Vanilla unit glass uses the copy in the units bundle.
    // Our see-through materials take that copy, read from a vanilla glass material; solid materials keep the shader they had.
    static readonly string[] GlassKeys = { "Assets/Models/US/US_F16/US_F16_Glass.mat", "US_F16_Glass", "US_F16_Glass.mat" };
    static AsyncOperationHandle<Material> glassLoad; static int glassKey = -1; static bool glassOff; static Shader glassLit; static int glassBound;
    static readonly List<Material> glassWait = new();
    static void PollGlass()
    {
        if (glassOff || glassLit != null) return;
        try
        {
            if (glassKey >= 0)
            {
                if (!glassLoad.IsDone) return;
                if (glassLoad.Status == AsyncOperationStatus.Succeeded && glassLoad.Result != null && glassLoad.Result.shader != null)
                {
                    glassLit = glassLoad.Result.shader;   // the handle is kept: it holds the units bundle's shader in memory
                    log.Msg($"FANATIVE glass: vanilla glass shader ready from {GlassKeys[glassKey]} ({glassLit.name}, id {glassLit.GetInstanceID()}; Shader.Find copy id {Shader.Find("HDRP/Lit")?.GetInstanceID()}), {glassWait.Count} material(s) waiting");
                    foreach (var m in glassWait) if (m != null) BindLit(m);
                    glassWait.Clear(); return;
                }
            }
            if (++glassKey >= GlassKeys.Length) { glassOff = true; glassWait.Clear(); log.Warning("FANATIVE glass: no vanilla glass material loaded; glass keeps the main file's shader"); return; }
            glassLoad = Addressables.LoadAssetAsync<Material>(GlassKeys[glassKey]);
        }
        catch (Exception ex) { glassOff = true; glassWait.Clear(); log.Error($"FANATIVE glass: first error, turned off (glass keeps the main file's shader): {ex}"); }
    }

    static void BindLit(Material material)
    {
        bool glass = !glassOff && material.HasProperty("_SurfaceType") && material.GetFloat("_SurfaceType") > 0.5f;
        if (glass && glassLit == null) glassWait.Add(material);
        if (glass && glassLit != null && ++glassBound <= 5) log.Msg($"FANATIVE glass: {material.name} on the vanilla glass shader");
        material.shader = glass && glassLit != null ? glassLit : lit;
        material.shaderKeywords = new Il2CppStringArray(0);
        UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material);
    }

    // ModelReplace points to a separate prefab outside modelRoot. Its bundled shader can report
    // isSupported even with no programs. Fix the shared materials before the death animation runs.
    static bool wreckOff;
    static int wreckRepairs;
    static void PrepareWrecks(GameObject modelRoot)
    {
        if (wreckOff || lit == null) return;
        try
        {
            foreach (var hub in modelRoot.GetComponentsInChildren<Il2CppBrokenArrow.Client.Ecs.Animations.AnimationHub>(true))
            {
                var actions = hub.DeathState;
                if (actions == null) continue;
                foreach (var action in actions)
                {
                    var swap = action?.TryCast<Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.ModelReplace>();
                    if (swap == null) continue;
                    var wreck = swap.NewModel;
                    if (wreck == null) continue;
                    foreach (var renderer in wreck.GetComponentsInChildren<Renderer>(true))
                        foreach (var material in renderer.sharedMaterials)
                        {
                            if (material == null) continue;
                            var shader = material.shader;
                            if (shader == null || shader == lit || shader == glassLit || shader.name != "HDRP/Lit") continue;
                            BindLit(material);
                            if (++wreckRepairs <= 5)
                                log.Msg($"FANATIVE wreck: {modelRoot.name} -> {wreck.name}/{material.name} bound to game HDRP/Lit");
                        }
                }
            }
        }
        catch (Exception ex)
        {
            wreckOff = true;
            log.Error($"FANATIVE wreck first error, wreck material repair disabled: {ex}");
        }
    }

    // The hook. modelRoot is the new unit model (a copy of the prefab named "<prefab>(Clone)"); vanilla models return at the name check.
    static void AfterInject(GameObject modelRoot) { if (!Measure.On) { Prepare(modelRoot); return; } long t = System.Diagnostics.Stopwatch.GetTimestamp(); Prepare(modelRoot); try { Measure.Model(modelRoot, t); } catch (Exception ex) { Measure.On = false; log.Error($"FANATIVE cost first error, turned off: {ex}"); } }
    static void Prepare(GameObject modelRoot)
    {
        if (hookOff || modelRoot == null) return;
        try
        {
            var name = modelRoot.name; if (name.EndsWith("(Clone)")) name = name[..^7];
            bool ours = name.StartsWith("FA_") || name.StartsWith("FAM_");
            if (!ours) return;
            int mats = 0;
            lit ??= Shader.Find("HDRP/Lit");
            foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
                foreach (var mt in r.sharedMaterials)
                {
                    if (mt == null || !litDone.Add(mt.GetInstanceID())) continue;
                    // 0.1.3: keywords set by the build editor can name a variant the game's HDRP/Lit does not ship (magenta glass): clear them
                    // and let HDRP set them again from the material's own properties and textures. Materials are shared with the prefab, so
                    // this runs once per material.
                    BindLit(mt); mats++;
                }
            PrepareWrecks(modelRoot);
            // 0.3.3 (Lateralus 13 Dec 2026 rc.2 test, "build"): the track renderers the builder keeps for the game's track animation have no mesh and
            // are built switched off. FAModels (AttachNative, InitView postfix) takes every non-FA renderer as a stand-in and copies the stand-ins'
            // on/off state onto all our parts every 0.2 s; with only these two left, the whole unit was switched off (Abrams X, ZTZ-99G ... 24 units).
            // Marking them forceRenderingOff here, before FAModels runs, keeps them out of its stand-in list (FAModels.Hide skips such renderers).
            int meshless = 0;
            foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("FAM_")) continue;
                var sm = r.TryCast<SkinnedMeshRenderer>(); var mf = sm == null ? r.GetComponent<MeshFilter>() : null;
                bool missingMesh = sm != null ? sm.sharedMesh == null : mf != null && mf.sharedMesh == null;
                if (!missingMesh) continue;
                if (!r.forceRenderingOff) { r.forceRenderingOff = true; meshless++; }
                if (sm != null) PrepareTrackMesh(sm, name);
            }
            int set = 0, dead = 0, missing = 0;
            if (links.TryGetValue(name, out var want))
            {
                var fx = new Dictionary<string, GameObject>();
                foreach (var (path, e) in want) if (effects.TryGetValue(e, out var g)) fx[path] = g; else missing++;
                (set, dead) = Effects.Fill(modelRoot, fx);
            }
            if (++hookActs <= 5 || missing > 0 && hookActs <= 50)
                log.Msg($"FANATIVE hook: {name}: {mats} material(s) put on HDRP/Lit, {set} effect link(s) set, {dead} missing turret renderer(s) dropped, {meshless} meshless renderer(s) kept out of FAModels' stand-ins" +
                        (missing > 0 ? $", {missing} effect(s) not loaded yet" : ""));
            if (probe) Watch(modelRoot, name);
            if (!attachOff)
                try { QueueGuns(modelRoot, name); }
                catch (Exception ex) { attachOff = true; log.Error($"FANATIVE gun attach first error, turned off (those turrets stay static): {ex}"); }
            try { QueueArmory(modelRoot, name); }
            catch (Exception ex) { armoryOff = true; log.Error($"FANATIVE Armory swap first error, turned off (the Armory shows the battle models): {ex}"); }
        }
        catch (Exception ex) { hookOff = true; log.Error($"FANATIVE hook first error, hook turned off: {ex}"); }
    }

    // 0.3.1 gun attach (Lateralus 13 Dec 2026, 0.9.13b: "turrets turning, and firing effects"). The native build puts our turret and gun parts on
    // the game's bones (BuildRocNative.AttachToBones). A unit whose turret is a separate game turret model (ZTQ-15 on the Kurganets) has those
    // bones only once the game has added the turret, so its gun parts are still in FAM_holder here; the same attach runs now: each
    // "FAM_FAG|<pitch bone path>|<trunnion>,<ring>|<follow bone>" part goes onto the follow bone (or the pitch bone), and the pitch bone and its
    // turret bone get their origin moved to our trunnion and ring (their children keep their place). Logs the first 5 units and the first error.
    static bool attachOff; static int attachMisses; static readonly HashSet<string> attachLogged = new();
    // 0.3.2 probe (Lateralus 13 Dec 2026, rc.1 test: Abrams X, ZTZ-99-II, ZTZ-96A, ZTZ-99G "invisible in game ... appear in the armory at first
    // but also disappear after 5-10 seconds"). For the first 24 FA native unit models, logs what their renderers look like 1, 6 and 15 s after
    // the model is made: drawn or not, and the first few that are not, with their place and size. Logging only; nothing is changed.
    // Off with UserData/FreedomArrow/Native/no-probe.txt.
    static bool probe; static readonly HashSet<string> probed = new();
    static readonly List<(GameObject root, string name, float t0, int step)> watch = new();
    static void Watch(GameObject root, string name)
    {
        if (probed.Count >= 24 || !probed.Add(name + (InMenu ? " (menu)" : " (battle)"))) return;
        watch.Add((root, name, Time.realtimeSinceStartup, 0));
    }
    static readonly float[] probeAt = { 1f, 6f, 20f };
    static void Probe()
    {
        for (int i = watch.Count - 1; i >= 0; i--)
        {
            var (root, name, t0, k) = watch[i];
            if (root == null) { log.Msg($"FANATIVE probe {name}: model gone before {probeAt[k]} s"); watch.RemoveAt(i); continue; }
            if (Time.realtimeSinceStartup - t0 < probeAt[k]) continue;
            int all = 0, off = 0, inactive = 0, forced = 0, noMesh = 0, seen = 0; var bad = new List<string>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                all++; bool isOff = !r.enabled, isIn = !r.gameObject.activeInHierarchy, f = r.forceRenderingOff;
                var mf = r.GetComponent<MeshFilter>(); bool nm = mf != null && mf.sharedMesh == null;
                if (isOff) off++; if (isIn) inactive++; if (f) forced++; if (nm) noMesh++; if (r.isVisible) seen++;
                if ((isOff || isIn || f || nm) && r.name.StartsWith("FAM_") && bad.Count < 4)
                {
                    var t = r.transform; var b = r.bounds;
                    bad.Add($"{t.parent?.name}/{r.name}{(isOff ? " off" : "")}{(isIn ? " inactive" : "")}{(f ? " forced-off" : "")}{(nm ? " no-mesh" : "")} at {t.position} scale {t.lossyScale} bounds {b.size}");
                }
            }
            var lg = root.GetComponent<LODGroup>();
            var body = root.transform.Find("root/root_scale/body");
            Transform tur = null; int fagHeld = 0, fagOn = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (tur == null && t.name == "turret_0") tur = t;
                if (!t.name.StartsWith("FAM_FAG|") || t.parent == null) continue;
                if (t.parent.name.StartsWith("FAM_holder") || t.parent.name == "FAN_pending") fagHeld++;
                else if (!t.parent.name.StartsWith("FAM_")) fagOn++;
            }
            var turret = tur == null ? "no turret_0" : $"turret_0 yaw {tur.localEulerAngles.y:F0}";
            log.Msg($"FANATIVE probe {name} at {probeAt[k]} s ({(InMenu ? "menu" : "battle")}): root {(root.activeInHierarchy ? "active" : "INACTIVE")} at {root.transform.position} scale {root.transform.lossyScale}; " +
                    $"{all} renderer(s): {off} off, {inactive} inactive, {forced} forced off, {noMesh} without mesh, {seen} seen by a camera; LODGroup {(lg == null ? "none" : lg.enabled ? "on" : "off")}; " +
                    $"body bone {(body == null ? "none" : body.lossyScale.ToString() + " at " + body.position)}; {turret}; gun parts {fagOn} on bones, {fagHeld} waiting" +
                    (bad.Count > 0 ? "; FA parts not drawn: " + string.Join(" | ", bad) : ""));
            if (++k >= probeAt.Length) watch.RemoveAt(i); else watch[i] = (root, name, t0, k);
        }
    }
    static bool SameChannel(string a, string b)
    {
        if (a == b) return true;
        var x = a.Split('_'); var y = b.Split('_');
        return x.Length > 1 && y.Length > 1 && x[0] == y[0] && x[1] == y[1] && (x[0] == "weapon" || x[0] == "recoil") && int.TryParse(x[1], out _);
    }
    static Transform Below(Transform from, string name, Vector3 near, Transform skip)
    {
        var level = new List<Transform> { from };
        while (level.Count > 0)
        {
            var next = new List<Transform>();
            foreach (var t in level) for (int i = 0; i < t.childCount; i++) { var c = t.GetChild(i); if (c != skip) next.Add(c); }
            foreach (var c in next) if (c.name == name) return c;
            Transform best = null; float bd = float.MaxValue; int n = 0;
            foreach (var c in next) if (SameChannel(c.name, name)) { n++; float d = (c.position - near).sqrMagnitude; if (d < bd) { bd = d; best = c; } }
            if (n > 0) return best;
            level = next;
        }
        return null;
    }
    static void MoveOrigin(Transform b, Vector3 world, HashSet<IntPtr> done)
    {
        if (!done.Add(b.Pointer)) return;
        int n = b.childCount; var kids = new Transform[n]; var pos = new Vector3[n]; var rot = new Quaternion[n];
        for (int i = 0; i < n; i++) { kids[i] = b.GetChild(i); pos[i] = kids[i].position; rot[i] = kids[i].rotation; }
        b.position = world;
        for (int i = 0; i < n; i++) { kids[i].position = pos[i]; kids[i].rotation = rot[i]; }
    }
    sealed class Pending { public GameObject root; public string name; public Transform src; public readonly HashSet<IntPtr> done = new(); public float t0; public int moved; }
    static readonly List<Pending> pendingGuns = new();
    static void QueueGuns(GameObject modelRoot, string name)
    {
        var holder = Holder(modelRoot.transform); if (holder == null) return;
        var parts = new List<Transform>();
        for (int i = 0; i < holder.childCount; i++) { var c = holder.GetChild(i); if (c.name.StartsWith("FAM_FAG|")) parts.Add(c); }
        if (parts.Count == 0) return;
        var src = new GameObject("FAN_pending").transform; src.SetParent(holder.parent, false);
        foreach (var part in parts) part.SetParent(src, true);
        var p = new Pending { root = modelRoot, name = name, src = src, t0 = Time.realtimeSinceStartup };
        pendingGuns.Add(p); AttachGuns(p, false);
    }
    static void AttachPending()
    {
        for (int i = pendingGuns.Count - 1; i >= 0; i--)
        {
            var p = pendingGuns[i];
            if (p.root == null || p.src == null) { pendingGuns.RemoveAt(i); continue; }
            bool last = Time.realtimeSinceStartup - p.t0 > 10f;
            if (AttachGuns(p, last) == 0 || last) pendingGuns.RemoveAt(i);
        }
    }
    // Returns the number of parts still waiting.
    static int AttachGuns(Pending p, bool last)
    {
        var parts = new List<Transform>();
        for (int i = 0; i < p.src.childCount; i++) parts.Add(p.src.GetChild(i));
        var root = p.root.transform; int missed = 0;
        foreach (var part in parts)
        {
            var tag = System.Text.RegularExpressions.Regex.Replace(part.name.Substring(4), @"_L\d+$", "");
            var f = tag.Split('|'); if (f.Length != 4) { missed++; continue; }
            var path = f[1].Contains(';') ? f[1][(f[1].IndexOf(';') + 1)..] : f[1];
            var nums = f[2].Split(','); if (nums.Length < 6) { missed++; continue; }
            float F(int i) => float.Parse(nums[i], System.Globalization.CultureInfo.InvariantCulture);
            var anchor = root.TransformPoint(new Vector3(F(0), F(1), F(2))); var ring = root.TransformPoint(new Vector3(F(3), F(4), F(5)));
            Transform pitch = root;
            // 0.3.5 (Lateralus 13 Dec 2026, China all-units test on rc.2: HQ-22 and HQ-9B 0 of 6 attached): their paths name a trailer level
            // ("root/pritsep/turret_0/weapon_0") that the native body does not have (root/body/turret_0/weapon_0). A level that is not a
            // turret, weapon or recoil bone and is not found is skipped; turret/weapon/recoil levels must still match.
            foreach (var seg in path.Split('/'))
            {
                var nx = pitch.name == seg ? pitch : Below(pitch, seg, anchor, p.src);
                if (nx == null && !(seg.StartsWith("turret_") || seg.StartsWith("weapon_") || seg.StartsWith("recoil_"))) continue;
                pitch = nx; if (pitch == null) break;
            }
            if (pitch == null) { missed++; continue; }
            Transform yaw = pitch.parent;
            for (var t = pitch.parent; t != null; t = t.parent) if (t.name.StartsWith("turret_") && t.name.Length > 7 && char.IsDigit(t.name[7])) { yaw = t; break; }
            if (yaw != null) MoveOrigin(yaw, ring, p.done);
            MoveOrigin(pitch, anchor, p.done);
            var target = f[3].Split('~')[0].TrimStart('@');
            var onto = yaw != null ? Below(yaw, target, anchor, p.src) : null;
            if (onto == null && yaw != null && yaw.name == target) onto = yaw;
            onto ??= pitch;
            part.SetParent(onto, true); p.moved++;
            if (attachLogged.Count < 400 && attachLogged.Add(p.name + "|" + f[1])) log.Msg($"FANATIVE gun attach: {p.name}: {f[1]} -> {onto.name} (turret bone {(yaw == null ? "none" : yaw.name)}) after {Time.realtimeSinceStartup - p.t0:F1} s");
        }
        if ((missed == 0 || last) && attachLogged.Add(p.name + "|done"))
            log.Msg($"FANATIVE gun attach: {p.name}: {p.moved} part(s) on the game's turret/gun bones, {missed} not found{(missed > 0 ? " after 10 s (stay static)" : "")}");
        if (last && missed > 0 && ++attachMisses <= 5)
        {
            var names = new List<string>();
            foreach (var t in p.root.GetComponentsInChildren<Transform>(true))
                if ((t.name.StartsWith("turret_") || t.name.StartsWith("weapon_") || t.name.StartsWith("recoil_") || t.name == "body" || t.name == "root") && names.Count < 40)
                { var q = t.name; for (var u = t.parent; u != null && u != root; u = u.parent) q = u.name + "/" + q; names.Add(q); }
            log.Msg($"FANATIVE gun attach: {p.name}: bones present: {string.Join(", ", names)}");
        }
        return missed;
    }

    // Armory-only models: prefab name of the battle model ("FA_PLA2_x") -> its Armory address ("FA/PLA2/x_armory"), from addresses.txt.
    static readonly Dictionary<string, string> armory = new();
    static readonly Dictionary<string, AsyncOperationHandle<GameObject>> armoryLoads = new();
    static readonly List<(GameObject root, string addr)> armoryPending = new();
    static bool armoryOff; static int armoryActs;
    static bool InMenu => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("Hangar");
    static void QueueArmory(GameObject root, string name)
    {
        if (armoryOff || !InMenu) return;
        if (Holder(root.transform) == null) { if (!rigOff) rigs.Add(root); return; }   // a rig of its own: OwnRig.cs
        if (!armory.TryGetValue(name, out var a)) return;
        if (!trimLooked) try { LookTrim(); } catch (Exception ex) { trimOff = true; log.Error($"FANATIVE Armory memory turned off: {ex.Message}"); }
        if (!armoryLoads.ContainsKey(a)) armoryLoads[a] = Addressables.LoadAssetAsync<GameObject>(a);
        armoryUsed.Remove(a); armoryUsed.Add(a); trimAt = Time.realtimeSinceStartup + 1f;
        armoryPending.Add((root, a));
    }
    // Virgil V615, 31 Dec 2026: every Armory model stayed loaded until the menu was left, about 240 MB more for each card opened (Sam's dev.5 and dev.6 logs). The last KEEP stay, older ones are let go.
    // Never one that a living object still shows, is still loading, waits for its swap, or belongs to a unit with paint schemes (FAModels keeps copies of its materials that point to these textures).
    // Off with an empty file UserData/FreedomArrow/keep-armory-models.txt.
    const int KEEP = 6;
    static readonly List<string> armoryUsed = new();                       // addresses, the last used at the end
    static readonly List<(GameObject root, string addr)> armoryShown = new();
    static readonly Dictionary<string, HashSet<int>> armoryMats = new();   // address -> its materials in litDone: a model that is loaded again needs its shader again
    static float trimAt; static bool trimOff, trimLooked; static int trimmed; static double trimmedMb; static System.Reflection.MethodInfo hasPaint;
    static void LookTrim()   // before the first model is swapped in
    {
        trimLooked = true; trimOff = File.Exists(Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "keep-armory-models.txt"));
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) hasPaint ??= asm.GetType("FAModels.Mod", false)?.GetMethod("HasPaintSchemes", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (hasPaint == null) trimOff = true;   // an FAModels that cannot say which units have paints
        log.Msg($"FANATIVE Armory memory: {(trimOff ? "every Armory model stays loaded" : $"the last {KEEP} Armory models stay loaded")}");
    }
    static void TrimArmory()
    {
        trimAt = 0; if (trimOff) return;
        armoryShown.RemoveAll(x => x.root == null);
        for (int i = 0; i < armoryUsed.Count - KEEP; i++)
        {
            var a = armoryUsed[i];
            if (!armoryLoads.TryGetValue(a, out var h) || !h.IsDone || armoryShown.Any(x => x.addr == a) || armoryPending.Any(x => x.addr == a) || painted.Contains(a)) continue;
            double mb = Weight(h); if (h.IsValid()) Addressables.Release(h);
            armoryLoads.Remove(a); armoryUsed.RemoveAt(i--); if (armoryMats.Remove(a, out var ids)) litDone.ExceptWith(ids);
            trimmed++; trimmedMb += mb; log.Msg($"FANATIVE Armory memory: {a} let go, {mb:F0} MB; {armoryLoads.Count} loaded, {painted.Count} of them stay (paint schemes), {trimmed} let go so far ({trimmedMb:F0} MB)");
        }
    }
    static readonly HashSet<string> painted = new();
    // textures as they lie in memory (with their smaller copies) and meshes
    static double Weight(AsyncOperationHandle<GameObject> h)
    {
        double b = 0; var seen = new HashSet<int>(); if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) return 0;
        foreach (var r in h.Result.GetComponentsInChildren<Renderer>(true))
        {
            var mesh = r.TryCast<SkinnedMeshRenderer>()?.sharedMesh ?? r.GetComponent<MeshFilter>()?.sharedMesh; if (mesh != null && seen.Add(mesh.GetInstanceID())) b += mesh.vertexCount * 48.0;
            foreach (var m in r.sharedMaterials)
                if (m != null) foreach (var n in new[] { "_BaseColorMap", "_NormalMap", "_MaskMap" })
                    if (m.HasProperty(n) && m.GetTexture(n)?.TryCast<Texture2D>() is { } t && seen.Add(t.GetInstanceID())) b += t.width * (double)t.height * (t.format is TextureFormat.DXT1 or TextureFormat.DXT1Crunched or TextureFormat.BC4 ? .5 : 1) * (t.mipmapCount > 1 ? 4 / 3.0 : 1) * (t.isReadable ? 2 : 1);
        }
        return b / 1048576;
    }
    static Transform Holder(Transform t)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name.StartsWith("FAM_holder")) return c;
        return null;
    }
    // 0.3.8 (Lateralus 21 Dec 2026: custom paint schemes lost since the native models, F-21 Super Tomcat and F-15 Silent Eagle): FAModels paints a
    // native unit when it is built, before the swap below destroys those renderers. After the swap, FAModels.Mod.RepaintNative(root) paints the
    // Arsenal model with the unit's current scheme. Found by reflection (FAModels is a separate mod; no reference between the two DLLs). Logs
    // when found or missing, the first calls, the first error; turns itself off after an error. No game method is patched.
    static System.Reflection.MethodInfo repaint; static bool repaintOff, repaintLooked; static int repaintActs;
    static void Repaint(GameObject root)
    {
        if (repaintOff) return;
        try
        {
            if (!repaintLooked)
            {
                repaintLooked = true;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("FAModels.Mod", false); if (t == null) continue;
                    repaint = t.GetMethod("RepaintNative", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, null, new[] { typeof(GameObject) }, null);
                    break;
                }
                log.Msg(repaint != null ? "FANATIVE paint: FAModels.Mod.RepaintNative found; Arsenal models get the unit's paint scheme after the swap"
                                        : "FANATIVE paint: FAModels.Mod.RepaintNative not found (old FAModels or none); Arsenal models keep base colours");
            }
            if (repaint == null) return;
            int r = (int)repaint.Invoke(null, new object[] { root });
            if (r > 0 && ++repaintActs <= 5) log.Msg($"FANATIVE paint: {root.name} painted again after the Armory swap");
        }
        catch (Exception ex) { repaintOff = true; log.Error($"FANATIVE paint: first error, turned off (Arsenal models keep base colours): {(ex.InnerException ?? ex).Message}"); }
    }
    // Every frame: put the loaded Armory model in place of the battle levels (same holder transform), point the game's renderer list at it.
    // 0.4.2 (Osama 29 Dec 2026 on the UK vehicles, Virgil V355): the armour kits (FAO_*, BuildRocNative.AddParts) kept their battle model and sheet in the Armory. The Armory prefab now carries fine
    // ones under the same nodes; each takes the place of the coarse one, and the game goes on switching the node. A kit tied to a joint (turret armour) gets the vehicle's own joint. No match: the coarse one stays.
    static List<Renderer> SwapKits(Transform src, Transform root)
    {
        string PathOf(Transform t) { var p = ""; for (; t != null && t != src; t = t.parent) p = p == "" ? t.name : t.name + "/" + p; return p; }
        Transform Same(Transform t) { var p = PathOf(t); return p == "" ? root : root.Find(p); }
        var made = new List<Renderer>();
        foreach (var fine in src.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("FAO_") && !t.parent.name.StartsWith("FAO_")).ToArray())
        {
            var node = Same(fine.parent); var coarse = node == null ? null : node.Find(fine.name);
            var rs = fine.GetComponentsInChildren<Renderer>(true); var joints = new List<(SkinnedMeshRenderer r, Transform[] b)>();
            foreach (var r in rs) if (r.TryCast<SkinnedMeshRenderer>() is { } k) joints.Add((k, k.bones.Select(Same).ToArray()));
            if (coarse == null || joints.Any(j => j.b.Any(b => b == null))) { if (++kitWarn <= 10) log.Warning($"FANATIVE Armory kit {PathOf(fine)}: no {(coarse == null ? "battle kit of that name" : "joint")} on {root.name}; battle kit kept"); continue; }
            int layer = coarse.GetComponentsInChildren<Renderer>(true).Select(r => r.gameObject.layer).DefaultIfEmpty(root.gameObject.layer).First();
            fine.SetParent(node, false); foreach (var (k, b) in joints) { k.bones = b; k.rootBone = b[0]; }
            foreach (var r in rs) { r.gameObject.layer = layer; made.Add(r); }
            UnityEngine.Object.Destroy(coarse.gameObject);
        }
        return made;
    }
    static int kitWarn;

    // An Armory model that is the whole vehicle ("|whole", BuildRocNative) beside a turret file with parts of ours (CM-11, M60A3 TTS, CM-21; Osama 30 Dec 2026 21:58, Virgil V590, V596): the turret file's parts are
    // not drawn, or two turrets would stand in each other. Menu only: the list is filled by the Armory swap above, which never runs in a match.
    // As long as the model is on the stage: the game may add the turret after the swap, and a click on a loadout may bring another turret file. Every frame for 2 s, then every 0.25 s.
    static readonly List<(GameObject root, string addr, float since)> whole = new(); static float wholeNext;
    static void HideTurretParts()
    {
        float now = Time.realtimeSinceStartup; bool all = now >= wholeNext; if (all) wholeNext = now + .25f;
        for (int i = whole.Count - 1; i >= 0; i--)
        {
            var (root, a, since) = whole[i]; if (root == null || !InMenu) { whole.RemoveAt(i); continue; }
            if (!all && now - since > 2f) continue;
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.forceRenderingOff) continue; var kit = r.transform; while (kit.parent != null && kit.parent.name.StartsWith("FAO_")) kit = kit.parent;   // FAO_turret_0, FAO_ERA_turret_0
                if (kit.name.StartsWith("FAO_") && kit.name.Contains("turret_")) { r.forceRenderingOff = true; n++; }
            }
            if (n > 0) log.Msg($"FANATIVE Armory whole: {a}: {n} part(s) of the turret file not drawn");
        }
    }

    static void SwapArmory()
    {
        for (int i = armoryPending.Count - 1; i >= 0; i--)
        {
            var (root, a) = armoryPending[i];
            if (root == null) { armoryPending.RemoveAt(i); continue; }
            var h = armoryLoads[a]; if (!h.IsDone) continue;
            armoryPending.RemoveAt(i);
            if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) { if (++armoryActs <= 10) log.Warning($"FANATIVE Armory swap: {a} did not load; battle model kept"); continue; }
            var oldH = Holder(root.transform); var src = UnityEngine.Object.Instantiate(h.Result); var newH = Holder(src.transform);
            if (oldH == null || newH == null) { UnityEngine.Object.Destroy(src); if (++armoryActs <= 10) log.Warning($"FANATIVE Armory swap: {a}: no FAM_holder; battle model kept"); continue; }
            int layer = root.layer; foreach (var r in oldH.GetComponentsInChildren<Renderer>(true)) { layer = r.gameObject.layer; break; }
            newH.SetParent(oldH.parent, false);
            // 0.3.1: battle parts that the native build put on the turret/gun bones (BuildRocNative.AttachToBones) are not under the holder.
            int onBones = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("FAM_") && !t.IsChildOf(newH) && !t.IsChildOf(oldH) && t.parent != null && !t.parent.name.StartsWith("FAM_")) { UnityEngine.Object.Destroy(t.gameObject); onBones++; }
            var kits = SwapKits(src.transform, root.transform);
            UnityEngine.Object.Destroy(oldH.gameObject); UnityEngine.Object.Destroy(src);
            var rs = newH.GetComponentsInChildren<Renderer>(true).Concat(kits).ToArray(); int mats = 0;
            lit ??= Shader.Find("HDRP/Lit");
            foreach (var r in rs)
            {
                r.gameObject.layer = layer;
                foreach (var mt in r.sharedMaterials)
                {
                    if (mt == null || !litDone.Add(mt.GetInstanceID())) continue;
                    if (!armoryMats.TryGetValue(a, out var ids)) armoryMats[a] = ids = new(); ids.Add(mt.GetInstanceID());
                    BindLit(mt); mats++;
                }
            }
            armoryShown.Add((root, a)); if (hasPaint?.Invoke(null, new object[] { root }) is true) painted.Add(a); trimAt = Time.realtimeSinceStartup + 1f;
            var lg = root.GetComponent<LODGroup>(); if (lg != null) lg.enabled = false;   // one level now: always drawn
            if (newH.name.Contains("|whole")) whole.Add((root, a, Time.realtimeSinceStartup));
            var upr = root.GetComponent<Il2CppBrokenArrow.Client.Ecs.Spawn.UnitPrefabRoot>();
            if (upr != null && upr.Renderers != null) { upr.Renderers.Clear(); foreach (var r in rs) upr.Renderers.Add(r); }
            if (++armoryActs <= 5) log.Msg($"FANATIVE Armory swap: {root.name} -> {a}: {rs.Length} renderer(s), {mats} material(s) put on HDRP/Lit, {onBones} battle part(s) on bones removed, {kits.Count} fine armour kit renderer(s), game renderer list {(upr != null ? "updated" : "not found")}");
            Repaint(root);
        }
    }

    public override void OnUpdate() { if (!Measure.On) { Work(); return; } long t = System.Diagnostics.Stopwatch.GetTimestamp(); Work(); Measure.Frame(t); }
    void Work()
    {
        try
        {
            if (step == Step.Done) Diag();
            if (step == Step.Effects || step == Step.Done) PollGlass();
            if (soldiers.Count > 0 && !soldiersReady) try { FinishSoldiers(); } catch (Exception ex) { soldiersReady = true; log.Error($"FANATIVE soldiers first error, turned off (their cloth keeps the build's shader): {ex}"); }
            if (whole.Count > 0) try { HideTurretParts(); } catch (Exception ex) { whole.Clear(); log.Error($"FANATIVE Armory whole, first error: {ex.Message}"); }
            if (pendingGuns.Count > 0 && !attachOff) try { AttachPending(); } catch (Exception ex) { attachOff = true; pendingGuns.Clear(); log.Error($"FANATIVE gun attach first error, turned off (those turrets stay static): {ex}"); }
            if (watch.Count > 0) try { Probe(); } catch (Exception ex) { watch.Clear(); probe = false; log.Error($"FANATIVE probe first error, turned off: {ex}"); }
            if (armoryPending.Count > 0 && !armoryOff)
                try { SwapArmory(); } catch (Exception ex) { armoryOff = true; armoryPending.Clear(); log.Error($"FANATIVE Armory swap first error, turned off (the Armory shows the battle models): {ex}"); }
            if (rigs.Count > 0 && !rigOff)
                try { SwapRigs(); } catch (Exception ex) { rigOff = true; rigs.Clear(); log.Error($"FANATIVE Armory own rig first error, turned off (those vehicles show their battle model): {ex}"); }
            if (trimAt > 0 && Time.realtimeSinceStartup >= trimAt && InMenu) try { TrimArmory(); } catch (Exception ex) { trimOff = true; log.Error($"FANATIVE Armory memory first error, turned off (every Armory model stays loaded): {ex}"); }
            switch (step)
            {
                case Step.Wait:
                    if (startAt == 0 || Time.realtimeSinceStartup < startAt) return;
                    foreach (var dir in Directory.GetDirectories(NativeDir))
                        foreach (var cat in Directory.GetFiles(dir, "catalog_*.bin"))
                        {
                            catalogs.Add((Path.GetFileName(dir), Addressables.LoadContentCatalogAsync(cat, false, null)));
                            log.Msg($"FANATIVE catalog {Path.GetFileName(dir)}: loading {cat}");
                        }
                    step = Step.Catalogs;
                    break;
                case Step.Catalogs:
                    if (catalogs.Any(c => !c.h.IsDone)) return;
                    foreach (var (set, h) in catalogs)
                        if (h.Status != AsyncOperationStatus.Succeeded) log.Warning($"FANATIVE catalog {set}: FAILED {h.OperationException?.Message}");
                        else
                        {
                            var list = Path.Combine(NativeDir, set, "addresses.txt"); int n = 0;
                            if (File.Exists(list)) foreach (var l in File.ReadAllLines(list)) { var a = l.Trim(); if (a.EndsWith("_armory")) { armory[a[..^7].Replace('/', '_')] = a; n++; } }
                            log.Msg($"FANATIVE catalog {set}: loaded; {n} Armory-only model(s)");
                        }
                    if (mapMode) { StartMap(); step = Step.Prefabs; break; }
                    StartSoldiers(); StartEffects(); step = Step.Effects;
                    break;
                case Step.Effects:
                    if (sources.Any(e => !e.h.IsDone)) return;
                    FinishEffects();
                    break;
                case Step.Prefabs:
                    if (prefabs.Any(p => !p.h.IsDone)) return;
                    StartStandIns(); step = Step.StandIns;
                    break;
                case Step.StandIns:
                    if (standins.Any(s => !s.h.IsDone)) return;
                    WriteMap(); step = Step.Done;
                    break;
            }
        }
        catch (Exception ex) { log.Error($"FANATIVE first error, turning off: {ex}"); step = Step.Off; }
    }

    // effects.tsv: "<model name>\t<link path>\t<effect name>", one line per link. effect-sources.tsv: "<effect name>\t<vanilla model>",
    // the few vanilla models that together link every effect (9 on 11 Dec, against 370 stand-ins in 0.1.x). Both written in map mode.
    // The effects are not Addressables entries of their own ("<name>.prefab" and the bare name failed, PC 11 Dec 14:33) and the game
    // opens its effect bundle only with a vanilla unit, so the effects are taken from these vanilla models, which stay loaded.
    static string SourcesFile => Path.Combine(NativeDir, "effect-sources.tsv");
    readonly List<(string key, AsyncOperationHandle<GameObject> h)> sources = new();
    readonly HashSet<string> wanted = new();
    void StartEffects()
    {
        if (!File.Exists(EffectsFile) || !File.Exists(SourcesFile)) { log.Warning($"FANATIVE no {EffectsFile} or {SourcesFile}: native models get no death or fire effects"); return; }
        foreach (var line in File.ReadAllLines(EffectsFile))
        {
            var f = line.Split('\t'); if (f.Length != 3 || f[2].Length == 0) continue;
            if (!links.TryGetValue(f[0], out var d)) links[f[0]] = d = new();
            d[f[1]] = f[2]; wanted.Add(f[2]);
        }
        var keys = new HashSet<string>();
        foreach (var line in File.ReadAllLines(SourcesFile)) { var f = line.Split('\t'); if (f.Length == 2) keys.Add(f[1].Trim()); }
        foreach (var k in keys) sources.Add((k, Addressables.LoadAssetAsync<GameObject>(k)));
        log.Msg($"FANATIVE effects: {links.Count} model(s), {links.Values.Sum(d => d.Count)} link(s), {wanted.Count} vanilla effect(s) from {sources.Count} vanilla model(s)");
    }

    // 0.4.0 native soldiers (Osama 28 Dec 2026: "add the sof bodies as eu bodies there should be 5 variants"): SquadMembers.ModelFileName names a
    // prefab of our own (FA/INF/..., tools/native-models/Editor/BuildSoldiers.cs) and the game loads, animates and arms it like its own soldiers.
    // One thing is left to do, as for our vehicles: the materials take the game's HDRP/Lit. A soldier does not pass the InjectWeaponSettings hook as a
    // model of ours, so it is done on the prefabs themselves, once, at the menu; the handles stay, so the game gets these same prefabs. No hook.
    readonly List<(string key, AsyncOperationHandle<GameObject> h)> soldiers = new(); bool soldiersReady;
    void StartSoldiers()
    {
        var list = Path.Combine(NativeDir, "INF", "addresses.txt");
        if (!File.Exists(list)) { log.Msg("FANATIVE soldiers: no INF set installed"); return; }
        foreach (var key in File.ReadAllLines(list).Select(x => x.Trim()).Where(x => x.StartsWith("FA/INF/"))) soldiers.Add((key, Addressables.LoadAssetAsync<GameObject>(key)));
        log.Msg($"FANATIVE soldiers: loading {soldiers.Count} native soldier prefab(s); no game method hooked");
    }
    void FinishSoldiers()
    {
        if (soldiers.Any(e => !e.h.IsDone)) return;
        soldiersReady = true; lit ??= Shader.Find("HDRP/Lit"); int ok = 0, mats = 0;
        foreach (var (key, h) in soldiers)
        {
            if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) { log.Warning($"FANATIVE soldiers: {key} did not load: {h.OperationException?.Message}"); continue; }
            foreach (var r in h.Result.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) if (m != null && litDone.Add(m.GetInstanceID())) { BindLit(m); mats++; }
            if (++ok <= 3) log.Msg($"FANATIVE soldiers: {key} ready ({h.Result.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length} detail levels, script {(h.Result.GetComponentInChildren<Il2CppBrokenArrow.Client.Ecs.Infantry.SoldierAnimationManager>(true) != null ? "ok" : "MISSING")})");
        }
        log.Msg($"FANATIVE soldiers: {ok} of {soldiers.Count} ready, {mats} material(s) on the game's HDRP/Lit");
    }

    void FinishEffects()
    {
        foreach (var (k, h) in sources)
        {
            if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) { log.Warning($"FANATIVE effects: vanilla model {k} did not load"); continue; }
            Effects.Collect(h.Result, wanted, effects);
        }
        foreach (var w in wanted) if (!effects.ContainsKey(w)) log.Warning($"FANATIVE effect {w}: not found; models that use it have no such effect");
        step = Step.Done;
        log.Msg($"FANATIVE effects ready: {effects.Count} of {wanted.Count} vanilla effect(s), held with {sources.Count} vanilla model(s); no FA models loaded at startup");
    }

    void StartMap()
    {
        foreach (var dir in Directory.GetDirectories(NativeDir))
        {
            var list = Path.Combine(dir, "addresses.txt");
            if (File.Exists(list)) foreach (var key in File.ReadAllLines(list).Select(x => x.Trim()).Where(x => x.StartsWith("FA/")))
                prefabs.Add((key, Addressables.LoadAssetAsync<GameObject>(key)));
        }
        log.Msg($"FANATIVE map: loading {prefabs.Count} model(s)");
    }

    void StartStandIns()
    {
        foreach (var dir in Directory.GetDirectories(NativeDir))
        {
            var map = Path.Combine(dir, "standins.txt"); if (!File.Exists(map)) continue;
            foreach (var line in File.ReadAllLines(map))
            {
                var f = line.Split('\t'); if (f.Length != 2) continue;
                var ours = prefabs.FirstOrDefault(p => p.key == f[0].Trim());
                if (ours.key == null || ours.h.Status != AsyncOperationStatus.Succeeded || ours.h.Result == null) continue;
                standins.Add((f[1].Trim(), ours.h.Result, Addressables.LoadAssetAsync<GameObject>(f[1].Trim())));
            }
        }
        log.Msg($"FANATIVE map: loading {standins.Count} stand-in(s)");
    }

    void WriteMap()
    {
        var lines = new List<string>(); int models = 0;
        foreach (var (sk, ours, h) in standins)
        {
            if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) { log.Warning($"FANATIVE map {ours.name}: stand-in {sk} did not load"); continue; }
            var rec = Effects.Record(ours, h.Result); models++;
            lines.AddRange(rec.Select(r => $"{ours.name}\t{r}"));
        }
        File.WriteAllLines(EffectsFile, lines);
        // Fewest vanilla models that link every effect (greedy): written to effect-sources.tsv.
        var has = new Dictionary<string, HashSet<string>>();
        foreach (var (sk, ours, h) in standins)
        {
            if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) continue;
            if (!has.TryGetValue(sk, out var hs)) has[sk] = hs = new();
            foreach (var r in Effects.Record(ours, h.Result)) hs.Add(r.Split('\t')[1]);
        }
        var need = new HashSet<string>(); foreach (var hs in has.Values) need.UnionWith(hs);
        var src = new List<string>(); int used = 0;
        while (need.Count > 0)
        {
            string bestKey = null; int bestN = 0;
            foreach (var kv in has) { int c = 0; foreach (var e in kv.Value) if (need.Contains(e)) c++; if (c > bestN) { bestN = c; bestKey = kv.Key; } }
            if (bestKey == null) break;
            used++;
            foreach (var e in has[bestKey]) if (need.Remove(e)) src.Add($"{e}\t{bestKey}");
        }
        File.WriteAllLines(SourcesFile, src);
        log.Msg($"FANATIVE map: {src.Count} effect(s) from {used} vanilla model(s) written to {SourcesFile}");
        log.Msg($"FANATIVE map: {lines.Count} link(s) from {models} model(s) written to {EffectsFile}");
    }
}
