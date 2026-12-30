"""T75 SFAW with a suppressor (Osama 30 Dec 2026 03:40: "T75 SFAW give them suppressors"; Virgil V457: only the suppressor). The base game has the same gun both ways: 53 M249 Para, which the T75 SFAW is a copy of, and
211 Mk.46 suppressed. What differs between them for the suppressor is copied: silent, muzzle flash 0.3 instead of 0.6, the suppressed sound, the picture. 211 also aims faster (at most 1.0 s instead of 2.0): that is its better
crew, not the suppressor, and stays out. Round, rate of fire, magazine and name stay. The plain T75 and the T75 (Reserve) stay loud."""
GUN, PLAIN, SUPPRESSED, FIELDS, LOUD = 'ROC T75 SFAW', 53, 211, ('Silent', 'FlashPerShot', 'AudioPreset', 'HUDIcon'), ('ROC T75', 'ROC T75 (Reserve)')


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    W, A = t['WeaponsJson'], t['AmmunitionsJson']; one = lambda n: [w for w in W.values() if w and w['Name'] == n][0]; w, p, s = one(GUN), W[PLAIN], W[SUPPRESSED]; loud = [dict(one(n)) for n in LOUD]
    ok({k for k in p if p[k] != s[k]} == {'Id', 'Name', 'HUDName', 'AimTimeMax', *FIELDS} and all(w[k] == p[k] for k in FIELDS) and s['Silent'] and not p['Silent'], (GUN, 'the plain gun and the suppressed one', {k: (p[k], s[k]) for k in p if p[k] != s[k]}))
    before = dict(w); (a,) = {r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w['Id']}; g.put('WeaponsJson', w['Id'], {k: s[k] for k in FIELDS}); w = W[w['Id']]
    dps = w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin']) * A[a]['Damage']
    ok({k for k in w if w[k] != before[k]} == set(FIELDS) and w['Silent'] and w['FlashPerShot'] == .3 and [one(n) for n in LOUD] == loud and not any(x['Silent'] for x in loud), (GUN, 'suppressed; the T75 and the T75 (Reserve) not'))
    U = t['Units']; rec['osama_t75sfaw_1230'] = {'weapon': w['Id'], **{k: w[k] for k in FIELDS}, 'damage a second, unchanged': round(dps, 4), 'carriers': sorted({U[r['UnitId']]['HUDName'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w['Id'] and U.get(r['UnitId'])})}
    return rec['osama_t75sfaw_1230']
