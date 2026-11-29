using System;
using HarmonyLib;
using Il2CppBrokenArrow.BrokenArrow.Client.Ecs.MapEnvironment;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal;
using Il2CppBrokenArrow.Shared.Ecs.Localization;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace FreedomArrow;

// "Basic Hangar Indoors" (Osama 27 Nov 2026 16:0x PST, thread 1573418243715113213): a third hangar option, the default, that shows every unit,
// ground units too, on the spot where the basic hangar shows planes. 16:1x: "make sure ... the planes despawn when ground units are selected
// because in vanilla they keep the planes there because ground units use a different slot".
// Game code (GameAssembly 1.2.2.1):
// - EnvironmentService._contentMembershipHangarsMapping (ContentMembership -> HangarData[]) lists the hangars; the menu's environment buttons
//   (SwitchMenu.PrepareEnvironmentOptions) and SwitchEnvironment read it. The choice is the HangarData name in PlayerPrefs "hangar_environment",
//   default "HangarMain" (EnvironmentService.LoadHangarEnvironment 0x2D6840, called from InitHangarData 0x2D66E0 <- MainMenuUIController.Start).
// - ArsenalUnitPreviewData.GetSpawnPointByUnitType (0x540B10; callers InternalShowModelAsync and UpdateCurrentPreviewPosition) gives the
//   first spawn point whose UnitType flags match the unit.
// - ArsenalUnitPreview keeps one model per spawn-point type (_spawnedModel) and, before it shows a unit, calls DestroyModel (0x541050) for that
//   unit's type only. That is why a plane stays when a tank is shown.
// This file adds a HangarData copy of HangarMain named BasicHangarIndoors (own AssetReference to the same prefab), switches to it once per
// install (PlayerPrefs marker; later choices stay), sends every unit type to the Aircraft spawn point while it is the current hangar, and then
// removes every shown model, not only the same type, before a new unit is shown.
static class HangarIndoors
{
    internal const string Name="BasicHangarIndoors";
    const string Label="Basic Hangar (Indoors)",LabelZh="基础机库（室内）",Basic="HangarMain",Pref="hangar_environment",Marker="fa_hangar_indoors_default_v1";
    // 0.9.8b (Osama 29 Nov 2026 04:3x, thread 1567745029781454889: "peple blue screen when swapping to vanilla from our mod", QQ: 如果选择不加载模组
    // 游玩原版会蓝屏): the game keeps the chosen hangar's name in PlayerPrefs "hangar_environment". With the mod off, vanilla does not have
    // BasicHangarIndoors, so a saved "BasicHangarIndoors" leaves the vanilla main menu on its blue background. The game's own key now never
    // keeps our name: Tick writes HangarMain back (and remembers the choice in "fa_hangar_indoors_chosen"); AddHangar, which runs just before
    // the game reads the key at main menu start, puts BasicHangarIndoors back for the modded session.
    const string Chosen="fa_hangar_indoors_chosen";
    static float nextTick;
    public static void Tick()
    {
        if(Time.unscaledTime<nextTick)return;
        nextTick=Time.unscaledTime+2f;
        try
        {
            if(env!=null&&!string.IsNullOrEmpty(env.CurrentHangarEnvironmentName))   // only once a hangar is loaded
            {
                int c=Active()?1:0;
                if(PlayerPrefs.GetInt(Chosen,-1)!=c)PlayerPrefs.SetInt(Chosen,c);
            }
            if(PlayerPrefs.HasKey(Pref)&&PlayerPrefs.GetString(Pref)==Name)
            {
                PlayerPrefs.SetInt(Chosen,1);PlayerPrefs.SetString(Pref,Basic);PlayerPrefs.Save();
                if(!loggedVanillaSafe){loggedVanillaSafe=true;MelonLogger.Msg("FREEDOM_ARROW_HANGAR_INDOORS saved hangar set back to HangarMain for vanilla (choice kept in fa_hangar_indoors_chosen)");}
            }
        }
        catch(Exception e){if(!loggedVanillaSafe){loggedVanillaSafe=true;MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS vanilla-safe pref: "+e.Message);}}
    }
    static bool loggedVanillaSafe;
    static EnvironmentService env;
    static bool busy,loggedSpawn,loggedClear;

    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(EnvironmentService),nameof(EnvironmentService.InitHangarData))??throw new MissingMethodException("EnvironmentService.InitHangarData"),
            prefix:new HarmonyMethod(typeof(HangarIndoors),nameof(AddHangar)));
        h.Patch(AccessTools.Method(typeof(ArsenalUnitPreviewData),nameof(ArsenalUnitPreviewData.GetSpawnPointByUnitType))??throw new MissingMethodException("ArsenalUnitPreviewData.GetSpawnPointByUnitType"),
            postfix:new HarmonyMethod(typeof(HangarIndoors),nameof(Spawn)));
        h.Patch(AccessTools.Method(typeof(ArsenalUnitPreview),nameof(ArsenalUnitPreview.DestroyModel))??throw new MissingMethodException("ArsenalUnitPreview.DestroyModel"),
            prefix:new HarmonyMethod(typeof(HangarIndoors),nameof(ClearAll)));
        h.Patch(AccessTools.Method(typeof(ArsenalUnitPreview),nameof(ArsenalUnitPreview.UpdateCurrentPreviewPosition))??throw new MissingMethodException("ArsenalUnitPreview.UpdateCurrentPreviewPosition"),
            prefix:new HarmonyMethod(typeof(HangarIndoors),nameof(KeepShown)));
        h.Patch(AccessTools.Method(typeof(LocalizationService),nameof(LocalizationService.TryResolveSimpleKey))??throw new MissingMethodException("LocalizationService.TryResolveSimpleKey"),
            postfix:new HarmonyMethod(typeof(HangarIndoors),nameof(Resolve)));
        MelonLogger.Msg("FREEDOM_ARROW_HANGAR_INDOORS installed");
    }

    static bool Active()
    {
        try{return env!=null&&env.CurrentHangarEnvironmentName==Name;}catch{return false;}
    }

    // Both basic hangars (the game's Basic Hangar and Basic Hangar (Indoors)) are the same Hangar_Main prefab (Osama 29 Nov 03:5x "remove the
    // yellow strip in basic hanger modes").
    static bool BasicHangar()
    {
        try{var n=env?.CurrentHangarEnvironmentName;return n==Name||n==Basic;}catch{return false;}
    }

    // Prefix of InitHangarData (main menu start): add the hangar once per game start, then make it the default once per install.
    public static void AddHangar(EnvironmentService __instance)
    {
        env=__instance;
        try
        {
            var map=__instance._contentMembershipHangarsMapping;
            if(map==null){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS no hangar list");return;}
            HangarData basic=null;object key=null;bool have=false;
            foreach(var pair in map)
            {
                if(pair.Value==null)continue;
                foreach(var d in pair.Value)
                {
                    if(d==null)continue;
                    if(d._name==Name)have=true;
                    if(d._name==Basic&&basic==null){basic=d;key=pair.Key;}
                }
            }
            if(!have)
            {
                if(basic==null){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS HangarMain not found; option not added");return;}
                var membership=(Il2CppNetworkCommon.Enums.ContentMembership)key;
                var old=map[membership];
                var arr=new Il2CppReferenceArray<HangarData>(old.Length+1);
                for(int i=0;i<old.Length;i++)arr[i]=old[i];
                var d=new HangarData();
                d._name=Name;
                d._nameLocalizationKey=Label;
                // Own AssetReference to the same prefab: SwitchEnvironment loads the new hangar before it releases the old one.
                d._environmentReference=new AssetReferenceGameObject(basic._environmentReference.AssetGUID);
                d._previewSpriteReference=basic._previewSpriteReference;
                arr[old.Length]=d;
                map[membership]=arr;
                MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS added '{Label}' after {Basic} ({membership}, {arr.Length} hangars), prefab {basic._environmentReference.AssetGUID}");
            }
            if(PlayerPrefs.GetInt(Marker,0)!=1)
            {
                string was=PlayerPrefs.HasKey(Pref)?PlayerPrefs.GetString(Pref):"(none)";
                PlayerPrefs.SetString(Pref,Name);PlayerPrefs.SetInt(Marker,1);PlayerPrefs.SetInt(Chosen,1);PlayerPrefs.Save();
                MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS default set once: {was} -> {Name}");
            }
            else if(PlayerPrefs.GetInt(Chosen,0)==1&&PlayerPrefs.GetString(Pref,Basic)==Basic)
                PlayerPrefs.SetString(Pref,Name);   // the modded session shows the player's indoor choice; Tick saves HangarMain again for vanilla
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS add failed: "+e);}
    }

    // Every unit type uses the Aircraft spawn point while this hangar is shown.
    public static void Spawn(ArsenalUnitPreviewData __instance,UnitType __0,ref Transform __result)
    {
        if(busy||!BasicHangar())return;
        busy=true;
        try
        {
            bool plane=(__0&UnitType.Aircraft)!=0;
            var t=plane?__result:__instance.GetSpawnPointByUnitType(UnitType.Aircraft);
            if(t!=null)
            {
                HideStripe(t);
                if(!plane&&Active())
                {
                    __result=t;
                    if(!loggedSpawn){loggedSpawn=true;MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS {__0} shown at the aircraft spot '{t.name}'");}
                }
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS spawn: "+e.Message);}
        finally{busy=false;}
    }

    // Osama 29 Nov 2026 03:4x ("for the next patch can we get rid of that yellow strip of paint running through the hanger?"): the yellow centre line
    // is 8 decals, Hangar_Main/Decals/'Decal yello road line7'..'14', all at x 87.4 from z 163 to 268, straight through PlanesSpawnPoint (87.3, 0,
    // 209.9) (read from the defaultlocalgroup bundle). They are switched off once per hangar instance, in both basic hangars (BasicHangar()): every 'Decal yello road line*' child of the
    // hangar's Decals within 1.5 m of the spot's x. The other yellow lines (the cross line at z 156.9 and line15 at x 25) stay.
    static IntPtr stripeRoot;
    static void HideStripe(Transform spot)
    {
        var root=spot.parent?.parent;   // PlanesSpawnPoint -> SpawnPoints -> Hangar_Main
        if(root==null||root.Pointer==stripeRoot)return;
        stripeRoot=root.Pointer;
        var d=root.Find("Decals");
        if(d==null){MelonLogger.Warning($"FREEDOM_ARROW_HANGAR_INDOORS no Decals under '{root.name}'; yellow line kept");return;}
        int n=0;var x=spot.position.x;
        for(int i=0;i<d.childCount;i++)
        {
            var c=d.GetChild(i);
            if(c.name.StartsWith("Decal yello road line")&&Mathf.Abs(c.position.x-x)<1.5f&&c.gameObject.activeSelf){c.gameObject.SetActive(false);n++;}
        }
        MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS yellow centre line: {n} decals off under '{root.name}'");
    }

    // Before the game removes the old model of the new unit's type, remove the models of every other type too: one spot, one model.
    public static void ClearAll(ArsenalUnitPreview __instance,UnitType __0)
    {
        if(busy||!Active())return;
        Clear(__instance,keep:0,why:$"show {__0}");
    }

    // Hangar switched (MainMenuScreen.UpdateArsenalUnitPreviewPosition): keep only the model of the unit on display.
    public static void KeepShown(ArsenalUnitPreview __instance)
    {
        if(busy||!Active())return;
        UnitType shown=0;
        try{shown=__instance._unitDisplayed?.Type??0;}catch{}
        Clear(__instance,shown,"hangar switch");
    }

    static void Clear(ArsenalUnitPreview p,UnitType keep,string why)
    {
        busy=true;
        try
        {
            var shown=p._spawnedModel;
            if(shown==null)return;
            var types=new List<UnitType>();
            foreach(var pair in shown)if(pair.Value!=null)types.Add(pair.Key);
            int n=0;
            foreach(var t in types)
            {
                if(keep!=0&&t==keep)continue;
                p.DestroyModel(t);n++;
            }
            if(n>0&&!loggedClear){loggedClear=true;MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS {why}: removed {n} model(s) from the shared spot");}
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS clear: "+e.Message);}
        finally{busy=false;}
    }

    // The option label: the game shows hangar names through localization keys.
    public static void Resolve(LocalizationService __instance,string __0,ref string __1,bool __2,ref bool __result)
    {
        if(__result||__0!=Label)return;
        string code="";try{code=__instance?.CurrentLanguage??"";}catch{}
        var c=code.Trim().ToLowerInvariant();
        __1=c.StartsWith("zh")||c.Contains("chin")?LabelZh:Label;__result=true;
    }
}
