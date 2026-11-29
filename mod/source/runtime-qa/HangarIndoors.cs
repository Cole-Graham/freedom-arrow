using System.IO;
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
                PlayerPrefs.SetString(Pref,Name);PlayerPrefs.SetInt(Marker,1);PlayerPrefs.Save();
                MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS default set once: {was} -> {Name}");
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS add failed: "+e);}
    }

    // Every unit type uses the Aircraft spawn point while this hangar is shown. Facing (Osama 27 Nov 22:1x "units in the indoor hanger spawn facing
    // away not towards the entrance"; 28 Nov 17:5x "you made the aircraft face inward not make the ground units the other way"; 22:4x on dev.13
    // "planes face outwards but units face inward in the hanger"): planes take the spot's rotation and face the entrance. Ground models and squads
    // come out facing inward whatever the spot does. dev.13 (f3a87c34) turned a model only when it sat exactly on the spot's rotation and
    // otherwise gave it the spot's rotation, which for a ground model is the inward facing again. Now every ground model / squad is turned half a
    // circle from the rotation the game gives it, in place; if the game resets it to that facing, it is turned again (small changes are left alone). Each
    // first turn is logged with the yaw before and after and the spot's yaw.
    // 29 Nov 00:0x (Osama on rc.1: "you never even flipped the ground units direction"): rc.1 turned PrefabRootScript's transform (log: yaw 180 -> 0)
    // and nothing turned on screen, so that transform is not what the hangar draws (a squad's soldiers are not under it). Now the turn goes to
    // what is drawn: the unit's top object (the highest parent of the root below the spot / scene) and every soldier view object of a squad
    // that is not under it, each rotated about the spot's vertical axis. The angle comes from UserData/FreedomArrow/hangar-facing.json
    // {"turn": 180} when that file exists (read once per shown model, so it can be changed while testing), else 180. Diagnostics for the first
    // 12 models: path, renderer counts, soldiers, yaw before / after.
    static Transform spot;
    static ArsenalUnitPreview preview;
    static readonly Dictionary<IntPtr,Quaternion> turned=new();   // transform -> the rotation this code last set
    static int logged;
    static float TurnAngle()
    {
        try
        {
            var f=Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"FreedomArrow","hangar-facing.json");
            if(File.Exists(f)){var j=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(f));if(j?["turn"]!=null)return (float)j["turn"]!;}
        }
        catch{}
        return 180f;
    }
    static string PathOf(Transform t){var s=t.name;var p=t.parent;for(int i=0;i<5&&p!=null;i++,p=p.parent)s=p.name+"/"+s;return s;}
    static bool Under(Transform t,Transform top){for(var p=t;p!=null;p=p.parent)if(p.Pointer==top.Pointer)return true;return false;}
    static void Turn(Transform t,Quaternion q,Vector3 pivot)
    {
        var r=t.rotation;
        if(turned.TryGetValue(t.Pointer,out var mine))
        {
            // Small changes (a drag or a settle) are kept; only a reset back to the game's own facing is turned again.
            if(Quaternion.Angle(r,mine)<120f){if(Quaternion.Angle(r,mine)>0.5f)turned[t.Pointer]=r;return;}
        }
        var p=t.position;var d=p-pivot;d.y=0;
        t.position=new Vector3(pivot.x,p.y,pivot.z)+q*d;
        t.rotation=q*r;turned[t.Pointer]=t.rotation;
    }
    internal static void Tick()
    {
        if(preview==null||spot==null||!Active())return;
        try
        {
            var shown=preview._spawnedModel;
            if(shown==null)return;
            foreach(var pair in shown)
            {
                if((pair.Key&UnitType.Aircraft)!=0||pair.Value==null)continue;
                var root=pair.Value.PrefabRootScript?.transform;
                if(root==null)continue;
                var top=root;
                // Climb only through wrapper parents that hold nothing but this model (never the spot or a shared container such as the hangar).
                while(top.parent!=null&&top.parent.Pointer!=spot.Pointer&&top.parent.childCount==1&&top.parent.parent!=null)top=top.parent;
                bool fresh=!turned.ContainsKey(top.Pointer);
                if(turned.Count>256)turned.Clear();
                var before=top.rotation.eulerAngles.y;
                var angle=fresh?TurnAngle():180f;
                var q=Quaternion.AngleAxis(angle,Vector3.up);var pivot=spot.position;
                Turn(top,q,pivot);
                int soldiers=0,outside=0;
                var squad=pair.Value.SquadSolders;
                if(squad!=null)
                    foreach(var s in squad)
                    {
                        var v=s?.ViewObject?.transform;if(v==null)continue;soldiers++;
                        if(Under(v,top))continue;
                        outside++;Turn(v,q,pivot);
                    }
                if(fresh&&logged++<12)
                {
                    int rr=0,rt=0;try{rr=root.GetComponentsInChildren<Renderer>(true).Length;rt=top.GetComponentsInChildren<Renderer>(true).Length;}catch{}
                    int extra=0;try{extra=preview._soldiers?.Length??0;}catch{}
                    MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS {pair.Key} turned {angle:0} deg: top '{PathOf(top)}' yaw {before:0} -> {top.rotation.eulerAngles.y:0} (spot yaw {spot.rotation.eulerAngles.y:0}); root '{root.name}' renderers root {rr} / top {rt}; squad soldiers {soldiers}, turned outside top {outside}; preview _soldiers {extra}");
                }
            }
        }
        catch(Exception e){if(logged++<12)MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS facing: "+e.Message);}
    }
    public static void Spawn(ArsenalUnitPreviewData __instance,UnitType __0,ref Transform __result)
    {
        if(busy||!Active())return;
        busy=true;
        try
        {
            var t=(__0&UnitType.Aircraft)!=0?__result:__instance.GetSpawnPointByUnitType(UnitType.Aircraft);
            if(t!=null)
            {
                __result=t;spot=t;
                if(!loggedSpawn){loggedSpawn=true;MelonLogger.Msg($"FREEDOM_ARROW_HANGAR_INDOORS {__0} shown at the aircraft spot '{t.name}'");}
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_HANGAR_INDOORS spawn: "+e.Message);}
        finally{busy=false;}
    }

    // Before the game removes the old model of the new unit's type, remove the models of every other type too: one spot, one model.
    public static void ClearAll(ArsenalUnitPreview __instance,UnitType __0)
    {
        preview=__instance;
        if(busy||!Active())return;
        Clear(__instance,keep:0,why:$"show {__0}");
    }

    // Hangar switched (MainMenuScreen.UpdateArsenalUnitPreviewPosition): keep only the model of the unit on display.
    public static void KeepShown(ArsenalUnitPreview __instance)
    {
        preview=__instance;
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
