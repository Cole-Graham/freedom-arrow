using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard.CompactMode;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;
namespace FreedomArrow;

// Penetration type on the ammo cards (Lateralus 6 Dec 2026, thread Lateralus3: "Can we change HEAT weapons so their penetration says '###mm HEAT'
// instead of '###mm Explosive damage'?" / "just get rid of 'damage' ... just '### mm HEAT' is fine").
// The game writes the penetration value as "<pen> mm <InfoCardLocalization.TextAmmoHEAT>" for every round with ArmorTargeted HEAT (2), and that
// text is "Explosive damage" in English. Before each ammo card is filled (expanded card and compact card), this sets the text to "HEAT" (Chinese
// "破甲"). After an expanded card is filled, a round in the HE/HEAT split list (he-split.json: artillery, bombs, cruise missiles, which hit KE armour
// in FA) reads "HE" (Chinese "高爆") instead. Display only. Logs: install line, the first 3 relabels, first error then off.
static class AmmoTypeLabel
{
    static bool broken;static int logged;static string original;
    public static void Install(HarmonyLib.Harmony h)
    {
        var full=AccessTools.Method(typeof(AmmoInfoExpansionPanel),"Init")??throw new MissingMethodException("AmmoInfoExpansionPanel.Init");
        var compact=AccessTools.Method(typeof(UnitAmmoCompactInfo),"Init")??throw new MissingMethodException("UnitAmmoCompactInfo.Init");
        h.Patch(full,prefix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(Before)),postfix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(AfterFull)));
        h.Patch(compact,prefix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(Before)));
        MelonLogger.Msg("FREEDOM_ARROW_AMMO_TYPE_LABEL installed: AmmoInfoExpansionPanel.Init (prefix+postfix), UnitAmmoCompactInfo.Init (prefix); HEAT penetration reads 'HEAT', HE/HEAT split rounds 'HE'");
    }
    static string Heat=>HeliRangeCard.Chinese()?"破甲":"HEAT";
    static string He=>HeliRangeCard.Chinese()?"高爆":"HE";
    static void Before()
    {
        if(broken)return;
        try
        {
            string now=InfoCardLocalization.TextAmmoHEAT;
            if(now==Heat)return;
            original??=now;
            InfoCardLocalization.TextAmmoHEAT=Heat;
            if(logged++<3)MelonLogger.Msg($"FREEDOM_ARROW_AMMO_TYPE_LABEL penetration type '{now}' -> '{Heat}'");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_AMMO_TYPE_LABEL_FAILED: off, game text kept. "+e.Message);}
    }
    static void AfterFull(AmmoInfoExpansionPanel __instance,Ammunitions __1)
    {
        if(broken||__1==null||!Conquest.Prototype.IsHeSplitRound(__1.Id))return;
        try
        {
            string heat=" "+Heat;
            foreach(var item in __instance._activeStatisticItems)
            {
                var v=item?.ValueText;if(v==null||!v.text.EndsWith(heat))continue;
                v.text=v.text.Substring(0,v.text.Length-heat.Length)+" "+He;
                if(logged++<3)MelonLogger.Msg($"FREEDOM_ARROW_AMMO_TYPE_LABEL {__1.Name}: HE/HEAT split round, penetration reads '{v.text}'");
                return;
            }
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_AMMO_TYPE_LABEL_FAILED: off, game text kept. "+e.Message);}
    }
}
