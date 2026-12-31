# Adding a new unit model (native)

> **This is the older `.fam` path. New vehicles are made as a Unity package, the vanilla way: `vanilla-unity-package.md`** (Lateralus, 30 December 2026). The unit data, dev-only list, packing and gates below still apply.

**A new unit model ships only as a native model: a Unity prefab in one of our native sets, loaded by the game itself.** A `models.json` entry is the build input, not the way the unit ships (Lateralus, 19 December 2026; `AGENTS.md`, "No new units through FAModels"). This page is the path one new unit takes, written from the first run: TEST RU Object 195, 19 December 2026.

Two checks stop a model build that skips a step:

- `native_hook.model_step` stops when a unit outside `tools/native-models/famodels-frozen.json` would still load through FAModels.
- `perf_gate.py` stops when a native battle model breaks the budget or is not the packed copy pinned in `pack_inputs.json` (see `performance-budget.md`). The budget includes triangles and textures in battle: at most 1.25 times the vanilla median of the unit's role (Lateralus, 27 December 2026).

## The steps

1. **Deck: source to `.fam`.** GLB or FBX in, `famconv.py` with the real length, battle model plus two lighter levels, `.fat` textures. Stage the files and the `models.json` entry in the model stage (`work/build-inputs/model-stage`).
2. **Deck: unit data.** An apply script in `tools/pla-specs` adds the unit rows. A dev-only unit goes on the list `tools/pla-specs/dev-only-units.json` by its internal Name; that list, not the card name, keeps it out of releases and RCs and gives it the green DEV tag (Lateralus, 20 and 28 December 2026). Do not write DEV or TEST in the name; the build stops. PREVIEW and TEST tags come from the specs by themselves: `docs/development/unit-tags.md`.
3. **PC: add the unit to its set and build the set.** Unity runs on Vengeance (`~/ba-native`).
4. **Deck: new set folder.** `work/build-inputs/native-sets/<version>/` with the rebuilt set, `native-map.json` and `stamp.json`.
5. **Deck: pack and pin.** `native_pack.py` on the new battle bundle, the packed copy into `work/build-inputs/pack-1218`, the pin into `pack_inputs.json`.
6. **Deck: effect links.** Rows for the new model in `effects.tsv` (set folder and repo copy).
7. **Deck: check the gates,** then build the next dev Models & music.

Steps 1 and 2 are unchanged from the FAModels days. Steps 3 to 7 are below.

## Before you build: check the parts

Read the `.fam` parts (`famread.py`: one name per part).

- **Only `root`:** the unit goes into `PLA` (name starts with `PLA `) or `USRU` (everything else).
- **Any other part name** (for example `turret_0`): `PLA2` or `USRU2`. The builder puts a part named after a bone onto that bone of the stand-in, so the game turns it.
- **Loadout variants** (`variants` in the entry): no native path yet. A native model cannot swap parts per loadout. Ask Lateralus before adding such a unit.
- **A turret part turns about the stand-in's turret bone, not about its own ring.** Compare the ring centre of the model with the `turret_0` bone of the stand-in prefab, and check that the turret part holds nothing that belongs to the hull. Object 195 fails both (see "Open on Object 195").

## Step 3: the set build on the PC

The set maker (`mkset.py`) reads model files from the game install and writes the config for a whole set from `~/ba-native/pla-units.json`. A new unit's files are not in the install yet, and a model build that would put them there is stopped by the rule. So run the set maker on the one unit in a side folder and add its entries to the set's config.

