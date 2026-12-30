# The HUD editors (ActualArrow)

**Short answer:** there are two editors on one saved layout. Both load and open with Freedom Arrow. Our minimap size code fights a moved minimap, and the layout code can move
the score panel without the player. Nothing here is fixed yet (investigation for Lateralus, 29 December 2026).
**Both editors are switched off for 1.0.0** (Lateralus, 29 December); the fixes come in a later patch.

- **Battle HUD menu** (HudQuick): the button left of the menu button, top right in a match. Moves the live panels, and hides chat, minimap, marker buttons, groups, tasks
  and voice.
- **Settings > Freedom Arrow > HUD layout > Open editor** (FlatIncomeMod): boxes on a fixed picture, with the sizes of the last match.
- **F10 does nothing.** The key is a setting (`LayoutEditKey`), but no code reads it.

**Off for 1.0.0** (`ThirdPartyOptions.cs`, `HudEditors=false`; true brings all of it back):
- No HUD button in battle, so no menu; no "HUD button in battle" and "Move HUD panels" rows in the settings.
- Panels that a player had hidden in the menu show again. Moved panels stay moved; "Reset all moved HUD panels" in the settings puts them back.
- Problem 1 below can still reach a player with an old saved move.
- Problem 3: `Layout.Heal` is skipped for the score panel (independent of the switch). A shift that is already saved stays until the reset.

---
**Problems found (code read; 1 and 2 also simulated; none seen in a game)**
1. **Moved minimap, marker buttons or group numbers.** `MinimapSize.Put` writes the place it first saw, every 0.5 s, also at 100 %. `Layout.Update` writes the player's place
   every frame. If ours sees the panel first, it shows in the old place for one frame, twice a second. If the editor sees it first, a saved move holds, but a new drag in
   that match lands wrong and a reset does not hold until the next match. Since 5 December 2026 (minimap size).
2. **Hidden minimap.** HudQuick hides with scale 0; `MinimapSize` writes the scale back every 0.5 s, after HudQuick in the frame. Marker buttons and groups: the same.
3. **Score panel moved without the player (probable).** `Layout.Heal` runs for the score panel every 2 s, also when nobody moved it: if a visible part is off the screen at
   that moment, it saves a shift for good. 27-29 December logs: 26 of 240 players with a readable layout have a saved move, 24 of them exactly one panel. 21 of the 26 never
   opened the battle HUD menu in these logs. 4 players went from 0 to 1; 3 of them without that menu in the session before. One saved file read: score panel, 32 units to the
   right. Not proven: the settings editor writes no log line, and the part that goes off the screen is not known.
4. **Shop in the settings editor.** It can be dragged there, but HudQuick locks the shop and puts it back within 0.5 s.
5. **`panels.json` grows.** The scan also stores unit and zone labels and never removes them: 1,489 entries, 173 KB in one file, 1,380 of them labels. The scan walks the HUD
   every 2 s in each match, for every player. Its cost is not measured.
6. **Texts** of both editors are English or Russian only, no Chinese.
7. **The AIR DEFENCE TARGETS panel** cannot be moved by itself: it is registered, but both editors leave it out. It follows the orders panel.

**What works with our HUD:** score box rows, ticks and tooltips are children of the score panel and move with it; zone shapes are children of the minimap; refund rings and
K/D income are on the shop, which is locked; the plane cards and the order name bar are measured each frame ([order name bar](order-name-bar.md)).

**Rule:** do not write `anchoredPosition` of a panel of `HUD Canvas`, `MiniMap` or `ShopCanvas` itself. `Layout.Update` takes a place it did not set as the new base and adds the
player's shift again. Move a child.

**Code:** `FlatIncomeMod.Layout`, `.HudEditor`; `HudQuick.Editor`, `.Rules`, `.Hider`. Saved in `UserData/FlatIncomeMod/layout.json` (shifts) and `panels.json` (sizes).
Use in the logs of 303 players: 31 opened the battle HUD menu, 2 opened its editor.

## The HUD button also set the language (29 Dec 2026)

**Short answer:** with the HUD button off, HudQuick never read the game language and stayed on Russian. 1.0.0 showed DAMAGE DEALT, DAMAGE TAKEN and MISSILES INTERCEPTED after a match in Russian (Lateralus).

- `HudQuick.Text.Ru` starts as true. `Text.Detect` corrects it, and in a match only `Corner.Build` called it, which `ThirdPartyOptions` skips since `cdc72a1a`.
- `ZhOptions.Russian` is now the one answer for TeamVoice, HudQuick and ArrowQueue: Russian only when the game is in Russian; while the language is not known, only when Windows is in Russian. It stands in for `HudQuick.Text.Detect` and `ArrowQueue.Game.LangRu`, which took "not known" for Russian.
- Checked on 29 Dec 2026, all 12 DLLs and all text files of 1.0.0: Russian texts are only in ArrowQueue, TeamVoice, HudQuick, FATow and FreedomArrowReplay. FATow is English unless its own setting says otherwise. FreedomArrowReplay follows the same rule now.
- Checked: every other third-party method we skip (`Economy.Draw`, `Corner.Update`, `Hider.Apply`, `Layout.Heal`, `CompactScorePanel.Update`, `ModTab.Layout`, `ModTab.Open`, `Flow.Host`, `Flow.Begin`, `Game.HasBots`) does nothing else that is missing. `Corner.Build` also picked HudQuick's font, but the labels after a match copy the font of the text next to them.
- Before you skip a method of a third-party DLL, read everything it does (ilspycmd), not only the part you want off.

## Document change log
- 2026-12-29 10:18 PST (America/Los_Angeles) — First version (Lateralus).
- 2026-12-29 10:23 PST (America/Los_Angeles) — Both editors off for 1.0.0 (Lateralus).
- 2026-12-29 10:25 PST (America/Los_Angeles) — Automatic shift of the score panel skipped (Lateralus).
- 2026-12-29 15:56 PST (America/Los_Angeles) — Russian headers after a match: cause and fix (Lateralus).
- 2026-12-29 16:34 PST (America/Los_Angeles) — One language rule for all third-party texts, list of what was checked (Lateralus).
