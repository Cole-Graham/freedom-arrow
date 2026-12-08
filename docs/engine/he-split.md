> **Retired in 0.9.12-dev.1 (Lateralus, 8 December 2026):** replaced by the overpressure sliding scale; see [Overpressure](overpressure.md#0912-sliding-scale-lateralus-8-december-2026).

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

## Document change log
- 2026-12-04 07:4x PST (America/Los_Angeles) — Written when the split was queued for dev (Osama 4 Dec 07:3x).
- 2026-12-06 17:2x PST (America/Los_Angeles) — Lateralus: the main dev line goes back to this simple split; the ammunition classes, hybrid rounds and card changes moved to branch `codex/batch/lateralus/he-heat-split` (dev.32 = that design).
