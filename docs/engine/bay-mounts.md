# Plane mounts without a model

**Short answer:** a plane mount without a model needs a weapon with `CanBeMerged` off. Otherwise the plane cannot fire a weapon that it carries in both bays.

## Details

- At spawn the game joins a plane's mergeable weapons that use the same round into one (`UnitEcsBuilder.CombinePylonsOnAircraft`). It takes the launch points from the model of each mount.
- A mount without a model has no launch points. The join stops with `Weapon merge for unit=F-35A failed`. The two bay weapons were joined just before that and their mounts are gone, but the plane still points to them. Each launch then fails in `WeaponShellSpawnData.GetShellSpawnPosition`, every frame.
- The game's own planes with armed mounts without a model (Tu-142 RBK-250, B-2 AGM-181A, B-1 AGM-86B) use weapons with `CanBeMerged` off.
- From 27 December 2026 (`616aad32`, 0.9.16-rc.5) the F-35 had such mounts with mergeable AMRAAM and Sidewinder. Lateralus found it on 29 December with the MAKO on the F-35A.
- Fix: `tools/pla-specs/lateralus/bay_mount_merge_1229.py` gives these mounts their own copy of the weapon with `CanBeMerged` off, for every plane. Its check stops a build that has the fault.
- Basis: game code (BA 1.5.0) and player logs of 26 to 29 December: 24 matches with an F-35 before the change without the error, nearly every one after it with the error. The fix is theoretical, not yet proven in a game.

## Document change log

- 2026-12-29 10:0x PST (America/Los_Angeles) — New page.
