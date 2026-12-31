# Native models (pilot)

**Summary.** ROC models built as vanilla-style Unity prefabs in our own Addressables catalog, loaded by the game itself (Osama, 9 Dec 2026). The CM-11 is the first: it loads and shows in the Armory (FA 0.9.11-dev.29, 9 Dec 02:22, Vengeance). Not yet tested in a battle.

---

## Pieces
- **Build project** (on Vengeance, `~/ba-native/fa-native`): Unity 6000.3.24f1 + Addressables 2.9.1 + HDRP 17.3, the game's versions. Packages: `Packages-manifest.json`.
- **Game code stubs:** AssetRipper 2.0 export of the game with its IL2CPP code (`Plugins/*.dll`, kept with their `.meta`), copied into `Assets/Plugins/BA`, all marked explicitly referenced; `Newtonsoft.Json` stub removed (the package provides it).
- **Templates:** `copy_templates.py` copies a vanilla stand-in prefab and its dependencies (no ripped shaders or DLLs) into `Assets/Rip`.
- **Build:** `Editor/BuildRocNative.cs` (`-executeMethod FANative.BuildRocNative.Run`, env `FA_IN` = FAModels files). Body = stand-in body, vanilla renderers removed, our `.fam` levels on `root`, our LODGroup. Turret = stand-in turret, renderers removed (weapon and shell points kept). Output `ServerData/FA_ROC`: catalog, model bundle, `fa_roc_monoscripts_*` bundle, `addresses.txt`.
- **Loader:** `mod/native-loader` (FANative 0.1.2): loads `UserData/FreedomArrow/Native/*/catalog_*.bin` after the Hangar scene, loads the addresses in `addresses.txt`, puts their materials on the game's HDRP/Lit (`HDMaterial.ValidateMaterial`). No Harmony patches.
- **Data:** unit `ModelFileName` and turret `ModelFileName` point at our addresses; the unit is removed from FAModels `models.json`.

## Found during the pilot
- Walking `IResourceLocator.Keys` through Il2CppInterop closed the game natively: use `addresses.txt`.
- Addressables 2.9.1 always builds a separate monoscripts bundle in the default group's path: name it `fa_roc` and build the default group to our folder.
- HDRP/Lit built without an HDRP asset is a single variant: swap to the game's shader at load.
- `SkinStorageData.CollectRendererMaterials` throws (null key) when FA's skin donors give the card the M60's paint schemes: native prefabs need their own skin data, or the donor rule must skip them.

## PLA plain set (9 Dec)
- `mkset.py SET` (was `mkpla.py`) writes `<set>-config.json` for the 50 PLA units that have only `root`/`body` parts (no `_faa_` animation files, no variants). The template is the vanilla prefab of the unit's current `ModelFileName`. Prefabs under `Turrets/` are skipped: they have no `UnitPrefabRoot` (ZBD-86 got `Turrets/RU_BMD2_base` and the game logged "Couldn't load unit").
- PLA prefabs use the holder layout: our parts sit under `FAM_holder`. FAModels 0.3.56 (`AttachNative`) moves them onto their bones at spawn, hides the stand-in renderers and applies the FA paint scheme.
- `native-test-install3.sh` installs ROC + PLA on the test PC and re-hashes the payload manifests. Unit rows that share a FAModels name with a native unit go native too: when the name leaves `models.json`, those rows lose their FA model (ZBD-86G, ZBD-86 Recon). Revert: `test-revert-1209.sh`.
- 10 of the 50 PLA units have no Armory card (not in any spec): JH-7A, H-6K, J-10S, J-10CE, J-20B, J-8II, Y-20B, J-7E, KJ-500, CSK-181. Their prefabs load ("ready" in the FANative log), but you cannot see them in the Armory.
- Not native yet: 171 animated PLA units. The pivot DLL finds their animated parts through FAModels' `_faa_` files.

