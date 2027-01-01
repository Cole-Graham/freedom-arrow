using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using MelonLoader;
namespace FreedomArrow;
// The deck editor showed 10495 points, the deck list 10485 for the same deck (Lateralus 1 Jan 2027, thread Lateralus2). The GJ-11 was in RECON when the deck was made and is an AIR card since 1 Dec 2026; the deck keeps it in the RECON row.
// The editor looks for the loadout of a card only in the row of its CategoryType (Deck.InitializeUnitAvailabilities 0x79E6D0, build 27569374). It found none in AIR and took the default loadout: 200 instead of 190 points, and the wrong weapons on the card.
// The list (GetTotalPoints) and the check of the lobby (ValidateDeck) read the deck itself and were right. Here each card in another row gets its own loadout, before the editor counts the points. The deck is not changed, the card stays in its row.
// Hook: Deck.InitializeCategoryPoints (prefix), once per deck that is opened in the editor. Log: FREEDOM_ARROW_DECK_ROW; the first error turns it off for the session.
static class DeckWrongRow
{
    static bool off;static int logs;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(Deck),nameof(Deck.InitializeCategoryPoints)),prefix:new HarmonyMethod(typeof(DeckWrongRow),nameof(Before)));
        MelonLogger.Msg("FREEDOM_ARROW_DECK_ROW installed on Deck.InitializeCategoryPoints: a card in another row than its own keeps its loadout in the deck editor");
    }
    static void Before(Deck __instance)
    {
        if(off)return;
        try
        {
            foreach(var row in __instance.Slots)foreach(var s in row.Value)
            {
                if(s==null||!s.IsValid||!__instance.Units.ContainsKey(s.UnitID))continue;
                var u=__instance.Units[s.UnitID];var shown=u.MainUnit;if(shown==null||shown.CategoryType==row.Key)continue;
                var own=UnitsInfoService.CreateUnit(s.Cast<IDeckSlotModel>());if(own==null)continue;
                own.CurrentSkinId=s.UnitSkinId;u.MainUnit=own;
                if(logs++<20)MelonLogger.Msg($"FREEDOM_ARROW_DECK_ROW deck '{__instance.Name}': {own.HUDName} is in row {row.Key}, its own is {shown.CategoryType}: {shown.Cost} -> {own.Cost} points");
            }
        }
        catch(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_DECK_ROW first error, off for this session: "+(e.InnerException??e));}
    }
}
