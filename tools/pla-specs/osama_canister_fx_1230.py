"""Canister of the Taiwanese tanks: one look for all of them (Osama 30 Dec 2026 20:35 "Is there any way we can make canister round effects for the Roc tanks?"; 1 Jan 2027 "the canister shots looked like normal HE", "I want the cluster to fire like a shotgun"; Virgil V564, V895, V903).
The row stays on the base game's fused tank round (M830A1). The look comes from mod/source/runtime-qa/CanisterLook.cs: at the start of the game it makes a copy of that preset with the tank's own muzzle, nothing glowing in flight and bullet hits, and points the round at it.
No other preset here: a barrel keeps the muzzle effect of the first round it has fired, so a round with a muzzle of its own would hand it to the tank's darts. What flies is the 12.7 mm bullet, not an APFSDS dart. No number of the round changes."""
ROUND, CHEETAH, M60 = 'ROC Round 105 Cheetah TC113 Canister', 'ROC Cheetah 105', 'ROC M60A3 TTS'
PRESET, BULLET = 'AMMUNITION_VFX_PRESET_ROUND_120mm_RADIOFUSE', 'Ammo\\12.7x99mm_NATO'


def apply(t, g, ok, rec):
    A, U, WA = t['AmmunitionsJson'], t['Units'], t['WeaponAmmunitionsJson']
    (i,) = [k for k, a in A.items() if a and a['Name'] == ROUND]; rows = [r for r in WA.values() if r and r['AmmunitionId'] == i]; ok({U[r['UnitId']]['Name'] for r in rows} == {CHEETAH, M60} and A[i]['RadioFuseDistance'] > 0, ('who fires it', rows))
    ok(any(a and a['RadioFuseDistance'] > 0 and a['FXPreset'] == PRESET for k, a in A.items() if k != i) and any(a and a['ModelFileName'] == BULLET for a in A.values()), 'a fused tank round and a bullet of the base game')
    old = dict(A[i]); g.put('AmmunitionsJson', i, {'FXPreset': PRESET, 'VfxCountPerShot': 1, 'ModelFileName': BULLET}); ok({k for k in old if A[i].get(k) != old[k]} <= {'FXPreset', 'VfxCountPerShot', 'ModelFileName'}, 'only the look changes')
    rec['osama_canister_fx_1230'] = {'round': i, 'fired by': [CHEETAH, M60], 'look': (PRESET, BULLET)}
    return rec['osama_canister_fx_1230']
