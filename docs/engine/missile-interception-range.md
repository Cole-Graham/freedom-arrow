# Range of ground air defence against missiles (SEAD, cruise, ballistic)

**Short answer:** it depends on the missile, not on the SAM. When a missile is made targetable, the game gives it a fixed altitude level: SEAD and ordinary guided missiles are **Low**, ballistic missiles are **High**, and cruise missiles are **Low** unless the last digit of their `LoftHeight` is 5 or more (then **High**). A SAM's range against that missile is its `LowAltRange` or `HighAltRange` for that level (each falls back to `GroundRange` if 0), times the radar modifier for that level when its radar is on, times the anti-missile factor (`NonSeadProjectileRangeOverride` / `SeadProjectileRangeOverride`, else the BattleSystemSettings multiplier). The radar modifier is applied twice in that path; the target search radius applies it once, which likely caps the result (calculated, not measured).

*Details (read from GameAssembly 1.2.2.1 with the il2cpp dump; not measured in a game):*

## 1. The missile's altitude level

`ProjectileSpawnerHelper.MakeShellTargetable` (RVA `0x7DEB60`) builds a unit for an interceptable missile (unit `HealthComponent` 1.0 HP, `FogOfWarComponent`, `ShootPriorityComponent`, `CounterMeasuresComponent`) and sets `AltitudeComponent.GlobalAltitudeLevel` (`0x18`) once. From the round (`Ammunitions`):

| Round | Unit type set (`Units.Type`, `0x7C`) | GlobalAltitudeLevel |
| --- | --- | --- |
| `TrajectoryType` 300 (ballistic) | `BallisticMissile` 1024 | **High** (2) |
| `TrajectoryType` 200 (cruise) | `CruiseMissile` 512 | **High** if `LoftHeight % 10 >= 5`, else **Low** |
| other, `Seeker` 200 (anti-radiation) | `SEADMissile` 256 | **Low** (1) |
| other | unchanged (projectile) | **Low** (1) |

`AltitudeSystem.UpdateAltitudeLevel` only updates helicopters and planes, so a missile keeps this level for its whole flight, at any real height.

0.9.6 cruise rounds that are **High** (`LoftHeight` 2506): AGM-183A ARRW, Kh-47M2 Kinzhal, MAKO, YJ-21. All other cruise rounds (Tomahawk class, AGM-84, JASSM, Kh-101, CJ-10, Kh-32 with 1994, …) are **Low**.

## 2. Range against a target

`BattleSystemHelpers.GetAmmoShootingDistance(shooter, target, ammo)` (RVA `0x7D6330`):

```text
if target has <component at the first check>:   return LowAltRange     (earlier decode: airdrop)
base by target GlobalAltitudeLevel:
  Ground: GroundRange
  Low:    (LowAltRange  or GroundRange) × m      m = shooter radar RadarLowAltWeaponRangeModifier (radar on), else 1
  High:   (HighAltRange or GroundRange) × m      m = RadarHighAltWeaponRangeModifier (radar on), else 1
if target Units.Type & 0x780 (projectile / SEAD / cruise / ballistic):
  v = target is SEAD (seeker 200) ? ammo.SeadProjectileRangeOverride : ammo.NonSeadProjectileRangeOverride
  if v == 0: v = BattleSystemSettings.RANGE_MULTIPLIER_AGAINST_SEAD_PROJECTILES / _NON_SEAD_PROJECTILES
  range = v >= 100 ? v × m          (absolute range)
                   : v × base × m   (multiplier; base already holds m, so m is applied twice)
```

Callers include the target evaluation, shell selection, missile spawn and `IsKinematicallyAbleToInterceptTarget` (RVA `0x7D8DA0`, which calls it after `GetPredictedShootParametersToTarget`).

**Data in 0.9.6:** no round sets `NonSeadProjectileRangeOverride`. Two rounds set `SeadProjectileRangeOverride` = 1100 (an absolute range against SEAD missiles): vanilla ammo 465 `Missile AA AIM9 Ground` (SLAMRAAM 389, MML 393, NASAMS 508; FA does not change it) and FA ammo 2019358 `PLA HHQ-10 missile` (HHQ-10 1273, copied from 465). Every other round uses the settings multipliers 1.0 / 1.0 (13 Nov decode of BattleSystemSettings), so `range = base × m` = level range × m². Read from the released `FreedomArrow-0.9.6.bamod` (sha256 `98e0e962…`) merged over the 10 Nov vanilla tables.

