# HE / HEAT split

**Short answer:** artillery, bombs and cruise missiles hit the target's **KE** armour, not its HEAT armour, counted at most 250. The damage formula is unchanged. Slat, ERA and composite HEAT kits no longer stop blast. Infantry and units whose KE and HEAT armour are equal are unchanged. Queued 4 Dec 2026 (Osama, Lateralus); calculated, not yet measured in a game.

## Rule

```text
healthLoss = baseDamage × P² / (P² + A²)      vanilla: A = HEAT armour of the face
A = min(KE armour of the face, 250)          in-scope rounds, real hits only
```

- `baseDamage` already includes the blast falloff (`damage-falloff.md`). `P` is the round's penetration.
- Face: the geometric face (`GetArmorSideFromShotVector`); Top only when the round comes down steeper than 30 degrees, because every in-scope round has `OverpressureRadius` 0.
- Only real hits (`GetPenetrationForShell` ran first). AI shot scoring still uses HEAT.

## Rounds (`tools/pla-specs/he_split_1204.py`, `UserData/FreedomArrow/he-split.json`)

- Howitzer, mortar and MLRS HE (TrajectoryType 20, 30, 40): penetration unchanged.
- Bombs (400, 410, Snakeye and FAB-ShL included, guided included): penetration 30.
- Land-attack and anti-ship cruise missiles (Tomahawk, JASSM, AGM-86D, Kh-101, Kh-55SM, Kh-32, 9M728, CJ-10/10K, YJ-12/15/18, HF-IIE, AGM-84, JSM, Kh-35U, Kh-31A, YJ-83K): penetration 150.
- Out: cluster, smoke, WP, incendiary/napalm, thermobaric, ballistic, hypersonic (ARRW, MAKO, YJ-21, Kinzhal), 400-penetration low-damage missiles, nuclear, SY-400.
- SEP v3 armour rows 2000402-2000407: KE top 60 -> 80 (shared with Abrams X and the Euro preview tanks that use them).

## Runtime

`mod/source/conquest/HeSplit.cs`: postfix on `BattleSystemHelpers.CalculateHitDamage`, priority First, scales the result by `f(KE capped) / f(HEAT)` with armour from `GetArmorBySideAndType`. Each changed hit is a `he_split` shot-log line (round, face, both armour values, damage before and after).

## Ammunition classes and hybrid rounds (Lateralus 6 Dec 2026)

**Short answer.** Every round is HE, HEAT or HEAT hybrid, from Lateralus's sheet (<https://docs.google.com/spreadsheets/d/1rnM0sljJ7cFtk1Znuc1_QKzIiUmOayHa2TupR9RiLLo/edit>, data `tools/pla-specs/lateralus/ammo_class_1206.json`). HE rounds use KE armour (this split) and read "### mm HE" with no type icon. HEAT rounds are unchanged. Hybrid rounds are HEAT against vehicles; against infantry they use a hidden penetration (20 mm) and their own Infantry Damage, which the detailed card shows above Damage.

---

*Details:*
- **Rule (Lateralus):** a shaped charge does HEAT damage, no shaped charge does HE damage; ballistic and cruise missiles are HE; cluster munitions (game Cluster trait: `NoDamageFalloff` set and no damage over time) are HEAT; hybrids are tank HEAT, HESH, HEDP, M72A7, Carl Gustaf m/84 and RMG. A round is a hybrid only if it can target infantry.
- **Data:** `ammo_class_1206.py` adds the HE rows to `he-split.json` "rounds" (kind `class`) and writes "hybrid" `{id: {pen, damage}}`. No table fields change: ArmorTargeted stays HEAT, so the AI shot scoring and the vanilla card still treat these rounds as HEAT.
- **Hybrid hook:** the same `HeSplitAfter` postfix. Target `UnitData.Type == Infantry` → `result × (infantryDamage / Damage) × f(infantryPen) / f(pen)`, same armour, f(A) = P²/(P²+A²). Direct and blast hits both reach `CalculateHitDamage` through `ShellHitSystem.DealUnitDamage` ([damage-falloff.md](damage-falloff.md)). Shot log line `hybrid_inf`; the first 3 also in `Latest.log` as `FREEDOM_ARROW_HYBRID`.
- **Cards:** `mod/source/runtime-qa/AmmoTypeLabel.cs`. The orange icon on the expanded card is its ammo type icon, chosen in `AmmoInfoExpansionPanel.Init` from ArmorTargeted (display only). The traits row is separate: laser guided, top attack, napalm, SEAD, cluster (`SetAmmoTraits`).
- **Not tested in a game** when written. Air armour has equal HEAT and KE values on every face (130 of 130 rows), so HE anti-air does the same damage to aircraft as before.

## Document change log
- 2026-12-04 07:4x PST (America/Los_Angeles) — Written when the split was queued for dev (Osama 4 Dec 07:3x).
- 2026-12-06 16:0x PST (America/Los_Angeles) — Added ammunition classes, hybrid rounds and the card changes (Lateralus "ok queue it").
