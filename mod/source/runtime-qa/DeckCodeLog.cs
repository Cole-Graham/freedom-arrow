using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2;
using MelonLoader;
namespace FreedomArrow;
// Every player's deck code in the game log (Osama 2 Dec 2026 14:2x PST, thread 1573561286803980289: "I want all game logs to have each players
// deck code"). The battle registers each player's deck through SharedPlayerDeck.SetDeck(playerUID, deck) (the same call BA Local Skirmish
// patches for AI decks). Each deck is logged once per battle as a DeckCodes "FA1-" code, keyed by player UID; the match log's "P" lines map
// the UID to the Steam name and team. A deck the client only knows in another form (not a DeckDataModel) is logged with its type, no code.
static class DeckCodeLog
{
    static readonly HashSet<string> seen=new();
    static bool broken;
    public static void Install(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(SharedPlayerDeck),nameof(SharedPlayerDeck.SetDeck))??throw new MissingMethodException("SharedPlayerDeck.SetDeck");
        h.Patch(m,prefix:new HarmonyMethod(typeof(DeckCodeLog),nameof(Before)),postfix:new HarmonyMethod(typeof(DeckCodeLog),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_DECK_CODE_LOG installed: each player's deck code is logged when the battle sets their deck");
    }
    public static void Clear()=>seen.Clear();
    // before the battle takes the deck: every card has its whole loadout, also in a deck that did not come through the deck guard (DeckLoadout.cs)
    static void Before(IDeckDataModel inputDeck)
    {
        try
        {
            var m=inputDeck?.TryCast<DeckDataModel>();var slots=m?._slots;if(slots==null||!GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.DataBaseService>(out var db)||db==null||!db.IsLoaded)return;
            foreach(Il2CppNetworkCommon.Enums.Common.UnitCategoryType c in Enum.GetValues(typeof(Il2CppNetworkCommon.Enums.Common.UnitCategoryType)))
            {
                if(!slots.TryGetValue(c,out var row)||row==null)continue;
                for(int i=0;i<row.Length;i++){var s=row[i];if(s==null||s.UnitID==0)continue;DeckLoadout.Fill(db,s.ModList,s.UnitID,m.Name,"battle");if(s.TransportID!=0)DeckLoadout.Fill(db,s.TransportModList,s.TransportID,m.Name,"battle");}
            }
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_DECK_LOADOUT battle check failed: "+x.Message);}
    }
    static void After(int playerUID,IDeckDataModel inputDeck)
    {
        if(broken||inputDeck==null)return;
        try
        {
            var m=inputDeck.TryCast<DeckDataModel>();
            if(m==null)
            {
                if(seen.Add(playerUID+"|?"))MelonLogger.Msg($"FREEDOM_ARROW_DECK_CODE uid {playerUID} deck type {inputDeck.GetType().Name}, no code");
                return;
            }
            var code=DeckCodes.Encode(m,out int cards);
            if(!seen.Add(playerUID+"|"+code))return;
            MelonLogger.Msg($"FREEDOM_ARROW_DECK_CODE uid {playerUID} deck '{m.Name}' country {m.CountryID} specs {m.Spec1ID}/{m.Spec2ID} cards {cards} code {code}");
            DiagnosticLog.Write("deck_code_battle",new{uid=playerUID,deck=m.Name,cards,code});
        }
        catch(Exception x){broken=true;MelonLogger.Warning("FREEDOM_ARROW_DECK_CODE_LOG off: "+x.Message);}
    }
}
