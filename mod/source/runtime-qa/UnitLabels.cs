using System.Text.Json;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2.UI;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// NEW tag on new US / Russian units (Osama 3 Dec 2026, thread 1573561286803980289: "Basically it shows new on US and Russian units that we added
// from vanilla. When they click on it, it dissappears"; "Preview units don't count"; "New factions don't need this"). The unit list is
// tools/pla-specs/unit_labels.py, written to UserData/FreedomArrow/unit-labels.json by the build.
// The Armory unit list, the deck slots and their transports are all DeckUnitButton; every fill and refill goes through DeckUnitButton.BaseInit(unitId)
// (RVA 0x5F21F0, 7 direct callers, all in DeckUnitButton / DeckCategory / DeckCategoryManager), so a postfix there shows the tag on the bottom left of
// the unit picture, or hides it on a reused button. Menu code only: nothing here runs in battle.
// A click clears the tag for that player: DeckCategoryManager.OnSelectedUnitButton (Armory list) and DeckCategory.OnSlotSelection (deck slot) are
// UI event handlers (GameObject parameter, no inlining by a direct caller). Cleared units are kept in UserData/FreedomArrow/player/seen-new-units.json;
// that file is not in the package, so the launcher leaves it alone on updates. Tag pictures: tools/card-icons/new_unit_tag.py.
// Green DEV tag (Osama 3 Dec 2026 20:3x: "a green dev icon ... units that are in the dev build but will not be shipped in any live build or is
// queued to"): the "dev" list, written only into dev builds (units the live release does not offer). It wins over NEW and a click does not clear it.
// Arsenal unit browser (Osama 3 Dec 21:2x: "They are supposed to show on the unit icon in the Armory and arsenal"; dev.8 showed them only on the
// army builder's DeckUnitButton): its cards are HangarUnitCardScript, a different class with the same _unitIcon. Postfixes on Initialize (fill)
// and UpdateInfo (refresh) draw the same tag; OnSelect (UI click handler) clears NEW like the army builder click.
static class UnitLabels
{
    static readonly HashSet<int> units=new(),dev=new(),seen=new();
    static readonly Dictionary<IntPtr,(GameObject go,int id)> badges=new();
    static Sprite tag,devTag;static bool broken;static int logs;static string seenPath;
    const string Name="FaNewUnitTag";
    public static void Install(HarmonyLib.Harmony h,string root)
    {
        try
        {
            var path=Path.Combine(root,"unit-labels.json");
            if(!File.Exists(path)){MelonLogger.Msg("FREEDOM_ARROW_UNIT_LABELS: no unit-labels.json, so no NEW tags");return;}
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            foreach(var (id,_) in json["units"]!.AsObject())units.Add(int.Parse(id));
            if(json["dev"] is JsonObject d)foreach(var (id,_) in d)dev.Add(int.Parse(id));
            seenPath=Path.Combine(root,"player","seen-new-units.json");
            try{if(File.Exists(seenPath))foreach(var id in JsonSerializer.Deserialize<int[]>(File.ReadAllText(seenPath))!)seen.Add(id);}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_UNIT_LABELS: seen list unreadable, all tags shown again. "+e.Message);}
            tag=LauncherClassCard.Load("FA_TAG_NEW.png");devTag=LauncherClassCard.Load("FA_TAG_DEV.png");
            h.Patch(AccessTools.Method(typeof(DeckUnitButton),"BaseInit"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterFill)));
            h.Patch(AccessTools.Method(typeof(DeckCategoryManager),"OnSelectedUnitButton"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterClick)));
            h.Patch(AccessTools.Method(typeof(DeckCategory),"OnSlotSelection"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterClick)));
            h.Patch(AccessTools.Method(typeof(HangarUnitCardScript),"Initialize"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterCard)));
            h.Patch(AccessTools.Method(typeof(HangarUnitCardScript),"UpdateInfo"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterCard)));
            h.Patch(AccessTools.Method(typeof(HangarUnitCardScript),"OnSelect"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterCardSelect)));
            MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS installed: NEW on {units.Count} units, {units.Count(u=>seen.Contains(u))} already clicked; DEV on {dev.Count} units");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: no NEW tags. "+e.Message);}
    }
    static void AfterFill(DeckUnitButton __instance,int __0){if(!broken&&__instance!=null)Badge(__instance._unitIcon,__0);}
    static void AfterCard(HangarUnitCardScript __instance){if(broken||__instance==null)return;try{var u=__instance.Unit;if(u!=null)Badge(__instance._unitIcon,u.Id);}catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: NEW tags off. "+e.Message);}}
    static void AfterCardSelect(HangarUnitCardScript __instance){if(broken||__instance==null)return;try{var u=__instance.Unit;if(u!=null)Clear(u.Id);}catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: NEW tags off. "+e.Message);}}
    static void Badge(Image icon,int __0)
    {
        try
        {
            if(icon==null)return;
            bool isDev=dev.Contains(__0),show=isDev||units.Contains(__0)&&!seen.Contains(__0);
            var t=icon.transform.Find(Name);
            if(t==null)
            {
                if(!show)return;
                var go=new GameObject(Name);var rt=go.AddComponent<RectTransform>();rt.SetParent(icon.transform,false);
                rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0f,0f);rt.anchoredPosition=new Vector2(3f,3f);rt.sizeDelta=new Vector2(36f,15f);   // bottom left (Osama 3 Dec 21:3x)
                var img=go.AddComponent<Image>();img.raycastTarget=false;img.preserveAspect=true;t=go.transform;
            }
            if(show)t.GetComponent<Image>().sprite=isDev?devTag:tag;
            t.gameObject.SetActive(show);
            badges[t.gameObject.Pointer]=(t.gameObject,__0);
            if(show&&logs++<5)MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS: {(isDev?"DEV":"NEW")} on unit {__0}");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: NEW tags off. "+e.Message);}
    }
    static void AfterClick(GameObject __0)
    {
        if(broken||__0==null)return;
        try
        {
            var b=__0.GetComponent<DeckUnitButton>()??__0.GetComponentInParent<DeckUnitButton>();
            Clear(b?.Unit?.Id??0);
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: NEW tags off. "+e.Message);}
    }
    static void Clear(int id)
    {
        try
        {
            if(dev.Contains(id)||!units.Contains(id)||!seen.Add(id))return;
            Directory.CreateDirectory(Path.GetDirectoryName(seenPath)!);
            File.WriteAllText(seenPath,JsonSerializer.Serialize(seen.OrderBy(x=>x)));
            foreach(var (key,(go,unit)) in badges.ToList())
            {
                if(go==null){badges.Remove(key);continue;}
                if(unit==id)go.SetActive(false);
            }
            MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS: unit {id} clicked, NEW cleared");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: NEW tags off. "+e.Message);}
    }
}
