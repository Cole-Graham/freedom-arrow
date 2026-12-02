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
// SUP 9). A box with no deck slot behind it gets null, as the game's own spare boxes do. The row is fitted to its width if the new boxes overflow it.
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
        Fit(row as RectTransform,last.transform as RectTransform,want);
        var key=p.Pointer;
        if(said.Count<12&&said.Add(key+(int)cat))
        {
            var rr=row as RectTransform;var lr=last.transform as RectTransform;
            var lg=row.GetComponent<HorizontalOrVerticalLayoutGroup>();var gg=row.GetComponent<GridLayoutGroup>();
            MelonLogger.Msg($"FREEDOM_ARROW_DECK_PREVIEW: '{p.gameObject.name}' {cat} {have} -> {want} boxes; row '{row.name}' {(rr==null?"-":$"{rr.rect.width:0}x{rr.rect.height:0}")}, box {(lr==null?"-":$"{lr.rect.width:0}x{lr.rect.height:0}")}, "+
                $"layout {(lg!=null?$"{lg.GetIl2CppType().Name} spacing {lg.spacing:0.#} controlWidth {lg.childControlWidth}":gg!=null?$"grid cell {gg.cellSize.x:0}x{gg.cellSize.y:0} constraint {gg.constraint} {gg.constraintCount}":"none")}, scale {row.localScale.x:0.##}");
        }
    }
    // A horizontal row that is now wider than its own rect: tighten the spacing first (not below 2), then scale the row down.
    static void Fit(RectTransform row,RectTransform box,int n)
    {
        if(row==null||box==null)return;
        var lg=row.GetComponent<HorizontalLayoutGroup>();if(lg==null||lg.childControlWidth)return;
        float w=row.rect.width,bw=box.rect.width;if(w<=1f||bw<=1f)return;
        float need=n*bw+(n-1)*lg.spacing+lg.padding.left+lg.padding.right;
        if(need<=w+0.5f)return;
        float sp=Mathf.Max(2f,(w-lg.padding.left-lg.padding.right-n*bw)/(n-1));
        if(sp<lg.spacing)lg.spacing=sp;
        need=n*bw+(n-1)*lg.spacing+lg.padding.left+lg.padding.right;
        if(need>w+0.5f){float s=w/need;row.localScale=new Vector3(s,s,1f);}
    }
}