## 3. The search radius

`GetAmmoMaxShootingDistance(shooter, ammo)` (RVA `0x7D60C0`) returns the largest of `GroundRange`, max(`LowAltRange × mLow`, `HighAltRange × mHigh`) and the anti-missile values built from that air maximum. With factor 1.0 that is max(Ground, Low × mLow, High × mHigh): the radar modifier once. If, as in the earlier decode, the target search uses this radius, the effective anti-missile range is min(level range × m², search radius) (calculated).

## 4. Worked examples (0.9.6 data, radar on, calculated)

- Long-range radar row 59 (Patriot, S-400, Buk, HQ-9, HQ-16, IRIS-T SLM): m = 2.0 low, 3.0 high. PAC-3 (Low/High 975): ballistic (High) 975 × 9 = 8775, search radius 2925 → about **2925** (5850 card m); SEAD or Low cruise 975 × 4 = 3900 → about **2925**. Radar off: 975 either way.
- SHORAD radar row 60 (Pantsir, Tor, FK-2000, HQ-17): m = 1.25 low, 1.0 high. Tor 9M331 (Low 1100, High 675): SEAD / Low cruise 1100 × 1.5625 = 1719, search 1375 → about **1375**; ballistic / Kinzhal / ARRW (High) **675**.
- AIM-9 ground round (ammo 465 / HHQ-10 2019358, Low 1050, High 775, SEAD override 1100) on SHORAD radar row 58/60 (m = 1.25 low): SEAD missile 1100 × 1.25 = 1375, search radius 1050 × 1.25 = 1312.5 → about **1312** (2625 card m); radar off 1100, search 1050 → about **1050**. Without the override it would be 1050 × 1.5625 = 1641, also cut to 1312, so the override changes little if the search radius applies. Cruise and ballistic missiles use the normal 1.0 path.
- Which missile types a SAM may shoot at all is its round's `TargetType` bits: 256 SEAD, 512 cruise, 1024 ballistic (`IsAntiProjectileSAM`, RVA `0x7D8920`).

## 5. Not verified

