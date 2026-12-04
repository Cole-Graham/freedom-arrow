"""Osama 4 Dec 2026 07:0x-07:1x PST (thread 1567745029781454889): "give them all flares but increase the little bird by +5 ... and Killer egg
goes up +10 pts", then "ok set the little birds and killer eggs to ECM 0".
- Flares: the vanilla helicopter row 24 'ECM Heli 00 Default' (15 flares, x0.9 each, 2 s, no passive ECM; used by UH-60M, Ka-60, Mi-26) as a
  default ability on MH-6 Little Bird 79, AH-6 Killer Egg 106 and MH-6 Little Bird Recon 736. None of them had an ability row before.
- Cost: MH-6 Little Bird 30 -> 35, MH-6 Little Bird Recon 35 -> 40 (the "+5 little bird" taken for both MH-6s), AH-6 Killer Egg 25 -> 35.
Runs as the last live section, right before the first reserved scope (plb), so the three new ability rows move no
later Id."""
ECM0 = 24
COST = {79: ('MH-6 Little Bird', 30, 35), 106: ('AH-6 Killer Egg', 25, 35), 736: ('MH-6 Little Bird Recon', 35, 40)}


def apply(t, g, ok, rec):
    U, A, UA = t['Units'], t['AbilitiesJson'], t['UnitAbilitiesJson']
    ok(A[ECM0]['Name'] == 'ECM Heli 00 Default' and A[ECM0]['IsDecoy'] and A[ECM0]['ECMAccuracyMultiplier'] == 1.0, ('ECM Heli 00 row', A[ECM0].get('Name')))
    tpl = next(r for r in UA.values() if r and r['AbilityId'] == ECM0)
    out = {}
    for uid, (hud, old, new) in COST.items():
        ok(U[uid]['HUDName'] == hud and U[uid]['Cost'] == old and U[uid].get('OriginalCost', 0) == 0 and U[uid]['Type'] == 8, (hud, 'before', U[uid].get('Cost')))
        ok(not [r for r in UA.values() if r and r['UnitId'] == uid], (hud, 'has no ability row yet'))
        g.add('UnitAbilitiesJson', tpl, {'UnitId': uid})
        g.put('Units', uid, {'Cost': new})
        ok([r['AbilityId'] for r in UA.values() if r and r['UnitId'] == uid] == [ECM0] and U[uid]['Cost'] == new, (hud, 'after'))
        out[hud] = f'flares (ECM Heli 00), {old} -> {new}'
    rec['osama_littlebird_flares_1204'] = out
    print('LITTLE BIRD FLARES', out)
