"""Osama 29 Nov 2026 15:1x PST, thread 1573561286803980289: "the sea dragons never got their new weapons loadout ... we added 2 more QBZ URGI and then
2 more QBS-09, removed 2x QJS-161" and "marine raiders have more weapons than men and it was fine". Sea Dragons 蛟龙 (1191) stay 8 men; the two
QJS-161 + PF-97 men become QBZ URGI + QBS-09, the vanilla Marine Raiders pattern (Mk18 CQBR + M1014 on one man). Kit: 4 URGI (2 with PF-97,
2 with QBS-09), 2 QCQ-05 + PF-97, 2 QBS-09 (one with the Flashbang). QJS-161 leaves the card and ammo. PF-97 6 -> 4 (one special weapon per man).
Price, armour, death priority unchanged. Runs after osama_jiaolong_cqc_1127.
Next patch (Osama 29 Nov 15:5x "ok just remove the flashbang then ... for next patch, not this patch"): the Flashbang leaves the squad (card + ammo)
and both QBS-09 men carry a PF-97, so PF-97 stays at 6 with 16 weapons in 16 slots (two per man). Sprint30 Smoke x4 stays."""
JL = 1191
FLASH = 590


def apply(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    name = lambda i: W[i]['HUDName'] if i else ''
    wid = lambda n: {name(m['PrimaryWeaponId']): m['PrimaryWeaponId'] for m in rows('SquadMembersJson', UnitId=JL)}[n]
    ok(U[JL]['HUDName'] == 'Sea Dragons 蛟龙', 'Sea Dragons 蛟龙 1191')
    URGI, QBS, QJS = wid('QBZ URGI'), wid('QBS-09'), wid('QJS-161')
    qjs = [m for m in rows('SquadMembersJson', UnitId=JL) if m['PrimaryWeaponId'] == QJS]
    ok(len(qjs) == 2 and all(name(m.get('SpecialWeaponId')) == 'PF-97' for m in qjs), ('two QJS-161 + PF-97 men', [m['Id'] for m in qjs]))
    PF97 = qjs[0]['SpecialWeaponId']
    for m in qjs: g.put('SquadMembersJson', m['Id'], {'PrimaryWeaponId': URGI, 'SpecialWeaponId': QBS})
    qbs = [m for m in rows('SquadMembersJson', UnitId=JL) if m['PrimaryWeaponId'] == QBS]
    ok(len(qbs) == 2 and sorted(name(m.get('SpecialWeaponId')) for m in qbs) == ['', 'Flashbang'], ('two QBS-09 men, one with the Flashbang', [m['Id'] for m in qbs]))
    for m in qbs: g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': PF97})
    for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson'):
        for w in (QJS, FLASH): (r,) = rows(tab, UnitId=JL, WeaponId=w); g.remove(tab, r['Id'])
    for i, r in enumerate(sorted(rows('SquadWeaponsJson', UnitId=JL), key=lambda r: r['Order']), 1):
        if r['Order'] != i: g.put('SquadWeaponsJson', r['Id'], {'Order': i})
    men = rows('SquadMembersJson', UnitId=JL)
    carried = {x for m in men for x in (m['PrimaryWeaponId'], m.get('SpecialWeaponId')) if x}
    ok(len(men) == 8 and QJS not in carried and FLASH not in carried, ('8 men, no QJS-161', len(men)))
    ok({r['WeaponId'] for r in rows('SquadWeaponsJson', UnitId=JL)} == carried == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=JL)}, 'card + ammo = carried')
    ok(sorted(r['Order'] for r in rows('SquadWeaponsJson', UnitId=JL)) == list(range(1, len(carried) + 1)), 'weapon order 1..n')
    kit = sorted(name(m['PrimaryWeaponId']) + (' + ' + name(m['SpecialWeaponId']) if m.get('SpecialWeaponId') else '') for m in men)
    ok(sum(k.startswith('QBZ URGI') for k in kit) == 4 and sum('QBS-09' in k for k in kit) == 4 and sum('PF-97' in k for k in kit) == 6, ('kit', kit))
    rec['osama_jiaolong_cqc2_1129'] = {'unit': JL, 'changed': [m['Id'] for m in qjs + qbs], 'kit': kit,
                                       'card': [name(r['WeaponId']) for r in sorted(rows('SquadWeaponsJson', UnitId=JL), key=lambda r: r['Order'])]}
    print('JIAOLONG CQC2', rec['osama_jiaolong_cqc2_1129'])
