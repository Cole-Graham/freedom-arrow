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
// Lateralus 6 Dec 15:5x ("ok queue it", sheet ammo_class_1206): every HE round (he-split.json "rounds") reads "HE" on the expanded and the compact
// card, and the expanded card hides its ammo type icon (the orange HEAT icon; Init picks it from ArmorTargeted, display only). Hybrid rounds
// (he-split.json "hybrid") keep "### mm HEAT" and get an "Infantry Damage" line (Chinese "对步兵伤害") directly above "Damage" on the expanded card
// only (Lateralus: "on the simple version ... just show the HEAT damage stat"). The line comes from the panel's own SetStatisticLine, so the
// panel's pool and Release handle it. The icon is shown again before the next Init on the same panel (pooled panels).
static class AmmoTypeLabel
{
    static bool broken;static int logged,hybridLogged;static string original;
    static readonly HashSet<IntPtr> hiddenIcon=new();
    public static void Install(HarmonyLib.Harmony h)
    {
        var full=AccessTools.Method(typeof(AmmoInfoExpansionPanel),"Init")??throw new MissingMethodException("AmmoInfoExpansionPanel.Init");
        var compact=AccessTools.Method(typeof(UnitAmmoCompactInfo),"Init")??throw new MissingMethodException("UnitAmmoCompactInfo.Init");
        h.Patch(full,prefix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(BeforeFull)),postfix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(AfterFull)));
        h.Patch(compact,prefix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(Before)),postfix:new HarmonyMethod(typeof(AmmoTypeLabel),nameof(AfterCompact)));
        MelonLogger.Msg("FREEDOM_ARROW_AMMO_TYPE_LABEL installed: AmmoInfoExpansionPanel.Init (prefix+postfix), UnitAmmoCompactInfo.Init (prefix+postfix), Arsenal/unit cards only; HEAT penetration reads 'HEAT', HE rounds 'HE' without the type icon, hybrid rounds get 'Infantry Damage'");
    }
    static string Heat=>HeliRangeCard.Chinese()?"破甲":"HEAT";
    static string He=>HeliRangeCard.Chinese()?"高爆":"HE";
    static string InfantryDamage=>HeliRangeCard.Chinese()?"对步兵伤害":"Infantry Damage";
    static void BeforeFull(AmmoInfoExpansionPanel __instance)
    {
        Before();
        if(broken||__instance==null)return;
        try{if(hiddenIcon.Remove(__instance.Pointer))__instance._ammoTypeIcon?.gameObject.SetActive(true);}
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_AMMO_TYPE_LABEL_FAILED: off, game text kept. "+e.Message);}
    }
    static bool Relabel(Il2CppTMPro.TextMeshProUGUI v)
    {
        string heat=" "+Heat;
        if(v==null||!v.text.EndsWith(heat))return false;
        v.text=v.text.Substring(0,v.text.Length-heat.Length)+" "+He;return true;
    }
    static void AfterCompact(UnitAmmoCompactInfo __instance,Ammunitions __1)
    {
        if(broken||__1==null||!Conquest.Prototype.IsHeSplitRound(__1.Id))return;
        try{if(Relabel(__instance._penetration)&&logged++<3)MelonLogger.Msg($"FREEDOM_ARROW_AMMO_TYPE_LABEL {__1.Name}: compact card penetration reads '{__instance._penetration.text}'");}
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_AMMO_TYPE_LABEL_FAILED: off, game text kept. "+e.Message);}
    }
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
        if(broken||__1==null)return;
        try
        {
            if(Conquest.Prototype.IsHeSplitRound(__1.Id))
            {
                foreach(var item in __instance._activeStatisticItems)
                    if(Relabel(item?.ValueText))
                    {
                        if(logged++<3)MelonLogger.Msg($"FREEDOM_ARROW_AMMO_TYPE_LABEL {__1.Name}: HE round, penetration reads '{item.ValueText.text}', type icon hidden");
                        break;
                    }
                var icon=__instance._ammoTypeIcon;
                if(icon!=null&&icon.gameObject.activeSelf){icon.gameObject.SetActive(false);hiddenIcon.Add(__instance.Pointer);}
                return;
            }
            if(!Conquest.Prototype.TryHybrid(__1.Id,out _,out float infantryDamage))return;
            string damageTitle=InfoCardLocalization.TextAmmoDamage;
            StatisticItem damage=null;
            foreach(var item in __instance._activeStatisticItems)
                if(item?.TitleText!=null&&item.TitleText.text==damageTitle){damage=item;break;}
            if(damage==null){if(hybridLogged++<3)MelonLogger.Warning($"FREEDOM_ARROW_AMMO_TYPE_LABEL {__1.Name}: no '{damageTitle}' line, Infantry Damage not shown");return;}
            string value=Math.Abs(infantryDamage-__1.Damage)<0.0005f?damage.ValueText.text:infantryDamage.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
            int count=__instance._activeStatisticItems.Count;
            __instance.SetStatisticLine(InfantryDamage,value,-1,null,null);
            if(__instance._activeStatisticItems.Count!=count+1)throw new InvalidOperationException("SetStatisticLine did not add one line");
            var line=__instance._activeStatisticItems[__instance._activeStatisticItems.Count-1];
            line.Transform.SetSiblingIndex(damage.Transform.GetSiblingIndex());
            if(hybridLogged++<3)MelonLogger.Msg($"FREEDOM_ARROW_AMMO_TYPE_LABEL {__1.Name}: hybrid round, '{InfantryDamage}' {value} above '{damageTitle}'");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_AMMO_TYPE_LABEL_FAILED: off, game text kept. "+e.Message);}
    }
}
