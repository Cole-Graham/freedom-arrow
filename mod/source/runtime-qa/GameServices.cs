using Il2CppInterop.Runtime;
using Il2CppVContainer.Unity;

// BA build 27034064 (1 Dec 2026) removed Il2CppBrokenArrow.Shared.Ecs.Services.Session. Services now live in VContainer scopes
// (Project, Hangar, Scene, EntryPoint, Utility LifetimeScope). Same call shape as the old Session.TryGetService. Scopes are
// re-found at most every 5 s, or at once when a cached scope was destroyed (scene change).
internal static class GameServices
{
    static LifetimeScope[] scopes = System.Array.Empty<LifetimeScope>();
    static float scopesAt = -10f;

    // Osama 1 Dec 10:16 ("18 fps in the armory"): several callers ask every frame. Found services are reused for 2 s (and dropped at
    // once if the object died); a type that is not found is not looked up again for 2 s; the full object scan for scopes runs at most
    // every 5 s. Before this, every miss re-scanned all ~250,000 Unity objects.
    static readonly System.Collections.Generic.Dictionary<System.IntPtr, (Il2CppSystem.Object obj, float at)> cache = new();

    public static Il2CppSystem.Object Resolve(Il2CppSystem.Type type)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        var key = type.Pointer;
        if (cache.TryGetValue(key, out var c) && now - c.at < 2f && (c.obj == null || c.obj.Pointer != System.IntPtr.Zero)) return c.obj;
        Il2CppSystem.Object found = null;
        foreach (var s in Scopes(false))
        {
            try { var con = s == null ? null : s.Container; Il2CppSystem.Object o = null; if (con != null && con.TryResolve(type, out o, null) && o != null) { found = o; break; } }
            catch { }
        }
        cache[key] = (found, now);
        return found;
    }

    public static bool TryGetService<T>(out T service, bool unused = false) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        service = Resolve(Il2CppType.Of<T>())?.TryCast<T>();
        return service != null;
    }

    static LifetimeScope[] Scopes(bool force)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        bool stale = force || now - scopesAt > 5f;
        if (!stale) foreach (var s in scopes) if (s == null) { stale = true; break; }
        if (!stale) return scopes;
        scopesAt = now;
        var found = new System.Collections.Generic.List<LifetimeScope>();
        foreach (var o in UnityEngine.Resources.FindObjectsOfTypeAll(Il2CppType.Of<LifetimeScope>()))
        {
            var s = o.TryCast<LifetimeScope>();
            if (s != null && s.gameObject.scene.IsValid()) found.Add(s);
        }
        // most specific scope first: scene, hangar, then project-wide
        found.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
        return scopes = found.ToArray();
    }

    static int Rank(LifetimeScope s)
    {
        var n = s.GetIl2CppType().Name;
        return n == "SceneLifetimeScope" ? 0 : n == "HangarLifetimeScope" ? 1 : n == "ProjectLifetimeScope" ? 3 : 2;
    }
}
