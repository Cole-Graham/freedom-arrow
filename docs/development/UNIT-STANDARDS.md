# Unit standards

Lateralus, 26 November 2026: "When Osama is making new units they should use all the mod's design standards for reloading, etc."

Every rule below is checked on each run of `tools/pla-specs/batch_0_9_5b.py`, including `--check`. A new or changed squad that breaks a rule stops the batch with the reason. To change a rule, change its check in the same commit.

## Infantry launchers

- **Disposable launchers (Weapons.Type 63, magazine 1) hold one round per carrier.** More rounds means more carriers (`SpecialWeaponId`), never `WeaponAmmunitions.Quantity` > 1 (Lateralus 23 Nov). Only vanilla's MRO-Z ×4 and RPO-M ×2 are exempt. Check: `disposable_launchers_1123.check`.
- **Disposable squad rate = 12.16 × carriers^(1/3) per minute** (Lateralus, 0.5 dev.35; `mod/squad-rof-contract.json`). `SquadReload.cs` sets each squad's reload to 60 × carriers ÷ rate from `squad-reload.json`. The batch rebuilds that table from the current squads every time (`unit_standards.squad_reload_table`), so new squads and changed carrier counts are always included.
- **Reusable launchers (Type 62, magazine 1) fire at a fixed squad rate: 10 per minute with 1 carrier, 15 with 2,** counted from the carriers still alive (`SquadReload.cs`, Lateralus 26 Nov). A squad may carry **1 or 2** of one reusable launcher. Check: `unit_standards.check`.
- **Launcher type matters.** The rate rules read Weapons.Type (62 reusable, 63 disposable). A new launcher must have the right type.

## Infantry weapons

- **One name, one set of stats** (Lateralus 26 Nov). An infantry weapon fires the same round, at the same damage, on every squad. Do not make per-squad tier variants (the vanilla T1/T2/T3 pattern). Vehicle-mounted weapons may differ. Check: `unit_standards.check`, on every squad in a deck, with no exceptions. Squads in no deck are not checked; vanilla keeps hidden tier variants there.
- **One main gun per soldier** (Lateralus 26 Dec 2026). Main guns are all small arms (rifles, DMRs, sniper and anti-materiel rifles, SMGs, machine guns, shotguns) and the magazine-fed launchers M32, MGL-140, RBG-6, RG-6, M-25 and MTL-30. Under-barrel launchers, GM-94, TKB-0257, ARWEN 37, rocket launchers and flashbangs are secondary weapons.
  - **Exception:** elite teams of 6 men or less without MANPADS or powerful anti-tank weapons. Each man with two main guns brings half the ammunition for both: `Quantity = round(normal × (carriers − two-gun men ÷ 2) ÷ carriers)`. The list is `unit_standards.TWO_GUNS`; a new team needs Lateralus or Osama.
  - Check: `unit_standards.main_guns`, on every squad in a deck. The half ammunition is not checked for new teams.
- **Reuse rows.** Link existing weapon, round and ability rows when the stats are the same. Copy a row only when the stats really differ, and say why in the commit. No `[TEST]` copies (Lateralus 26 Nov).

## One unit, one spec

- **No unit has a card in two specs of its country, except a supply truck** (Osama 25 Dec 2026: "we have so many shared units between SAS And the UK Mech spec, we never share unless its a logistic truck"). A second spec gets its own unit. Check: `unit_standards.one_spec`, on the final tables. 18 units that were shared before the rule (5 of the base game, 5 recon units of Russia and the USA, 8 of China) are on its list `FOUND_1225` until Osama decides; do not add to it.
- **A squad rides only vehicles of its own spec.** A ride that has a card must have it in the squad's spec, except a supply truck. A ride without any card is a transport only, as most IFVs and APCs of the base game are. Same check.

## Aircraft

- **European combat aircraft and helicopters have one "Weapon package" slot with role loadouts, as the China aircraft have** (Osama 25 Dec 2026). A name is "Role (main weapon)" without quantities, the load comes from the CMO database, the weapons are the ones the aircraft carries in Europe. Checks: `euro_packages_1225`, `osama_loadout_names_1224.check`.

- **Every anti-radar missile of a plane has the numbers of the AGM-88 HARM** (Osama 28 Dec 2026: "SEAD missiles are all HARM stat copies"). Name, picture, model, sound and effect are its own, and the loadout price follows the HARM's price per missile. Exceptions, by number, in `unit_standards.SEAD_EXCEPT`: the base game's Kh-31P and AGM-122, and the two Chinese copies of the Kh-31P until Osama decides them. Check: `unit_standards.sead`.

## Stealth

- **No unit has more than 3 stealth on its card**, planes and dev-only units included (Lateralus, 28 December 2026: "we would never use anything higher than 3 stealth").
- The tables hold 1 ÷ the card value, so 3 is `0.333`. The check reads `Stealth` and `CurrentStealth` of every unit and `StealthOverride` of every loadout option: `unit_standards.max_stealth`.

## Data the game needs

- **Every weapon row on a unit needs an ammo row**, or the game drops all Freedom Arrow data. Check: `weapon_coverage_check`.
- **Every loadout category has a standard option**: one with `IsDefault`, or one with `Order` 0. The game gives a fresh card nothing for a category without one, so no gun for a weapon category (28 December 2026). A spec script that keeps only some options of a copied category counts their `Order` again from 0. The check is `unit_standards.default_options`.

## Document change log

- 2026-11-26 17:3x PST (America/Los_Angeles) — Created: launcher and infantry weapon standards, enforced by the batch (`unit_standards.py`); the disposable squad rate table is now rebuilt from the data each build.
- 2026-11-26 17:4x PST (America/Los_Angeles) — Removed the KNOWN exceptions: in decks, Ksp 58B (1.8) and M249 Para (2.4) already have one damage; the other values are on squads in no deck.
- 2026-12-25 19:06 PST (America/Los_Angeles) — One unit, one spec; European aircraft with weapon packages (Osama).
- 2026-12-25 19:24 PST (America/Los_Angeles) — Rides belong to the squad's spec (Virgil, on Osama's one-spec rule).
- 2026-12-26 21:2x PST (America/Los_Angeles) — One main gun per soldier, with the small-team exception (Lateralus).
- 2026-12-28 15:42 PST (America/Los_Angeles) — Stealth: 3 is the highest (Lateralus).
- 2026-12-28 17:25 PST (America/Los_Angeles) — Every loadout category needs a standard option (Virgil, V209).
- 2026-12-28 21:49 PST (America/Los_Angeles) — Aircraft: every anti-radar missile of a plane is a copy of the HARM (Osama).
