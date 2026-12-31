# Air stun (feasibility, Lateralus 25 Nov 2026)

**Short answer.** Broken Arrow has no stun state. It does have a stress bar on planes and helicopters, and that bar is already sent over the network. A WARNO-style air stun can be built on top of that bar: data and config alone give a weak version, and one small Freedom Arrow system gives the WARNO effects (helicopter slowed, plane weapons held, stun icon). Nothing is built.

---

**Details (read from code, 1.2.2.1 dump; not tested in a game):**
- **No stun in BA.** `dump.cs` has no stun component, tag or state. The closest system is stress (see [stress.md](stress.md)).
- **Air units have the bar.** In the 0.9.7-dev.15 data, 109 planes and 89 helicopters have `MaxStress` 1000; 18 planes and 3 helicopters (drones) have 0.
- **Hits already add stress to aircraft.** A hit adds `StressDamage × falloff + MaxStress × health removed / max health`. AA missiles carry `StressDamage` 144 to 668 (FA data).
- **What stress already does to aircraft.** Shocked (50% of the bar) and panicked (80%) scale aim time, time between bursts, reload, dispersion and missile accuracy. Planes have their own columns (panicked: aim ×2, dispersion ×2, missile accuracy ×0.6). Movement speed is read only for infantry.
- **Recovery.** FA `StressRecoveryMultiplier` 0.33: a full bar drops under 800 after 32 s and under 700 after 40 s. The rate is global (one value for all units).
- **Network.** `NetworkUnitValuesSync` carries `Stress` and `MaxSpeed` (with `RemoteUpdateStress` / `RemoteUpdateMaxSpeed`), so every PC sees the same stress value, and a unit's max speed set on its owner's PC reaches the others.
- **Hooks.** `StressSystem.ApplyStressDamage` (0x811530), `SetStressLevel` (0x8116E0) and `StressRecovery` (0x8117C0) have no direct native callers (inlined), so a Harmony patch on them would not run. A stun system has to read `StressComponent` (`CurrentStressValue` +0x18) itself, a few times a second for air units only.

**WARNO model (docs/warno-air-stun.md) against BA:**
- Separate stun bar (plane max 255, helicopter 100, regen 1/s): BA has one bar. Use the stress bar with its own stun cut, or keep a Freedom Arrow bar (harder online: it would have to be computed from hits on every PC).
- Stun tag and icon: Freedom Arrow can draw an icon from the synced stress value.
- Helicopter speed ×0.30: needs Freedom Arrow code (stress does not slow vehicles); `MaxSpeed` is synced.
- Plane: in WARNO a stunned plane cannot fire, takes no orders, and keeps flying its last course until the stun clears (Lateralus 25 Nov; the WARNO doc lists only the tag).
- Veterancy resistance: BA has no veterancy.

## Building the WARNO plane stun in BA (proposal)

