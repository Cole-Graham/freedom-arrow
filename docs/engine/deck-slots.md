# Deck tab slots

Code: `mod/source/runtime-qa/SupportSlots.cs`, `mod/source/runtime-qa/DeckPreviewSlots.cs`.

## Slot count

- `Deck.GetMaxCategoryPointsOrSlots(specs, category, slots)` adds the two specializations' slots and caps the total at 7.
- FA sets a fixed count for each open tab: INF 8, RECON 9, SUP 9, others 7 (`SupportSlots.Slots`). A closed tab (0 slots) stays closed.
- Saved decks keep their slot arrays in the file. FA adds empty slots in memory when decks load (`DeckService.InitAllDeckDataModels`)
  and when a deck opens (`DeckService.CreateDeck(DeckDataModel)`).

## Deck preview (hover in the deck list, lobby / scenario / ranked deck dropdowns)

- `DeckPreview` has one `DeckPreviewCategory` per tab (`_tabRecon` .. `_tabAircraft`). Each one holds a fixed array of prefab boxes,
  `SlotItems` (`DeckPreviewItem`).
- `DeckPreview.Init(DeckDataModel, isReadOnly, compactMode, showDlc, dropSlotCache)` (BA 27085931, RVA 0x5F0710) calls
  `SlotItems[i].Init(i < deckSlots.Length ? deckSlots[i] : null)` for every box and stops at the box count. Deck slots past the
  prefab's boxes are not drawn (Lateralus 2 Dec 2026).
- Native callers: `DeckListButton.EnableDeckPreview` / `UpdateDeckPreview` (armory), `TeamPanelPlayerInfo.OnDeckDropdownHoverEnter`
  (lobby), `ScenarioTabInfoPanel` / `ScenarioInfoPanel.OnDeckDropdownHoverEnter`. The FA ranked page calls it on its own copy.
- FA fix: a prefix on `Init` copies a tab's last box up to the FA count, after it in the same row. Spare boxes get null, as the game's
  own do. If the row is a `HorizontalLayoutGroup` that the boxes now overflow, the spacing gets tighter (not below 2), then the row
  scales down. `FREEDOM_ARROW_DECK_PREVIEW` logs each row's size, box size and layout once.
- 0.9.10-dev.3 test (Lateralus, 2 Dec 2026): the tab rows (`Tab_Recon` ..) have no layout group; the prefab places each box itself, so
  copied boxes sat on the last box. FA now lays out all six tabs on one grid of as many columns as the longest tab (9), in the width the
  7 boxes used: same step and box shape, scaled evenly from the first box's left edge. `FREEDOM_ARROW_DECK_PREVIEW` logs columns, box
  width, step and scale.

## A unit that changed its row (1 Jan 2027)

**Short answer:** a card that is in another row than its unit is now (`Units.CategoryType`) is removed from the deck when the deck loads, with a message (Lateralus). Not seen in the game yet.

- **Base game:** `DeckService.TryFixDeck` (0x7BE160, build 27569374) runs at the start, on save and when a deck goes into a match. It removes a card that the database, the deck's nation or its two specializations no longer have, lowers the count to the limit, removes a transport that is no longer offered, puts the standard option in a loadout slot without a valid one and sets the saved option prices to the new ones. A deck that is over its points stays and is invalid until the player edits it. It never looks at the row. In the five game builds we have (1.2.2.1 to 27569374) no unit changed its row.
- **What went wrong:** the card stayed in the old row and counted for its points. The editor looks for the loadout only in the row of the unit (`Deck.InitializeUnitAvailabilities`) and showed the standard loadout and its price: 10495 points instead of 10485.
- **Now:** `DeckConvert.DropOldRows`, called by the deck guard before `DeckService.PostLoad` (files, imported codes, saves). The message is the one of `DeckChangesPopup.cs`, shown when the player enters the Armory (`ArsenalUnitPreview` on, Home page off). The file keeps the card until the player saves (`DeckFolder.cs`). Log: `FREEDOM_ARROW_DECK_CONVERT ... removed from row`.
- **Units so far:** GJ-11 (1 Dec 2026) and S-70 Okhotnik, RECON -> AIR. 12 of 959 player decks of 29 to 31 Dec have one (9 S-70, 3 GJ-11).

## Document change log

- 2027-01-01 14:24 PST (America/Los_Angeles) — A card in another row than its own: cause of the wrong points in the editor, fix (Lateralus).
- 2027-01-01 15:27 PST (America/Los_Angeles) — Such a card is removed when the deck loads (Lateralus); the editor fix of 14:24 is not needed and is out.
- 2027-01-01 19:35 PST (America/Los_Angeles) — The deck message comes in the Armory, not at the start (Lateralus).
