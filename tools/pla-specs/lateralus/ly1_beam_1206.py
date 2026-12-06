"""LY-1 steady beam (Lateralus 6 Dec 2026 11:3x-11:39 PST, thread 1572962048705429598: "Can we try modeling the LY-1 so it fires on every
engine tick and kills SEAD missiles about as fast as a C-RAM?" / "1. yes"). Real high-energy lasers hold one continuous beam on a target
for seconds; the LY-1 fired 2 single 5.4-damage pulses per cycle. The battle has no fixed tick (ShootingSystem runs every frame), so the beam
is 10 shots a second (0.1 s apart), the same on every frame rate.
- Weapon 2019445 'LY-1 laser' (only the LY-1, unit 1275): one 20-shot beam (2 s) per magazine, MagazineSize 2 -> 20, shots per burst
  1 -> 20, 0.4 -> 0.1 s between shots, reload 2.1 -> 2.0 s. Aim 0.5 s unchanged.
- Round 2019446 'LY-1 laser pulse': Damage 5.4 -> 0.5, so a 5 HP SEAD missile (projectile-health.json) takes 10 shots = 1.0 s of beam,
  about 1.5 s with the aim (C-RAM: 2 hits of 2.7, about 1.2-2.2 s best case). StressDamage 86 -> 8 (same stress per damage).
  SupplyCost 0.04 -> 0.004 and ResupplyTime 0.05 -> 0.005, rounds 1000 -> 10000: the same supply and stock per kill as before.
- Average damage against ground targets and helicopters: about 3.5/s before (10.8 per 3.1 s cycle), 2.5/s now (10 per 4 s); 5/s while the beam
  is on. Range, penetration 20, dispersion 0 unchanged. Not yet tested in a game: whether the rest of a beam moves to a new target after a kill.
- Each shot draws the Dazzler.cs beam for 0.2 s (dazzler.json laserSeconds), so shots 0.1 s apart overlap into one steady beam.
- 13:5x revision (Lateralus "can we design the LY-1 to use a burst-length sound clip?" -> "go"), the C-RAM pattern: one game shot = one whole
beam. Weapon: magazine 1, 1 shot per burst, reload 1.5 s, aim 0.5 -> 1.0 s (the aim stands for holding the beam on the target). Round:
damage 5.0 (one beam kills a 5 HP SEAD missile; ~1.0 s to the first kill, ~2.5 s per kill after), stress 80, supply 0.04 / 0.05 and 1000
rounds (per kill as before). The beam is drawn 1.0 s per shot (dazzler.json laserSecondsByWeapon) and plays a 1.0 s clip
(audio/ly1-laser-beam.ogg, LaserLoop.cs clip mode). Average damage vs ground ~2.0/s (was 3.5/s before 6 Dec).
- 14:0x (Lateralus "forget the custom preset, just queue up the vss version"): AudioPreset INF_SNIPER_Subsonic -> INF_DMR_Subsonic
  (the VSS): its shot plays once per beam under the clip. The preset also gives the hit sound (VSS impact now). A blank preset plays
  the default US_Shooting_120mm (AudioWeapons.PlayShot), so it is not used.
"""
UNIT, W_ID, A_ID = 1275, 2019445, 2019446
W_OLD = {'MagazineSize': 2, 'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1, 'TimeBetweenShotsInBurst': 0.4, 'MagazineReloadTimeMin': 2.1, 'MagazineReloadTimeMax': 2.1,
         'AimTimeMin': 0.5, 'AimTimeMax': 0.5, 'AudioPreset': 'WEAPON_SOUND_PRESET_INF_SNIPER_Subsonic'}
W_NEW = {'MagazineSize': 1, 'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1, 'TimeBetweenShotsInBurst': 0.1, 'MagazineReloadTimeMin': 1.5, 'MagazineReloadTimeMax': 1.5,
         'AimTimeMin': 1.0, 'AimTimeMax': 1.0, 'AudioPreset': 'WEAPON_SOUND_PRESET_INF_DMR_Subsonic'}
A_OLD = {'Damage': 5.4, 'StressDamage': 86.0, 'SupplyCost': 0.04, 'ResupplyTime': 0.05}
A_NEW = {'Damage': 5.0, 'StressDamage': 80.0, 'SupplyCost': 0.04, 'ResupplyTime': 0.05}
ROUNDS = (1000, 1000)


def apply(t, g, ok, rec):
    U, W, A, WA = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    ok(U[UNIT]['HUDName'] == 'LY-1' and W[W_ID]['HUDName'] == 'LY-1 laser' and A[A_ID]['HUDName'] == 'LY-1 laser pulse', 'LY-1 rows')
    rows = [r for r in WA.values() if r and (r['WeaponId'] == W_ID or r['AmmunitionId'] == A_ID)]
    ok(len(rows) == 1 and rows[0]['UnitId'] == UNIT and rows[0]['Quantity'] == ROUNDS[0], ('LY-1 laser used only by the LY-1', [(r['UnitId'], r['Quantity']) for r in rows]))
    ok(all(W[W_ID][k] == v for k, v in W_OLD.items()), ('LY-1 laser before', {k: W[W_ID][k] for k in W_OLD}))
    ok(all(A[A_ID][k] == v for k, v in A_OLD.items()), ('LY-1 pulse before', {k: A[A_ID][k] for k in A_OLD}))
    g.put('WeaponsJson', W_ID, W_NEW)
    g.put('AmmunitionsJson', A_ID, A_NEW)
    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'Quantity': ROUNDS[1]})
    ok(A[A_ID]['Damage'] >= 5.0, 'one beam kills a 5 HP SEAD missile')
    rec['ly1_beam_1206'] = {'weapon': W_NEW, 'round': A_NEW, 'rounds': list(ROUNDS)}
    return rec['ly1_beam_1206']
