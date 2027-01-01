// Effects of our own, made the native way: Unity effect graphs in a prefab of our native set (Osama 1 Jan 2027: "I want the cluster to fire like a shotgun ... a tight shotgun"; Virgil V901 2a, V903 1c).
// The graphs are written here block by block, as Unity's own tests do it, so that a build gives the same effect every time and no one has to draw it in the editor.
// This folder belongs to Unity's effect graph assembly (FAEffects.asmref), because the classes of a graph are internal there. A config unit with "effect": "<name>" is built by Build().
// LENGTHS: game units, 1 unit = 2 m.
using System; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.VFX; using UnityEditor; using UnityEditor.VFX; using UnityEditor.VFX.Block;

namespace FANative {
public static class BuildEffect {
    public const string VERSION = "effect-1";
    // The round: 550 units/s, 12.5 units blast radius (row 2900031). 2.5 degrees across = 1.25 to each side: 550 * tan(1.25 deg) = 12 units/s sideways, 11 units to each side at the end of its 500 units
    const float Side = 12f, Patch = 10f; const uint Pellets = 32, Hits = 26;

    public static string Build(string effect, string path) {
        var vfx = Path.ChangeExtension(path, ".vfx"); if (File.Exists(vfx)) AssetDatabase.DeleteAsset(vfx); Directory.CreateDirectory(Path.GetDirectoryName(path));
        var asset = VisualEffectAssetEditorUtility.CreateNew<VisualEffectAsset>(vfx); var res = asset.GetResource(); var g = res.GetOrCreateGraph();
        switch (effect) { case "canister_cone": Cone(g); break; case "canister_hits": Dust(g); break; default: throw new Exception("no effect " + effect); }
        g.SetExpressionGraphDirty(); g.RecompileIfNeeded(); res.WriteAssetWithSubAssets(); AssetDatabase.ImportAsset(vfx, ImportAssetOptions.ForceUpdate);
        asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(vfx);
        var info = new System.Collections.Generic.List<string>(); asset.GetParticleSystemNames(info); if (info.Count != 1) throw new Exception($"{effect}: {info.Count} particle systems after the import, 1 wanted");
        var go = new GameObject(Path.GetFileNameWithoutExtension(path)); go.AddComponent<VisualEffect>().visualEffectAsset = asset; PrefabUtility.SaveAsPrefabAsset(go, path); UnityEngine.Object.DestroyImmediate(go);
        Debug.Log($"FAEFFECT {effect}: {path}, systems {string.Join(",", info)}, {new FileInfo(vfx).Length} bytes"); return path;
    }

    // Hung on the shell: the game moves and turns this object with it and takes it away at the hit. The pellets therefore only need their way sideways, in the shell's own space; speed, drop and end come from the shell.
    static void Cone(VFXGraph g) {
        var (init, update, _) = System_(g, Pellets, new Vector3(0, 0, -2), new Vector3(60, 60, 20));
        Set(init, "lifetime", 5f); Random(init, "position", new Vector3(-.03f, -.03f, -1.5f), new Vector3(.03f, .03f, 0f));      // not all in one plane
        Random(init, "velocity", new Vector3(-Side, -Side, 0), new Vector3(Side, Side, 0)); Set(init, "color", new Vector3(3f, 1.7f, .6f));
        var o = Add<VFXLineOutput>(g); update.LinkTo(o); o.SetSettingValue("blendMode", VFXAbstractRenderedOutput.BlendMode.Additive); o.SetSettingValue("useExposureWeight", true);
        Put(o, "targetOffset", new Vector3(0, 0, -2.5f)); Put(o, "exposureWeight", 0f);      // a streak of 5 m behind each pellet, as bright by day as by night
    }