- **Stun state:** an air unit is stunned while its synced stress is above a chosen cut (for example 70% of `MaxStress`). Every PC reads the same synced value.
- **No firing:** a prefix on `ShootingSystem.InternalUpdate` (the shooter's own firing path, already hooked by `SameUnitClaim.cs`) skips the weapons of a stunned air unit. Shots from it are then never sent (`NetworkShootService.Send`), so other PCs see nothing to replay. Missiles already in flight keep flying.
- **No orders:** the player's order path (`MainCommandSystem.AddCommandToQuery`, 0x78C220) has no direct native callers, so it cannot be patched reliably. Instead, stunned air units are taken out of the player's selection every frame and cannot be re-selected while stunned (local UI only, same result on every PC because no order is sent). The unit keeps its last command, so it flies its previous course.
- **Not checked yet:** which PC applies stress damage to a unit (the owner's or each PC's), whether a plane's own automatic actions (return to base when out of ammo or fuel) should stay allowed, and whether a control-group hotkey re-selects before the filter runs.

## Lateralus's decisions so far (25 Nov 2026, proposal only, not being implemented this patch)

- Helicopters get the same stun as planes (no firing, no orders); no helicopter slowdown.
- The stun lasts a fixed 3 seconds; it is not tied to stress recovery.
- The stun trigger is chosen from a missile table: "Air stun (proposal)" tab of the Lateralus 0.9 Changelog sheet.
- **Why not the stress bar (calculated from 0.9.7-dev.15 data):** one AA hit fills 55-167% of a 1000 stress bar, mostly through the health share (1000 x damage / max HP: planes mostly 20 HP, helicopters 15, all 0 armour), so almost every hit that does not kill would stun. The draft uses separate stun points per missile (100 = one-hit stun).
- **Hit hook:** `BattleSystemHelpers.CalculateStressDamage` (0x7D3E30) has direct callers (`ShellHitSystem.DealUnitDamage`, close-quarters combat) but no entity arguments; `ShellHitSystem.DealUnitDamage` (0x7FC060) has direct callers but takes `ref HitDamageInfo` (FA crashed the game patching a `ref` struct argument before: see harmony-nonblittable-ref-crash). A stun build needs a safe way to read the hit's ammo and target.

## Trigger from stress gain, any source (Lateralus 25 Nov 12:5x)

- No missile lookup is needed: the stun can trigger on stress gained, whatever caused it.
- **Do not watch the bar value:** it is clamped to `MaxStress`, so an aircraft already at 900 shows only +100 for a 600 hit.
- **Read the hit queue instead:** each hit adds its unclamped stress to `StressComponent.PendingDamages` (List<float>, +0x10); `StressSystem.Update` (0x811900, an override called through the system list, so it can be patched) sums and clears that queue. A prefix there can read every pending hit of air units, then stun for 3 s. To verify in game with a log line.
- **Per-hit gain on a 20-HP plane** (blast + 1000 x damage / 20, calculated): MANPADS 560-640, radar SHORAD 800-1170, medium SAMs 955-1330; AA guns 138-305 per round (FK-2000 30 mm 305, Pantsir 30 mm 260, M61 220), MGs 54-66. On a 15-HP helicopter the damage share is a third higher.
- **Rule options:** (A) one hit of at least T stuns (T 700: SHORAD and up stun, MANPADS and guns never); (B) stress gained inside a short window of at least T stuns, so gun bursts and MANPADS pairs can stun too.

## WARNO stun bar port (Lateralus 30 Nov 2026, design; not built)

**Short answer.** Lateralus's WARNO model replaces every earlier trigger here, and Osama's "Patriot 16+ damage" rule (Lateralus: "he didn't know I was already designing it"). Each aircraft gets its own stun bar. Each hit adds a fixed stun value by the round's damage tier, and the bar drains 1 per second. While the bar is at or above 70% of its max, the aircraft cannot fire and takes no orders (3 s minimum).

---

**Details:**
- **Source:** <https://github.com/Cole-Graham/warno-actual>: `Airplane_MaxStunDamages` 255, line 70% = 178.5, `Airplane_StunDamagesRegen` 1 per second, `StunEffectDuration` 3.0, `Helico_MaxStunDamages` 100.
- **Per-hit stun = WARNO written suppress = `AA_SUPPRESS_BY_PHYSICAL_DAMAGE` − 25 × physical:** tier 9 240, 8 265, 7 190, 6 160, 5 115, 4 80. There is no ratio: the stun bar does not get the engine's 25 × P bonus. Margins: "must stun" clears 178.5 by at least 11, and "must not stun" stays at least 18 under it.
- **BA tiers (proposal, Lateralus to confirm):** BA planes have 20 HP (WARNO about half), so BA damage maps to about twice the WARNO tier. Guided AA rounds in the 0.9.8-dev.13 data: 7-8 (MANPADS, R-60) tier 4 = 80; 11-13 (R-73, AIM-9, PL-8/10, Tor) tier 6 = 160; 14-15 (IRIS-T SLM, HQ-7, Osa, FB-10, HQ-17) tier 7 = 190; 16-19 (AMRAAM, PAC-3, 9M96, R-77, R-27, SM-6, AIM-7) tier 8 = 265; 20 kills a 20-HP plane.
- **BA build:** a Freedom Arrow bar per aircraft on the owner's PC (firing and orders run there), filled from the hit's round, not from the stress value. No firing, no orders, keeps course, as decided on 25 Nov. A log line on every stun for the Skirmish check.
- **Open:** helicopters' bar (WARNO 100), AA guns (WARNO: 2/3 of the gun's suppress on air-only round copies).

