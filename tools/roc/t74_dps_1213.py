"""ROC T74 machine gun 1.3 damage a second, rate of fire unchanged (Tim Gery 13 Dec 2026 18:13 UTC #roc: "Increase the damage of the T74
machine gun to 1.3/s, without altering its rate of fire"). Same rule as rifle_damage_1209.py: DPS = damage x real rate / 60, real rate =
60 x mag / ((mag - 1) x shot gap + reload). The T74 fires the shared round 153, so it gets its own ROC copy with only Damage changed.
Applies to the infantry T74 (the ROC 'T74' that squad members carry: Riflemen, Riflemen T112, SMAW Team; Mobile AT Task Force since 20 Dec). The vehicle T74 mounts
(CM-12, CM-32/33/34, CM-34 AACV: own rows on the vehicle MG round 27) are not changed; the Reserve Marine's 'T74 (Reserve)' (reserve_marine_t74_1213.py, split just
before) keeps its stats. Runs after reserve_marine_t74_1213.py."""
NAME, DPS = 'T74', 1.3


def apply(t, g, ok, rec):
    W, A, WA, U = t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], t['Units']
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    squad = {m['PrimaryWeaponId'] for m in t['SquadMembersJson'].values() if m}
    ws = [w for w in W.values() if w and w['Id'] >= 2900000 and (w['HUDName'] or '').strip() == NAME and w['Id'] in squad]
    ok(len(ws) == 1, (NAME, 'one ROC infantry gun row', [w['Id'] for w in ws])); w = ws[0]
    rs = [r for r in WA.values() if r and r['WeaponId'] == w['Id']]
    am = {r['AmmunitionId'] for r in rs}
    ok(len(am) == 1, (NAME, 'one round', am)); a = A[am.pop()]
    ok(w['TimeBetweenBurstsMin'] == w['TimeBetweenBurstsMax'] and w['MagazineReloadTimeMin'] == w['MagazineReloadTimeMax'], (NAME, 'fixed gap and reload'))
    dmg = round(DPS * 60 / rate(w), 3)
    na = g.add('AmmunitionsJson', a, {'Name': f"ROC {NAME} {a['HUDName'].strip()}", 'Damage': dmg})
    for r in rs: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': na})
    others = sorted({r['WeaponId'] for r in WA.values() if r and r['AmmunitionId'] == a['Id']})
    ok(abs(rate(w) / 60 * A[na]['Damage'] - DPS) < 0.001 and A[a['Id']]['Damage'] == a['Damage'], (NAME, 'readback DPS; shared round unchanged', rate(w), dmg))
    out = {'weapon': w['Id'], 'round': f"{a['Id']} -> {na}", 'damage': f"{a['Damage']} -> {dmg}", 'dps': f"{round(rate(w) / 60 * a['Damage'], 3)} -> {DPS}",
           'card_rate': round(rate(w) * (a.get('HUDMultiplier') or 1), 1), 'units': sorted({U[r['UnitId']]['HUDName'].strip() for r in rs}),
           'other_weapons_on_shared_round': len(others)}
    rec['roc_t74_dps_1213'] = out
    return out
