// FANative: Freedom Arrow models loaded the vanilla way (Osama 9 Dec 2026: "can we start trying out to load models natively like vanilla?",
// "in the next dev build, lets try to do it with the Taiwan units"). The models are Unity prefabs in our own Addressables catalog
// (built with Unity 6000.3.24f1 + Addressables 2.9.1, the game's versions; source in tools/native-models). Each unit row's ModelFileName
// names our address, and the game loads, draws and frees the model itself through UnitModelBuilder.GetObjectReference.
// This mod only registers the catalogs with the game's Addressables and gives our materials the game's own HDRP/Lit shader.
// No Harmony patches. Logs: install, each catalog, each prefab, first error (then it stops), all prefixed "FANATIVE".
using MelonLoader;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

[assembly: MelonInfo(typeof(FANative.Mod), "FANative", "0.1.6", "Freedom Arrow")]
[assembly: MelonGame(null, "BrokenArrow")]

namespace FANative;

public class Mod : MelonMod
{
    // <game>/UserData/FreedomArrow/Native/<set>/catalog_fa_<set>.bin; each set is one Addressables build (ROC first).
    static string NativeDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "Native");
    enum Step { Wait, Catalogs, Prefabs, Effects, Done, Off }
    Step step = Step.Wait;
    readonly List<(string set, AsyncOperationHandle<UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator> h)> catalogs = new();
    readonly List<(string key, AsyncOperationHandle<GameObject> h)> prefabs = new();
    readonly List<AsyncOperationHandle<GameObject>> keep = new();   // held for the session so patched materials stay loaded
    float startAt; bool logged1, logged2;
    readonly List<string> fxMap = new();   // 0.1.6: "<our prefab>\t<stand-in>\t<behaviour.field>\t<effect name>"
    // 0.1.4 (Osama 10 Dec 23:1x: "map effects from the stand ins to the new empty models"): standins.txt beside each catalog,
    // "<our address>\t<vanilla ModelFileName>", written by the install. The stand-in is loaded once and kept, and its effect links are
    // copied onto our prefab before the game makes any unit from it.
    readonly List<(string key, GameObject ours, AsyncOperationHandle<GameObject> h)> standins = new();

    public override void OnInitializeMelon()
    {
        if (!Directory.Exists(NativeDir)) { LoggerInstance.Msg($"FANATIVE installed: no {NativeDir}; nothing to load"); step = Step.Off; return; }
        LoggerInstance.Msg($"FANATIVE installed 0.1.6: catalogs from {NativeDir}, stand-in effect links (no Harmony patches)");
    }

    // Addressables is set up by the game during its first scene; start a few seconds after the first scene loads.
    public override void OnSceneWasInitialized(int buildIndex, string sceneName)
    {
        LoggerInstance.Msg($"FANATIVE scene {sceneName} ({buildIndex})");
        // 0.1.1: start once the main menu scene is up (0.1.0 started 3 s after the first scene and the game closed during the catalog load).
        if (step == Step.Wait && startAt == 0 && sceneName.Contains("Hangar")) startAt = Time.realtimeSinceStartup + 5f;
    }

    public override void OnUpdate()
    {
        try
        {
            switch (step)
            {
                case Step.Wait:
                    if (startAt == 0 || Time.realtimeSinceStartup < startAt) return;
                    foreach (var dir in Directory.GetDirectories(NativeDir))
                        foreach (var cat in Directory.GetFiles(dir, "catalog_*.bin"))
                        {
                            LoggerInstance.Msg($"FANATIVE catalog {Path.GetFileName(dir)}: calling LoadContentCatalogAsync");
                            var h = Addressables.LoadContentCatalogAsync(cat, false, null);
                            catalogs.Add((Path.GetFileName(dir), h));
                            LoggerInstance.Msg($"FANATIVE catalog {Path.GetFileName(dir)}: loading {cat}");
                        }
                    step = catalogs.Count > 0 ? Step.Catalogs : Step.Done;
                    break;
                case Step.Catalogs:
                    if (!logged1) { logged1 = true; LoggerInstance.Msg("FANATIVE checking catalog handles"); }
                    if (catalogs.Any(c => !c.h.IsDone)) return;
                    LoggerInstance.Msg("FANATIVE catalog handles done");
                    foreach (var (set, h) in catalogs)
                    {
                        if (h.Status != AsyncOperationStatus.Succeeded) { LoggerInstance.Warning($"FANATIVE catalog {set}: FAILED {h.OperationException?.Message}"); continue; }
                        LoggerInstance.Msg($"FANATIVE catalog {set}: status {h.Status}");
                        var loc = h.Result; int n = 0;
                        LoggerInstance.Msg($"FANATIVE catalog {set}: locator {loc?.LocatorId}");
                        // 0.1.2: addresses come from addresses.txt beside the catalog (written by the build). Walking loc.Keys through
                        // Il2CppInterop closed the game natively in 0.1.1 (9 Dec 02:14, right after "locator").
                        var list = Path.Combine(NativeDir, set, "addresses.txt");
                        foreach (var key in File.Exists(list) ? File.ReadAllLines(list).Select(x => x.Trim()).Where(x => x.StartsWith("FA/")) : Enumerable.Empty<string>())
                        { prefabs.Add((key, Addressables.LoadAssetAsync<GameObject>(key))); n++; }
                        LoggerInstance.Msg($"FANATIVE catalog {set}: loaded ({loc.LocatorId}), {n} model address(es)");
                    }
                    step = Step.Prefabs;
                    break;
                case Step.Prefabs:
                    if (!logged2) { logged2 = true; LoggerInstance.Msg($"FANATIVE waiting for {prefabs.Count} model(s)"); }
                    if (prefabs.Any(p => !p.h.IsDone)) return;
                    LoggerInstance.Msg("FANATIVE models loaded; fixing materials");
                    var lit = Shader.Find("HDRP/Lit");
                    foreach (var (key, h) in prefabs)
                    {
                        if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) { LoggerInstance.Warning($"FANATIVE {key}: load FAILED {h.OperationException?.Message}"); continue; }
                        int mats = 0, ok = 0;
                        foreach (var r in h.Result.GetComponentsInChildren<Renderer>(true))
                            foreach (var m in r.sharedMaterials)
                            {
                                if (m == null) continue;
                                // 0.1.3: keywords set by the build editor can name a variant the game's HDRP/Lit does not ship (magenta glass, 9 Dec Armory
                                // test): clear them and let HDRP set them again from the material's own properties and textures.
                                m.shader = lit; m.shaderKeywords = new Il2CppStringArray(0); mats++;
                                if (UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m)) ok++;
                            }
                        keep.Add(h);
                        LoggerInstance.Msg($"FANATIVE {key}: ready, {h.Result.GetComponentsInChildren<Renderer>(true).Length} renderer(s), {mats} material(s) on the game's HDRP/Lit ({ok} validated)");
                    }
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
                    LoggerInstance.Msg($"FANATIVE {keep.Count} model(s) ready; loading {standins.Count} stand-in(s) for effect links");
                    step = Step.Effects;
                    break;
                case Step.Effects:
                    if (standins.Any(s => !s.h.IsDone)) return;
                    int done = 0, links = 0, dead = 0;
                    foreach (var (sk, ours, h) in standins)
                    {
                        if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) { LoggerInstance.Warning($"FANATIVE effects {ours.name}: stand-in {sk} did not load {h.OperationException?.Message}"); continue; }
                        keep.Add(h);
                        Effects.Names.Clear();
                        var (l, d) = Effects.Copy(ours, h.Result); links += l; dead += d; done++;
                        foreach (var nm in Effects.Names) fxMap.Add($"{ours.name}\t{sk}\t{nm}");
                        if (done <= 5) LoggerInstance.Msg($"FANATIVE effects {ours.name} <- {sk}: {l} link(s) copied, {d} missing turret renderer(s) dropped");
                    }
                    step = Step.Done;
                    try { File.WriteAllLines(Path.Combine(NativeDir, "effect-map.tsv"), fxMap); LoggerInstance.Msg($"FANATIVE effect map: {fxMap.Count} line(s) in effect-map.tsv"); }
                    catch (Exception ex) { LoggerInstance.Warning($"FANATIVE effect map not written: {ex.Message}"); }
                    LoggerInstance.Msg($"FANATIVE done: {keep.Count - done} model(s) ready; effects from {done} stand-in(s): {links} link(s) copied, {dead} missing turret renderer(s) dropped");
                    break;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.Error($"FANATIVE first error, turning off: {ex}");
            step = Step.Off;
        }
    }
}
