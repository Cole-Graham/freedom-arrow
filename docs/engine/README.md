# Engine combat math

How a detonation becomes health loss, a roof hit, or stress. The notes are the game methods in `ShellHitSystem`, `BattleSystemHelpers`, `StressSystem`, and `BuffDebuffSystem`, read from the installed binary. Stored radii are world units. The unit card prints twice that number: `HealthAOERadius` 50 is 100 m on the card.


**Before disassembling anything, search these pages (`grep -ri TERM docs/engine`) and the BA Codex work notes. After any new
investigation, add or extend a page here, list it below, and keep the code addresses, the BA build, the basis (code / measured /
calculated) and what is still open (Lateralus, 22 Nov and 10 Dec 2026).**

At every release, `bin/ba-patch-notes release` runs `python tools/docs/check_engine_index.py` on the pushed `codex/development` and
prints any page missing from this list (Lateralus, 10 Dec 2026). Run it yourself after adding a page.

- [Damage falloff](damage-falloff.md) scales raw damage by distance inside `HealthAOERadius` before armor.
- [Overpressure](overpressure.md) forces that already scaled hit onto top armor inside `OverpressureRadius`.
- [Damage over time](damage-over-time.md): burning rounds deal no impact damage; their fire hits everything in `HealthAOERadius` every 0.5 s.
- [Stress](stress.md) adds blast stress and a share of the health lost, then Shocked and Panicked scale the unit until the bar recovers.
- [Target and ammunition selection](target-and-ammo-selection.md) scores each round and each target, and shows why a weapon fires at a target it can barely damage.
- [Missile flight](missile-flight.md) explains how start speed, burn time, acceleration, top speed and the 30% death speed set a missile's real reach, and how that compares with its table range, and when a launcher's reload waits for its missile.
- [Low altitude and air sight](low-altitude-and-air-sight.md) explains the Ground / Low / High states, which optics an air target is checked against, and the 15-unit forest layer that blocks sight lines above the visible trees.
- [Infantry casualty and weapon order](infantry-casualty-and-weapon-order.md) explains which soldier dies first (`SquadMembers.DeathPriority`, highest first, ties random) and what `SquadWeapons.Order`, `WeaponChannel` and `WeaponPriority` do for infantry (list order only; no fire priority).
- [Infantry soldiers with two weapons](infantry-dual-weapons.md): no shotgun switch; each weapon fires at its own rate × carriers, inside its own range, and a man aiming one weapon is skipped by the other for about 0.5 s.
- [Separate damage against infantry](infantry-damage.md): four launcher rounds do a different damage to infantry than to vehicles; card line only when they differ.
- [Infantry ammunition](infantry-ammo.md) explains the squad ammo pool (`WeaponAmmunitions.Quantity` × carriers) and the Arsenal card number (× `Ammunitions.HUDMultiplier`).
- [NLOS missiles](nlos.md) explains the cruise-launcher data and the `NlosTrait` hook that lets the HJ-10, CTL-181 and QN-502 fire on spotted targets without line of sight and keep their lock, and the bugs that shaped it.
- [Cargo capacity](cargo-capacity.md) explains why a truck's supply and a helicopter's lift are `MobilityJson.HeavyLiftWeight` on the mobility row the unit actually uses (armory options with `MobilityId` replace it), why the HMV3 Cargo 15000 change failed three times, and how to change cargo safely.
- [Menu fly-in animation](ui-fly-in-animation.md) explains why a GalaxyUI card ends where it was before the layout ran (FlyFadeIn saves, flies, snaps back), and how the Play tab keeps layout and resting position together.
- [FAModels model loading](model-loading.md) explains when FAModels swaps a unit's model, how its detail levels (LOD0 most detailed) switch, and the 0.3.45 lightest-level-first loading with a 6 ms per-frame limit.
- [Buildings](buildings.md) explains building health (`Durability` on the map prefab), the 5-point threshold per hit, how a hit's damage is shared among soldiers inside (`IgnoreCover` and crowding), and what is known about collapse.
- [Muzzle flashes and shell starts on FA models](muzzle-vfx.md) explains why flashes sit at the stand-in's barrel, the per-unit `ShellSpawnOffset` that fixes it without a hook, and the shared-code hooks never to use (the 5 Dec effects bug).
- [Unit animations](unit-animations.md) explains focolate's add-on: rigged `_faa_` model copies, the driver DLL, and how dev model builds add it and releases remove it.
- [Option stealth override](option-stealth-override.md) explains how a loadout option changes a unit's stealth in battle (`StealthOverride`, first selected option wins) and which vanilla options use it.
- [Card categories with one option](single-option-categories.md) explains why the Armory card hides a customization category that has one option, and why its row stays in the data.
- [Spotted penalty and weapon flash](spotted-penalty.md) explains max(flash, spotted penalty) in spotting range and FA's quiet 1.2 rule.
- [Lua map scripts](lua-scripts.md): why an order to a dead unit ends the AI script, FA's LuaUnit guard and the Lua call timing.
- [map-pings.md](map-pings.md): how map pings work (types, network message, limits, minimap) and how bots mark their targets in the deployment phase
- [Zone sounds](zone-sounds.md): when a zone falls (also while contested), the game's three zone alerts, and the five Freedom Arrow sounds that replace them.
- [Zones on the minimap](minimap-zones.md): real size, shape and angle of each zone, and how the game colours the markers.
- [Plane mounts without a model](bay-mounts.md): why the F-35 could not fire a weapon it carried in both bays, and the rule for such mounts.
- [The bar with an order's name](order-name-bar.md): where the game puts it, and why the AIR DEFENCE TARGETS panel jumped, and how the plane cards go up over that panel.
- [HUD editors](hud-editor.md): the two ActualArrow editors, how they save, and where our minimap size and their score panel rule go wrong.
- [Weapon trait tooltips](trait-tooltips.md): why they were all bold, and how to write one (`Title\nText`, grey side note last).
- [FAModels canopy glass](model-glass.md) explains borrowed cockpit glass (`cockpitDonor`), the stand-in used until the game loads it, and the 0.3.50 `preserveSpecular` option that keeps the stand-in reflective.
- [Transports and unit-swap loadouts](transport-unit-swaps.md) explains why a transport must not use `ReplaceUnitId` loadouts: the deck builds the transport without following the swap, so the shop counts a different unit from the one on the map (Type 100 CSV availability bug).
- [Fire mission hotkey](fire-mission-hotkey.md) explains why pressing the fire mission key again changes the ammo, and the Freedom Arrow option that turns that off (vanilla stays the default).
- [A teammate leaves](desertion.md) explains the vanilla income split for teammates of a player who left (and why FA flat income cancels it), and where card counts live.

- [Air stun](air-stun.md): feasibility notes on stunning aircraft hit by big air defence.
- [Deck tab slots](deck-slots.md): how many cards each deck tab holds (sum of the two specialisations, capped in code).
- [Deployment ready button](deployment-ready.md): the FA ready panel, beeps and the hub ready count.
- [Escape menu](escape-menu.md): EscapeMenu buttons and layout, FA title and music cards.
- [Gun lead](gun-lead.md): whether direct-fire shells lead moving targets and flying shells; interceptable projectile hit box.
- [HE / HEAT split](he-split.md) (retired in 0.9.12-dev.1, kept for history).
- [Lobby screen](lobby-ui.md): lobby structure and the FA restyle.
- [Measuring ruler](measure-ruler.md): the editor ruler (world units; card m = x2) and the FA observer ruler.
- [FA menus](menus.md): router, pages and checks.
- [Missile interception range](missile-interception-range.md): ground air defence range against SEAD, cruise and ballistic missiles; Interceptions/Burst.
- [Resupply icon](resupply-icon.md): why the unit label's ammo icon flashes and how FA holds it on.
- [Plane return and refund](plane-return-and-refund.md): the return delay formula, how fuel is used, and what a refund can read from a plane.
- [SEAD targeting](sead-targeting.md): why SEAD fires at radars nobody has spotted.
- [Spectator stats](spectator-stats.md): observer/replay player rows and FA's values.
- [Weapon and loadout icons](weapon-hud-icons.md): 936x360, fill = solid white muzzle right, outline muzzle left (the game mirrors it), FA_PLA_ names only; checked every build.
- [Battle unit card art](unit-card-art.md): `_BASIC` cut-out and `_HOVER` oval on the battle card; FA builds both from the card picture + a mask (CardArt.cs).
- [Freedom Arrow settings tab](thirdparty-settings-tab.md): what FlatIncomeMod and TeamVoice put in the tab, and what FA trims.
- [Zone values on the zone icon](zone-labels.md): FA's "+N" tab inside the game's own zone icon (`ObjectiveZoneLabel`), how that icon is built and scaled, and why zone icons stay bigger at a distance.
- [Destruction score](destruction-score.md) explains the late-game destruction score in FA conquest: the rule, tick order, who ends the match online, replays and the score box.

## Document change log

- 2026-11-24 13:50 PST (America/Los_Angeles) — Added the FAModels model loading page.
- 2026-11-25 18:5x PST (America/Los_Angeles) — Added the damage-over-time page.
- 2026-11-26 01:26 PST (America/Los_Angeles) — Added the transport unit-swap page.
- 2026-11-26 16:3x PST (America/Los_Angeles) — Missile flight entry: reload wait.
- 2026-11-26 21:4x PST (America/Los_Angeles) — Added the FAModels canopy glass page.
- 2026-12-06 13:2x PST (America/Los_Angeles) — Added the muzzle flash page.
- 2026-12-06 19:3x PST (America/Los_Angeles) — Added the buildings page.
- 2026-12-10 12:0x PST (America/Los_Angeles) — Added the fire mission hotkey page.
- 2026-12-10 14:3x PST (America/Los_Angeles) — Added the teammate-leaves page.
- 2026-12-10 15:5x PST (America/Los_Angeles) — Indexed 13 pages that were missing, added the icon and settings-tab pages, and the look-here-first rule.
- 2026-12-10 18:2x PST (America/Los_Angeles) — Added the spotted penalty page.
- 2026-12-11 18:1x PST (America/Los_Angeles) — Added the destruction score page.
