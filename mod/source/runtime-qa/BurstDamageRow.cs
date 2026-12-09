using System;
using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
namespace FreedomArrow;
// "Interceptions/Burst" ammo line (first queued as "Burst Damage") (Lateralus 8 Dec 2026, thread Lateralus UI: "add a "Burst Damage" stat to intercept-capable SPAAGs and the LY-1,
// below the normal "Damage per second" stat. It should be the total damage output over an entire burst ... how many SEAD missiles a SPAAG is
// capable of killing in one burst").
// Weapons: the SPAAG list in spaag-weapons.json "weapons" (the intercept-capable SPAAG guns, JRVG-1 and the LY-1 laser; SpaagWeapons.Listed).
// Lateralus 8 Dec 20:5x: 'Change the stat to simply be "Interceptions/Burst" and forget showing the damage all together.'
// Value: missiles one burst can kill if every round hits = floor(shots per burst / ceil(missile HP / ammo Damage)); missile HP is
// projectile-health.json (5; vanilla 1), ammo Damage is the value the card's "Damage per second" uses (RateOfFireSecond x Ammunitions.Damage).
// A range when ShotsPerBurstMin and Max differ. No line when the weapon fires one shot per burst or the burst kills no missile
// (Lateralus 8 Dec 21:1x: "just don't show the stat on ammo that doesn't intercept or doesn't have multiple shots per burst"; so not the JRVG-1). E.g. LY-1 5.4 x 4 pulses = 4; 2A38M 4.0 x 7 = 3 (2 hits per missile).
// Placed in an AmmoInfoExpansionPanel.Init postfix, after Init has put Dispersion/Guidance in by position, so no other line moves.
// Display only. Logs: install line with the patched method, the first 5 lines added, the first error (then off).
static class BurstDamageRow
{
    static bool broken;static int logged;
    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(AmmoInfoExpansionPanel),"Init")??throw new MissingMethodException("AmmoInfoExpansionPanel.Init");
        h.Patch(m,postfix:new HarmonyMethod(typeof(BurstDamageRow),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_BURST_DAMAGE installed: AmmoInfoExpansionPanel.Init (postfix, card only); 'Interceptions/Burst' under 'Damage per second' for SPAAG-list weapons");
    }
    static void After(AmmoInfoExpansionPanel __instance,Weapons __0,Ammunitions __1)
    {
        if(broken||__instance==null||__0==null||__1==null||!SpaagWeapons.Listed(__0.Id))return;
        try
        {
            if(!(__1.Damage>0)||__0.ShotsPerBurstMax<2)return;   // one shot per burst: no line (JRVG-1)
            string dps=InfoCardLocalization.TextAmmoDamagePerSecond;var items=__instance._activeStatisticItems;
            if(string.IsNullOrEmpty(dps)||items==null)return;
            int at=-1;
            for(int i=0;i<items.Count;i++){var t=items[i]?.TitleText;if(t!=null&&t.text==dps&&items[i].gameObject.activeSelf){at=items[i].transform.GetSiblingIndex()+1;break;}}
            if(at<0)return;
            int lo=Math.Max(1,__0.ShotsPerBurstMin),hi=Math.Max(lo,__0.ShotsPerBurstMax);
            float hp=ProjectileHealth.Hp;int per=Math.Max(1,(int)MathF.Ceiling(hp/__1.Damage-1e-4f));
            int a=lo/per,b=hi/per;
            if(b<1)return;   // the round cannot kill a missile in one burst: no line
            string value=a==b?$"{a}":$"{a}–{b}";
            __instance.SetStatisticLine(HeliRangeCard.Chinese()?"每轮拦截数":"Interceptions/Burst",value,at,null,null);
            if(logged++<5)MelonLogger.Msg($"FREEDOM_ARROW_BURST_DAMAGE {__0.Name} / {__1.Name}: {hp:0.##} HP / {__1.Damage:0.##} dmg = {per} hits per missile, {lo}{(lo==hi?"":"-"+hi)} shots = {value} interceptions");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_BURST_DAMAGE_FAILED: line off for this session. "+e.Message);}
    }
}
