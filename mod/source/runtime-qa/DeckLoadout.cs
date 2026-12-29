using System;
using System.Collections.Generic;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs;
using MelonLoader;
namespace FreedomArrow;
// A deck card never goes without a part of its loadout. Osama 28 Dec 2026, 17:03 to 17:10: "It should just hide the menu option and still give the loadout. Not remove it", "his AGS had no weapon" (Virgil, V207; Lateralus the same evening).
// How a gun got lost: a card keeps the numbers of its options. When an option moved to a card of its own (M8 AGS with 120 mm -> M8 Thunderbolt), the deck guard took it off the old card and nothing took its place. The game fills in the standard loadout only
// when a card has no option at all (UnitsCache.CreateUnit -> GetDefaultOptions, DeckService.PostLoad; build 27569374). With an armour or engine option still on the card it applies what is there (ApplyMods), and the category without one gives nothing: no gun.
// Now each category of the unit without an option gets one: the standard one (IsDefault), else the first by order. Nothing that is chosen changes. A card with an option that turns the unit into another one (ReplaceUnitId), or with options of another unit, is
// left alone: there the game has its own rule. Used by the deck guard when decks load (BA Local Skirmish) and when the battle sets each player's deck (DeckCodeLog). Compiled into both DLLs
internal static class DeckLoadout
{
    static bool off; static int logged;
    internal static int Fill(DataBaseService db, Il2CppSystem.Collections.Generic.List<DeckModData> mods, int unit, string deck, string where)
    {
        if (off || db == null || mods == null || mods.Count == 0 || unit == 0) return 0;   // no option at all: the game's own standard loadout
        try
        {
            var all = db.GetUnitById(unit, false)?.Modifications; if (all == null || all.Count == 0) return 0;
            var own = new HashSet<int>(); for (int i = 0; i < all.Count; i++) if (all[i] != null) own.Add(all[i].Id);
            var have = new HashSet<int>();
            for (int i = 0; i < mods.Count; i++)
            {
                int id = mods[i]?.OptionID ?? 0; var o = id == 0 ? null : db.GetOptionById(id); if (o == null) continue;
                if (o.ReplaceUnitId != 0 || !own.Contains(o.ModificationId)) return 0; have.Add(o.ModificationId);
            }
            int added = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i]; var l = m?.Options; if (l == null || l.Count == 0 || have.Contains(m.Id)) continue;
                Options pick = null; for (int k = 0; k < l.Count; k++) { var o = l[k]; if (o == null || o.ReplaceUnitId != 0) continue; if (pick == null || o.IsDefault && !pick.IsDefault || o.IsDefault == pick.IsDefault && o.Order < pick.Order) pick = o; }
                if (pick == null) continue; mods.Add(new DeckModData(m, pick)); added++;
                if (logged++ < 60) MelonLogger.Msg($"FREEDOM_ARROW_DECK_LOADOUT {where} deck '{deck}': unit {unit} had no option for '{m.Name}', gets {pick.Id} '{pick.Name}'");
            }
            return added;
        }
        catch (Exception e) { off = true; MelonLogger.Error("FREEDOM_ARROW_DECK_LOADOUT_FAILED, off for this session: " + e.Message); return 0; }
    }
}