## US/RU set and mesh merge (9 Dec)
- `mkset.py USRU`: the 91 other plain FA models (US and RU additions, Japan, Korea, Euro and TEST previews). 7 animated ones stay on FAModels: XM30, Object 640, ZIL Karatel, LOSAT, LRHW, Type 74 STB-2, Type 74 (G).
- `native-test-install4.sh` installs ROC + PLA + USRU and matches unit rows **by name** in the install's own `units.json`. The survey ids of 12 TEST UK units are one higher than in 0.9.11-dev.29, and matching by id would give each one its neighbour's model.
- Mesh merge (Osama: "do another set of optimization"): `BuildRocNative.cs` now joins the sub-meshes of each part and detail level that share a material into one mesh and one renderer, as FAModels 0.3.31 does at runtime. Renderers, all detail levels: ROC 4,159 -> 551, PLA 12,998 -> 815, USRU 5,806 -> 1,251 (22,963 -> 2,617). `build-merged.sh` rebuilds the three sets one after another and keeps the unmerged output in `~/ba-native/unmerged`.
- Template parts with scripts the project cannot load are removed and logged: pilot, driver and gunner figures, and a grenade prop (USRU 60, PLA 46).

## Animated models built static, 5v5 test (9-10 Dec)
- Osama: "Just build it and ignore the animations. We will add it back in later." `mkset.py PLA2` (167) and `USRU2` (7) take the models with moving parts (FAG/FAWR/FAA tags) and no loadout variants; `flat` builds every part at its rest position under one `FAM_root`, so nothing moves. 6 PLA models with loadout variants stay on FAModels. `native-test-install5.sh` installs all five sets (370 models).
- 5v5 Local AI Skirmish, Airbase, Large, Hard, me + 4 AI (China decks) vs 5 AI (US decks + ROC), 33.7 min each, one run each (`fps-1210/`):
  - all native: 75.7 fps average (63-74 during the fight), 154 frames > 50 ms, 12 > 100 ms; memory 13.3 GB average in the match, 10.6 GB in the menu
  - FAModels: 65.9 fps (52-62), 416 > 50 ms, 17 > 100 ms; 11.1 GB in the match, 6.1 GB in the menu
