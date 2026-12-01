using System;
using System.Linq;
using HarmonyLib;
using MelonLoader;

// Osama 1 Dec 11:3x ("end screen doesn't look right"): on BA 27034064 PlayerCard.Init gained an Il2CppSystem.Nullable<LobbyType>
// argument. The SteamAvatars add-on inside FlatIncomeMod still postfixes PlayerCard.Init; Il2CppInterop's native->managed trampoline
// for that argument throws (NullReferenceException in Buffer.Memmove) before any patch runs, so no score card is filled: empty
// friendly side and the prefab's "Player name" placeholder row. Another mod's hook on a game method with a Nullable argument
// is logged here (not removed: dev.8 removed working ones). Runs in the menu for the first 5 minutes, because add-ons install their hooks late.
static class NullableHookGuard
{
    // The certain part: SteamAvatars is loaded from FlatIncomeMod's resources after we start, so its TryPatch is caught when the
    // assembly loads and told to skip PlayerCard.Init (the end-screen score card). The Tick pass below is the fallback for others.
    static HarmonyLib.Harmony h;
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        h = harmony;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) Hook(a);
        AppDomain.CurrentDomain.AssemblyLoad += OnLoad;
    }
    static void OnLoad(object sender, AssemblyLoadEventArgs e) { Hook(e.LoadedAssembly); }
    static bool avatarsHooked;
    static void Hook(System.Reflection.Assembly a)
    {
        try
        {
            if (avatarsHooked || a.GetName().Name != "SteamAvatars") return;
            var m = a.GetType("SteamAvatars.Patches")?.GetMethod("TryPatch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (m == null) { MelonLogger.Warning("FREEDOM_ARROW_COMPAT SteamAvatars loaded but its TryPatch was not found; the end-screen guard is the 20 s pass only"); return; }
            h.Patch(m, prefix: new HarmonyMethod(typeof(NullableHookGuard), nameof(SkipBroken)));
            avatarsHooked = true; MelonLogger.Msg("FREEDOM_ARROW_COMPAT SteamAvatars: PlayerCard.Init hook will be skipped (end-screen score cards)");
        }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_COMPAT SteamAvatars guard: " + e.Message); }
    }
    static bool SkipBroken(Type t, string name) => !(t == typeof(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.PlayerCard) && (name == "Init" || name == "InitBot"));   // InitBot gained the same Nullable argument

    // Osama 1 Dec 11:4x ("are you sure every hook we have in the game has logging"): once, 60 s after start (all add-ons loaded), every
    // patched game method is logged with the mods that patch it, so a hook that silently failed to install shows up as missing here.
    static void Census(string ownId)
    {
        try
        {
            var rows = new System.Collections.Generic.List<string>(); var per = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var m in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
            {
                var info = HarmonyLib.Harmony.GetPatchInfo(m); if (info == null) continue;
                var owners = info.Owners.Select(o => o == ownId ? "FreedomArrow" : o).OrderBy(o => o).ToList();
                foreach (var o in owners) per[o] = per.GetValueOrDefault(o) + 1;
                bool nullable = m.GetParameters().Any(p => p.ParameterType.IsGenericType && p.ParameterType.GetGenericTypeDefinition().FullName == "Il2CppSystem.Nullable`1");
                rows.Add($"{m.DeclaringType?.Name}.{m.Name}({m.GetParameters().Length}) by {string.Join("+", owners)}{(nullable ? " NULLABLE" : "")}");
            }
            MelonLogger.Msg($"FREEDOM_ARROW_HOOK_CENSUS {rows.Count} patched methods; per mod: {string.Join(", ", per.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value))}");
            foreach (var r in rows.OrderBy(r => r)) MelonLogger.Msg("FREEDOM_ARROW_HOOK_CENSUS  " + r);
        }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_HOOK_CENSUS failed: " + e.Message); }
    }

    static float nextAt = 20f; static int passes; static readonly System.Collections.Generic.HashSet<string> said = new();
    internal static void Tick(string ownId)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (passes >= 15 || now < nextAt) return;
        nextAt = now + 20f; passes++;
        if (passes == 3) Census(ownId);
        try
        {
            foreach (var m in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
            {
                if (m.DeclaringType == null || !typeof(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase).IsAssignableFrom(m.DeclaringType)) continue;
                if (!m.GetParameters().Any(p => p.ParameterType.IsGenericType && p.ParameterType.GetGenericTypeDefinition().FullName == "Il2CppSystem.Nullable`1")) continue;
                var info = HarmonyLib.Harmony.GetPatchInfo(m); if (info == null) continue;
                string name = m.DeclaringType.Name + "." + m.Name;
                // dev.8 (1 Dec 12:24) unpatched these and so removed working hooks (our conquest ShootingSystem.WeaponForceFire shot count,
                // FlatIncomeMod's AlertsSystem.AddAlert plane alert): a Nullable argument alone does not break a hook. Log only; the one
                // proven break (SteamAvatars on PlayerCard.Init/InitBot) is skipped at install above.
                foreach (var owner in info.Owners.ToList())
                    if (said.Add(owner + " " + name)) MelonLogger.Msg($"FREEDOM_ARROW_COMPAT note: {(owner == ownId ? "FreedomArrow" : owner)} hooks {name}, which has a Nullable argument (left as is)");
            }
        }
        catch (Exception e) { if (said.Add("err")) MelonLogger.Warning("FREEDOM_ARROW_COMPAT nullable hook guard: " + e.Message); }
    }
}