- Which component the first check in `GetAmmoShootingDistance` reads (airdrop in the earlier decode) and the name of the component compared with 200 for SEAD (read as the missile's seeker type).
- That the target search uses `GetAmmoMaxShootingDistance` in 1.2.2.1 (read in the earlier version).
- The BattleSystemSettings multipliers are from the 13 Nov decode (pre-1.2.2.1).
- Nothing here has been measured in a match.

## 6. "Hypersonic" missiles: why the fast ones are hard to intercept (1 Dec 2026)

**Short answer:** our hypersonics are two different kinds of round. The air-launched ones (Kh-47M2 Kinzhal, AGM-183A ARRW, YJ-21, MAKO) are vanilla-style cruise missiles (`TrajectoryType` 200) that loft to 2506 m at 85° and then dive almost straight down. Vanilla flies the Kinzhal at 1000; FA set all of them to 600 on 24 Nov (1631c9b9, 41127521) so that SAMs engage. The ground ones (DF-17/ZF, LRHW Dark Eagle) are ballistic (`TrajectoryType` 300) at 1200, acceleration 300 (vanilla ballistics 800 / 100). Every SAM interceptor in the data flies at 800.

*Details (data read from the 0.9.9 development batch; mechanics from code reads; nothing measured in a match):*
- **Engage only if the interceptor arrives in time.** `IsKinematicallyAbleToInterceptTarget` (section 2) predicts the intercept time and requires it to be no longer than the target's remaining flight. A cruise missile in its near-vertical dive from 2506 m has about 2506 / v seconds left: 2.5 s at 1000, 3.1 s at 800, 4.2 s at 600. An HQ-9 / PAC-2 class round (acceleration 300, MaxSpeed 800) needs about 2.7 s just to reach full speed (about 1070 m flown). That is the likely reason a 1000-speed dive is rarely engaged and 600 is (calculated, not measured).
- **Lead needs speed.** BAManager's notes (third-party TrajectoryEditorMod 1.2.7, source read only, not run) give `START_LEAD_MISSILE_SPEED_PROPORTION` 0.4 and `FULL_LEAD_MISSILE_SPEED_PROPORTION` 0.9: an interceptor leads its target only from 40 % of its MaxSpeed, fully from 90 %. While accelerating it chases where the target is, which loses against a faster target.
- **How missile lead works (code, `MissileGuidanceSystem.InternalUpdate` 0x806E90, 1.2.2.1):** the round's `TrajectoryType` picks the guidance. 100 `PursuitMissile` aims at the target's current position (no lead). 120 `LeadMissile` uses lead coefficient 1.0. 110 `LeadPursuitMissile` uses 0.64 (0x807EAA), so it aims only 64 % of the way to the full intercept point. The coefficient is then multiplied by k = clamp((v − 0.4 × MaxSpeed) / (0.9 × MaxSpeed − 0.4 × MaxSpeed), 0, 1), v = the missile's current speed (0x807F5A–0x807F97; the system copies `START_/FULL_LEAD_MISSILE_SPEED_PROPORTION` 0.4 / 0.9 from the settings, fields 0x68 / 0x6C). So no lead below 40 % of MaxSpeed and full lead from 90 %. A stack flag skips the ramp (keeps the full coefficient); what sets it is not traced. Target velocity comes from `BattleSystemHelpers.GetTargetSpeed`.
- **The heading itself (code, 0x807F9C–0x808121, partly traced):** guidance does not compute a time-to-go or an intercept point. The target velocity (×lead coefficient) is split with `Vector3.OrthoNormalize` against the line of sight; the missile steers so that its own velocity across the line of sight matches the target's (a constant-bearing / collision-course heading), using its **current** speed. If the across-line-of-sight component is larger than the current speed × a per-missile factor (`[rdi+0x40]`, not identified), another branch is taken (not traced). So a slow, still-accelerating interceptor cannot yet match a fast crossing or diving target; its future speed is not used.
- **Data:** all 296 anti-air missile rounds in 0.9.8d (40 of them can engage cruise or ballistic missiles: PAC-2/3/MSE, SM-6, S-300/350/400, Buk, Tor, Pantsir, HQ-9/16/22, …) are type 110. None uses 120.
- **Ballistic window.** Type 300 rounds can be engaged only between `INTERCEPTION_MINIMAL_TRAJECTORY_PROPORTION` 0.33 and `..._MAXIMAL_...` 1.0 of their trajectory; apex `BALLISTIC_MISSILES_APOAPSIS` 2500 m. These are global `BattleSystemSettings`, not per round. A type 300 path is precomputed (`TrajectoryStruct.PointHeights`, one height per `DistanceDelta`); BAManager reshapes it per round in a `ProjectileSpawnerHelper.SpawnTrajectoryShell` prefix and scales `ShellSpawnData.InitialSpeed` in `SpawnTrajectoryShell` / `SpawnMissile` prefixes.
- **Missile speed after the motor.** After `BurnTime` a guided missile loses `MISSILE_DECELERATION_PROPORTION` 0.13 × MaxSpeed per second and dies below `MISSILE_DEATH_SPEED_PROPORTION` 0.3 × MaxSpeed.
- **Levers (proposals, none built):** a terminal-phase speed hook (fast climb and cruise, slower final dive, as the real Kinzhal); per-round interception window for type 300; faster anti-ballistic interceptors (PAC-3, SM-6, HQ-9, S-300/400 class); or a different height profile. Each needs a Skirmish test with SAM engagement logging.
- The game updated on 1 Dec 2026 (Steam build 27034064); re-check these settings and RVAs after the port.

## 7. The fire decision against a missile, and the Dark Eagle cut-off (20 Dec 2026)

**Short answer:** a SAM fires at a missile only when its predicted intercept time is no longer than the missile's remaining time to impact. The prediction assumes the missile keeps flying straight at its current velocity. A ballistic missile curves, so the check passes only in a short stretch just after the top of the arc. For a Dark Eagle that stretch is 0 to 0.8 s long with a margin of at most 0.13 s, so a small change in where the SAM stands decides fire or no fire. A regular ballistic on the same path has 1.5 times as long, and the check stays open much farther out.

*Details. The check is read from game code (1.2.2.1); the Dark Eagle numbers are measured from player logs on game build 27471703; the regular ballistic numbers are calculated.*

- **The check, `BattleSystemHelpers.IsKinematicallyAbleToInterceptTarget` (RVA `0x7D8DA0`).** For a target that is a missile (`Units.Type & 0x780`) it returns true only when all three hold:
  1. `timeToIntercept <= GetProjectileTimeToTarget(target)`;
  2. the predicted intercept distance `<= GetAmmoShootingDistance` (section 2);
  3. the target is above the terrain.
- **Predicted intercept, `GetPredictedShootParametersToTarget` (RVA `0x7D73F0`, 4 cycles).** Target velocity = `GetTargetSpeed` (a ballistic round: `TrajectoryShellComponent.GetCurrentProjectileVector`). First guess `t = (D - Vt*d) / (Vt + max(MuzzleVelocity, MaxSpeed)) + d`, `d = MainEngineIgnitionDelay`. Each cycle: predicted point `P = target + velocity * t` (a straight line), `dist = |P - shooter|`, SAM flight time over `dist` = `dist / vavg + d` while it still accelerates (`vavg = (MaxSpeed + MuzzleVelocity) / 2`, `tacc = (MaxSpeed - MuzzleVelocity) / Acceleration`), else `(dist - vavg*tacc) / MaxSpeed + tacc + d`; then `t = 0.3 t + 0.7 flight time`. `BurnTime` is not used.
- **Remaining time of a ballistic round, `TrajectoryShellComponent.GetTimeToTrajectoryEnd` (RVA `0x82BBC0`):** (total ground distance - `CurrentDistance`) / `HorizontalSpeed`. A guided missile (cruise type) uses distance to its target point / closing speed instead.
- **Measured Dark Eagle flight (14 tracks, 0.9.15-dev.23 and dev.24 test logs, launcher about 3,770 from the SAMs):** ground speed about 418 for the whole flight; path speed 421 at the top (2,624 high) and about 1,170 in the dive; flight 5.7 to 8.7 s.
- **The check replayed on those tracks for the S-350 (9M96M: 100 / 800 / 800, delay 0.15):** it reproduces all 14 outcomes. The S-350 fired at the 5 Dark Eagles that landed 1,076 to 1,170 from it (margin +0.01 to +0.13 s, check open 0.2 to 0.8 s, about 2.5 to 2.9 s before impact). It did not fire at the 9 that landed 1,178 to 1,687 from it (margin 0.00 to -0.33 s). Before the top of the arc the straight line points up and away; in the dive (path speed over 1,000, steeply down) it points far below the ground, so the predicted time grows from about 1.8 s to over 4 s while the time left shrinks.
- **Stand-off at which the check still passes (same 14 paths, SAM moved along its line from the impact point):** Dark Eagle, measured speeds: S-350 median 1,175 (2,350 m on the card scale), HQ-11 1,200, acceleration-400 rounds 925, acceleration-300 rounds 925. The same paths at a regular ballistic's speed (velocities x 800/1200, time left x 1.5; calculated): S-350 2,025, HQ-11 2,050, acceleration 400: 1,875, acceleration 300: 1,750.
- **Not verified:** the check on the current game build by disassembly (only by the replay matching the logs); a regular ballistic's real path at this range (the 800 case reuses the Dark Eagle path); how often the SAM runs the check (a 0.2 s window can fall between two runs).
- Scripts and listings: deck `work/s350-lead-1220` (`gate.py`, `scan.py`, `kin-1221.txt`, `pred-1221.txt`, `ptt-1221.txt`).

### 7a. Fire-check tuning for hypersonic targets: stored-path prediction for DF-17 and Dark Eagle, spare times (`HypersonicIntercept.cs`, Lateralus 20 Dec 2026, "A")

**Short answer:** for a guided round aimed at a DF-17 (2010351) or a Dark Eagle (2020150), the predicted intercept is now the point on the missile's stored flight path where the round and the missile meet. Every other weapon and target keeps the game's straight-line result. The fire check itself is unchanged. A spare time tunes it, and the 1000 m/s cruise-type hypersonic rounds have a spare time of their own. Not built and not tested in a game yet.

*Details. Read from game code of build 27471703; the maths is checked against the 14 recorded tracks; the effect in a game is theoretical, not yet proven in a game.*

- **The stored path (build 27471703).** `TrajectoryShellSystem.InternalUpdate` (RVA `0x909490`): `CurrentDistance += dt * HorizontalSpeed`; position = `InitialPosition + InitialAzimuth * CurrentDistance + up * height`; path speed = `HorizontalSpeed * sqrt(1 + slope^2)`. `TrajectoryStruct.GetPoint` (RVA `0x909990`): height = straight line between `PointHeights[i]` and `[i+1]`, `i = int(distance / DistanceDelta)`, 2001 heights, the path ends at index 2000. `GetTimeToTrajectoryEnd` (RVA `0x909190`) = `(DistanceDelta * 2000 - CurrentDistance) / HorizontalSpeed`.
- **Build 27471703 against 1.2.2.1:** `GetPredictedShootParametersToTarget` (now RVA `0x8B0540`) and `IsKinematicallyAbleToInterceptTarget` (now `0x8B1E80`) are instruction for instruction the same. This closes the first "not verified" item above.
- **What the hook does.** A native detour on `GetPredictedShootParametersToTarget` runs the game's function first. When the round is guided (`TrajectoryType != 10`, acceleration and top speed above 0) and the target is one of the two rounds on a stored path, it returns instead: time = the earliest time at which the round, by the game's own flight-time formula, is where the missile then is on its path, plus the spare time; distance = the distance to that point. When the round cannot get there before the path ends, time = its flight time to the end point plus the spare time, which is more than the time left, so the fire check fails as before.
- **Spare time, DF-17 and Dark Eagle** (`DefaultPathSpare`, 0.1 s; release value Lateralus 21 Dec): the meeting must be that long before impact. 0 = fire whenever the round can just get there; more = more careful; less than 0 = more eager.
- **Spare time, the 1000 m/s hypersonics** (`DefaultCruiseSpare`, 0.13 s, release value Lateralus 21 Dec; Lateralus 20 Dec 23:4x): the 7 cruise-type rounds of the full-lead list (Kinzhal 340, 455, 919; ARRW 2001364; MAKO 2002024; YJ-12 2016948; YJ-21 2016952; top speed 1000, acceleration 100). They have no stored path, so the game's straight-line prediction stays and this spare time is added to its time. At 0 the game's result is not touched. No fire-check measurement exists for these rounds yet; the decision lines give it.
- **Regular ballistic missiles (Lateralus 21 Dec 15:31, "2850m missiles seem to have a sharp cutoff issue for regular ballistic missiles"):** every TrajectoryType 300 round on a stored path now gets the stored-path prediction, not only DF-17 and Dark Eagle. Its spare time is a third number, `DefaultBallisticSpare` (0.1 s, release value Lateralus 21 Dec) / file line `800 = seconds`. The 2,850 m card rounds are 9M82MD, 40N6 and HQ-9B; the 2,750 m ones are 48N6P-01 and TK-III (all 100 / 800 / acceleration 300). The cut-off for them is reported by Lateralus, not measured by me.
- **Where the two numbers come from:** a release build uses the two constants (Lateralus names the release values). A dev build reads `UserData/FreedomArrow/hypersonic-intercept.txt` at each scene load: lines `1200 = seconds` and `1000 = seconds`, from -5 to 10; the file is written with the defaults when it is missing.
- **Which calls it reaches:** the function has three direct native callers in build 27471703: the fire check (`0x8B20EA`) and two in `CalculateTimeToHit` (`0x8AD77B`, `0x8AD8D6`, target scoring). It runs for every weapon-against-target time prediction; the result changes only for the two rounds. The spare time is in the time `CalculateTimeToHit` sees too.
- **Safety checks:** game build hash; field offsets of `TrajectoryShellComponent` and `TrajectoryStruct` against the game's metadata at install; a table of 2001 heights; the stored path must pass within 40 of the missile's present position, else the game result is kept and counted. The first error turns the hook off for the session.
- **Attach (21 Dec 2026):** in 0.9.15-dev.28 the hook never attached on Lateralus's Windows PC: five times "Could not create snapshot to process. Error 1450". MelonLoader's `NativeHook.Attach` takes a ClrMD snapshot of the whole game process first (`CoreClrDelegateFixer.SanityCheckDetour`), and Windows refuses it once the process is large; MelonLoader skips that check under Wine/Proton. The hook now attaches through `BootstrapInterop.NativeHookAttachDirect` (`DirectHook.cs`), the call MelonLoader makes after the check. The same error kept InterceptLead off in his dev.23 and dev.24 sessions. Since 21 Dec (Lateralus: "go") InterceptLead, LosToolCap, LosTooltipCap and BuildingLedger attach the same way; each install line says how it attached. The third-party Tow repair hook is a separate DLL and still uses `NativeHook`.
- **Maths check:** `HypersonicInterceptPolicy.Solve` against an independent 0.5 ms brute-force on path tables made from the 14 tracks: 1,120 cases (4 SAM profiles, 5 distances, 4 moments), 600 reachable and 520 not, worst difference 0.0005 s (`work/s350-lead-1220/hyptest.py`).
- **Expected stand-off against the Dark Eagle (calculated on the 14 tracks, launcher about 3,770 away; median, raw units):** S-350 now 1,175; spare 0: 1,650; spare 0.3 s: 1,400; spare 0.6 s: 1,225; spare 1.0 s: 1,000; spare -0.3 s: 1,775. HQ-11 spare 0: 1,650. Acceleration-400 rounds spare 0: 1,500. Acceleration-300 rounds spare 0: 1,400 (`calib2.py`).
- **Not verified:** any of this in a game; whether a round fired at the new, longer ranges hits; the DF-17 (no recorded track).

## Card: "Interceptions/Burst" (BurstDamageRow.cs, 0.9.12, Lateralus 8 Dec 2026; first queued as "Burst Damage")

The card's "Damage per second" is `WeaponHelper.DamagePerSecond = RateOfFireSecond x Ammunitions.Damage` (called from
`AmmoInfoExpansionPanel.SetMainAmmoStats`). For weapons in `spaag-weapons.json` "weapons" the ammo panel adds "Interceptions/Burst" under it:
`floor(ShotsPerBurst / ceil(missile HP / Ammunitions.Damage))` (a range when Min and Max differ); no damage is shown. Not shown for one shot per burst or 0 interceptions (so not the JRVG-1). Interceptable projectiles have 5 HP (projectile-health.json), so the
number of missiles one burst can kill is `floor(shots / ceil(5 / Damage))`, which is lower than burst damage / 5 when a round does not
divide 5 (4.0 damage: 2 hits per missile, 7 rounds = 28 damage but 3 missiles). Calculated from the 0.9.12-dev.1 tables, all rounds hitting:
2A38M 28 (3), M61 20 mm 12 (1), AZP-23 13.8 (1), C-RAM 29.7 (5), PG99 35 mm 28 (3), PGL-625 25 mm 25.9 / 22.2 (3), PGZ-04/04A and PGZ-88
13.8 (1), PGZ-95 18.2 (3), FK-2000 30 mm 53.9 (5), JRVG-1 76 mm 2.9 / proximity 6.4 (0 / 1 per shot), LY-1 21.6 (4).

