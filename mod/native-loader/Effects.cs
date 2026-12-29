// FANative effect links (Osama 10 Dec 2026 23:1x "map effects from the stand ins"; Lateralus 11 Dec 2026 "ship option 1": borrow the
// vanilla effects by name, no stand-in models at runtime).
// Our prefabs are the stand-in prefabs with the vanilla meshes taken out (tools/native-models). The ripped copies keep the AnimationHub
// and its behaviours, but every link to the game's effect prefabs is empty: the rip has no effect prefabs.
// Two uses, one walk:
//  - Record (map mode, build tooling only): our prefab and its stand-in are walked side by side. Every empty effect-prefab link on ours
//    (a public GameObject field or GameObject[] that is not part of the stand-in) that the stand-in fills is written as
//    "<path>\t<effect name>", e.g. "hub0/_deathState/2/_data[0]/Data[1]/Vfx\tVFX_FIRE_SMOKE_VEH". Written to effects.tsv per model.
//  - Fill (normal play): the same walk on a new unit's model fills each recorded path with the vanilla effect, loaded once by name.
// Links into a model's own hierarchy (Transform, Renderer, bones) and Material fields are never touched (0.1.5: a copied Material in
// Tracks._left/_right gave 3,879 Tracks.Move NREs). Null entries leave TurretFly.DestroyedRenderers.
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Hub = Il2CppBrokenArrow.Client.Ecs.Animations.AnimationHub;
using Behaviour = Il2CppBrokenArrow.Client.Ecs.Animations.IAnimationBehaviour;

namespace FANative;

static class Effects
{
    static readonly string[] States = { "_universalState", "_demoState", "_gameState", "_preDeathState", "_deathState" };

    // Record: returns "<path>\t<effect name>" for every link the stand-in would give ours. Changes nothing.
    public static List<string> Record(GameObject ours, GameObject standin)
    {
        var rec = new List<string>();
        Pairs(ours, standin, (path, a, b) => Walk(a, b, null, path, standin.transform, rec, 0));
        return rec;
    }

    // Fill: sets every recorded path on a new model. fx: path -> loaded vanilla effect prefab. Returns links set, dead renderers dropped.
    public static (int links, int dead) Fill(GameObject model, Dictionary<string, GameObject> fx)
    {
        int links = 0, dead = 0;
        Pairs(model, null, (path, a, _) =>
        {
            var tf = (a as Il2CppObjectBase)?.TryCast<Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.TurretFly>();
            if (tf != null && tf.DestroyedRenderers != null)
            {
                var live = tf.DestroyedRenderers.Where(r => r != null).ToArray();
                if (live.Length != tf.DestroyedRenderers.Length) { dead += tf.DestroyedRenderers.Length - live.Length; tf.DestroyedRenderers = new Il2CppReferenceArray<Renderer>(live); }
            }
            // The dirt on the stand-in's vanilla renderers, which our prefab does not have (Object 195, ZTZ-20): ProceduralDirt.OnStart threw on them, so the game never gave the unit
            // its AnimationHub (UnitEcsBuilder.InitAnimation) and UnitDeathSystem had no death state to start: no explosion, no wreck.
            var dirt = (a as Il2CppObjectBase)?.TryCast<Il2Cpp.ProceduralDirt>();
            if (dirt != null && dirt._renderers != null)
            {
                var live = dirt._renderers.Where(r => r != null).ToArray();
                if (live.Length != dirt._renderers.Length) { dead += dirt._renderers.Length - live.Length; dirt._renderers = new Il2CppReferenceArray<Renderer>(live); }
            }
            links += Walk(a, null, fx, path, null, null, 0);
        });
        return (links, dead);
    }

    // Collect: every effect prefab a vanilla model links to, by name (only names in want).
    public static void Collect(GameObject vanilla, HashSet<string> want, Dictionary<string, GameObject> found)
    {
        Pairs(vanilla, null, (path, a, _) => Gather(a, want, found, vanilla.transform, 0));
    }

