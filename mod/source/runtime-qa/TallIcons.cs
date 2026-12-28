using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD.Models;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace FreedomArrow;

// Tripod weapon icons may be higher than the normal 234 x 90 picture (Lateralus 28 Dec 2026: "weapon icons with tripod mounts might need a custom
// standard, and I think we should allow them to violate the normal rules for the height of the weapon icon"). Sizes read from the game's prefabs:
// - Weapon list (WeaponListButton): the box is 84 x 32 in a row of 72; the count line above it is empty for a single weapon. A tall picture keeps the
//   width and the lower edge, and its box grows upward. The row and the name do not move (a scale is not part of the layout).
// - Battle panel (HUDWeaponInfo): the box is 104 x 40 at the top edge of the panel, so there is no room. The picture keeps its proportions and is narrower.
// Both hooks run for every unit; a normal picture gets the game's own values back, because the game reuses the buttons.
// Logs: install lines with the methods, the first 3 tall pictures of each list, first error then off.
static class TallIcons
{
    static bool failed;static int listLogs,hudLogs;
    public static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(WeaponListButton),nameof(WeaponListButton.Init))??throw new MissingMethodException("WeaponListButton.Init"),
                postfix:new HarmonyMethod(typeof(TallIcons),nameof(ListAfter)));
            h.Patch(AccessTools.Method(typeof(HUDWeaponInfo),nameof(HUDWeaponInfo.Init))??throw new MissingMethodException("HUDWeaponInfo.Init"),
                postfix:new HarmonyMethod(typeof(TallIcons),nameof(HudAfter)));
            MelonLogger.Msg("FA_TALL_ICONS installed: WeaponListButton.Init, HUDWeaponInfo.Init (postfix, pictures only)");
        }
        catch(Exception e){failed=true;MelonLogger.Error("FA_TALL_ICONS not installed: "+e.Message);}
    }
    static void ListAfter(WeaponListButton __instance)
    {
        if(failed)return;
        try
        {
            var name=__instance.Weapon?.HUDIcon;float tall=ChinaUi.Tall(name);
            if(!Box(__instance._weaponFillIcon,tall)|!Box(__instance._weaponOutlineIcon,tall))return;
            LayoutRebuilder.MarkLayoutForRebuild(__instance.transform.Cast<RectTransform>());
            if(tall>1&&listLogs++<3)MelonLogger.Msg($"FA_TALL_ICONS weapon list {name}: box height x{tall:0.00}");
        }
        catch(Exception e){Off(e);}
    }
    // True when the box changed.
    static bool Box(Image image,float tall)
    {
        if(image==null)return false;
        var r=image.rectTransform;
        if(Mathf.Approximately(r.localScale.y,tall))return false;
        image.preserveAspect=tall==1;
        r.pivot=new Vector2(.5f,tall==1?.5f:0);
        r.localScale=new Vector3(1,tall,1);
        return true;
    }
    static void HudAfter(HUDWeaponInfo __instance,WeaponInfoUpdateModel weaponModel)
    {
        if(failed)return;
        try
        {
            var image=__instance._weaponImage;if(image==null)return;
            var name=weaponModel?.Info?.HUDIcon;bool tall=ChinaUi.Tall(name)>1;
            if(image.preserveAspect!=tall)image.preserveAspect=tall;
            if(tall&&hudLogs++<3)MelonLogger.Msg($"FA_TALL_ICONS battle panel {name}: keeps its proportions");
        }
        catch(Exception e){Off(e);}
    }
    static void Off(Exception e){failed=true;MelonLogger.Error("FA_TALL_ICONS off: "+e.Message);}
}
