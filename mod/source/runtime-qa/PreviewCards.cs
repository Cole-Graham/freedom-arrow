using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Preview factions (Osama 24 Nov 2026 21:2x PST, thread 1567745029781454889: "for the BD and Eurocorp preview factions. I want people to go in and
// see the spec and look around. But I don't want people to click on it and see the stats"). Specs 23 Blue Dragon, 24 France and 25 Germany stay
// in the Armory; for their units the Armory info card (UnitInfoCard: stats, weapons, armour, abilities) is made invisible and click-through after
// it is filled (SetUnitStatistic, called by Init). Other units get the card back. test-spec.json {"show": true} and every dev build (Osama 25 Dec 2026, TestSpec.Why) show the cards. The unit set comes from the
// SpecializationAvailabilities rows this game loads (Runtime.cs), so new preview cards need no code change.
static class PreviewCards
{
    static readonly int[] Specs = { 23, 24, 25, 80, 90 };   // 80: United Kingdom (Preview), Osama 1 Dec 2026 (uk_preview_1201.py); 90: Italy (Preview), dev builds only (eurocorp_infantry_1224.py)
    static readonly HashSet<int> units = new();
    static bool logged, broken;
    internal static void Collect(JsonArray rows)
    {
        units.Clear();
        foreach (var row in rows)
            if (row?["SpecializationId"] is JsonNode s && System.Array.IndexOf(Specs, s.GetValue<int>()) >= 0 && row["UnitId"] is JsonNode u) units.Add(u.GetValue<int>());
        MelonLogger.Msg($"FREEDOM_ARROW_PREVIEW_CARDS: {units.Count} preview units in specs 23, 24, 25, 80, 90");
    }
    public static void Install(HarmonyLib.Harmony h, string root, string version)
    {
        if (TestSpec.Why(root, version) is string why) { MelonLogger.Msg($"FREEDOM_ARROW_PREVIEW_CARDS off: the preview stat cards show ({why})"); return; }
        var after = new HarmonyMethod(typeof(PreviewCards), nameof(After));
        // Not UnitInfoCard.Init (Osama 24 Nov 2026 21:5x, bugs thread 1573561286803980289: "why is every unit a KA-52 alligator"). Its first overload
        // takes Nullable<bool> isCompactMode by value; the Harmony trampoline for it threw NullReferenceException in Buffer.Memmove on every call
        // (his 21:49 log), so the game's in-battle unit card never filled in and showed the template (Ka-52 Aligator, 1500, "242 Bushmaster super
        // long name"). Same family as the SetMissileDead(ref SeekerComponent) crash: never patch methods with non-blittable struct parameters.
        // Refresh (Osama 24 Nov 2026 22:0x: "I still see the whole unit card on the right") is only Release + Init (1.2.2.1 0x55C1B0), so the first
        // click, which calls Init directly, never reached it. Init (0x559270) calls SetUnitStatistic(Units) (0x55F870) on every fill, first click and
        // Refresh alike; it takes one class parameter, so it is safe to patch.
        h.Patch(AccessTools.Method(typeof(UnitInfoCard), "SetUnitStatistic"), postfix: after);
        MelonLogger.Msg("FREEDOM_ARROW_PREVIEW_CARDS installed: Armory stat card hidden for units of specs 23, 24, 25, 80, 90 (unit list read at database load)");
    }
    static void After(UnitInfoCard __instance, Units __0)
    {
        if (broken || __instance == null) return;
        try
        {
            bool hide = __0 != null && units.Contains(__0.Id);
            var go = __instance.gameObject;
            var group = go.GetComponent<CanvasGroup>();
            if (group == null) { if (!hide) return; group = go.AddComponent<CanvasGroup>(); }
            group.alpha = hide ? 0f : 1f; group.interactable = !hide; group.blocksRaycasts = !hide;
            if (hide && !logged) { logged = true; MelonLogger.Msg($"FREEDOM_ARROW_PREVIEW_CARDS stat card hidden for preview unit {__0.Id}"); }
        }
        catch (Exception e) { broken = true; MelonLogger.Error("FREEDOM_ARROW_PREVIEW_CARDS_FAILED: native card kept. " + e.Message); }
    }
}
