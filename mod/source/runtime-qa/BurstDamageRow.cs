using System;
using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
namespace FreedomArrow;
// "Burst Damage" ammo line (Lateralus 8 Dec 2026, thread Lateralus UI: "add a "Burst Damage" stat to intercept-capable SPAAGs and the LY-1,
// below the normal "Damage per second" stat. It should be the total damage output over an entire burst ... how many SEAD missiles a SPAAG is
// capable of killing in one burst").
// Weapons: the SPAAG list in spaag-weapons.json "weapons" (the intercept-capable SPAAG guns, JRVG-1 and the LY-1 laser; SpaagWeapons.Listed).
// Value: ammo Damage x shots per burst (ShotsPerBurstMin..Max), the same ammo Damage the card's "Damage per second" uses
// (WeaponHelper.DamagePerSecond = RateOfFireSecond x Ammunitions.Damage, read from AmmoInfoExpansionPanel.SetMainAmmoStats). Every interceptable
// projectile has projectile-health.json HP (5), so 5.4 x 4 = 21.6 on the LY-1 reads as 4 missiles.
// Placed in an AmmoInfoExpansionPanel.Init postfix, after Init has put Dispersion/Guidance in by position, so no other line moves.
// Display only. Logs: install line with the patched method, the first 5 lines added, the first error (then off).
static class BurstDamageRow
{
    static bool broken;static int logged;
    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(AmmoInfoExpansionPanel),"Init")??throw new MissingMethodException("AmmoInfoExpansionPanel.Init");
        h.Patch(m,postfix:new HarmonyMethod(typeof(BurstDamageRow),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_BURST_DAMAGE installed: AmmoInfoExpansionPanel.Init (postfix, card only); 'Burst Damage' under 'Damage per second' for SPAAG-list weapons");
    }
    static void After(AmmoInfoExpansionPanel __instance,Weapons __0,Ammunitions __1)
    {
        if(broken||__instance==null||__0==null||__1==null||!SpaagWeapons.Listed(__0.Id))return;
        try
        {
            if(!(__1.Damage>0)||__0.ShotsPerBurstMax<1)return;
            string dps=InfoCardLocalization.TextAmmoDamagePerSecond;var items=__instance._activeStatisticItems;
            if(string.IsNullOrEmpty(dps)||items==null)return;
            int at=-1;
            for(int i=0;i<items.Count;i++){var t=items[i]?.TitleText;if(t!=null&&t.text==dps&&items[i].gameObject.activeSelf){at=items[i].transform.GetSiblingIndex()+1;break;}}
            if(at<0)return;
            int lo=Math.Max(1,__0.ShotsPerBurstMin),hi=Math.Max(lo,__0.ShotsPerBurstMax);
            float a=__1.Damage*lo,b=__1.Damage*hi;
            string value=lo==hi?$"{a:0.##}":$"{a:0.##}–{b:0.##}";
            __instance.SetStatisticLine(HeliRangeCard.Chinese()?"单轮连射伤害":"Burst Damage",value,at,null,null);
            if(logged++<5)MelonLogger.Msg($"FREEDOM_ARROW_BURST_DAMAGE {__0.Name} / {__1.Name}: {__1.Damage:0.##} x {lo}{(lo==hi?"":"-"+hi)} shots = {value}");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_BURST_DAMAGE_FAILED: line off for this session. "+e.Message);}
    }
}