```
# deck -> PC: the unit's staged files, then verify them
rsync -a work/build-inputs/model-stage/UserData/FAModels/m_<slug>_* sam@192.168.1.193:ba-native/<topic>/stage/

# PC: side run of the set maker (S = the side folder instead of the game install)
mkdir -p ~/ba-native/<topic>/home && ln -sfn ~/ba-native/rip-all ~/ba-native/<topic>/home/rip-all
# ~/ba-native/<topic>/home/pla-units.json: one entry
#   {"name": <unit Name>, "unit": <unit Id>, "body": <stand-in ModelFileName>, "entry": <models.json entry>, "bones": [<part names>], "turrets": [], "schemes": []}
sed "s#^S=os.path.expanduser('~/.steam/steam/steamapps/common/broken_arrow/UserData/FAModels/')#S='$HOME/ba-native/<topic>/stage/'#" ~/ba-native/mkset.py > ~/ba-native/<topic>/mkset_one.py
FA_NATIVE_HOME=~/ba-native/<topic>/home python3 ~/ba-native/<topic>/mkset_one.py <SET>
```

It must print `missing templates []`. It writes two config entries (battle address, and `<address>_armory` when the entry has its own Armory model) and the input files.

- Append the two entries to `~/ba-native/<set>-config.json`. Keep a copy of the old config. The existing entries must not change.
- Copy the input files into `~/ba-native/in/<set>/` as real files (`cp -L`).
- The stand-in prefab must be in `fa-native/Assets/Rip`. If no unit used it before, run `copy_templates.py` with the side run's `<set>-templates.txt`.
- Build: `bash ~/ba-native/build-sets.sh --config dev <SET>`. It refuses while another Unity batch build runs.

Read the result in `~/ba-native/build-sets.status` and `build-sets-dev-<set>.log`:

- `N prefab(s) unchanged and kept, 2 built` and `rc=0`. If more than the new unit was built, stop and find out why before you go on: players would download those models again.
- `FANATIVE <address>: N part(s) on their bones ... 0 left static`.
- Compare every older bundle with the last set on the deck (`sha256sum -c` against its `bundles.sha256`). On 19 December all 14 older USRU2 bundles were byte-identical, so nothing had to be put back.