## Built: AirStun.cs (Lateralus 30 Nov 2026 20:1x "A, go"; not tested in a game)

**Short answer.** The owner's PC builds the bar from the missiles aimed at its aircraft. No network message is needed, and nothing is sent.

---

**Details:**
- **Why not a network carrier:** the shooter's PC sends each hit to the server as `UnitGetDamage` (15) and `UnitGetStressDamage` (23) (`ShellHitSystem.DealUnitDamage`, RVA 0x7FC060). `NetworkUnitComponent.OnInMessage` (0x66EF30) ignores both codes, so the owner gets only synced health and stress. A tagged stress value would have changed real stress on the server.
- **Why the owner still knows the round:** every guided missile aimed at a player's units reaches `MissileHitChance` on that player's PC. Player logs of 27-29 Nov: 468 tracked missiles at the logger's own units and 987 at allies, out of 56 logs.
- **Rule:** a round counts when its `TargetType` includes planes (16) and its damage is at least 7. Guns and unguided rounds never reach the roll.
  - Bar gain = tier value x min(1, health lost / round damage): health is read just before the missile ends and within 1 s after it.
  - Tiers: 7-8 80, 11-13 160, 14-15 190, 16-19 265, 20+ 240.
  - Bars: planes 255 (line 178.5), helicopters 100 (line 70). Drain 1 per second. The stun lasts at least 3 s.
- **Effect:** a prefix on `ShootingSystem.InternalUpdate` skips a stunned aircraft's weapons. Each tick the aircraft loses `SelectedComponent`, so the player cannot give it orders and it keeps its last command.
- **Log:** `FREEDOM_ARROW_AIR_STUN hit|stunned|recovered` lines (first 200).
- **Cost (estimated, not measured):**
  - Firing prefix: one set-size check per weapon per frame while nothing is stunned (about 0.02 ms per frame for 1000 weapons). A lookup otherwise.
  - Tracker: 10 times a second, a few component reads per AA missile in flight and per aircraft with a bar. No allocation while no aircraft has a bar.
- **Limits:**
  - Two missiles ending at the same aircraft within the same 0.1 s share one health drop: the first one takes it all.
  - Gun damage that lands in the same window as a missile counts toward that missile, up to its full damage.
  - Drones (UAVs) are included; WARNO left them out.
  - Online, test that a stunned plane cannot be re-selected through a control group and that firing stops on the owner's PC.

## dev.4 test fix (Lateralus 30 Nov 2026, editor test: no stun)

