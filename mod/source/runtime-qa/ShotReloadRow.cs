using System;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// "Shot Reload" weapon line (Lateralus 7 Dec 2026, thread Lateralus: groups "A-E / no infantry ATGM teams / queue it").
// The card's "Reload time" is the magazine reload (MagazineReloadTimeMin/Max); Patriot-type launchers hold every missile in one magazine, so it
// reads 0. The time between two missiles is TimeBetweenBurstsMin/Max when each burst is one shot. This postfix on UnitInfoCard.
// OnWeaponButtonSelected adds "Shot Reload  a–b sec" under "Reload time" for: missile, cruise/ballistic and MLRS/mortar weapons
// (WeaponType 80-83, 86-89, 112, 113), one shot per burst, more than one shot in the magazine, time between shots above 0,
// on vehicles, helicopters and planes (not infantry, Units.Type 8). Display only.
// Logs: install line with the patched method, the first 5 rows added, first error then off.
static class ShotReloadRow
{
    static readonly int[] Types={80,81,82,83,86,87,88,89,112,113};
    static bool broken;static int logged;
    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(UnitInfoCard),"OnWeaponButtonSelected")??throw new MissingMethodException("UnitInfoCard.OnWeaponButtonSelected");
        h.Patch(m,postfix:new HarmonyMethod(typeof(ShotReloadRow),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_SHOT_RELOAD installed: UnitInfoCard.OnWeaponButtonSelected (postfix, card only); 'Shot Reload' line for missile/rocket weapons");
    }
    static void After(UnitInfoCard __instance,GameObject __0)
    {
        if(broken||__instance==null||__0==null)return;
        try
        {
            var unit=__instance._unit;if(unit==null||(int)unit.Type==8)return;
            WeaponListButton sel=null;var btns=__instance._activeWeaponListButtons;
            if(btns!=null)for(int i=0;i<btns.Count;i++){var b=btns[i];if(b==null)continue;if(b.gameObject.Pointer==__0.Pointer||(b.Button!=null&&b.Button.gameObject.Pointer==__0.Pointer)){sel=b;break;}}
            if(sel==null)sel=__0.GetComponentInParent<WeaponListButton>();
            var w=sel?.Weapon;if(w==null)return;
            if(Array.IndexOf(Types,(int)w.Type)<0||w.ShotsPerBurstMax!=1||w.MagazineSize<=1||w.TimeBetweenBurstsMax<=0)return;
            var items=__instance._activeStatisticItems;string reload=InfoCardLocalization.TextWeaponReloadTime;
            int at=-1;
            if(items!=null)for(int i=0;i<items.Count;i++){var t=items[i]?.TitleText;if(t!=null&&t.text==reload){at=items[i].transform.GetSiblingIndex()+1;break;}}
            if(at<0)return;
            float a=w.TimeBetweenBurstsMin,b2=w.TimeBetweenBurstsMax;
            string value=MathF.Abs(a-b2)<0.001f?$"{a:0.##} sec":$"{a:0.##}–{b2:0.##} sec";
            __instance.SetStatisticLine(HeliRangeCard.Chinese()?"单发间隔":"Shot Reload",value,at,null,null);
            if(logged++<5)MelonLogger.Msg($"FREEDOM_ARROW_SHOT_RELOAD {unit.HUDName} / {w.Name} (type {(int)w.Type}): {value}");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_SHOT_RELOAD_FAILED: line off for this session. "+e.Message);}
    }
}
