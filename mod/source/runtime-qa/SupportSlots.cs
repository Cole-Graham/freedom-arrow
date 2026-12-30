using System.Linq;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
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
        // Saved decks get the new slots (dev.30; 0.9.9 INF 8). Game 27034064 (1 Dec 2026): the Deck constructor became Deck(data, dbService,
        // gameConfig) and a Harmony patch on it never runs (rc.1 log: "Failed to init IL2CPP patch backend" for that .ctor, no grow line;
        // Lateralus 1 Dec: "the additional infantry slot is still not being added to existing decks"). The slots are now added to the deck data
        // instead: to every deck the game has just loaded (DeckService.InitAllDeckDataModels postfix, AllValidDecks) and to any deck the game
        // opens (DeckService.CreateDeck(DeckDataModel) prefix, which also covers decks added later).
        h.Patch(AccessTools.Method(typeof(DeckService),nameof(DeckService.InitAllDeckDataModels)),postfix:new HarmonyMethod(typeof(SupportSlots),nameof(AfterLoad)));
        h.Patch(AccessTools.Method(typeof(DeckService),nameof(DeckService.CreateDeck),new[]{typeof(DeckDataModel)}),prefix:new HarmonyMethod(typeof(SupportSlots),nameof(BeforeOpen)),
            finalizer:new HarmonyMethod(typeof(SupportSlots),nameof(OpenFailed)));
        h.Patch(AccessTools.Method(typeof(DeckOverview),nameof(DeckOverview.Init)),finalizer:new HarmonyMethod(typeof(SupportSlots),nameof(BuilderFailed)));
        MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: every open tab 7 slots, INF 8, SUP and RECON {7+Extra} (vanilla: spec sum capped at 7); saved decks topped up at load and open; a deck builder that breaks while it opens is closed (DeckOverview.Init)");
    }
    internal static int Slots(UnitCategoryType c)=>c==UnitCategoryType.Recon||c==UnitCategoryType.Support?7+Extra:c==UnitCategoryType.Infantry?8:7;
    static void AfterLoad(DeckService __instance)
    {
        try{var all=__instance.AllValidDecks;int n=all==null?0:all.Length,g0=grown;for(int i=0;i<n;i++)Grow(all[i]);MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: {n} loaded deck(s) checked, {grown-g0} tab(s) topped up");}
        catch(System.Exception e){MelonLogger.Error("FREEDOM_ARROW_SUPPORT_SLOTS load top-up failed: "+e.Message);}
    }
    static void BeforeOpen(DeckDataModel __0)=>Grow(__0);
    // Lateralus 2 Dec 2026 (NightxBandit, 0.9.10-dev.2): a saved deck that holds a card its specs no longer have (EA-18G moved Airborne -> USMC,
    // KJ-500) made Deck.InitializeCategoryPoints throw KeyNotFoundException ('The given key 742 was not present') inside CreateDeck: the deck
    // editor never opened and half-built cards stayed on screen. The card is taken out of the deck in memory (its slot left empty, as the game's
    // own Clear does) and the deck is opened again; the file changes only when the player saves. Each removal is logged.
    // Osama 30 Dec 2026 (1.0.0, "this overlay comes up and gets stuck on the ui"; "I think its when you click the invalid decks"): the missing key can also be the VEHICLE of a squad: InitializeCategoryPoints looks the squad up in the specs and then
    // its transport among the squad's transports there (four players' logs of 29 and 30 Dec: 253, 467, 1076, 1232). The squad stays, its vehicle is taken off (0: the game skips the lookup), the player picks a new one.
    static int reopen;
    static System.Exception OpenFailed(System.Exception __exception,DeckService __instance,DeckDataModel __0,ref Deck __result)
    {
        if(__exception==null||__0==null||reopen>=20)return __exception;
        var m=System.Text.RegularExpressions.Regex.Match(__exception.ToString(),@"KeyNotFoundException: The given key '(\d+)' was not present");
        if(!m.Success||!__exception.ToString().Contains("InitializeCategoryPoints"))return __exception;
        int unit=int.Parse(m.Groups[1].Value),cleared=0,rides=0;
        try
        {
            var data=__0.Cast<IDeckDataModel>();
            foreach(var cat in Deck.GetCategories())
            {
                var cur=Deck.GetCategorySlots(data,cat);if(cur==null)continue;
                bool hit=false;var arr=new Il2CppReferenceArray<DeckSlotModel>(cur.Length);
                for(int i=0;i<cur.Length;i++){var sl=cur[i];if(sl!=null&&sl.UnitID==unit){arr[i]=new DeckSlotModel{Category=cat,SlotIndex=i};hit=true;cleared++;}else arr[i]=sl;}   // the unit itself
                if(hit)Deck.ApplyResize(data,cat,arr);
            }
            if(cleared==0)foreach(var cat in Deck.GetCategories())
            {
                var cur=Deck.GetCategorySlots(data,cat);if(cur==null)continue;
                for(int i=0;i<cur.Length;i++){var sl=cur[i];if(sl==null||sl.UnitID==0||sl.TransportID!=unit)continue;sl.TransportID=0;sl.TransportModList?.Clear();rides++;}
            }
            if(cleared+rides==0)return __exception;
            MelonLogger.Warning($"FREEDOM_ARROW_DECK_OPEN: deck '{__0.Name}' holds unit {unit}, which its specs no longer have; {(cleared>0?$"{cleared} card(s) removed":$"{rides} squad(s) lost it as their vehicle")} in memory, deck opened again");
            reopen++;try{__result=__instance.CreateDeck(__0);}finally{reopen--;}
            return null;
        }
        catch(System.Exception e){MelonLogger.Error("FREEDOM_ARROW_DECK_OPEN repair failed: "+e.Message);return __exception;}
    }
    // The deck builder is made from its template and then filled (DeckOverview.Init). When that breaks half way the template stays on the screen over every other page: the raw key of a name, a flag, two rows with a tank called "Ingenery Shturmoviki".
    // So whatever breaks in there, the panel goes away and the list of decks stays, as the game itself does it for a deck it refuses (Init false).
    static int closed;
    static System.Exception BuilderFailed(System.Exception __exception,DeckOverview __instance,DeckDataModel __0,ref bool __result)
    {
        if(__exception==null)return null;
        __result=false;
        try
        {
            if(closed++<10)MelonLogger.Error($"FREEDOM_ARROW_DECK_BUILDER: deck '{__0?.Name}' could not be shown, its half-made page is closed: {__exception.Message.Split('\n')[0]}");
            var go=__instance==null?null:__instance.gameObject;if(go!=null){go.SetActive(false);UnityEngine.Object.Destroy(go);}
        }
        catch(System.Exception e){MelonLogger.Error("FREEDOM_ARROW_DECK_BUILDER closing failed: "+e.Message);}
        return null;
    }   // by position: BA 27034064 renamed the parameter deckModel -> data (2 Dec log: "Parameter deckModel not found")
    // dev.30 (Osama, 7 November 2026): a saved deck keeps the slot arrays in its file (DeckDataModel "set2"), so decks
    // saved before dev.21 still showed 7 RECON and SUP slots. When a deck opens, a tab with fewer slots than the current
    // count gets empty slots at the end (new DeckSlotModel with only Category and SlotIndex, as CreateDeckDataModel makes
    // them), through the game's own Deck.ApplyResize. Cards and their order are not touched; a tab is never shortened.
    // A tab that is open (has slots) and has fewer than the current count gets empty slots at the end. A closed tab (0 slots) stays closed.
    // In memory only: the file changes when the player saves the deck (DeckFolder keeps load-time saves off).
    static int grown;
    static void Grow(DeckDataModel m)
    {
        if(m==null)return;
        try
        {
            var data=m.Cast<IDeckDataModel>();
            foreach(var cat in Deck.GetCategories())
            {
                var cur=Deck.GetCategorySlots(data,cat);
                int have=cur==null?0:cur.Length,max=Slots(cat);
                if(have==0||max<=have)continue;
                var arr=new Il2CppReferenceArray<DeckSlotModel>(max);
                for(int i=0;i<max;i++)arr[i]=i<have?cur[i]:new DeckSlotModel{Category=cat,SlotIndex=i};
                Deck.ApplyResize(data,cat,arr);
                if(++grown<=20)MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: deck '{m.Name}' {cat} {have} -> {max} slots");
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
        __result=Slots(categoryType);
        if(!(recon||sup)||(recon?saidRecon:said))return;
        if(recon)saidRecon=true;else said=true;
        MelonLogger.Msg($"FREEDOM_ARROW_SUPPORT_SLOTS: first {(recon?"RECON":"SUP")} tab read {was} -> {__result}");
    }
}
