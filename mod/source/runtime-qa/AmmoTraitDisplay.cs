using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard.CompactMode;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;
using TraitList = Il2CppSystem.Collections.Generic.List<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard.UnitTraitItem>;

namespace FreedomArrow;

// Lateralus, 15 Dec. Override by ammunition ID only. Keep the game's computed property
// and the shared ammunition object intact, including while the player inspects a card.
static class AmmoTraitDisplay
{
    static readonly HashSet<int> HideTopAttack = new() { 2014237 }; // QN-202
    const string Tag = "FREEDOM_ARROW_AMMO_TRAIT";
    const string Detail = "AmmoInfoExpansionPanel.SetAmmoTraits";
    const string Compact = "UnitAmmoCompactInfo.SetAmmoTraits";
    static bool detailOff, compactOff;
    static int detailLogs, compactLogs;

    public static void Install(HarmonyLib.Harmony h)
    {
        Patch(h, typeof(AmmoInfoExpansionPanel), Detail, nameof(AfterDetail));
        Patch(h, typeof(UnitAmmoCompactInfo), Compact, nameof(AfterCompact));
    }

    static void Patch(HarmonyLib.Harmony h, Type panel, string method, string handler)
    {
        try
        {
            var target = AccessTools.Method(panel, "SetAmmoTraits") ?? throw new MissingMethodException(method);
            h.Patch(target, postfix: new HarmonyMethod(typeof(AmmoTraitDisplay), handler));
            MelonLogger.Msg($"{Tag} installed {method} postfix");
        }
        catch (Exception e) { MelonLogger.Error($"{Tag} failed to install {method}: {e.Message}"); }
    }

    static void AfterDetail(Ammunitions __0, TraitList __1)
    {
        if (detailOff) return;
        try
        {
            if (__0 == null || !HideTopAttack.Contains(__0.Id)) return;
            Hide(__1, UnitInfoCard.InfocardConfig.TopAttack, Detail, __0.Id, ref detailLogs);
        }
        catch (Exception e) { detailOff = true; MelonLogger.Error($"{Tag} disabled {Detail}: {e.Message}"); }
    }

    static void AfterCompact(UnitAmmoCompactInfo __instance, Ammunitions __0)
    {
        if (compactOff) return;
        try
        {
            if (__0 == null || !HideTopAttack.Contains(__0.Id)) return;
            Hide(__instance._activeAmmoTraitItems, UnitInfoCard.InfocardConfig.TopAttackTrait, Compact, __0.Id, ref compactLogs);
        }
        catch (Exception e) { compactOff = true; MelonLogger.Error($"{Tag} disabled {Compact}: {e.Message}"); }
    }

    // Both pools reactivate the item on checkout (27085931, OnGetItem/OnGetTraitItem).
    // Keep the entry in the list so the game can release it along with the other icons.
    static void Hide(TraitList items, UnityEngine.Sprite target, string method, int id, ref int logs)
    {
        if (target == null) throw new InvalidOperationException("Missing top attack sprite");
        for (int i = 0; i < items.Count; ++i)
        {
            var item = items[i];
            var sprite = item?.Icon?.sprite;
            if (sprite == null || sprite.Pointer != target.Pointer) continue;
            item.gameObject.SetActive(false);
            if (logs < 3) { ++logs; MelonLogger.Msg($"{Tag} {method} hid top attack for ammo {id}"); }
            return;
        }
        if (logs < 3) { ++logs; MelonLogger.Msg($"{Tag} {method} no top attack icon for ammo {id}"); }
    }
}
