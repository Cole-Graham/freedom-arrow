"""Howitzer ignore cover 30% (Osama 2 Dec 2026 01:1x PST, thread 1567745029781454889: "and set all howitzers to 30% ignore cover", with the
next-patch MLRS ignore-cover removal). Every howitzer shell that ignores cover at all (HE, HE-RAP, guided, HEAT guided; vanilla 0.15-0.395)
gets IgnoreCover 0.30. Shells at 0 stay 0 (smoke, cluster, direct-fire HEAT). Howitzer = a launcher named '... Howitzer/howitzer ...' plus the
PCL-181 155 mm and the ROC M201 203 mm (dev builds); not the naval AK-130 / Mk 45 guns, the AC-130's M102, or the 120 mm gun-mortars (PLL-05, PLZ-25, Lynx Howitzer).
Next patch only: 0.9.9b builds skip it."""
NOT_HOWITZER = ('AK130', 'MK45', 'M102 AC130', 'gun-mortar')
IC = 0.3


def apply(t, g, ok, rec, V):
    if V.startswith('0.9.9b'): print('HOWITZER COVER 1202: next patch only, skipped in', V); return
    A, W, WA = t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson']
    how = lambda n: ('owitzer' in n or n.startswith(('PLA PCL-181 155 mm', 'ROC M201 203mm'))) and not any(x in n for x in NOT_HOWITZER)
    hw = {w['Id'] for w in W.values() if w and how(w['Name'] or '')}
    rounds = sorted({r['AmmunitionId'] for r in WA.values() if r and r['WeaponId'] in hw and A[r['AmmunitionId']].get('IgnoreCover')})
    ok(len(rounds) >= 44 and all(0.15 <= A[a]['IgnoreCover'] <= 0.395 for a in rounds), ('howitzer rounds with ignore cover', len(rounds)))
    shared = {a for a in rounds if any(r['AmmunitionId'] == a and r['WeaponId'] not in hw for r in WA.values() if r)}
    ok(not shared, ('howitzer rounds also fired by other weapons', {a: sorted({W[r['WeaponId']]['Name'] for r in WA.values() if r and r['AmmunitionId'] == a}) for a in shared}))
    before = {a: A[a]['IgnoreCover'] for a in rounds}
    for a in rounds: g.put('AmmunitionsJson', a, {'IgnoreCover': IC})
    ok(all(A[a]['IgnoreCover'] == IC for a in rounds), 'howitzer ignore cover 0.30')
    rec['osama_howitzer_cover_1202'] = before
    print('HOWITZER COVER 1202', len(rounds), 'rounds', sorted(set(before.values())), '->', IC)
