# Card categories with one option

**Short answer.** The unit card in the Armory does not show a customization category that has only one option (Osama, 27 Dec 2026). The rows stay in the data. `mod/source/runtime-qa/SingleOptionHide.cs` hides the button, for every unit of every country.

---

- A category is a `ModificationsJson` row, an option an `OptionsJson` row. `UnitInfoCard.SetModifications` opens `UnitModificationsPanel` when the unit has at least one category, and switches the panel off when it has none. `UnitModificationsPanel.Init` makes one button per category.
- The patch runs after `SetModifications`: it switches off the button of each category with fewer than two options, and the panel when no button is left.
- Why the rows are not removed: the option gives the unit its turret, armor, engine or sensor; its cost is part of the card price (`Units.Cost` + the option's cost); saved decks store option numbers, and a missing option can make the game repair and save the deck again.
- On 27 Dec 2026: 73 categories on 61 units, 57 of them on a card. A unit that gets a second option later shows the category again without any change here.
- Compiled against game build 27569374. Not seen in a game yet.
