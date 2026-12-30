using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Launcher class trait icons (Lateralus 30 Nov 2026, thread 1572962048705429598; icon option A, 12:4x "queue it"). On an infantry unit's card, the
// selected weapon's trait row (the silent / Close quarter icons) gets one more icon: weapon Type 62 = reloadable (R in a circling arrow, also SPG-9M,
// PF-98 (tripod), M202 Flash and FHJ-02), Type 63 = disposable (D in a ring of three pieces). These are the two classes SquadReload.cs fires at
// different squad rates. Vehicle cards are skipped: some vehicles mount the same weapon rows (SPG-9M, RPO-A/M, Pv-1110, 73 mm low-pressure gun).
// Same route as the radar trait (HeliRangeCard.WeaponTraitAfter): UnitInfoCard.SetTraitItem after OnWeaponButtonSelected, then the row is switched on,
// because the game shows it only for weapons with a native trait. CardLauncherRof.cs (FreedomArrow.Conquest) shows single-shot launchers as Type 60
// while the game builds the card, so the real type is read in a prefix that runs first. Icons: tools/card-icons/launcher_class_icons.py.
// Tooltip = title line + text, as the game's own "Close quarter" tooltip (ui_infocard_weapon_cqc). SetTraitItem writes the whole string into the
// tooltip's title, so all of it was in the bold title font (Lateralus 28 Dec 2026, thread Lateralus UI: "only Reloadable Launcher title should be
// bold"). TitleAfter runs after every SetTraitItem: the first line stays the title, the rest becomes the text. The items are pooled and the game
// never writes the text, so a string of one line clears it. This covers the radar trait and the game's own traits in the same row as well.
static class LauncherClassCard
{
    const int Reloadable=62,Disposable=63;
    static Sprite reloadable,disposable;
    static bool broken;static int logs;
    static bool titleBroken;static int titleLogs;
    [ThreadStatic] static int clickedType;
    const string Grey="\n<size=45%> </size>\n<color=#A0A8A2>";   // side note after a small gap, as in ScoreTips.cs
    const string ReloadableEn="Reloadable launcher\nInfantry can have up to 2 reloadable launchers. The overall rate of fire is lower than with disposables, but the other soldiers are free to carry other weapons and/or more ammo."+Grey+"Some reloadable launchers have disposable firing tubes that attach to a sighting unit, but these weapons are still classified as reloadable.</color>";
    const string DisposableEn="Disposable launcher\nDisposable launchers are spread amongst the squad and have the advantage of overall increased rate of fire.";
    const string ReloadableZh="可重复装填发射器\n步兵最多可携带2具可重复装填发射器。整体射速低于一次性发射器，但其他士兵可以腾出手携带其他武器，和/或携带更多弹药。"+Grey+"部分可重复装填发射器使用安装在瞄准具上的一次性发射筒，但这类武器仍归为可重复装填发射器。</color>";
    const string DisposableZh="一次性发射器\n一次性发射器分散配发给全班士兵，优点是整体射速更高。";
    public static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            reloadable=Load("FA_TRAIT_LAUNCHER_RELOADABLE.png");disposable=Load("FA_TRAIT_LAUNCHER_DISPOSABLE.png");
            var m=AccessTools.Method(typeof(UnitInfoCard),"OnWeaponButtonSelected");
            h.Patch(m,prefix:new HarmonyMethod(typeof(LauncherClassCard),nameof(Before)){priority=Priority.First},
                      postfix:new HarmonyMethod(typeof(LauncherClassCard),nameof(After)){priority=Priority.Last});
            MelonLogger.Msg("FREEDOM_ARROW_LAUNCHER_CLASS installed: reloadable / disposable icons on infantry launcher cards");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_LAUNCHER_CLASS_FAILED: no launcher class icons. "+e.Message);}
        try
        {
            h.Patch(AccessTools.Method(typeof(UnitInfoCard),"SetTraitItem",new[]{typeof(Sprite),typeof(string)})??throw new MissingMethodException("UnitInfoCard.SetTraitItem"),
                    postfix:new HarmonyMethod(typeof(LauncherClassCard),nameof(TitleAfter)));
            MelonLogger.Msg("FREEDOM_ARROW_TRAIT_TITLE installed: UnitInfoCard.SetTraitItem; only the first line of a weapon trait tooltip is the title");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_TRAIT_TITLE_FAILED: weapon trait tooltips stay all bold. "+e.Message);}
    }
    public static void TitleAfter(UnitInfoCard __instance,string __1)
    {
        if(titleBroken||__instance==null||string.IsNullOrEmpty(__1))return;
        try
        {
            var items=__instance._activeTraitItems;if(items==null)return;
            for(int i=items.Count-1;i>=0;i--)   // the item just written: the pool puts it last
            {
                var tip=items[i]?.Tooltip;if(tip==null)continue;
                var d=tip.Data;if(d.TitleLocKey!=__1)continue;
                int cut=__1.IndexOf('\n');
                d.TitleLocKey=cut<0?__1:__1.Substring(0,cut).TrimEnd();d.TextLocKey=cut<0?"":__1.Substring(cut+1);TipText.Put(tip,d);
                if(titleLogs<6){titleLogs++;MelonLogger.Msg($"FREEDOM_ARROW_TRAIT_TITLE '{d.TitleLocKey}', text of {d.TextLocKey.Length} characters");}
                return;
            }
            if(titleLogs<6){titleLogs++;MelonLogger.Warning("FREEDOM_ARROW_TRAIT_TITLE no item holds '"+__1.Split('\n')[0]+"'");}
        }
        catch(Exception e){titleBroken=true;MelonLogger.Error("FREEDOM_ARROW_TRAIT_TITLE_FAILED: off, weapon trait tooltips are all bold. "+e.Message);}
    }
    internal static Sprite Load(string file)
    {
        using var s=typeof(LauncherClassCard).Assembly.GetManifestResourceStream("FreedomArrow.icons."+file)??throw new InvalidOperationException("missing embedded icon "+file);
        using var ms=new MemoryStream();s.CopyTo(ms);
        var t=new Texture2D(2,2,TextureFormat.RGBA32,false){name="FA_"+file,hideFlags=HideFlags.DontUnloadUnusedAsset};
        if(!ImageConversion.LoadImage(t,(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>)ms.ToArray(),true))throw new InvalidDataException(file+" did not load");
        var sp=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(0.5f,0.5f),100f);sp.hideFlags=HideFlags.DontUnloadUnusedAsset;return sp;
    }
    static void Log(string m){if(logs<40){logs++;MelonLogger.Msg("FREEDOM_ARROW_LAUNCHER_CLASS "+m);}}
    public static void Before(GameObject __0)
    {
        clickedType=0;
        if(broken||__0==null)return;
        try{var w=__0.GetComponent<WeaponListButton>()?.Weapon;if(w!=null)clickedType=(int)w.Type;}
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_LAUNCHER_CLASS_FAILED: launcher icons off. "+e.Message);}
    }
    public static void After(UnitInfoCard __instance)
    {
        int type=clickedType;clickedType=0;
        if(broken||__instance==null||type is not (Reloadable or Disposable))return;
        try
        {
            var unit=__instance._unit??HeliRangeCard.Current;
            if(unit==null){Log("no unit on the card");return;}
            if(!unit.IsInfantry())return;
            bool r=type==Reloadable,zh=HeliRangeCard.Chinese();
            __instance.SetTraitItem(r?reloadable:disposable,r?(zh?ReloadableZh:ReloadableEn):(zh?DisposableZh:DisposableEn));
            var row=__instance._selectedWeaponTraits;if(row!=null&&!row.gameObject.activeSelf)row.gameObject.SetActive(true);
            Log($"{unit.HUDName}: {(r?"reloadable":"disposable")} icon");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_LAUNCHER_CLASS_FAILED: launcher icons off. "+e.Message);}
    }
}
