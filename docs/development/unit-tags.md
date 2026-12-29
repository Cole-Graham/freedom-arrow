# Unit tags: DEV, PREVIEW, TEST, NEW

**Short answer.** A tag on the unit's picture says how finished it is, not its name. One list is kept by hand: `tools/pla-specs/dev-only-units.json`. The build works out
the rest. Lateralus, 28 December 2026. Compiled and checked on the data; not yet seen in the game.

---

**What each tag means** (`tools/pla-specs/unit_status.py`; no unit has two of them)

- **DEV** (green): on `dev-only-units.json`. Dev builds only. ROC is there as a whole (`name_starts`).
- **PREVIEW** (green): used only by a "(Preview)" specialization and not on the list. Ships in releases.
- **TEST** (yellow): one of our units that no visible specialization uses, as a card, a transport or a loadout. Goes before DEV. The game's own unused units have no tag.
- **NEW** (yellow): shows a player which units the mod added. It stays until that player clicks the unit, in every version. Each unit that a finished specialization offers and that
  0.9.16c did not have gets it by itself (`units-0.9.16c.json`); the 19 older ones are a list in `unit_labels.py`. Not on preview specializations. A whole new nation (China) has the tag on its flag instead, in
  the Arsenal and in the New battlegroup window, until the player clicks the flag. The other
  three go before it.

**Where they show**

- Armory, deck slots, unit browser and the unit lists of the scenario editor: bottom left of the picture. Unit card: between the Front and Sides armour.
- A public release or RC does not list DEV and TEST units in the scenario editor. A scenario that already uses one keeps it.

**Who reads the list**

- `release_content_1128.py` (cards, transports, loadouts), `package.py` (models), `roc_hook.py` (ROC rows), `unit_labels.py` (the tags, `unit-labels.json`),
  `tools/native-models/build-sets.sh` (a copy on the PC; `native_hook.py` stops a release with an old copy). The stat card of preview units: `PreviewCards.cs`.
- The build stops on a unit name with DEV, TEST or Test in it.

**To do it**

- Make a unit dev only: add its internal Name to the list, with the reason.
- Ship a unit: take its line out, with the message of Osama or Lateralus in the commit. In a "(Preview)" specialization it is then PREVIEW by itself.

**Game code** (BA build 27569374): `UnitSearchPanel.Load` 0x1DB280 is the unit list of every editor window. It makes nation rows only for Russia and the USA;
`EditorUnits.cs` adds one for each other nation that has a visible specialization.

## Document change log

- 2026-12-28 12:32 PST (America/Los_Angeles) - Page created (Lateralus).
- 2026-12-29 10:47 PST (America/Los_Angeles) - The NEW tag works by itself from 1.0.0 (Lateralus).
- 2026-12-29 10:56 PST (America/Los_Angeles) - The NEW tag has no end by version: each player clears it by a click (Lateralus).
- 2026-12-29 11:0x PST (America/Los_Angeles) - NEW on the flag of a whole new nation (Lateralus).
