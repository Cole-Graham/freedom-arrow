using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppBrokenArrow.Client.Ecs.Decks;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.Services;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
namespace BALocalSkirmish
{
    // An old deck card becomes the unit it is today (Lateralus 28 Dec 2026, thread 1580640410185764885: "yes ok" to the proposal; asked first by Osama
    // through Virgil, V210). Example: the base game's M8 AGS card with the 120 mm gun is the M8 Thunderbolt here. Without this the card kept its
    // unit and got the standard gun (DeckLoadout.cs), not the gun the player picked.
    // The new unit is the one that has the option now (deck-migration.json names the options that moved). Armor and engine choices go along by name.
    // The card stays what it is when the new unit is in the deck already, is not in the deck's specializations, cannot use the card's transport, or does
    // not fit the points of the category. The number of units goes down to the new unit's limit, and to what the points allow, never up.
    // Transports are never converted. The deck file is not saved here (DeckFolder.cs): the change is made again at every load until the player saves.
    internal static class DeckConvert
    {
        static bool _off; static int _logged;
        internal static void Run(DataBaseService db, DeckDataModel deck, Dictionary<int, int> moved)
        {
            if (_off) return;
            try
            {
                var specs = new[] { deck.Spec1ID, deck.Spec2ID }.Where(x => x > 0).Distinct().Select(x => db.GetSpecializationsById(x)).Where(x => x != null).ToArray();
                if (specs.Length == 0) return;
                var units = new HashSet<int>();
                foreach (var row in Rows(deck)) foreach (var s in row.slots) units.Add(s.UnitID);
                foreach (var row in Rows(deck)) foreach (var s in row.slots) Card(db, deck, specs, units, row.category, row.slots, s, moved);
            }
            catch (Exception e) { _off = true; MelonLogger.Error("FREEDOM_ARROW_DECK_CONVERT_FAILED, off for this session: " + e.Message); }
        }
        // A unit that changed its row (GJ-11 and S-70: RECON -> AIR) leaves the decks that have it in the old one (Lateralus 1 Jan 2027: "Any units that are changed category should just be removed from the deck I think?"). The game itself takes out a card that
        // the deck's specializations no longer have (TryFixDeck), but never looks at the row: the card stayed, counted for the points of the old row, and the deck editor showed it with the standard loadout and its price (10495 points instead of 10485).
        internal static void DropOldRows(DataBaseService db, DeckDataModel deck)
        {
            foreach (var row in Rows(deck)) foreach (var s in row.slots)
            {
                var u = db.GetUnitById(s.UnitID, false); if (u == null || u.CategoryType == row.category) continue;
                if (_logged++ < 60) MelonLogger.Msg($"FREEDOM_ARROW_DECK_CONVERT deck '{deck.Name}': card {u.Id} '{u.HUDName}' x{s.Count} removed from row {row.category}, it is in {u.CategoryType} now");
                DeckChanges.Add(deck.Name, u.Id + "-row", u.HUDName, "row:" + (int)row.category + ":" + (int)u.CategoryType, 0, 0); s.ResetUnit();
            }
        }
        static List<(UnitCategoryType category, List<DeckSlotModel> slots)> Rows(DeckDataModel deck)
        {
            var rows = new List<(UnitCategoryType, List<DeckSlotModel>)>();
            foreach (UnitCategoryType c in Enum.GetValues(typeof(UnitCategoryType)))
            {
                if (!deck._slots.TryGetValue(c, out var row) || row == null) continue;
                var l = new List<DeckSlotModel>(); for (int i = 0; i < row.Length; i++) if (row[i] != null && row[i].UnitID != 0) l.Add(row[i]);
                rows.Add((c, l));
            }
            return rows;
        }
        static void Card(DataBaseService db, DeckDataModel deck, Specializations[] specs, HashSet<int> units, UnitCategoryType category, List<DeckSlotModel> row, DeckSlotModel s, Dictionary<int, int> moved)
        {
            var mods = s.ModList; Options option = null; int from = s.UnitID;
            for (int i = 0; i < (mods?.Count ?? 0); i++)
            {
                int id = mods[i]?.OptionID ?? 0;
                if (id != 0 && moved.TryGetValue(id, out int parent) && parent == from && (option = db.GetOptionById(id)) != null) break;
            }
            if (option == null) return;
            int to = db.GetModificationById(option.ModificationId)?.UnitId ?? 0; var unit = to == 0 || to == from ? null : db.GetUnitById(to, false);
            if (unit == null) return;
            string why = null; int most = 0;
            if (units.Contains(to)) why = "is in the deck already";
            else if (unit.CategoryType != category) why = "is in another category";
            else if ((most = Most(specs, to, s.TransportID)) == 0) why = "is not in the deck's specializations with this transport";
            if (why == null)
            {
                var list = Loadout(db, unit, mods, option);
                int max = Points(specs, category), before = Cost(db, row), count = Math.Min(s.Count, most), kept = s.Count, transports = s.TransportCount;
                s.UnitID = to; s.ModList = list;
                for (; count > 0; count--) { s.Count = count; s.TransportCount = Math.Min(transports, count); if (Cost(db, row) <= Math.Max(max, before)) break; }
                if (count == 0) { s.UnitID = from; s.ModList = mods; s.Count = kept; s.TransportCount = transports; why = "does not fit the points of the category"; }
                else
                {
                    s.UnitSkinId = 0; s._loadedUnit = null; units.Remove(from); units.Add(to);
                    if (_logged++ < 60) MelonLogger.Msg($"FREEDOM_ARROW_DECK_CONVERT deck '{deck.Name}': card {from} with option {option.Id} is now unit {to} '{unit.HUDName}', {kept} -> {count}, category points {before} -> {Cost(db, row)} of {max}");
                    DeckChanges.Add(deck.Name, from + ">" + to, Name(db, from), unit.HUDName, kept, count);
                    return;
                }
            }
            if (_logged++ < 60) MelonLogger.Msg($"FREEDOM_ARROW_DECK_CONVERT deck '{deck.Name}': card {from} with option {option.Id} stays: unit {to} {why}");
        }
        internal static string Name(DataBaseService db, int unit) => db.GetUnitById(unit, false)?.HUDName ?? unit.ToString();
        internal static bool HasOptions(DataBaseService db, int unit)
        {
            var l = db.GetUnitById(unit, false)?.Modifications;
            for (int i = 0; i < (l?.Count ?? 0); i++) if (l[i]?.Options?.Count > 0) return true;
            return false;
        }
        // The most cards of the unit in the deck's specializations; 0 when no specialization has it with this transport.
        static int Most(Specializations[] specs, int unit, int transport)
        {
            int most = 0;
            foreach (var spec in specs)
            {
                var l = spec.Availabilities;
                for (int i = 0; i < (l?.Count ?? 0); i++)
                {
                    var a = l[i]; if (a == null || a.UnitId != unit) continue;
                    bool ok = transport == 0; for (int k = 0; !ok && k < (a.Transport?.Count ?? 0); k++) ok = a.Transport[k]?.UnitId == transport;
                    if (ok) most = Math.Max(most, a.MaxAvailabilityXp0);
                }
            }
            return most;
        }
        // The option that moved, and in every other slot of the new unit the old card's choice with the same slot type and name. An empty slot gets the standard option (DeckLoadout).
        static Il2CppSystem.Collections.Generic.List<DeckModData> Loadout(DataBaseService db, Units unit, Il2CppSystem.Collections.Generic.List<DeckModData> old, Options option)
        {
            var had = new HashSet<(int, string)>();
            for (int i = 0; i < old.Count; i++)
            {
                var o = db.GetOptionById(old[i]?.OptionID ?? 0); var m = o == null ? null : db.GetModificationById(o.ModificationId);
                if (m != null && o.Id != option.Id) had.Add(((int)m.Type, o.UIName));
            }
            var list = new Il2CppSystem.Collections.Generic.List<DeckModData>(); var all = unit.Modifications;
            for (int i = 0; i < (all?.Count ?? 0); i++)
            {
                var m = all[i]; var l = m?.Options; if (l == null) continue;
                for (int k = 0; k < l.Count; k++)
                {
                    var o = l[k]; if (o == null || (m.Id == option.ModificationId ? o.Id != option.Id : !had.Contains(((int)m.Type, o.UIName)))) continue;
                    list.Add(new DeckModData(m, o)); break;
                }
            }
            return list;
        }
        static int Points(Specializations[] specs, UnitCategoryType category) => Deck.GetMaxCategoryPointsOrSlots(new Il2CppReferenceArray<Specializations>(specs), category, false);
        // As DeckService.ValidateDeck counts a category: price with options x number of cards, for units and transports.
        static int Cost(DataBaseService db, List<DeckSlotModel> row)
        {
            int sum = 0;
            foreach (var s in row)
            {
                if (UnitsInfoService.HasUnit(s.UnitID)) sum += Price(db, s.UnitID, s.ModList) * s.Count;
                if (s.TransportID != 0 && UnitsInfoService.HasUnit(s.TransportID)) sum += Price(db, s.TransportID, s.TransportModList) * s.TransportCount;
            }
            return sum;
        }
        static int Price(DataBaseService db, int unit, Il2CppSystem.Collections.Generic.List<DeckModData> mods)
        {
            var ids = new Il2CppSystem.Collections.Generic.List<int>(); for (int i = 0; i < (mods?.Count ?? 0); i++) if (db.GetOptionById(mods[i]?.OptionID ?? 0) != null) ids.Add(mods[i].OptionID);   // cards further on are not cleaned yet
            return UnitsInfoService.GetUnitCost(unit, ids.Cast<Il2CppSystem.Collections.Generic.ICollection<int>>());
        }
    }
    // What the deck check changed in the player's own decks, for the message on the Home page (runtime-qa/DeckChangesPopup.cs, another DLL, so the list goes
    // through the AppDomain). One entry: deck, key, old unit, new unit ("" = same unit, standard part), units before, units after.
    internal static class DeckChanges
    {
        internal const string Slot = "FreedomArrow.DeckChanges";
        internal static void Add(string deck, string key, string from, string to, int before, int after)
        {
            if (deck == null || deck.EndsWith("_DEFAULT_DECK", StringComparison.Ordinal)) return;   // the game's own decks, also shown for other players
            var l = AppDomain.CurrentDomain.GetData(Slot) as List<string[]>; if (l == null) AppDomain.CurrentDomain.SetData(Slot, l = new List<string[]>());
            lock (l) if (!l.Any(x => x[0] == deck && x[1] == key)) l.Add(new[] { deck, key, from, to, before.ToString(), after.ToString() });
        }
    }
}
