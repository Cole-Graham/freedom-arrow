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
