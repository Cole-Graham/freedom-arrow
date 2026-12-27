using System.Globalization;
using System.Text.Json;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.Infantry.Components;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppDefaultEcs;
using MelonLoader;

namespace FreedomArrow;

// Separate base damage against infantry for listed infantry launcher rounds (Lateralus 26 Dec 2026, thread 1568104480459722894: "I want to bring that
// back JUST for infantry launchers"; "go and include my values"). The idea and the card line come from his 0.9.11-dev.32 (e8d8bec4, HeSplit.cs and
// AmmoTypeLabel.cs), without its hidden 20 mm penetration: only the damage differs.
// UserData/FreedomArrow/infantry-damage.json, built by tools/pla-specs/lateralus/launcher_damage_1226.py: {"rounds": {ammo id: {"damage": x}}}.
// Ammunitions.Damage is the value against everything else.
// 1. Battle: postfix on BattleSystemHelpers.CalculateHitDamage, before the postfixes that add cover or read the final damage. Listed round and a target
//    with InfantryUnitComponent: result x (infantry damage / Damage). Blast falloff, penetration, armour and cover stay the game's. The game calls this
//    method for direct hits, blast, soldiers in buildings and for the choice of round and target, so an SPG-9 also picks its HE round against infantry.
// 2. Card: postfix on AmmoInfoExpansionPanel.Init (detailed card only): an "Infantry Damage" line directly above "Damage". No line when both are equal
//    (Lateralus: "simply doesn't show up on the card").
// Logs: one install line per part with the patched method, the first 5 changed results and card lines, the first error per part, then that part is off.
static class InfantryDamage
{
    const string Tag = "FREEDOM_ARROW_INFANTRY_DAMAGE", Battle = "BattleSystemHelpers.CalculateHitDamage", Card = "AmmoInfoExpansionPanel.Init";
    static Dictionary<int, float> rounds = new();   // filled once at install, read-only after
    static volatile bool battleOff;
    static bool cardOff;
    static int battleLogged, cardLogged;

    public static void Install(HarmonyLib.Harmony h, string root)
    {
        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "infantry-damage.json"))))
            rounds = doc.RootElement.GetProperty("rounds").EnumerateObject()
                .ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture), p => p.Value.GetProperty("damage").GetSingle());
        if (rounds.Values.Any(d => !(d > 0))) throw new InvalidDataException("infantry-damage.json: damage must be above 0");
        try
        {
            var m = AccessTools.Method(typeof(BattleSystemHelpers), "CalculateHitDamage") ?? throw new MissingMethodException(Battle);
            h.Patch(m, postfix: new HarmonyMethod(typeof(InfantryDamage), nameof(AfterHit)) { priority = Priority.VeryHigh });
            MelonLogger.Msg($"{Tag} installed: {Battle} (postfix, runs for every hit and shot score; acts only on {rounds.Count} launcher rounds against infantry)");
        }
        catch (Exception e) { battleOff = true; MelonLogger.Error($"{Tag}_FAILED: {Battle} not patched, infantry takes the normal damage. {e.Message}"); }
        try
        {
            var m = AccessTools.Method(typeof(AmmoInfoExpansionPanel), "Init") ?? throw new MissingMethodException(Card);
            h.Patch(m, postfix: new HarmonyMethod(typeof(InfantryDamage), nameof(AfterCard)));
            MelonLogger.Msg($"{Tag} installed: {Card} (postfix, detailed ammo card only)");
        }
        catch (Exception e) { cardOff = true; MelonLogger.Error($"{Tag}_FAILED: {Card} not patched, no Infantry Damage line. {e.Message}"); }
    }

    static void AfterHit(Entity __0, Ammunitions __2, ref float __result)
    {
        if (battleOff || !Runtime.IsApplied || __2 == null || __result <= 0 || !rounds.TryGetValue(__2.Id, out float infantry)) return;
        try
        {
            float normal = __2.Damage;
            if (normal <= 0 || infantry == normal || !__0.IsAlive || !__0.Has<InfantryUnitComponent>()) return;
            float before = __result;
            __result = before * infantry / normal;
            if (battleLogged < 5 && Interlocked.Increment(ref battleLogged) <= 5)
                MelonLogger.Msg($"{Tag} {__2.Name} against infantry: {before:0.###} -> {__result:0.###} (base {normal:0.##} -> {infantry:0.##})");
        }
        catch (Exception e) { battleOff = true; MelonLogger.Error($"{Tag}_FAILED: battle part off, infantry takes the normal damage for this session. {e.Message}"); }
    }

    static void AfterCard(AmmoInfoExpansionPanel __instance, Ammunitions __1)
    {
        if (cardOff || !Runtime.IsApplied || __instance == null || __1 == null || !rounds.TryGetValue(__1.Id, out float infantry) || infantry == __1.Damage) return;
        try
        {
            string title = InfoCardLocalization.TextAmmoDamage; var items = __instance._activeStatisticItems;
            if (string.IsNullOrEmpty(title) || items == null) return;
            StatisticItem damage = null;
            for (int i = 0; i < items.Count && damage == null; i++)
                if (items[i]?.TitleText != null && items[i].gameObject.activeSelf && items[i].TitleText.text == title) damage = items[i];
            if (damage == null) { if (cardLogged++ < 5) MelonLogger.Warning($"{Tag} {__1.Name}: no '{title}' line on the card, Infantry Damage not shown"); return; }
            string name = HeliRangeCard.Chinese() ? "对步兵伤害" : "Infantry Damage", value = infantry.ToString("0.##", CultureInfo.InvariantCulture);
            __instance.SetStatisticLine(name, value, -1, null, null);   // the panel's own pool puts the new line last
            items = __instance._activeStatisticItems;
            items[items.Count - 1].transform.SetSiblingIndex(damage.transform.GetSiblingIndex());
            if (cardLogged++ < 5) MelonLogger.Msg($"{Tag} card {__1.Name}: '{name}' {value} above '{title}' {damage.ValueText?.text}");
        }
        catch (Exception e) { cardOff = true; MelonLogger.Error($"{Tag}_FAILED: card line off for this session. {e.Message}"); }
    }
}