- **Cause:** the test planes were immortal. Every logged hit on the Growlers has `targetHpBefore` 20, even after a 15-damage FK-2000 hit and many 4.9 gun hits. The health-drop path saw no loss, so it never fired.
- **Fix:** the PC that calculates a hit (the `CombatHooks` real-hit hook: Skirmish, editor, the host's AI, the shooter online) now adds the stun from the hit's own damage (`FREEDOM_ARROW_AIR_STUN hit` lines). The owner's PC online still uses the health drop (`... health` lines). That path skips a missile when a calculated hit stunned the same aircraft in the last 2 s.
- **Replay of the test (calculated):** Growler 2656 took HQ-9A 4.59 (+55), then FK-2000 15 (+190): bar about 240, over the 178.5 line, so it is stunned.

## dev.5: missiles in flight (Lateralus 30 Nov 2026, second dev.4 test)

- **Found:** an HQ-11 hit (16 damage) took Growler 2609 from 20 to 4 HP, but that missile never reached the tracker (no `MISSILE_RESULT` line): not every missile makes a hit-chance roll.
- **Fix:** every 0.1 s the tracker also scans missiles in flight (`SeekerComponent` + `WarheadComponent`) and follows each anti-air one whose seeker target is an aircraft. That covers the owner's PC online. The `MissileHitChance` hand-off stays; a missile is tracked once.

## dev.6: duration, orders and label (Lateralus 30 Nov 2026, dev.5 test)

- **"Lasts forever":** a 16-damage hit fills a plane's bar to 255, and the old rule (stunned while the bar is at or above 178.5) took about 76 s at 1/s. Now each hit that leaves the bar at or above the line stuns for 3 s (`StunEffectDuration`); the bar still decides which hits stun.
- **Orders:** the plane stays selectable. A prefix on `CommandsStateSystem.Update` (per unit, per frame; it starts the next order) skips stunned aircraft, so new orders wait and start when the stun ends.
- **Label:** "STUNNED" shows above the unit's label title while it is stunned.

## Bombs (Lateralus 30 Dec 2026)

**Short answer.** Until 1.0.0c a stunned plane still dropped its bombs on a bombing run. Now the run waits: bombs that are overdue when the stun ends drop at once, long of the target.

---

- **Cause (read from code, build 27569374):** `ShootingSystem.WeaponForceFire` has three callers. `ShootingSystem.InternalUpdate` (guns, missiles, rockets, precision strikes) is what the stun blocks. `AircraftWeaponSystem.BombingRun` (0x444E30) drops the bombs of a bombing run itself: every bomb with `Seeker` 0, so guided ones too. `NetworkShootService.Remote` replays the shots of other PCs.
- **Fix:** a prefix on `BombingRun` returns false while the plane is stunned. It runs on the PC that flies the plane, like the rest of the stun.
- **After the stun:** a bomb drops when the plane is nearer to its drop point than the bomb flies, one per weapon and frame, and only inside the target zone. A plane that has left the zone keeps its bombs.
- **Match:** fight 10371905 (Oil Rush). A J-11B was stunned on seven PCs in the same moment; eight 250 kg bombs dropped between 11 s before the stun and its death 4 s after it.
- **Log:** `FREEDOM_ARROW_AIR_STUN bombs held`. Stun lines stop after 200 in a session, so a missing line proves nothing. Not tested in a game.

## Document change log

- 2026-11-25 12:3x PST (America/Los_Angeles) — Created: air stun feasibility against the WARNO model (Lateralus).
- 2026-11-25 12:4x PST (America/Los_Angeles) — WARNO plane stun effects corrected (no firing, no orders, keeps course) and a BA build plan added (Lateralus).
- 2026-11-25 12:5x PST (America/Los_Angeles) — Added Lateralus's decisions, why the stress bar cannot trigger the stun, and the hit hook options (proposal only).
- 2026-11-25 13:0x PST (America/Los_Angeles) — Trigger from stress gain of any source via the pending hit queue (Lateralus).
- 2026-11-30 19:2x PST (America/Los_Angeles) — WARNO stun bar port: Lateralus's design replaces earlier triggers and Osama's 16+ damage rule; per-hit stun table and BA tier proposal.
- 2026-11-30 20:5x PST (America/Los_Angeles) — Built AirStun.cs: owner-side bar from tracked anti-air missiles; why no network carrier; cost estimate and limits.
- 2026-11-30 21:3x PST (America/Los_Angeles) — dev.4 test fix: stun from the calculated hit as well as from the health drop (immortal test planes).
- 2026-11-30 21:5x PST (America/Los_Angeles) — dev.5: tracker also scans missiles in flight (missed HQ-11 in the second dev.4 test).
- 2026-11-30 22:5x PST (America/Los_Angeles) — dev.6: 3 s stun per qualifying hit, orders held not blocked, STUNNED label.
- 2026-12-30 17:52 PST (America/Los_Angeles) — A stunned plane no longer drops bombs on a bombing run (Lateralus).