    static void Gather(object o, HashSet<string> want, Dictionary<string, GameObject> found, Transform root, int depth)
    {
        if (o == null || depth > 4) return;
        foreach (var p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (!p.CanRead || p.GetIndexParameters().Length > 0) continue;
            var t = p.PropertyType;
            if (t == typeof(GameObject)) { if (p.GetValue(o) is GameObject g && g.transform.root != root && want.Contains(g.name)) found[g.name] = g; }
            else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Il2CppReferenceArray<>))
            {
                var e = t.GetGenericArguments()[0]; var arr = p.GetValue(o); if (arr == null) continue;
                int n = (int)t.GetProperty("Length")!.GetValue(arr)!; var item = t.GetProperty("Item")!;
                for (int i = 0; i < n; i++)
                {
                    var v = item.GetValue(arr, new object[] { i });
                    if (e == typeof(GameObject)) { if (v is GameObject g && g.transform.root != root && want.Contains(g.name)) found[g.name] = g; }
                    else if (InGame(e)) Gather(v, want, found, root, depth + 1);
                }
            }
            else if (InGame(t) && !t.IsValueType) Gather(p.GetValue(o), want, found, root, depth + 1);
        }
    }

    // Calls f(path, ourBehaviour, theirBehaviour) for each behaviour of each state of each AnimationHub, in a fixed order.
    static void Pairs(GameObject ours, GameObject theirs, Action<string, object, object> f)
    {
        var a = ours.GetComponentsInChildren<Hub>(true);
        var b = theirs == null ? null : theirs.GetComponentsInChildren<Hub>(true);
        for (int i = 0; i < (b == null ? a.Length : Math.Min(a.Length, b.Length)); i++)
            foreach (var st in States)
            {
                var pa = typeof(Hub).GetProperty(st); if (pa == null) continue;
                var x = pa.GetValue(a[i]) as Il2CppReferenceArray<Behaviour>;
                var y = b == null ? null : pa.GetValue(b[i]) as Il2CppReferenceArray<Behaviour>;
                if (x == null || (b != null && y == null)) continue;
                for (int k = 0; k < (y == null ? x.Length : Math.Min(x.Length, y.Length)); k++)
                {
                    if (x[k] == null || (y != null && y[k] == null)) continue;
                    f($"hub{i}/{st}/{k}", Concrete(x[k]), y == null ? null : Concrete(y[k]));
                }
            }
    }

    // The interface wrapper hides the fields: cast to the behaviour's own class (SpawnVFX, TurretFly, ...).
    static readonly Dictionary<string, Type> types = new();
    static object Concrete(Il2CppObjectBase o)
    {
        var name = o.Cast<Il2CppSystem.Object>().GetIl2CppType().FullName;
        if (!types.TryGetValue(name, out var t))
            types[name] = t = typeof(Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.SpawnVFX).Assembly.GetTypes().FirstOrDefault(t => t.FullName == "Il2Cpp" + name || t.FullName == name);
        if (t == null) return o;
        return typeof(Il2CppObjectBase).GetMethod("Cast")!.MakeGenericMethod(t).Invoke(o, null)!;
    }

    static bool InGame(Type t) => t.Assembly == typeof(Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.SpawnVFX).Assembly;

    // Record mode: theirs != null, rec != null. Fill mode: theirs == null, fx != null.
    static int Walk(object ours, object theirs, Dictionary<string, GameObject> fx, string path, Transform standinRoot, List<string> rec, int depth)
    {
        if (ours == null || depth > 4 || (rec != null && (theirs == null || ours.GetType() != theirs.GetType()))) return 0;
        int n = 0;
        foreach (var p in ours.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length > 0) continue;
            var t = p.PropertyType; var here = $"{path}/{p.Name}";
            if (typeof(UnityEngine.Object).IsAssignableFrom(t))
            {
                if (t != typeof(GameObject) || p.Name.StartsWith("_")) continue;
                if (p.GetValue(ours) as UnityEngine.Object != null) continue;
                if (rec != null)
                {
                    var src = p.GetValue(theirs) as GameObject;
                    if (src == null || src.transform.root == standinRoot) continue;   // empty, or a part of the stand-in itself
                    rec.Add($"{here}\t{src.name}"); n++;
                }
                else if (fx!.TryGetValue(here, out var g)) { p.SetValue(ours, g); n++; }
            }
            else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Il2CppReferenceArray<>))
            {
                var e = t.GetGenericArguments()[0]; var item = t.GetProperty("Item")!; var len = t.GetProperty("Length")!;
                var ma = p.GetValue(ours); var sa = rec != null ? p.GetValue(theirs) : null;
                int ml = ma == null ? 0 : (int)len.GetValue(ma)!;
                if (typeof(UnityEngine.Object).IsAssignableFrom(e))
                {
                    if (e != typeof(GameObject) || p.Name.StartsWith("_")) continue;
                    // GameObject[] of effect prefabs (TurretFly.DeathVFXs): only an empty list on ours is filled, as a whole.
                    if (!(ml == 0 || Enumerable.Range(0, ml).All(i => item.GetValue(ma, new object[] { i }) == null))) continue;
                    if (rec != null)
                    {
                        int sl = sa == null ? 0 : (int)len.GetValue(sa)!;
                        for (int i = 0; i < sl; i++) if (item.GetValue(sa, new object[] { i }) is GameObject g && g.transform.root != standinRoot) { rec.Add($"{here}[{i}]\t{g.name}"); n++; }
                    }
                    else
                    {
                        var got = fx!.Where(kv => kv.Key.StartsWith(here + "[")).Select(kv => (i: int.Parse(kv.Key[(here.Length + 1)..^1]), g: kv.Value)).ToList();
                        if (got.Count == 0) continue;
                        var copy = Activator.CreateInstance(t, got.Max(x => x.i) + 1)!;
                        foreach (var (i, g) in got) item.SetValue(copy, g, new object[] { i });
                        p.SetValue(ours, copy); n += got.Count;
                    }
                }
                else if (InGame(e) && ma != null)
                {
                    int sl = rec != null ? (sa == null ? 0 : (int)len.GetValue(sa)!) : ml;
                    for (int i = 0; i < Math.Min(ml, sl); i++)
                        n += Walk(item.GetValue(ma, new object[] { i })!, rec != null ? item.GetValue(sa, new object[] { i }) : null, fx, $"{here}[{i}]", standinRoot, rec, depth + 1);
                }
            }
            else if (InGame(t) && !t.IsValueType)
                n += Walk(p.GetValue(ours)!, rec != null ? p.GetValue(theirs) : null, fx, here, standinRoot, rec, depth + 1);
        }
        return n;
    }
}
