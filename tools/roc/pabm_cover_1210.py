"""CM-34 AACV 30x173mm PABM: IgnoreCover 0.15 (Tim Gery 10 Dec 2026 09:1x #roc: "I want to give the 30x173mm PABM a 15% cover-negation
coefficient"). IgnoreCover is the share of cover the round ignores: in forest damage share = 1 - (1 - ForestDamageTaken) x (1 - IgnoreCover),
in buildings D = m + (1 - m) x IgnoreCover (docs/engine/damage-falloff.md, buildings.md). 0.15 is a vanilla value (22 vanilla rounds).
The PABM is the AACV's own ROC round copy; the CM-34's HEI-T and API rounds are not touched."""
CARD, PABM, VALUE = 'ROC CM-34 AACV', '30x173mm PABM', 0.15


def apply(t, g, ok, rec):
    A, WA = t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    uid = rec['roc_cm34_aacv_1205']['unit']
    ok(t['Units'][uid]['Name'] == CARD, (CARD, 'unit'))
    pa = {r['AmmunitionId'] for r in WA.values() if r and r['UnitId'] == uid and A[r['AmmunitionId']]['HUDName'].strip() == PABM}
    ok(len(pa) == 1, ('one AACV PABM round', pa)); p = pa.pop()
    users = {r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == p}
    ok(p >= 2900000 and users == {uid}, ('PABM is the AACV own row', p, users))
    before = A[p]['IgnoreCover']
    g.put('AmmunitionsJson', p, {'IgnoreCover': VALUE})
    ok(A[p]['IgnoreCover'] == VALUE, (PABM, 'readback IgnoreCover', A[p]['IgnoreCover']))
    out = {'ammo': p, 'IgnoreCover': (before, VALUE)}
    rec['roc_pabm_cover_1210'] = out
    return out
