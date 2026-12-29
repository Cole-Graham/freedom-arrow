# Weapon trait tooltips on the unit card

**Short answer:** the small icons in a weapon's trait row (Close quarter, Suppressed, Reloadable launcher, radar, ...) show a bold title, normal text below it and, where we
add a side note, grey text after a small gap.

- Write a trait tooltip as `Title\nText`. Only the first line is the title.
- A side note goes last, in the grey of the score box tooltips: `\n<size=45%> </size>\n<color=#A0A8A2>...</color>`.

---
**Details (read from game build 27569374, not yet seen in game)**
- Cause: `UnitInfoCard.SetTraitItem(Sprite, string)` writes the whole string into the tooltip's title and never writes its text, so everything was in the bold title font.
- Fix: `LauncherClassCard.TitleAfter`, a postfix on that method, splits the string at the first line break. The items are pooled, so a string of one line clears the text.
- It runs for every trait icon of the selected weapon, on every unit card. It covers our launcher and radar icons and the game's Autoloading, Radar required, Suppressed and
  Close quarter icons.
- Not covered: the ammunition icons (Incendiary, Anti-radiation, Cluster) and the unit's own rows (Armor points, Stealth, ECM, ...). Those are the game's own texts, built
  by other methods.
- Log: `FREEDOM_ARROW_TRAIT_TITLE`.

## Document change log
- 2026-12-28 22:36 PST (America/Los_Angeles) — First version (Lateralus).
