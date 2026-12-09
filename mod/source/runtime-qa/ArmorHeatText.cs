using HarmonyLib;
using Il2CppBrokenArrow.Shared.Ecs.Localization;
using MelonLoader;
namespace FreedomArrow;
// Unit card armour tooltip "Anti-Explosive armor" -> "HEAT armor" (Lateralus 8 Dec 2026, thread 1568104480459722894: "can we change the wording of
// this tooltip to say "HEAT armor" instead of "Anti-Explosive Armor""). The text is the game's localization key ui_infocard_armor_heat. After the
// game loads a language (LocalizationService.LoadDefaultDictionary / ChangeLanguage) this writes the key into both of its dictionaries
// (_defaultDictionary, _currentDictionary) and refreshes the visible texts; a postfix on TryResolveSimpleKey answers the same key for any path that
// reads it there. Chinese game language: "破甲防护". Display only. Logs: install line, each dictionary write (first 5), first error then off.
static class ArmorHeatText
{
    const string Key="ui_infocard_armor_heat";
    static bool broken;static int logged;
    static string Text=>HeliRangeCard.Chinese()?"破甲防护":"HEAT armor";
    public static void Install(HarmonyLib.Harmony h)
    {
        var post=new HarmonyMethod(typeof(ArmorHeatText),nameof(AfterLoad));
        h.Patch(AccessTools.Method(typeof(LocalizationService),"LoadDefaultDictionary")??throw new MissingMethodException("LocalizationService.LoadDefaultDictionary"),postfix:post);
        h.Patch(AccessTools.Method(typeof(LocalizationService),nameof(LocalizationService.ChangeLanguage))??throw new MissingMethodException("LocalizationService.ChangeLanguage"),postfix:post);
        h.Patch(AccessTools.Method(typeof(LocalizationService),nameof(LocalizationService.TryResolveSimpleKey))??throw new MissingMethodException("LocalizationService.TryResolveSimpleKey"),
            postfix:new HarmonyMethod(typeof(ArmorHeatText),nameof(AfterResolve)));
        MelonLogger.Msg($"FREEDOM_ARROW_ARMOR_HEAT_TEXT installed: LocalizationService.LoadDefaultDictionary + ChangeLanguage (postfix, writes {Key}), TryResolveSimpleKey (postfix, that key only)");
        try{if(GameServices.TryGetService<LocalizationService>(out var loc,false)&&loc!=null)AfterLoad(loc);}catch{}   // language already loaded
    }
    static void AfterLoad(LocalizationService __instance)
    {
        if(broken||__instance==null)return;
        try
        {
            string t=Text;
            foreach(var d in new[]{__instance._defaultDictionary,__instance._currentDictionary})
                if(d!=null&&d.ContainsKey(Key)){var old=d[Key];if(old!=t){d[Key]=t;if(logged++<5)MelonLogger.Msg($"FREEDOM_ARROW_ARMOR_HEAT_TEXT {Key}: '{old}' -> '{t}'");}}
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_ARMOR_HEAT_TEXT_FAILED: off, game text kept. "+e.Message);}
    }
    static void AfterResolve(string key,ref string value,bool __result)
    {
        if(broken||!__result||key!=Key)return;
        try{value=Text;}catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_ARMOR_HEAT_TEXT_FAILED: off, game text kept. "+e.Message);}
    }
}
