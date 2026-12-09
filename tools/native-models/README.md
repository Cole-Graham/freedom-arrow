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

## Document change log
- 2026-12-09 02:25 PST (America/Los_Angeles) — New page: native model pilot (CM-11 in the Armory).
