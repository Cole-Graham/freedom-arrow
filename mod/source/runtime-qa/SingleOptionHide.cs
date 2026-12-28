using System;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using MelonLoader;
namespace FreedomArrow;
// Osama, 27 December 2026 22:37: "for customization options that only have 1 option in a category such as the VU-T10 'side weapon emplacements' just remove the
// options", "for all units". The unit card in the Armory lists a category (Modifications row) even when it has one option, so there is nothing to choose.
// UnitInfoCard.SetModifications fills UnitModificationsPanel; after it, the button of every category with fewer than two options is switched off, and the whole
// panel when no button is left, as the game does for a unit without categories.
// The rows stay in the data on purpose. The option still gives the unit its turret, armor and engine, its cost is part of the card price, and saved decks store
// the numbers of their options (a missing option makes the game repair and save the deck again).
static class SingleOptionHide
{
    static bool broken,logged;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(UnitInfoCard),"SetModifications")??throw new MissingMethodException("UnitInfoCard.SetModifications"),
            postfix:new HarmonyMethod(typeof(SingleOptionHide),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_SINGLE_OPTION_HIDE installed: card categories with one option are not shown");
    }
    static void After(UnitInfoCard __instance)
    {
        if(broken||__instance==null)return;
        try
        {
            var panel=__instance._unitModifications;var buttons=panel==null?null:panel._activeButtons;
            if(buttons==null||buttons.Count==0)return;
            int shown=0,hidden=0;
            for(int i=0;i<buttons.Count;i++)
            {
                var b=buttons[i];var options=b==null?null:b.Modification?.Options;
                if(options==null||options.Count>=2){shown++;continue;}
                if(b.gameObject.activeSelf)b.gameObject.SetActive(false);   // the pool switches it on again for the next unit
                hidden++;
            }
            if(hidden>0&&shown==0&&panel.gameObject.activeSelf)panel.gameObject.SetActive(false);
            if(hidden>0&&!logged){logged=true;MelonLogger.Msg($"FREEDOM_ARROW_SINGLE_OPTION_HIDE first card: {hidden} hidden, {shown} shown");}
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_SINGLE_OPTION_HIDE_FAILED: every category is shown. "+e.Message);}
    }
}
