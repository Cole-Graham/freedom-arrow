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

## A card in another row than its own (1 Jan 2027)

**Short answer:** a saved deck keeps a card in the row it had when the deck was made. If we move a unit to another row later, the editor showed the default loadout and price for that card; the deck list was right. Fixed in `DeckWrongRow.cs`, not seen in the game yet.

- Units that moved from RECON to AIR: GJ-11 (1 Dec 2026) and S-70 Okhotnik. 12 of 959 player decks of 29 to 31 Dec have one of them in RECON (9 S-70, 3 GJ-11).
- Editor: `Deck.InitializeUnitAvailabilities` (0x79E6D0, build 27569374) looks for the card only in the row of its `CategoryType`, else default loadout. `Deck.InitializeCategoryPoints` adds these prices. A loadout change books the difference to the loadout in the deck (`ChangeUnitOptions`).
- List and preview: `Deck.GetTotalPoints`, base price + option prices in the deck file. Lobby and save: `DeckService.ValidateDeck`, base price + today's prices of the options in the deck; a row may go 10 % over, the total may not.
- The card stays in the old row and counts for the points of that row. To change `CategoryType` of a unit again means the same for old decks.

## Document change log

- 2027-01-01 14:24 PST (America/Los_Angeles) — A card in another row than its own: cause of the wrong points in the editor, fix (Lateralus).
