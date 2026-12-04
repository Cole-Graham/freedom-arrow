using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// NEW tag on unit cards (Osama 3 Dec 2026 19:1x PST, thread 1573561286803980289: "Can we add a tiny new in yellow icon for new units added? Like
// the 2 new US planes we added last patch"; "I guess really for people who first boot up the mod too"). The build writes
// UserData/FreedomArrow/unit-labels.json (tools/pla-specs/unit_labels.py): the units a real specialization offers that the comparison release
// did not. The list is the same for every player for the whole patch, so a first-time player sees the same tags as a returning one.
// The Armory unit list, the deck slots and their transport buttons are all DeckUnitButton; every fill and refill goes through
// DeckUnitButton.BaseInit(unitId) (RVA 0x5F21F0, 7 direct callers: Init, InitSlotButton, DeckCategory / DeckCategoryManager.OnSlotChanged and
// OnUnitOptionChanged), so a postfix there puts the tag on the top left of the unit picture and takes it off a reused button.
// Tag picture: tools/card-icons/new_unit_tag.py. Not yet seen in game.
static class UnitLabels
{
    static readonly HashSet<int> units=new();
    static Sprite tag;static bool broken;static int logs;
    const string Name="FaNewUnitTag";
    public static void Install(HarmonyLib.Harmony h,string root)
    {
        try
        {
            var path=Path.Combine(root,"unit-labels.json");
            if(!File.Exists(path)){MelonLogger.Msg("FREEDOM_ARROW_UNIT_LABELS: no unit-labels.json, so no NEW tags");return;}
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            foreach(var (id,_) in json["units"]!.AsObject())units.Add(int.Parse(id));
            if(units.Count==0){MelonLogger.Msg("FREEDOM_ARROW_UNIT_LABELS: no new units since "+json["since"]);return;}
            tag=LauncherClassCard.Load("FA_TAG_NEW.png");
            h.Patch(AccessTools.Method(typeof(DeckUnitButton),"BaseInit"),postfix:new HarmonyMethod(typeof(UnitLabels),nameof(After)));
            MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS installed: NEW on {units.Count} units new since {json["since"]}");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: no NEW tags. "+e.Message);}
    }
    static void After(DeckUnitButton __instance,int __0)
    {
        if(broken||__instance==null)return;
        try
        {
            var icon=__instance._unitIcon;if(icon==null)return;
            var old=icon.transform.Find(Name);bool show=units.Contains(__0);
            if(old!=null){old.gameObject.SetActive(show);return;}
            if(!show)return;
            var go=new GameObject(Name);var rt=go.AddComponent<RectTransform>();rt.SetParent(icon.transform,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0f,1f);rt.anchoredPosition=new Vector2(3f,-3f);rt.sizeDelta=new Vector2(36f,15f);
            var img=go.AddComponent<Image>();img.sprite=tag;img.raycastTarget=false;img.preserveAspect=true;
            if(logs++<5)MelonLogger.Msg($"FREEDOM_ARROW_UNIT_LABELS: NEW on unit {__0}");
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_UNIT_LABELS_FAILED: NEW tags off. "+e.Message);}
    }
}
