# Zone value labels ("+2" beside each zone icon)

**Short answer.** FA's zone values are game UI since 11 Dec 2026: TextMeshPro text on FA's own Screen Space Overlay canvas, sorted under every
game canvas, so the unit card, shop and menus cover them. Each value sits level with the zone's own icon. Basis: code (BA build 27085931);
not yet checked in game.

---

**Details**

- Code: `mod/source/conquest/ZoneLabels.cs`, called from `View.DrawWeights` (`Mod.cs`) during `Prototype.OnGUI` (repaint), so the existing
  gates (Escape menu, settings, scoreboard, match end, guarded scenario, replay reasons) still decide when they show. `Prototype.OnUpdate`
  disables the canvas when OnGUI did not place them this frame or the last.
- Why not IMGUI: `GUI.Label` draws after every uGUI canvas, so the old labels showed on top of the buy-menu unit card (Lateralus, 11 Dec).
  A Screen Space Overlay canvas with `sortingOrder` -30000 draws first, under the game's canvases.
- The game's zone icon: `ObjectiveZoneScript.LabelInstance` (`ObjectiveZoneLabel`, a MonoBehaviour with world-space `SpriteRenderer`s
  `_labelProgress`, `_labelCenter`, `_labelCenterIcon`, `_labelBorder`, `_labelBackground`; `HoverPosition` from `_hoverPoint`). FA projects
  `_labelBorder` (else `_labelBackground`) renderer bounds to the screen and puts the value 0.3 x font size right of the box, centred on it.
  The old spot (75 world units above the zone centre, then right) is kept only when no icon is found; it sat ~49 px right and ~20 px below
  the icon centre on Lateralus's 2560x1440 screenshot.
- `ZonePointIcon` (`UI.HUD.GameModes.WarGoals`) is the war-goals bar icon, not the map icon.
- Font: the game's UI font is Inter (`TMP_FontAsset` `Inter-SemiBold`, seen in FA menu logs); found once with
  `Resources.FindObjectsOfTypeAll<TMP_FontAsset>()`. Size = screen height / 56 (25 px at 1440).
- Style (Lateralus 11 Dec 17:4x, picked): C with colour fill. Inter ExtraBold, text colour = the game's own zone colours, read at run time from
  `BAColors` (UI namespace): own team `Player` (+0x110, default #1990E7 = 25,144,231), enemy `Enemy` (= `EnemyColors[0]`, default #E52C23 =
  229,44,35), neutral `Gray` (+0xE0, #B9AEAE = 185,174,174; the game itself uses `White` for unowned zones). Rule from
  `ObjectiveZoneScript.SetColor(TeamSide)` 0x2AF530 -> `GetObjectiveColor` 0x2AEC00; a spectator sees Alpha as Player, Bravo as Enemy.
  Defaults read from `BAColors..cctor` 0x49D650. Thin black TMP outline (outlineWidth 0.2). Owner
  from the mode's captured-zones dictionary (`_capturedZones`).
- Style previews (11 Dec): `work/zone-values-1211/zone-label-styles.png` in BA Codex's work folder: A HUD gold, B pill, C owner-colour glow,
  D minimal (current, default until Lateralus picks).
- Logs: `FREEDOM_ARROW_ZONE_LABELS` canvas made, font, first icon placement / first fallback.
