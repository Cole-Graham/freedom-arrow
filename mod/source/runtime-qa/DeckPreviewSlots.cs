using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Lateralus 2 Dec 2026: "When hovering over a deck in the deck list in armory, or dropdown menus in lobby and ranked deck selection, the deck
// previews don't show the extra slots we added". DeckPreview.Init (BA 27085931, RVA 0x5F0710) fills each tab's prefab boxes
// (DeckPreviewCategory.SlotItems) with item.Init(i < deckSlots.Length ? deckSlots[i] : null) and stops at SlotItems.Length, so deck slots past the
// prefab's box count are never drawn. Before Init, each tab gets copies of its last box up to the FA slot count (SupportSlots: INF 8, RECON and
// SUP 9). A box with no deck slot behind it gets null, as the game's own spare boxes do.
// The tab rows ('Tab_Recon' ..) have no layout group: the prefab places each box itself (0.9.10-dev.3 log), so the copies sat on the last box
// (Lateralus 2 Dec 12:1x "it just stacks the units in the extra slots on top of the last position"). Now every tab, the 7-box ones too, is laid
// out on one grid of as many columns as the longest tab, in the width the 7 boxes used: same step and box shape, scaled down evenly from the
// first box's left edge, so the columns line up from REC to AIR.
static class DeckPreviewSlots
{
    static readonly System.Collections.Generic.HashSet<System.IntPtr> said=new();
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(DeckPreview),nameof(DeckPreview.Init)),prefix:new HarmonyMethod(typeof(DeckPreviewSlots),nameof(Before)));
        MelonLogger.Msg("FREEDOM_ARROW_DECK_PREVIEW: deck previews get boxes for INF 8, RECON and SUP 9");
    }
    static void Before(DeckPreview __instance)
    {
        try
        {
            Grow(__instance,__instance._tabRecon,UnitCategoryType.Recon);
            Grow(__instance,__instance._tabInfantry,UnitCategoryType.Infantry);
            Grow(__instance,__instance._tabSupport,UnitCategoryType.Support);
            Layout(__instance);
        }
        catch(System.Exception e){MelonLogger.Error("FREEDOM_ARROW_DECK_PREVIEW failed: "+e.Message);}
    }
    static void Grow(DeckPreview p,DeckPreview.DeckPreviewCategory tab,UnitCategoryType cat)
    {
        var items=tab?.SlotItems;if(items==null||items.Length==0)return;
        int have=items.Length,want=SupportSlots.Slots(cat);
        if(have>=want)return;
        var last=items[have-1];if(last==null)return;
        var row=last.transform.parent;
        var arr=new Il2CppReferenceArray<DeckPreviewItem>(want);
        for(int i=0;i<have;i++)arr[i]=items[i];
        int at=last.transform.GetSiblingIndex();
        for(int i=have;i<want;i++)
        {
            var go=UnityEngine.Object.Instantiate(last.gameObject,row,false);go.name=last.gameObject.name+" FA"+i;
            go.transform.SetSiblingIndex(++at);
            arr[i]=go.GetComponent<DeckPreviewItem>();
        }
        tab.SlotItems=arr;
    }
    static readonly System.Collections.Generic.HashSet<System.IntPtr> laid=new();
    static RectTransform R(Component c)=>c==null?null:c.GetComponent<RectTransform>();
    // Once per preview, after the copies exist: n columns (longest tab) in the width of the 7-box layout.
    static void Layout(DeckPreview p)
    {
        if(laid.Contains(p.Pointer))return;
        var tabs=new[]{p._tabRecon,p._tabInfantry,p._tabVehicles,p._tabSupport,p._tabHelicopters,p._tabAircraft};
        int cols=0;foreach(var t in tabs)if(t?.SlotItems!=null)cols=System.Math.Max(cols,t.SlotItems.Length);
        DeckPreview.DeckPreviewCategory refTab=null;foreach(var t in tabs)if(t?.SlotItems!=null&&t.SlotItems.Length>=2){refTab=t;break;}
        if(refTab==null)return;
        var a=R(refTab.SlotItems[0]);var b=R(refTab.SlotItems[1]);if(a==null||b==null)return;
        float w=a.rect.width,step=b.localPosition.x-a.localPosition.x,orig=7;   // the prefab's 7 boxes: 6 steps + one box
        if(w<=1f||step<=1f){MelonLogger.Warning($"FREEDOM_ARROW_DECK_PREVIEW: box {w:0}, step {step:0}: layout kept");laid.Add(p.Pointer);return;}
        float k=cols<=orig?1f:((orig-1)*step+w)/((cols-1)*step+w);
        int moved=0;
        foreach(var t in tabs)
        {
            var items=t?.SlotItems;if(items==null||items.Length==0)continue;
            var f=R(items[0]);if(f==null)continue;
            float left=f.localPosition.x-f.pivot.x*w*f.localScale.x;   // first box's left edge in the row
            for(int i=0;i<items.Length;i++)
            {
                var r=R(items[i]);if(r==null)continue;
                r.localScale=new Vector3(k,k,1f);
                var lp=r.localPosition;r.localPosition=new Vector3(left+i*step*k+r.pivot.x*w*k,lp.y,lp.z);moved++;
            }
        }
        laid.Add(p.Pointer);
        if(said.Count<12&&said.Add(p.Pointer))MelonLogger.Msg($"FREEDOM_ARROW_DECK_PREVIEW: '{p.gameObject.name}' {cols} columns, box {w:0} wide, step {step:0}, scale {k:0.###}, {moved} boxes placed");
    }
}
