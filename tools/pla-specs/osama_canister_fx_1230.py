"""Canister effect of the Taiwanese tanks, a trial (Osama 30 Dec 2026 20:35 "Is there any way we can make canister round effects for the Roc tanks?", 20:5x "try adding the canister effects to the canister shots"; Virgil V564, V566).
Look only, no number of the round changes. An effect of the base game comes as a whole (FXPreset: muzzle, tracer, impact); the canister has a proximity fuse, so its preset needs an air burst: all 118 fused rounds of
the base game have one, without it the game shows nothing and logs an error (ExplosionEventSystem.TryGetEffectPrefab). Read from the game's own effect files (work/canister-1230). Until now: SHELL_130mm_AA, a
howitzer's muzzle and one ball of fire.
- Cheetah 105: ROUND_120mm_RADIOFUSE, the anti-personnel burst of the M830A1: tank muzzle blast, dust under the gun, an air burst of 656 sparks and a ring of dust.
- M60A3 TTS: MINIGUN_12.7x99mm_Shooting_RADIOFUSE: its muzzle effect throws 50 tracers forward and is played VfxCountPerShot times for one shot, small hits at the target. No tank muzzle blast.
One of the two stays after he has seen both; then the copy of the round goes."""
ROUND, CHEETAH, M60 = 'ROC Round 105 Cheetah TC113 Canister', 'ROC Cheetah 105', 'ROC M60A3 TTS'
BURST, SPRAY, COUNT = 'AMMUNITION_VFX_PRESET_ROUND_120mm_RADIOFUSE', 'AMMUNITION_VFX_PRESET_MINIGUN_12.7x99mm_Shooting_RADIOFUSE', 20


def apply(t, g, ok, rec):
    A, U, WA = t['AmmunitionsJson'], t['Units'], t['WeaponAmmunitionsJson']; known = {a['FXPreset'] for a in A.values() if a}; ok({BURST, SPRAY} <= known, 'effects of base-game rounds')
    (i,) = [k for k, a in A.items() if a and a['Name'] == ROUND]; rows = [r for r in WA.values() if r and r['AmmunitionId'] == i]; ok({U[r['UnitId']]['Name'] for r in rows} == {CHEETAH, M60} and A[i]['RadioFuseDistance'] > 0, ('who fires it', rows))
    ok(all(a['RadioFuseDistance'] > 0 for a in A.values() if a and a['FXPreset'] == SPRAY), 'an effect with an air burst')
    old = dict(A[i]); n = g.add('AmmunitionsJson', A[i], {'Name': ROUND + ' (tracer look)', 'FXPreset': SPRAY, 'VfxCountPerShot': COUNT}); g.put('AmmunitionsJson', i, {'FXPreset': BURST})
    for r in rows:
        if U[r['UnitId']]['Name'] == M60: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': n})
    look = {'Id', 'Name', 'FXPreset', 'VfxCountPerShot'}; ok(all({k for k in old if A[x].get(k) != old[k]} <= look for x in (i, n)), 'only the look changes')
    rec['osama_canister_fx_1230'] = {CHEETAH: (i, BURST), M60: (n, SPRAY, COUNT)}
    return rec['osama_canister_fx_1230']
