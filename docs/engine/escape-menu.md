# Escape menu (EscapeMenu)

`Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.EscapeMenu` (TypeDefIndex 3517, build 27085931). One menu serves battle, editor test and replay; the
game shows or hides rows per mode. Static `IsActive` is true while it is open.

Button fields (top to bottom): `_hotkeysButton`, `_returnToMEButton` (editor), `_restartMissionButton` (editor/missions),
`_surrenderButton` (`RemoteTimerButton`, online), `_leaveMatchButton`, `_endReplayButton` (replay), `_settingsButton`,
`_returnToMainMenuButton`, `_exitToDesktopButton`, `_resumeButton`. Hidden rows keep their slot, so the column has gaps. Measured at 1440p:
rows about 105 px apart; the gap between Exit to desktop and Resume is free in both battle and editor (about 126 px, 94 canvas units).

## FA additions (0.9.11, `EscapeMenuExtras.cs`)

- The BROKEN ARROW logo image is hidden (`Graphic.enabled = false`) and `menu-art/title.png` is drawn in its place, sized between the
  first visible button and the logo top + 60 %. The logo is found once per menu object: an Image/RawImage above the first button, not inside
  a Selectable, under 40 % of the screen high and 50 % wide; a name or sprite with "logo" wins, else the largest. The log line
  `FREEDOM_ARROW_ESCAPE_MENU logo candidates:` lists what was considered.
- MUSIC PACK and VOICE LINES cards (FA Music) in the gap above Resume, 84 units high (112 px at 1440p) or lower if the gap is smaller.
  Below 48 units they go right of the menu column. FA Music is called by reflection (`FAMusic.Player.CyclePack/CycleVoices`,
  `CurrentPack/CurrentVoiceMode`), so no new Models & music version is needed; without FA Music there are no cards.
- All objects are children of the EscapeMenu object, so they open, close and fade with it. Layout is re-measured every 0.5 s while
  the menu is open and logged when it changes.