- Native-only errors (none in the FAModels run): `VFX is null in SpawnVFX` (586; the ripped templates have placeholder links to the game's effect prefabs, so native units have no muzzle or launch effects, which can account for part of the FPS difference) and 39 NullReferenceExceptions in `TurretFly.ThrowTurret` (the death turret-throw lists the vanilla renderers the builder removed).
- The Armory shows no stat panel for units in Preview specs, on FAModels as well: this is not caused by native loading.

## Stand-in effects (10 Dec)
- Osama: "map effects from the stand ins to the new empty models". FANative 0.1.4 (`Effects.cs`, no Harmony patches): after our prefabs load, it loads each unit's vanilla stand-in once (`Native/<set>/standins.txt`, "<our address>\t<vanilla ModelFileName>", written by `native-test-install6.sh` from the backed-up rows) and keeps it loaded. The two AnimationHubs are walked side by side; every empty asset link on our behaviours (SpawnVFX effect prefabs, TurretFly death effects, materials) takes the stand-in's value. Links into the stand-in's own hierarchy are never copied. Null entries leave `TurretFly.DestroyedRenderers`.
- PC, 10 Dec 23:54 (0.9.11-dev.29 test install): 370 stand-ins, 1,421 links copied, 96 missing turret renderers dropped, no error. Game memory in the menu 12.0 GB (stand-ins kept loaded). Not yet checked in a battle.
- FANative 0.4.1 (29 Dec 2026, Lateralus): `Effects.Fill` also drops the missing renderers of `ProceduralDirt` (Object 195 and ZTZ-20, the only two of 272 battle bundles that have it). Its `OnStart` threw on them; the game caught that, but did not give the unit its `AnimationHub`, and `UnitDeathSystem` then starts no death state: no explosion and no wreck (read from game code, not seen in a game yet).

## Full native test install, 11 Dec
- Osama: "test the build that has all natively loaded models", "It needs to be built for release", "Animations can sit for now". `native-full-1211.sh` installs dev.6 + Models & music 0.2.162 on the PC, surveys all 358 FA models and builds the 177 static ones native (PLA 50, USRU 127 incl. ROC, holder layout); `native-anim-1211.sh` builds the 173 with moving parts static (flat) and installs all four sets. Result: 350 native, 15 left on FAModels (8 loadout-variant models, 7 hide-only or no-row entries).
- FANative 0.1.5: 0.1.4 also filled Material fields; `Tracks._left/_right` then held a material with no track renderer and `Tracks.Move` threw 3,879 NullReferenceExceptions in a 5v5. Only public GameObject fields are copied now.
- 5v5 Local Skirmish (Airbase_Skirmish, Large, Hard, 9 AI, all on China Armored SF), 0.1.5: 0 `VFX is null`, 0 `TurretFly`, 0 `Tracks` errors, 60 missile kills logged; 2 `RadioFuseHit` impact errors from ammo preset 57mm HE (ammo data, not models). Menu 11.8 GB, battle 14.4 GB working set. Sound checked only by the absence of audio errors in the log.

## Effects by name, nothing loaded at startup (FANative 0.2.0, 11 Dec)
- Lateralus: "Let's ship option 1 for the open beta" (borrow vanilla effects by name; no stand-in models at runtime).
- Vanilla effects are VFX Graph assets. The rip can't rebuild them, and every effect link in the ripped prefabs is a placeholder, so our build can't carry them.
- **Map mode** (build tooling only): with `UserData/FreedomArrow/Native/make-effect-map.txt` present, FANative loads every model and stand-in at the menu as 0.1.x did. It then writes `effects.tsv` ("<model>\t<link path>\t<effect>", 1,220 links for 344 models) and `effect-sources.tsv` (26 effects from 9 vanilla models). Ship both files with the native sets.
- **Normal play:** at the menu FANative registers the catalogs and loads the 9 vanilla source models (kept loaded), taking the 26 effects from them. `<name>.prefab` and the bare name are not Addressables keys, and the game opens its effect bundle only together with a vanilla unit. No FA model is loaded at startup.
- **Hook** (needs a pass from Osama or Lateralus): one Harmony postfix on `UnitModelBuilder.InjectWeaponSettings(GameObject, SettingsService)`. `InstantiateObject` calls it on every new unit model, right after the copy is made and before the animations and effects are set up (the call sits at 0x3B138D in build 27085931). `InitAnimations` itself is inlined (0 direct callers), so it can't be hooked. For `FA_`/`FAM_` models only, the hook puts the materials on HDRP/Lit (once per material) and fills the effect links by path.
- PC, 11 Dec, measured: menu RSS 6.6 GB (0.1.5: about 12 GB; FAModels: 6.1 GB). All 26 effects loaded.

## Every dev build is native (11 Dec)
- Lateralus: "pass" on the FANative hook, then "B": every dev build loads its FA vehicle, aircraft and boat models natively.
- **Inputs:** `work/native-sets/<assets version>/`, kept by bin/ba-keep because `native_hook.py` names the folder. It holds `Native/` (the Unity sets plus `effects.tsv` and `effect-sources.tsv`), `native-map.json` (unit Name to native address) and `stamp.json` (the models.json entry and the file CRCs of each unit in the Assets the sets were built from). The first set is 0.2.162: 350 units.
- **`tools/pla-specs/package.py` (dev and test builds only):**
  - **Model build:** `native_hook.model_step` adds `UserData/FreedomArrow/Native/...` to Models & music and takes the native units out of models.json. Until 19 Dec a unit whose entry or files changed since the stamp stayed on FAModels (`stale_kept_on_famodels`); now the build stops (see Native-only rule).
  - **Every build:** `native_hook.data_step` points those units' `units.json` rows at the native address, drops their skin-donor entries and adds `Mods/FANative.dll`. Which units are native is read from the Models & music the build pairs with, so a gameplay build stays consistent with it.
- Native files are not pinned in any manifest, as in 0.9.13-dev.6-native.1.
- **Build `mod/native-loader` first:** `dotnet build -c Release -p:GameDir=<game with MelonLoader>`. The packager stops if `bin/Release/net6.0/FANative.dll` is missing.
- **Dry run (11 Dec) against 0.9.13-dev.6 and Assets 0.2.162:** 350 native units, 355 unit rows, 372 native files. units.json and models.json are identical to the hand-built dev.6-native.1. Paired with a non-native Models & music, nothing is switched.
- **New or changed models** need a Unity rebuild of the sets on Vengeance (`native-full-1211.sh` / `native-anim-1211.sh`) and a new `native-sets/<version>` folder.

## White materials fixed (12 Dec)
- Lateralus: the J-31 Armory model was all white in dev.10. Two causes in the set build, both fixed:
  - `mkset.py` linked only textures named in each model's `.mat.json`. A texture the `.fam` mesh uses but the `.mat.json` doesn't list (J-31 body, its J-35N wing sheet, Z-9 body, K21 105) never reached the builder, and `BuildRocNative.Fat()` then made a material with no colour map. `mkset.py` now also reads the texture names inside each `.fam`.
  - `BuildRocNative.Mat()` cached materials by texture and colour across a whole set, so one model's cockpit-glass entry (clear glass, no colour map) could become another model's surface. The cache key now includes the model's surface settings.
- Check: `work/native-white-1212/scan3.py` lists opaque materials with no colour map. 0.2.163: J-31 and K21 105. Rebuilt set 0.2.165 (`work/native-sets/0.2.165`, from Assets 0.2.165): 0 of 349 bundles.

## Releases carry native models (12 Dec)
- Lateralus: "I will be releasing 0.9.13 publicly with the native models", "ROC is not in 0.9.13", "build the release-only native set".
- `work/native-sets/0.2.165/release/`: the four sets built without the ROC and TEST units, 272 of 349 models, about 15 GB (the full set is 22.4 GB; ROC and TEST were 8.9 GB). Same build tools; `native-map.json` and `stamp.json` are the dev set's filtered to those units.
- `package.py` now runs the native steps for RC and release builds as well, with `native_hook.newest_set(release=True)`; dev and test builds keep the full set.

## Native-only rule (Lateralus, 19 Dec 2026)

**Short answer:** every new model, effect and animation is built natively. Nothing new goes through FAModels, and no script animation comes back.

- **What native means (Lateralus, 30 Dec 2026):** "exactly the way its done by Steel Balalaika in vanilla BA ... proper Unity packages, no more scripts or other hacks". Hull and turret are complete prefabs with their own skinned meshes, bones, detail levels and links. The one allowed difference is a separate Armory model. The `.fam`/`FAM_holder` layout of these sets does not meet that. Standard and steps: `docs/models/vanilla-unity-package.md`.
- **Models:** no new unit loads through FAModels. `native_hook.model_step` stops a model build for any FAModels unit that is not on `famodels-frozen.json`. Names leave that list as units go native; none is added.
- **Changed native models:** a native unit whose model changed since the native set was built no longer falls back to FAModels. `native_hook.model_step` stops the model build until the sets are rebuilt with the new model (Lateralus 19 Dec 22:2x, "Close these"). `famodels-frozen.json` holds only the 17 units that were never native.
- **First rebuild under that stop (19 Dec, Lateralus "go"):** the 14 ROC units whose `.fam` files changed after set 0.2.170 (CM-32, CM-33, CM-34, CM-34 AACV, Cheetah 105, Hsiung Feng IIE, Kung Feng VI and v2, Land Sword II, M110A2, MTWV, Thunderbolt-2000, Tien Kung III and v2; 46 files). How: copy the new files over the unit's inputs in `~/ba-native/in-dev/usru/` on Vengeance (old ones kept in `~/ba-native/roc-1219/old`), `build-sets.sh --config dev USRU` (7 min: 224 prefabs kept, 28 built, the other 225 files byte-identical), new set folder `native-sets/0.2.182` with new file CRCs in `stamp.json`, `native_pack.py` on the 14 battle bundles and new pins in `pack_inputs.json`. Config, addresses, `native-map.json`, `effects.tsv` and the release set did not change. Dry run of the model-build steps against Models & music 0.2.180: set 0.2.181 stops on the 14 units; set 0.2.182 passes (345 native, 17 on FAModels, all on the frozen list; 343 packed bundles swapped). Not yet in a build, not tested in the game.
- **Changed model entry (20 Dec, Osama: "For ROC, we want to use the V2 of the Tien Kung III and Kung Feng VI"):** the two main cards take the V2 Armory model and the two v2 unit copies lose their deck card and their native addresses. On the PC only `~/ba-native/usru-config.json` changed (two `_armory` entries point at the v2 `.fam`; four v2 entries removed; old file in `~/ba-native/roc-v2main-1220/`), then `build-sets.sh --config dev USRU` (246 kept, 2 built, 248 addresses). Set `native-sets/0.2.184`: 2 Armory bundles and the catalog changed, 4 bundles removed, the rest byte-identical to 0.2.183. The pins of the two removed battle bundles left `pack_inputs.json`, and their 5 rows left `effects.tsv`. Battle models unchanged. Dry run over Models & music 0.2.181: set 0.2.183 stops on the two units, set 0.2.184 passes (343 native units, performance gate 348 models, 0 problems).
- **Four new units in one run (21 Dec, Osama: "make dev unit coppies"):** FR Leclerc XLR v2 and M1E3 Abrams (stand-in `US_M1A2C`, parts `root` + `turret_0`, set USRU2), KR K-SAM Chunma and FR Crotale 4x4 (stand-in `DLC2_NASAMS`, `root` only because that stand-in has no turret bone, set USRU). Path of `docs/models/adding-a-unit.md`: side run of `mkset.py` for the four units (`~/ba-native/newassets-1221`), 8 entries appended to the two configs, `build-sets.sh --config dev USRU2 USRU` (USRU2 16 kept, 4 built; USRU 248 kept, 4 built). Set `native-sets/0.2.187`: 8 new bundles, two catalogs changed, every older bundle byte-identical to 0.2.186. Arsenal textures were fitted to the 15x limit and crunched before the set build; the tanks' battle textures were cut to the vanilla tank median (7.3 MiB) by mip drop. Effect rows are those of a model on the same stand-in. All four are on `tools/pla-specs/dev-only-units.json`, so the release set did not change. Deck tools and notes: `work/new-assets-1221`.
- **FANative:** it loads native prefabs the vanilla way. Do not add FAModels-style work to it: no model files read at runtime, no meshes or parts made at runtime, no parts moved by script.
- **Animations:** an animation is a native Unity animation in the prefab, started by what the game already sends.
- **Temporary exceptions:** script animation is allowed only for turret rotation, firing FX and FX offsets, and helicopter rotor blades, with far-level skips. Lateralus: "only allowed temporarily just to have the most basic animations... this should not be considered a permanent solution". Each is to be replaced by a native Unity animation.
- **Removed and not to return by script:** doors, tracks, wheels, hinges, launcher links, ground contacts, ballistic rounds (pivots 1.3.0), the Z-11WB cabin gun, a gun mesh made at runtime and aimed by script (pivots 1.3.1), and the held companion DLL `FA099bAnimationFix` (wheel roll, muzzle flashes, tracers).
- **Who approves:** only Lateralus. A request from anyone else, Osama included, does not change this rule.

**How the build enforces it:** `native_only_gate.py` runs at the start of every `package.py` build. It stops the build when a file under `tools/unit-animations` changed or was added (sha256 in `native-only-frozen.json`), when `anim_hook.FIX_DLL_HELD` is not True, or when FANative or FAModels has more code that moves model parts, makes objects or meshes, names FAModels files, runs per frame or patches the game than the recorded cap. Removing a file or lowering a count is always allowed. An approved change is recorded with `--repin --approved-by <link to Lateralus's message>`.

## Canopy and window glass (Osama, 21 Dec 2026)

**Short answer:** see-through materials use the game's own glass shader copy and a vanilla glass material. Without that the inside of a canopy is white or frosted.

- **Why it was white:** the game ships several copies of `HDRP/Lit`, each with only the shader programs its own content uses. `Shader.Find` returns the copy in `globalgamemanagers.assets`: 32 see-through forward programs, 0 with thin film and clear coat. The copy in `units_assets_all` has 104, with the exact vanilla canopy program. The game draws a missing program with the nearest one and logs nothing.
- **Loader:** FANative 0.3.9 takes the shader of the vanilla material `US_F16_Glass.mat` for every see-through FA material (`PollGlass`, `BindLit`). Solid materials keep the shader they had. Log: `FANATIVE glass`.
- **Builder:** `GlassProgram` checks every see-through material against the 13 keyword sets that copy ships, and corrects fog, double side and cut-out until one fits. It logs an error when none fits. All 13 have fog on; the old clear glass had fog off, so it was drawn with a wrong program (frosted windows).
- **Which glass:** `glass_map.py` is the one list (5th gen = F-35B, Su-57D and Su-75 = Su-57, 4th gen = F-16, helicopters = vanilla helicopter glass). The values are in `glass-donors/`, read from the game's units bundle.
- **Waves:** vanilla glass covers 0.05 to 0.12 of the film image per metre. `Film` shrinks the texture layout of denser panes to the vanilla value (Z-10 0.54, Z-20 0.37, Su-57D 0.24 before).
- **No separate glass part:** H-6K, KJ-500, KQ-200, Y-8, Z-8L, Z-18, UK Lynx and UK Scout have painted windows; they cannot take glass without a model change.

## Document change log
- 2026-12-09 02:25 PST (America/Los_Angeles) — New page: native model pilot (CM-11 in the Armory).
- 2026-12-09 20:40 PST (America/Los_Angeles) — Added the PLA plain set: mkpla, holder layout, shared-name rows, units without an Armory card.
- 2026-12-09 23:00 PST (America/Los_Angeles) — Added the US/RU set, name-matched install and the per-material mesh merge.
- 2026-12-10 01:50 PST (America/Los_Angeles) — Added static animated sets (PLA2/USRU2) and the native vs FAModels 5v5 results.
- 2026-12-10 23:58 PST (America/Los_Angeles) — Added FANative 0.1.4 stand-in effect links and the first menu result.
- 2026-12-11 04:40 PST (America/Los_Angeles) — Added the full native test install (350 models), FANative 0.1.5 and the 5v5 result.
- 2026-12-11 15:05 PST (America/Los_Angeles) — FANative 0.2.0: effects by name via 9 vanilla source models, InjectWeaponSettings hook, no startup model load; menu 6.6 GB.
- 2026-12-11 18:50 PST (America/Los_Angeles) — Every dev build native: native_hook.py in package.py, native-sets inputs, stale guard, dry run.
- 2026-12-12 15:10 PST (America/Los_Angeles) — White materials: mkset links .fam textures, material cache per surface settings; set 0.2.165 rebuilt.
- 2026-12-12 16:05 PST (America/Los_Angeles) — Releases carry native models from a release-only set (no ROC/TEST).
- 2026-12-19 22:25 PST (America/Los_Angeles) — Added the native-only rule (no new FAModels work, no script animations beyond three temporary kinds) and its build gate.
- 2026-12-19 22:45 PST (America/Los_Angeles) — Changed native models stop the model build (no FAModels fallback); frozen list cut to the 17 never-native units; pivots 1.3.1 removes the Z-11WB cabin gun.
- 2026-12-19 23:02 PST (America/Los_Angeles) — 14 changed ROC models rebuilt into native set 0.2.182 (USRU); packed copies pinned.
- 2026-12-21 03:4x PST (America/Los_Angeles) — Four new-model dev copies built into native set 0.2.187 (Leclerc XLR v2, M1E3 Abrams, K-SAM Chunma, Crotale 4x4).
- 2026-12-21 22:1x PST (America/Los_Angeles) — Canopy and window glass: shader copy, program check, glass map, film scale (FANative 0.3.9).
- 2026-12-21 22:4x PST (America/Los_Angeles) — Native set 0.2.188: canopy glass on every plane and helicopter, J-20 and J-20S canopies, German Arsenal textures; 157 battle bundles packed and pinned again.
- 2026-12-29 13:43 PST (America/Los_Angeles) — FANative 0.4.1: missing dirt renderers dropped, so Object 195 gets its death state (Lateralus).
- 2026-12-30 18:15 PST (America/Los_Angeles) — Added Lateralus's definition of native and the link to `vanilla-unity-package.md`.
