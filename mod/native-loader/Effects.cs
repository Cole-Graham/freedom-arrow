// FANative 0.1.4: effect links from the vanilla stand-in onto our prefab (Osama 10 Dec 2026 23:1x).
// Our prefabs are the stand-in prefabs with the vanilla meshes taken out (tools/native-models). The ripped copies keep the AnimationHub
// and its behaviours, but every link to the game's effect prefabs is empty: the rip has no effect prefabs. In the 10 Dec 5v5 this gave
// 586 "VFX is null in SpawnVFX" errors at unit death (SpawnVFX._data[].Data[].Vfx) and 39 TurretFly.ThrowTurret errors (its
// DestroyedRenderers list names the vanilla renderers the builder removed).
// Copy: the two AnimationHubs are walked side by side (same states, same order: one is a copy of the other). On each pair of behaviours of
// the same type, every empty effect-prefab link on ours (a public GameObject field or array that is not part of the stand-in) takes the
// stand-in's value (0.1.5: GameObjects only, see Walk), also inside nested data classes and arrays (by index). Links into the stand-in's own hierarchy (Transform, Renderer,
// bones) are never copied. Null entries leave TurretFly.DestroyedRenderers. Runs once per model, before any unit is made from it.
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FANative;

static class Effects
{
    // 0.1.6 (Lateralus 11 Dec, option 1 "borrow vanilla effects by name"): every copied link is recorded as
    // "<behaviour>.<field>[index] = <effect name>" and written to effect-map.tsv beside the catalogs, so the model build can store names.
    public static readonly List<string> Names = new();
    static readonly string[] States = { "_universalState", "_demoState", "_gameState", "_preDeathState", "_deathState" };

    public static (int links, int dead) Copy(GameObject ours, GameObject standin)
    {
        int links = 0, dead = 0;
        var a = ours.GetComponentsInChildren<Il2CppBrokenArrow.Client.Ecs.Animations.AnimationHub>(true);
        var b = standin.GetComponentsInChildren<Il2CppBrokenArrow.Client.Ecs.Animations.AnimationHub>(true);
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            foreach (var st in States)
            {
                var pa = typeof(Il2CppBrokenArrow.Client.Ecs.Animations.AnimationHub).GetProperty(st);
                if (pa == null) continue;
                var x = pa.GetValue(a[i]) as Il2CppReferenceArray<Il2CppBrokenArrow.Client.Ecs.Animations.IAnimationBehaviour>;
                var y = pa.GetValue(b[i]) as Il2CppReferenceArray<Il2CppBrokenArrow.Client.Ecs.Animations.IAnimationBehaviour>;
                if (x == null || y == null) continue;
                for (int k = 0; k < Math.Min(x.Length, y.Length); k++)
                {
                    if (x[k] == null || y[k] == null) continue;
                    var tf = x[k].TryCast<Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.TurretFly>();
                    if (tf != null && tf.DestroyedRenderers != null)
                    {
                        var live = tf.DestroyedRenderers.Where(r => r != null).ToArray();
                        if (live.Length != tf.DestroyedRenderers.Length) { dead += tf.DestroyedRenderers.Length - live.Length; tf.DestroyedRenderers = new Il2CppReferenceArray<Renderer>(live); }
                    }
                    links += Walk(Concrete(x[k]), Concrete(y[k]), standin.transform, 0);
                }
            }
        return (links, dead);
    }

    // The interface wrapper hides the fields: cast to the behaviour's own class (SpawnVFX, TurretFly, ...).
    static object Concrete(Il2CppObjectBase o)
    {
        var name = o.Cast<Il2CppSystem.Object>().GetIl2CppType().FullName;
        var t = typeof(Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.SpawnVFX).Assembly.GetTypes().FirstOrDefault(t => t.FullName == "Il2Cpp" + name || t.FullName == name);
        if (t == null) return o;
        return typeof(Il2CppObjectBase).GetMethod("Cast")!.MakeGenericMethod(t).Invoke(o, null)!;
    }

    static bool InGame(Type t) => t.Assembly == typeof(Il2CppBrokenArrow.Client.Ecs.AnimationBehaviors.SpawnVFX).Assembly;

    static int Walk(object ours, object theirs, Transform standinRoot, int depth)
    {
        if (ours == null || theirs == null || depth > 4 || ours.GetType() != theirs.GetType()) return 0;
        int n = 0;
        foreach (var p in ours.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length > 0) continue;
            var t = p.PropertyType;
            if (typeof(UnityEngine.Object).IsAssignableFrom(t))
            {
                // 0.1.5: effect prefabs only. 0.1.4 also filled Material fields, which include runtime caches such as Tracks._left/_right:
                // with a material set and no track renderer, Tracks.Move threw 3,879 NullReferenceExceptions in the 11 Dec 5v5.
                if (t != typeof(GameObject) || p.Name.StartsWith("_")) continue;
                var mine = p.GetValue(ours) as UnityEngine.Object; var src = p.GetValue(theirs) as UnityEngine.Object;
                if (mine != null || src == null) continue;
                if (src is GameObject g && g.transform.root == standinRoot) continue;   // a part of the stand-in itself
                p.SetValue(ours, src); n++; Names.Add($"{ours.GetType().Name}.{p.Name}\t{src.name}");
            }
            else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Il2CppReferenceArray<>))
            {
                var e = t.GetGenericArguments()[0];
                var ma = p.GetValue(ours); var sa = p.GetValue(theirs); if (sa == null) continue;
                int sl = (int)t.GetProperty("Length")!.GetValue(sa)!; var item = t.GetProperty("Item")!;
                if (typeof(UnityEngine.Object).IsAssignableFrom(e))
                {
                    if (e != typeof(GameObject) || p.Name.StartsWith("_")) continue;
                    int ml = ma == null ? 0 : (int)t.GetProperty("Length")!.GetValue(ma)!;
                    bool empty = ml == 0 || Enumerable.Range(0, ml).All(i => item.GetValue(ma, new object[] { i }) == null);
                    if (!empty || sl == 0) continue;
                    // GameObject[] of effect prefabs (TurretFly.DeathVFXs): take the stand-in's whole list.
                    var copy = Activator.CreateInstance(t, sl)!;
                    for (int i = 0; i < sl; i++) { var v = item.GetValue(sa, new object[] { i }); item.SetValue(copy, v, new object[] { i }); Names.Add($"{ours.GetType().Name}.{p.Name}[{i}]\t{(v as UnityEngine.Object)?.name}"); }
                    p.SetValue(ours, copy); n += sl;
                }
                else if (InGame(e) && ma != null)
                {
                    int ml = (int)t.GetProperty("Length")!.GetValue(ma)!;
                    for (int i = 0; i < Math.Min(ml, sl); i++) n += Walk(item.GetValue(ma, new object[] { i }), item.GetValue(sa, new object[] { i }), standinRoot, depth + 1);
                }
            }
            else if (InGame(t) && !t.IsValueType)
                n += Walk(p.GetValue(ours), p.GetValue(theirs), standinRoot, depth + 1);
        }
        return n;
    }
}
