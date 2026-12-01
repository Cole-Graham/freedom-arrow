using Il2CppInterop.Runtime;
using Il2CppVContainer.Unity;

// BA build 27034064 (1 Dec 2026) removed Il2CppBrokenArrow.Shared.Ecs.Services.Session. Services now live in VContainer scopes
// (Project, Hangar, Scene, EntryPoint, Utility LifetimeScope). Same call shape as the old Session.TryGetService. Scopes are
// re-found at most once a second, or at once when a cached scope was destroyed (scene change).
internal static class GameServices
{
    static LifetimeScope[] scopes = System.Array.Empty<LifetimeScope>();
    static float scopesAt = -10f;

    public static Il2CppSystem.Object Resolve(Il2CppSystem.Type type)
    {
        for (int pass = 0; pass < 2; pass++)
            foreach (var s in Scopes(pass == 1))
            {
                try { var c = s == null ? null : s.Container; Il2CppSystem.Object o = null; if (c != null && c.TryResolve(type, out o, null) && o != null) return o; }
                catch { }
            }
        return null;
    }

    public static bool TryGetService<T>(out T service, bool unused = false) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        service = null;
        var type = Il2CppType.Of<T>();
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (var s in Scopes(pass == 1))
            {
                try
                {
                    if (s == null) continue;
                    var c = s.Container;
                    if (c == null) continue;
                    Il2CppSystem.Object o = null;
                    if (c.TryResolve(type, out o, null) && o != null)
                    {
                        service = o.TryCast<T>();
                        if (service != null) return true;
                    }
                }
                catch { }
            }
        }
        return false;
    }

    static LifetimeScope[] Scopes(bool force)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        bool stale = force || now - scopesAt > 1f;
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