## AIR DEFENCE TARGETS buttons: SEAD, AIR, BALLISTIC, CRUISE (28 Dec 2026)

**Short answer:** ballistic and cruise missiles have their own buttons, and the MLRS button is gone (Lateralus: "Our mod does not have interceptable MLRS rockets, and I
want seperate buttons for Ballistic and Cruise missiles"). Code: `mod/source/runtime-qa/AaTargetKinds.cs`. Not seen in a match.

- Kinds are the game's own, from `TrajectoryType`: 300 = ballistic (17 rounds), 200 = cruise (45), 110 with a SEAD seeker = SEAD (13). Counted on 28 Dec 2026 over all
  rounds with `CanBeTargeted`; none of them is an MLRS round.
- Two groups the game has as cruise stand under BALLISTIC (Lateralus: "Yes move all of them and the sy-400 to ballistic"): cruise rounds at the high level
  (`LoftHeight % 10 >= 5`: Kinzhal, AGM-183A ARRW, MAKO, YJ-21) and the SY-400 rockets. Only the button; flight and interception ranges are as before.
- `FlatIncomeMod.TargetFilter` keeps the block mask per unit. Bit 4 (was ballistic + cruise) is ballistic now, bit 8 (was guided MLRS rockets) is cruise. A postfix on its
  `RefreshKinds` sorts the sets; its lock removal and our range rule (`TargetRestrict.cs`) read them.
- Pictures: `icons/FA_ADTarget_CRUISE*.png`, six states, in the style of the other buttons. Log: `FREEDOM_ARROW_AA_TARGETS`.

## Document change log

- 2026-11-24 14:4x PST (America/Los_Angeles) — New: missile altitude levels, the anti-missile range formula and the search radius (Lateralus asked whether High or Low range is used).
- 2026-11-24 15:0x PST (America/Los_Angeles) — Corrected: two rounds do set `SeadProjectileRangeOverride` (1100: vanilla AIM-9 ground on SLAMRAAM/MML/NASAMS, FA HHQ-10); added their worked example (Lateralus asked for a unit with a factor other than 1.0).
- 2026-12-01 10:3x PST (America/Los_Angeles) — Added section 6: hypersonic rounds, why fast ones are hard to intercept, BAManager findings (Lateralus asked).
- 2026-12-01 10:4x PST (America/Los_Angeles) — Section 6: missile lead read from code (type 110 = 0.64 lead, 120 = 1.0, speed ramp 0.4–0.9); all AA rounds are 110 (Lateralus asked).

- 2026-12-01 11:1x PST (America/Los_Angeles) — Section 6: guidance heading = constant bearing with current speed, no time-to-go (corrects the time-to-go assumption in the 1 Dec sweep illustration).
- 2026-12-20 22:55 PST (America/Los_Angeles) — Added section 7: the fire decision against a missile (intercept time against time to impact, straight-line prediction) and the measured Dark Eagle cut-off (Lateralus asked).
- 2026-12-20 23:33 PST (America/Los_Angeles) — Added section 7a: intercept prediction along the stored flight path for DF-17 and Dark Eagle (HypersonicIntercept.cs), path code of build 27471703, checks and expected stand-off (Lateralus: "A").
- 2026-12-20 23:42 PST (America/Los_Angeles) — Section 7a: second spare time for the 1000 m/s cruise-type hypersonic rounds; file format `1200 = ` / `1000 = `; release builds use the constants (Lateralus asked).
- 2026-12-21 00:13 PST (America/Los_Angeles) — Section 7a: the hook attaches without MelonLoader's process snapshot (dev.28 test log: Error 1450, never attached).
- 2026-12-21 00:25 PST (America/Los_Angeles) — Section 7a: the four older native detours also attach without the process snapshot (Lateralus: "go").
- 2026-12-21 15:33 PST (America/Los_Angeles) — Section 7a: stored-path prediction for all regular ballistic rounds, third spare time `800 =` (Lateralus).
- 2026-12-21 16:23 PST (America/Los_Angeles) — Section 7a: release spare times 1200 = 0.1, 1000 = 0.13, 800 = 0.1 (Lateralus).
- 2026-12-28 22:18 PST (America/Los_Angeles) — Separate buttons for ballistic and cruise missiles (Lateralus).
- 2026-12-28 22:23 PST (America/Los_Angeles) — Kinzhal, ARRW, MAKO, YJ-21 and SY-400 stand under BALLISTIC (Lateralus).
