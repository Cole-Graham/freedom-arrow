using System.Text.Json;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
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
// DEV (green), PREVIEW (green) and TEST (yellow) (Lateralus 28 Dec 2026, thread 1577770382537134193): tools/pla-specs/unit_status.py says which units; the
// build writes them into the same file. They win over NEW and a click does not clear them. DEV was first asked for by Osama on 3 Dec 2026.
// A whole new nation (China) has the tag on its flag instead of on its units (Lateralus 29 Dec 2026 10:58, thread 1572962048705429598): PreviewDots.cs, in the
// Arsenal bar and in the New battlegroup window. A click on the flag clears it. "nations" in the same file; in the lists here and in seen-new-units.json a nation is minus its id.
// The scenario editor's unit lists and its nation rows: EditorUnits.cs. The unit card: SetUnitStatistic (postfix; Init calls it on every fill, see
// PreviewCards.cs) puts the tag between the Front and Sides armour, above the line; that spot is empty on the cards of all unit types.
// Arsenal unit browser (Osama 3 Dec 21:2x: "They are supposed to show on the unit icon in the Armory and arsenal"; dev.8 showed them only on the
// army builder's DeckUnitButton): its cards are HangarUnitCardScript, a different class with the same _unitIcon. Postfixes on Initialize (fill)
// and UpdateInfo (refresh) draw the same tag; OnSelect (UI click handler) clears NEW like the army builder click.
static class UnitLabels
{
    static readonly HashSet<int> units=new(),seen=new();
    static readonly Dictionary<int,string> fixedTag=new();   // unit -> DEV, PREVIEW or TEST
    static readonly Dictionary<string,Sprite> pictures=new();
    // units the scenario editor does not list (a release: DEV and TEST); preview units (PreviewCards.cs)
    internal static readonly HashSet<int> EditorHides=new(),Preview=new();
    static readonly Dictionary<IntPtr,(GameObject go,int id)> badges=new();
    static bool broken,cardOff;static int logs,cardLogs;static string seenPath;
    const string Name="FaNewUnitTag",CardName="FaUnitCardTag";
    public static void Install(HarmonyLib.Harmony h,string root)
    {
        try
        {
            var path=Path.Combine(root,"unit-labels.json");
            if(!File.Exists(path)){MelonLogger.Msg("FREEDOM_ARROW_UNIT_LABELS: no unit-labels.json, so no NEW tags");return;}
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            foreach(var (id,_) in json["units"]!.AsObject())units.Add(int.Parse(id));
            foreach(var (id,_) in json["nations"]?.AsObject()??new JsonObject())units.Add(-int.Parse(id));
            bool hide=json["hide_in_editor"]?.GetValue<bool>()==true;
            foreach(var kind in new[]{"dev","preview","test"})
                foreach(var (id,_) in json[kind]?.AsObject()??new JsonObject())
                {
                    int n=int.Parse(id);fixedTag[n]=kind.ToUpperInvariant();
                    if(kind=="preview")Preview.Add(n);else if(hide)EditorHides.Add(n);
                }
            seenPath=Path.Combine(root,"player","seen-new-units.json");
            try{if(File.Exists(seenPath))foreach(var id in JsonSerializer.Deserialize<int[]>(File.ReadAllText(seenPath))!)seen.Add(id);}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_UNIT_LABELS: seen list unreadable, all tags shown again. "+e.Message);}
            foreach(var t in new[]{"NEW","DEV","PREVIEW","TEST"})pictures[t]=LauncherClassCard.Load("FA_TAG_"+t+".png");
            h.Patch(AccessTools.Method(typeof(DeckUnitButton),"BaseInit"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterFill)));
            h.Patch(AccessTools.Method(typeof(DeckCategoryManager),"OnSelectedUnitButton"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterClick)));
            h.Patch(AccessTools.Method(typeof(DeckCategory),"OnSlotSelection"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterClick)));
            h.Patch(AccessTools.Method(typeof(HangarUnitCardScript),"Initialize"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterCard)));
            h.Patch(AccessTools.Method(typeof(HangarUnitCardScript),"UpdateInfo"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterCard)));
            h.Patch(AccessTools.Method(typeof(HangarUnitCardScript),"OnSelect"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterCardSelect)));
            MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS installed: NEW on {units.Count(u=>u>0)} units, {units.Count(u=>u>0&&seen.Contains(u))} already clicked, and on {units.Count(u=>u<0)} nations, {units.Count(u=>u<0&&seen.Contains(u))} already clicked; {string.Join(", ",fixedTag.Values.GroupBy(v=>v).Select(v=>v.Key+" on "+v.Count()))}");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: no unit tags. "+e.Message);return;}
        try
        {
            h.Patch(AccessTools.Method(typeof(UnitInfoCard),"SetUnitStatistic"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(AfterInfoCard)));
            MelonLogger.Msg("FREEDOM_ARROW_UNIT_LABELS unit card installed: UnitInfoCard.SetUnitStatistic");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: no tag on the unit card. "+e.Message);}
    }
    static void AfterInfoCard(UnitInfoCard __instance,Units __0)
    {
        if(cardOff||__instance==null)return;
        try
        {
            var picture=__instance._unitPortrait;if(picture==null)return;
            var box=picture.transform.parent;var t=box.Find(CardName);string kind=null;
            if(__0==null||!fixedTag.TryGetValue(__0.Id,out kind)){if(t!=null)t.gameObject.SetActive(false);return;}
            if(t==null)
            {
                // The top part of the card is 408 x 274 and its line is 63 above the bottom. Behind the skin menu (it covers this area while it is open).
                var go=new GameObject(CardName);var rt=go.AddComponent<RectTransform>();rt.SetParent(box,false);
                go.AddComponent<LayoutElement>().ignoreLayout=true;
                rt.anchorMin=rt.anchorMax=new Vector2(0f,0f);rt.pivot=new Vector2(.5f,.5f);rt.anchoredPosition=new Vector2(168f,88f);
                var img=go.AddComponent<Image>();img.raycastTarget=false;img.preserveAspect=true;t=go.transform;t.SetSiblingIndex(picture.transform.GetSiblingIndex()+1);
            }
            Show(t,kind,22f);
            if(cardLogs++<3)MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS: {kind} on the card of unit {__0.Id}");
        }
        catch(Exception e){cardOff=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: tag on the unit card off. "+e.Message);}
    }
    static void Show(Transform t,string kind,float height)
    {
        var s=pictures[kind];t.GetComponent<Image>().sprite=s;t.GetComponent<RectTransform>().sizeDelta=new Vector2(height*s.rect.width/s.rect.height,height);
        t.gameObject.SetActive(true);
    }
    static void AfterFill(DeckUnitButton __instance,int __0){if(!broken&&__instance!=null)Badge(__instance._unitIcon,__0);}
    static void AfterCard(HangarUnitCardScript __instance){if(broken||__instance==null)return;try{var u=__instance.Unit;if(u!=null)Badge(__instance._unitIcon,u.Id);}catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: unit tags off. "+e.Message);}}
    static void AfterCardSelect(HangarUnitCardScript __instance){if(broken||__instance==null)return;try{var u=__instance.Unit;if(u!=null)Clear(u.Id);}catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: unit tags off. "+e.Message);}}
    // the flag of a nation; the tag while it is shown, else null
    internal static Transform Nation(Image icon,int country,float height){Badge(icon,-country,height);var t=icon==null?null:icon.transform.Find(Name);return t!=null&&t.gameObject.activeSelf?t:null;}
    internal static void NationClicked(int country){if(!broken)Clear(-country);}
    internal static void Badge(Image icon,int __0,float height=15f)
    {
        try
        {
            if(icon==null||broken)return;
            string kind=fixedTag.TryGetValue(__0,out var k)?k:units.Contains(__0)&&!seen.Contains(__0)?"NEW":null;bool show=kind!=null;
            var t=icon.transform.Find(Name);
            if(t==null)
            {
                if(!show)return;
                var go=new GameObject(Name);var rt=go.AddComponent<RectTransform>();rt.SetParent(icon.transform,false);
                rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0f,0f);rt.anchoredPosition=new Vector2(3f,3f);   // bottom left (Osama 3 Dec 21:3x)
                var img=go.AddComponent<Image>();img.raycastTarget=false;img.preserveAspect=true;t=go.transform;
            }
            if(show)Show(t,kind,height);else t.gameObject.SetActive(false);
            badges[t.gameObject.Pointer]=(t.gameObject,__0);
            if(show&&logs++<5)MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS: {kind} on {(__0<0?"nation":"unit")} {Math.Abs(__0)}");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: unit tags off. "+e.Message);}
    }
    static void AfterClick(GameObject __0)
    {
        if(broken||__0==null)return;
        try
        {
            var b=__0.GetComponent<DeckUnitButton>()??__0.GetComponentInParent<DeckUnitButton>();
            Clear(b?.Unit?.Id??0);
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: unit tags off. "+e.Message);}
    }
    static void Clear(int id)
    {
        try
        {
            if(fixedTag.ContainsKey(id)||!units.Contains(id)||!seen.Add(id))return;
            Directory.CreateDirectory(Path.GetDirectoryName(seenPath)!);
            File.WriteAllText(seenPath,JsonSerializer.Serialize(seen.OrderBy(x=>x)));
            foreach(var (key,(go,unit)) in badges.ToList())
            {
                if(go==null){badges.Remove(key);continue;}
                if(unit==id)go.SetActive(false);
            }
            MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS: {(id<0?"nation":"unit")} {Math.Abs(id)} clicked, NEW cleared");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: unit tags off. "+e.Message);}
    }
}
