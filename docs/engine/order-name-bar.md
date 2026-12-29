# The bar with an order's name and hotkey

**Short answer: it stands above the AIR DEFENCE TARGETS panel, so that panel does not jump any more** (Lateralus, 28 December 2026). Code:
`mod/source/runtime-qa/OrderHintBar.cs`. Not seen in a match.

- Units without that panel: the bar is where the game puts it, right above the orders.
- A player who moved the panel away with the HUD editor (F10) gets the bar in the game's place too.

---
**Details (HUD Canvas prefab of 7 Nov 2026; FlatIncomeMod decompiled)**
- Game: `HUD Canvas/OrdersPanel` is 262 x 192, bottom right. `HintsTitle` (name and hotkey, 36 high) stands at y 200 and `HintsDescription` (44 high) at y 240, both
  with fixed places and no layout group. `ButtonHints` (on `OrdersPanel/ActionPanel`) switches them on at a mouse-over.
- Cause of the jump: `FlatIncomeMod.TargetFilter.Place` runs each frame while its panel shows and puts the panel 6 units above everything visible in the OrdersPanel,
  so also above the name bar.
- Fix: a prefix on `Place` gives the two bars scale 0 while it measures, the postfix gives the scale back and lifts the bars over the panel (8 units above it), also
  while they are off. No game method is hooked.
- Log: `FREEDOM_ARROW_ORDER_HINT`.

## Document change log
- 2026-12-28 22:03 PST (America/Los_Angeles) — First version (Lateralus).
