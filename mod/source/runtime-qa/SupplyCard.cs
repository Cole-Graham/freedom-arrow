using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using MelonLoader;
using Il2CppBrokenArrow.DataBase.Models;

namespace FreedomArrow;
// Lateralus 3 Dec 2026 17:2x: "can we make the unit card abilities still read the starting capacity ... divide the number by 2 before
// displaying it" and "adjust the tooltip to say 250/500, 400/800, 800/1600". IFV-style supply rows hold the doubled capacity
// (AbilitiesJson.ResupplyPoints, 0.9.11 00e02be8) and units spawn at half of it (conquest/SupplyStart.cs). The card's supply ability
// number comes from Units.ActiveAbilities.ResupplyPoints inside UnitInfoCard.SetUnitAbilities, so the prefix shows half by lowering
// that value for the duration of the call and the postfix puts it back (the call is synchronous on the main thread). The postfix then
// rewrites that ability's tooltip number as "start/capacity". FREEDOM_ARROW_SUPPLY_CARD logs the first rewrites.
static class SupplyCard
{
    static bool broken;static int logged;
    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(UnitInfoCard),"SetUnitAbilities")??throw new MissingMethodException("UnitInfoCard.SetUnitAbilities");
        h.Patch(m,prefix:new HarmonyMethod(typeof(SupplyCard),nameof(Before)),postfix:new HarmonyMethod(typeof(SupplyCard),nameof(After)),
            finalizer:new HarmonyMethod(typeof(SupplyCard),nameof(Restore)));
        MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_CARD installed: IFV-style supply shows the starting amount, tooltip start/capacity");
    }
    static void Log(string s){if(logged++<20)MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_CARD "+s);}
    public static void Before(Units __0,out int __state)
    {
        __state=0;
        if(broken)return;
        try
        {
            var a=__0?.ActiveAbilities;
            if(a==null||!a.IsResupplyAbility||a.ResupplyPoints<=0)return;
            __state=a.ResupplyPoints;a.ResupplyPoints=(int)MathF.Round(__state*0.5f);
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_CARD_FAILED: card shows the capacity. "+e.Message);}
    }
    public static void After(UnitInfoCard __instance,Units __0,int __state)
    {
        if(__state<=0)return;
        int full=__state,start=(int)MathF.Round(full*0.5f);
        try
        {
            // dev.6 (Lateralus 3 Dec 18:1x screenshot: tooltip still "250 kg"): the item was matched by its number text, but the card shows the
            // supply in tonnes ("0.25t"), so no item matched. Now the supply item is found by its tooltip: the resupply title and "<start> kg".
            string label=InfoCardLocalization.TextAbilityResupply??"";
            var num=new Regex($@"(?<![\d/.,]){start}(\s*kg)");
            bool done=false;
            foreach(var item in __instance.GetComponentsInChildren<UnitStatisticItem>(true))
            {
                var tip=item?._uiTooltip;if(tip==null)continue;
                var data=tip.Data;string title=data.TitleLocKey??"",body=data.TextLocKey??"";
                if(label.Length>0&&!title.Contains(label)&&!body.Contains(label))continue;
                if(!num.IsMatch(body))continue;
                string before=body;
                body=num.Replace(body,$"{start}/{full}$1",1);
                data.TextLocKey=body;tip.Data=data;done=true;
                Log($"{__0.HUDName}: card '{item._text?.text}', tooltip '{before.Replace("\n"," | ")}' -> '{body.Replace("\n"," | ")}' (title '{title}')");
            }
            if(!done)
            {
                // say what the card's tooltips hold, so a failed match shows why
                var seen=new List<string>();
                foreach(var item in __instance.GetComponentsInChildren<UnitStatisticItem>(true)){var tp=item?._uiTooltip;if(tp==null)continue;var d=tp.Data;seen.Add($"'{item._text?.text}': '{d.TitleLocKey}' / '{(d.TextLocKey??"").Replace("\n"," | ")}'");}
                Log($"{__0.HUDName}: start {start}, capacity {full}; no tooltip with '{start} kg' (label '{label}'). Items: {string.Join("; ",seen.Take(12))}");
            }
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_CARD_FAILED: tooltip unchanged. "+e.Message);}
    }
    // A finalizer runs even when SetUnitAbilities throws, so the shared ability row never stays halved.
    public static Exception Restore(Exception __exception,Units __0,int __state)
    {
        if(__state>0)
            try{var a=__0?.ActiveAbilities;if(a!=null)a.ResupplyPoints=__state;}
            catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_CARD_FAILED: could not restore ResupplyPoints. "+e.Message);}
        return __exception;
    }
}