    // At the hit: 26 small puffs of earth over the patch, lit by the scene, gone after a second
    static void Dust(VFXGraph g) {
        var (init, update, _) = System_(g, Hits, new Vector3(0, 1, 0), new Vector3(30, 8, 30));
        Random(init, "lifetime", .6f, 1.2f); Random(init, "position", new Vector3(-Patch, 0, -Patch), new Vector3(Patch, .1f, Patch)); Random(init, "velocity", new Vector3(-.4f, 1.2f, -.4f), new Vector3(.4f, 3.2f, .4f));
        Random(init, "size", .5f, 1.1f); Random(init, "angle", Vector3.zero, new Vector3(0, 0, 360)); Set(init, "color", new Vector3(.36f, .29f, .2f));
        var drag = ScriptableObject.CreateInstance<Drag>(); update.AddChild(drag); Put(drag, "dragCoefficient", 2.5f);
        var o = ScriptableObject.CreateInstance("UnityEditor.VFX.HDRP.VFXLitPlanarPrimitiveOutput") as VFXAbstractParticleOutput ?? throw new Exception("the lit output of HDRP is not there"); g.AddChild(o); update.LinkTo(o);
        o.SetSettingValue("blendMode", VFXAbstractRenderedOutput.BlendMode.Alpha); o.SetSettingValue("useSoftParticle", true); Put(o, "softParticleFadeDistance", .4f); Put(o, "smoothness", 0f);
        o.AddChild(ScriptableObject.CreateInstance<Orient>());      // towards the camera
        Curve(o, "size", new AnimationCurve(new Keyframe(0, .25f), new Keyframe(.25f, .8f), new Keyframe(1, 1.5f))); Curve(o, "alpha", new AnimationCurve(new Keyframe(0, .9f), new Keyframe(.3f, .6f), new Keyframe(1, 0)));
    }

    // one burst when the game starts the effect, no second one
    static (VFXBasicInitialize, VFXBasicUpdate, VFXBasicSpawner) System_(VFXGraph g, uint count, Vector3 centre, Vector3 size) {
        var s = Add<VFXBasicSpawner>(g); s.SetSettingValue("loopDuration", VFXBasicSpawner.LoopMode.Constant); s.SetSettingValue("loopCount", VFXBasicSpawner.LoopMode.Constant); Put(s, "LoopDuration", .1f); Put(s, "LoopCount", 1);
        var b = ScriptableObject.CreateInstance<VFXSpawnerBurst>(); s.AddChild(b); Put(b, "Count", (float)count); Put(b, "Delay", 0f);
        var i = Add<VFXBasicInitialize>(g); var u = Add<VFXBasicUpdate>(g); s.LinkTo(i); i.LinkTo(u);
        var d = (VFXDataParticle)i.GetData(); d.SetSettingValue("capacity", count); d.SetSettingValue("boundsMode", BoundsSettingMode.Manual); d.space = VFXSpace.Local; i.ResyncSlots(true); Put(i, "bounds", new AABox { center = centre, size = size });
        return (i, u, s);
    }
    static T Add<T>(VFXGraph g) where T : VFXContext { var c = ScriptableObject.CreateInstance<T>(); g.AddChild(c); return c; }
    // a value into the input of that name, in the form the input has (a place or a way is a struct of Unity's around the three numbers); an unknown name stops the build
    static void Put(IVFXSlotContainer m, string name, object v) {
        var s = m.inputSlots.FirstOrDefault(x => x.name == name) ?? throw new Exception($"{m.GetType().Name} has no input {name}: {string.Join(",", m.inputSlots.Select(x => x.name))}");
        if (v is Vector3 a) { var t = s.property.type; v = t == typeof(Position) ? (object)(Position)a : t == typeof(Vector) ? (Vector)a : t == typeof(DirectionType) ? (DirectionType)a : a; }
        s.value = v;
    }
    static SetAttribute Attribute_(VFXContext c, string name, RandomMode mode) {
        var a = ScriptableObject.CreateInstance<SetAttribute>(); a.SetSettingValue("attribute", name); a.SetSettingValue("Random", mode); c.AddChild(a); a.ResyncSlots(true); return a;
    }
    static void Set(VFXContext c, string name, object v) { var a = Attribute_(c, name, RandomMode.Off); Put(a, a.inputSlots[0].name, v); }
    static void Random(VFXContext c, string name, object from, object to) { var a = Attribute_(c, name, RandomMode.PerComponent); Put(a, "A", from); Put(a, "B", to); }
    static void Curve(VFXContext c, string name, AnimationCurve v) {
        var a = ScriptableObject.CreateInstance<AttributeFromCurve>(); a.SetSettingValue("attribute", name); a.SetSettingValue("Composition", AttributeCompositionMode.Multiply); a.SetSettingValue("Mode", AttributeFromCurve.ComputeMode.Uniform);
        c.AddChild(a); a.ResyncSlots(true); Put(a, a.inputSlots[0].name, v);
    }
}
}
