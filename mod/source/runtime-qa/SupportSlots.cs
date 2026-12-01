using System.Linq;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace FreedomArrow;
// 0.6 dev.21 (Osama, 7 November 2026): the SUP tab gets 2 more slots. dev.22 (Osama): the RECON tab gets 2 more slots too.
// Deck.GetMaxCategoryPointsOrSlots adds the slots of the deck's two specializations and then clamps the total to 7
// (cmp eax,7; cmovg at RVA 0x6F339B). The deck builder, deck preview, deck creation popup, ValidateDeck and TryFixDeck
// all read the slot count from this one method, so +2 here moves all of them together. Point caps are not changed.
static class SupportSlots
{
    const int Extra=2;
    static bool said,saidRecon;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(Deck),nameof(Deck.GetMaxCategoryPointsOrSlots)),postfix:new HarmonyMethod(typeof(SupportSlots),nameof(After)));
        // Game 27034064 (1 Dec 2026) made the constructor Deck(data, dbService, gameConfig); the old Deck(data) hook no longer ran, so saved decks
        // kept 7 INF slots (Lateralus 1 Dec: "existing decks didn't automatically get the additional infantry slot"). Every managed constructor
        // that takes the deck data is patched, so the next signature change cannot silently skip it.
        var ctors=AccessTools.GetDeclaredConstructors(typeof(Deck)).Where(c=>c.GetParameters().Length>0&&c.GetParameters()[0].ParameterType==typeof(DeckDataModel)).ToList();
        foreach(var c in ctors)h.Patch(c,postfix:new HarmonyMethod(typeof(SupportSlots),nameof(Grow)));
        if(ctors.Count==0)MelonLogger.Error("FREEDOM_ARROW_SUPPORT_SLOTS: no Deck(DeckDataModel, ...) constructor; saved decks do not get new slots");
        MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: every open tab 7 slots, INF 8, SUP and RECON {7+Extra} (vanilla: spec sum capped at 7); saved-deck grow on {string.Join(", ",ctors.Select(c=>"Deck("+string.Join(",",c.GetParameters().Select(x=>x.ParameterType.Name))+")"))}");
    }
    // dev.30 (Osama, 7 November 2026): a saved deck keeps the slot arrays in its file (DeckDataModel "set2"), so decks
    // saved before dev.21 still showed 7 RECON and SUP slots. When a deck opens, a tab with fewer slots than the current
    // count gets empty slots at the end (new DeckSlotModel with only Category and SlotIndex, as CreateDeckDataModel makes
    // them), through the game's own Deck.ApplyResize. Cards and their order are not touched; a tab is never shortened.
    static int grown;
    static void Grow(Deck __instance)
    {
        try
        {
            foreach(var cat in Deck.GetCategories())
            {
                int max=Deck.GetMaxCategoryPointsOrSlots(__instance.Specs,cat,true);
                var data=__instance.Data.Cast<IDeckDataModel>();
                var cur=Deck.GetCategorySlots(data,cat);
                int have=cur==null?0:cur.Length;
                if(max<=have)continue;
                var arr=new Il2CppReferenceArray<DeckSlotModel>(max);
                for(int i=0;i<max;i++)arr[i]=i<have?cur[i]:new DeckSlotModel{Category=cat,SlotIndex=i};
                Deck.ApplyResize(data,cat,arr);
                if(++grown<=20)MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: deck '{__instance.Name}' {cat} {have} -> {max} slots");
            }
        }
        catch(System.Exception e){MelonLogger.Error("FREEDOM_ARROW_SUPPORT_SLOTS deck grow failed: "+e.Message);}
    }
    // dev.32 (Osama, 7 November 2026): every open tab has a fixed slot count for every spec pair: 9 for RECON and SUP, 7 for
    // the others (vanilla: the two specs' slots added, capped at 7). A tab with no slots in either spec stays closed.
    // 0.9.9 (Lateralus, 30 November 2026): "add 1 more infantry slot to all decks": INF 8. Saved decks get the new slot when they open (Grow).
    static void After(UnitCategoryType categoryType,bool slots,ref int __result)
    {
        if(!slots||__result<=0)return;
        bool recon=categoryType==UnitCategoryType.Recon,sup=categoryType==UnitCategoryType.Support,inf=categoryType==UnitCategoryType.Infantry;
        int was=__result;
        __result=recon||sup?7+Extra:inf?8:7;
        if(!(recon||sup)||(recon?saidRecon:said))return;
        if(recon)saidRecon=true;else said=true;
        MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: first {(recon?"RECON":"SUP")} tab read {was} -> {__result}");
    }
}
