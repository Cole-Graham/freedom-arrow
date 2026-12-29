# The bar with an order's name and hotkey, and the plane cards

**Short answer: it stands above the AIR DEFENCE TARGETS panel, so that panel does not jump any more** (Lateralus, 28 December 2026). Code:
`mod/source/runtime-qa/OrderHintBar.cs`. Not seen in a match.

- **Plane cards** (bottom right): they go up while the AIR DEFENCE TARGETS panel shows, because it covered their lowest row (Lateralus, 29 December 2026). They keep the
  60 units of space they have above the orders, so the name bar fits between. They come down when the panel has closed and the mouse is off them.
- Units without that panel: the bar is where the game puts it, right above the orders.
- If the panel stands somewhere else, the bar is in the game's place too. (The panel follows the orders panel; the [HUD editors](hud-editor.md) cannot move it by itself.)

---
**Details (HUD Canvas prefab of 7 Nov 2026; FlatIncomeMod decompiled)**
- Game: `HUD Canvas/OrdersPanel` is 262 x 192, bottom right. `HintsTitle` (name and hotkey, 36 high) stands at y 200 and `HintsDescription` (44 high) at y 240, both
  with fixed places and no layout group. `ButtonHints` (on `OrdersPanel/ActionPanel`) switches them on at a mouse-over.
- Cause of the jump: `FlatIncomeMod.TargetFilter.Place` runs each frame while its panel shows and puts the panel 6 units above everything visible in the OrdersPanel,
  so also above the name bar.
- Fix: a prefix on `Place` gives the two bars scale 0 while it measures, the postfix gives the scale back and lifts the bars over the panel (8 units above it), also
  while they are off. No game method is hooked.
- Plane cards: `HUD Canvas/AirVignettePanel` is a ScrollRect, 378 x 236 at y 252, rows of cards from the bottom up. The panel stands from about y 198 to 332. We move its
  `Viewport` and scrollbar, not the panel object: FlatIncomeMod's [layout code](hud-editor.md) takes a place it did not set as the new base and would add the player's own shift again
  each frame. While the cards are up the editor can draw their box higher; saved places are not changed.
- The cards wait for the mouse because `AirVignetteButton` knows a double click (camera to the plane): the first click selects the plane and closes the panel.
- Log: `FREEDOM_ARROW_ORDER_HINT`.

## Document change log
- 2026-12-28 22:03 PST (America/Los_Angeles) — First version (Lateralus).
- 2026-12-29 10:10 PST (America/Los_Angeles) — Plane cards go up with the panel (Lateralus).
- 2026-12-29 10:18 PST (America/Los_Angeles) — Corrected: F10 opens nothing, and the panel cannot be moved by itself.
