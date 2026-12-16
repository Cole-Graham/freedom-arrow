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
// on vehicles, helicopters and planes (not infantry, Units.Type 2). Display only.
// Aircraft (Units.Type 16 planes, 8 helicopters; rc.3 fix, Lateralus 7 Dec "I don't see the shot reload on air-to-air missiles ... hellfires"):
// the card lists each pylon weapon once (WeaponListButton.WeaponsCount = pylons), but in battle UnitBuilder.CombinePylonsOnAircraft merges
// identical pylons: magazine = sum, and for guided rounds the time between bursts is divided by the merged count (read 16 Nov, measured /4 on a
// MiG-29K 4x Kh-31P). So for aircraft the line shows TimeBetweenBursts / pylons and needs pylons x magazine > 1 shots. Plane weapon panels have no
// "Reload time" line, so the line then goes under "Aim time".
// Logs: install line with the patched method, the first 5 rows added, first error then off.
static class ShotReloadRow
{
    static readonly int[] Types={80,81,82,83,86,87,88,89,112,113};
    static bool broken;static int logged;
    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(UnitInfoCard),"OnWeaponButtonSelected")??throw new MissingMethodException("UnitInfoCard.OnWeaponButtonSelected");
        h.Patch(m,postfix:new HarmonyMethod(typeof(ShotReloadRow),nameof(After)) { priority = Priority.Last });
        MelonLogger.Msg("FREEDOM_ARROW_SHOT_RELOAD installed: UnitInfoCard.OnWeaponButtonSelected (postfix, card only); 'Shot Reload' line for missile/rocket weapons");
    }
    static void After(UnitInfoCard __instance,GameObject __0)
    {
        if(broken||__instance==null||__0==null)return;
        try
        {
            var unit=__instance._unit;if(unit==null||(int)unit.Type==2)return;
            bool air=(int)unit.Type==16||(int)unit.Type==8;
            WeaponListButton sel=null;var btns=__instance._activeWeaponListButtons;
            if(btns!=null)for(int i=0;i<btns.Count;i++){var b=btns[i];if(b==null)continue;if(b.gameObject.Pointer==__0.Pointer||(b.Button!=null&&b.Button.gameObject.Pointer==__0.Pointer)){sel=b;break;}}
            if(sel==null)sel=__0.GetComponentInParent<WeaponListButton>();
            var w=sel?.Weapon;if(w==null)return;
            int pylons=air?Math.Max(1,sel.WeaponsCount):1;
            bool guided=(int)w.Type is 80 or 81 or 86 or 87 or 88 or 89;
            if(Array.IndexOf(Types,(int)w.Type)<0||w.ShotsPerBurstMax!=1||w.MagazineSize*pylons<=1||w.TimeBetweenBurstsMax<=0)return;
            float div=air&&guided?pylons:1;
            var items = __instance._activeStatisticItems;
            if (items == null) return;
            string reload = InfoCardLocalization.TextWeaponReloadTime;
            string aim = InfoCardLocalization.TextWeaponAimTime;
            string title = HeliRangeCard.Chinese() ? "单发间隔" : "Shot Reload";
            StatisticItem anchor = null, shot = null;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item?.TitleText == null || !item.gameObject.activeSelf) continue;
                string label = item.TitleText.text;
                if (string.IsNullOrEmpty(label)) continue;
                if (label == reload || (anchor == null && label == aim)) anchor = item;
                if (label == title) shot = item;
            }
            if (anchor == null) return;
            float a=w.TimeBetweenBurstsMin/div,b2=w.TimeBetweenBurstsMax/div;
            string value=MathF.Abs(a-b2)<0.001f?$"{a:0.##} sec":$"{a:0.##}–{b2:0.##} sec";
            if (shot == null)
            {
                __instance.SetStatisticLine(title, value, -1, null, null);
                shot = items[items.Count - 1];
            }
            else
            {
                shot.ValueText.text = value;
                shot.transform.SetAsLastSibling();
            }
            // Getting a pooled row can move it from above Reload time to the end.
            // Read the anchor position only after that move, on each card independently.
            shot.transform.SetSiblingIndex(anchor.transform.GetSiblingIndex() + 1);
            if(logged++<5)MelonLogger.Msg($"FREEDOM_ARROW_SHOT_RELOAD {unit.HUDName} / {w.Name} (type {(int)w.Type}, pylons {pylons}, divided by {div:g}): {value}");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_SHOT_RELOAD_FAILED: line off for this session. "+e.Message);}
    }
}