A unit on the dev-only list (`~/ba-native/dev-only-units.json`, a copy of the repo's list; its `name_starts` holds ROC) is not in the release config, so the release set does not change and needs no build.

## Step 4: the new set folder

`native_hook.newest_set` takes the highest version folder in `work/build-inputs/native-sets` that has a `native-map.json`.

- **Build the folder outside `native-sets` and move it in when it is complete.** Any folder in there whose name is not a version (`0.2.181.tmp`) makes `newest_set` fail for every build that runs meanwhile.
- Start from a hardlink copy of the last set (`cp -al`), so the unchanged 40 GB takes no space. Remove a file before you replace it: writing into a hardlinked file changes the old set too.
- Replace in `Native/<SET>/`: `addresses.txt`, `bundles.sha256`, `catalog_*.bin`, `catalog_*.hash`; add `builder.txt` and the new bundles. Then `sha256sum -c bundles.sha256`.
- `native-map.json`: add `<unit Name>: <address>`.
- `stamp.json`: add `{"entry": <models.json entry>, "files": {"UserData/FAModels/<file>": CRC32}}` for every staged file of the unit. A unit is native in a build only while its entry and files equal the stamp.
- Save the set's config (`<set>-config.json`) and a `README.txt` that says what was built, when, and by which builder.

## Step 5: pack and pin

```
import native_pack            # tools/native-models, a Python with UnityPy (work/rigging-prep/.venv)
out, stats = native_pack.transform(open(<battle bundle>, 'rb').read())
```

- Write `out` to `work/build-inputs/pack-1218/<sha256 of out>.bundle`.
- Add `"UserData/FreedomArrow/Native/<SET>/<bundle>": [<sha256 of the set's bundle>, <sha256 of out>]` to `tools/native-models/pack_inputs.json` (keys sorted, `indent=1`).
- `transform` returns `None` when it has nothing to change. Then pin source = target, as for the F-111.
- The Armory bundle is not packed and not pinned.

## Step 6: effect links

`effects.tsv` gives each native model its death and smoke effects by link path. The paths belong to the stand-in prefab, so a new model takes the rows of a model built on the same stand-in, with its own name (`FA_<SET>_<slug>`). The file has CRLF line ends; keep the rows in name order. Change the set folder's `Native/effects.tsv` and the repo copy together. A stand-in no native model uses yet needs the map mode of FANative (`make-effect-map.txt`, README).

## Step 7: check the gates

Run the three real checks against the model stage and the current Models & music before you build:

- `native_hook.model_step`: no STOP, and the new unit is neither in `models.json` afterwards nor in `stale_kept_on_famodels`.
- `transport_batch.package_delta`, then `native_pack.package_delta`: every pinned bundle is swapped without an error.
- `perf_gate.gate(files, release, units)`: 0 problems. Give it the rows of `units.json` with the new unit in it; without them it does not check triangles and textures.

A control run against the previous set must stop on the new unit. That proves the check sees it.

## The first run: TEST RU Object 195 (19 December 2026)

- Set `USRU2`, stand-in `RU_T14`, addresses `FA/USRU2/testruobject195` and `FA/USRU2/testruobject195_armory`. Parts `root` and `turret_0`.
- Unity build 42 s: 14 prefabs kept, 2 built; the 14 older bundles byte-identical to set 0.2.170.
- Battle bundle: 2 pieces on each of 3 levels; packed: a one-piece far level added. 0 seats, 0 animated parts. Gate: 0 problems.
- Set folder `work/build-inputs/native-sets/0.2.181`; `PLA`, `PLA2`, `USRU` and `release/` are hardlinks to 0.2.170.
- Effect rows copied from PLA ZTZ-20 (same stand-in). Not mapped in the game.
- Not done: no dev build, no test in the game.

## Object 195: the two model faults, fixed 20 December 2026

Osama saw both in his game ("the fuel tanks and shovels move with the turret"). The fix is in the model, then steps 3 to 6 again for this one unit (native set 0.2.183).

- **Hull items in the turret mesh.** The seller's turret mesh held the two rear fuel drums with their rack, the tools on the front hull and a rod on the rear fender. `bake_dec.py` (work/object195-model-1218/tools) now moves every connected piece of the turret mesh that lies wholly below the turret to the hull mesh, except the turret ring disc: 10 pieces, 2,452 triangles.
- **Turret ring off the stand-in's bone.** The `.fam` was centred on the overall length with the gun, so the ring was 0.90 m behind the T-14's `turret_0` bone (and the hull 1.27 m behind the unit's centre). `shift_fam.py` moves the whole model 0.901 m forward: the ring centre is on the bone (z -0.165) and the hull centre is 0.07 m from the T-14's `body` bone.
- Rebuild: 14 prefabs kept, 2 built; only the catalog and the two Object 195 bundles changed. Gate: 4 levels, 2 / 2 / 2 / 1 pieces, 0 problems.
- **Check a new model the same way before step 3:** list the connected pieces of each part with their height, and compare the ring centre with the stand-in's turret bone (read both from the built bundle).

## Document change log

- 2026-12-19 22:27 PST (America/Los_Angeles) - First version, from the Object 195 run (Osama 19 Dec: "add it according to the rule we have").
- 2026-12-20 02:3x PST (America/Los_Angeles) - Object 195 model faults fixed (hull items off the turret mesh, ring on the turret bone); native set 0.2.183.
- 2026-12-20 11:4x PST (America/Los_Angeles) - Dev-only units come from the list `tools/pla-specs/dev-only-units.json`, not from TEST in a name (Lateralus).
- 2026-12-27 16:4x PST (America/Los_Angeles) - Battle triangle and texture limit of 1.25x vanilla named; `perf_gate.gate` needs the unit rows for it (Lateralus).
- 2026-12-28 12:32 PST (America/Los_Angeles) - The dev-only list also gives the DEV tag; ROC is on it; no DEV or TEST in names (Lateralus).
- 2026-12-29 10:2x PST (America/Los_Angeles) - Object 195 is off the dev-only list and ships from 1.0.0 (Lateralus). The next release native sets must be built with the new list: rc.1's do not hold the model.
- 2026-12-30 18:15 PST (America/Los_Angeles) — Marked as the older path; new vehicles follow `vanilla-unity-package.md` (Lateralus).
