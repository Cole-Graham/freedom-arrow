"""Canister of the Taiwanese tanks: one look for all of them (Osama 30 Dec 2026 20:35 "Is there any way we can make canister round effects for the Roc tanks?"; 1 Jan 2027 03:18 "I want the cluster to fire like a shotgun, is that possible? a tight shotgun", "or realistic?";
Virgil V564, V566, V895). Look only, no number of the round changes. The two looks of the trial of 30 December are gone (M830A1 burst on the Cheetah 105, the spray as a second row on the M60A3 TTS).
An effect of the base game comes as a whole (FXPreset: muzzle, tracer, hits); the round has a proximity fuse, so the preset needs a fuse effect: without it the game shows nothing and logs an error (ExplosionEventSystem.TryGetEffectPrefab).
- MINIGUN_12.7x99mm_Shooting_RADIOFUSE: the muzzle sends out 50 tracers a second straight ahead, bullet hits at the target, no ball of fire. Read from the game code 1 Jan 2027: VfxCountPerShot is how often the MUZZLE effect is started for one shot, one start in each
  frame for a gun without a burst time; it is no number of pellets and has nothing to do with the hits. 20 = a stream of about a third of a second. A cone of pellets at one moment is in none of the 194 presets.
- The thing that flies is the 12.7 mm bullet, not the dart of an APFSDS round."""
ROUND, CHEETAH, M60 = 'ROC Round 105 Cheetah TC113 Canister', 'ROC Cheetah 105', 'ROC M60A3 TTS'
SPRAY, COUNT, BULLET = 'AMMUNITION_VFX_PRESET_MINIGUN_12.7x99mm_Shooting_RADIOFUSE', 20, 'Ammo\\12.7x99mm_NATO'


def apply(t, g, ok, rec):
    A, U, WA = t['AmmunitionsJson'], t['Units'], t['WeaponAmmunitionsJson']
    (i,) = [k for k, a in A.items() if a and a['Name'] == ROUND]; rows = [r for r in WA.values() if r and r['AmmunitionId'] == i]; ok({U[r['UnitId']]['Name'] for r in rows} == {CHEETAH, M60} and A[i]['RadioFuseDistance'] > 0, ('who fires it', rows))
    ok(all(any(a and a['RadioFuseDistance'] > 0 and a[f] == v for k, a in A.items() if k != i) for f, v in (('FXPreset', SPRAY),)) and any(a and a['ModelFileName'] == BULLET for a in A.values()), 'an effect with a fuse and a bullet of the base game')
    old = dict(A[i]); g.put('AmmunitionsJson', i, {'FXPreset': SPRAY, 'VfxCountPerShot': COUNT, 'ModelFileName': BULLET}); ok({k for k in old if A[i].get(k) != old[k]} <= {'FXPreset', 'VfxCountPerShot', 'ModelFileName'}, 'only the look changes')
    rec['osama_canister_fx_1230'] = {'round': i, 'fired by': [CHEETAH, M60], 'look': (SPRAY, COUNT, BULLET)}
    return rec['osama_canister_fx_1230']
