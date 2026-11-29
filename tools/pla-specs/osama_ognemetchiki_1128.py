"""Ognemetchiki (Osama 28 Nov 2026 21:3x-21:5x PST, thread 1567745029781454889: "Ognemetchiki should have 8 disposable launchers, not 2 reusable
over 2 launchers", then "Ognemetchiki 6 man and 6 MRO-Z launchers").
Ognemetchiki (122, Russia, default MRO-Z loadout): 4 men (2 AK-74 + MRO-Z, 2 AK-74) with the vanilla 'RocketLauncher 73 MROZ x4 Disposable'
(668: MagazineSize 4, 4 rounds per carrier, 3-5 s between shots; so two carriers each fire 4 and read as reusable). Now:
- 6 men, every one AK-74 + MRO-Z: two new members, copies of the riflemen rows (DeathPriority 2) with the MRO-Z added.
- MRO-Z one shot per carrier, as every FA disposable launcher (type 63, Lateralus 23 Nov rule): its WeaponAmmunitions row 4 -> 1 round, weapon 668
  MagazineSize 4 -> 1 and TimeBetweenBursts 3-5 -> 0 (as the AT4CS HP disposable). 668 is carried by no other unit. 6 rounds in all (was 8).
- Armour row 'Armor Infantry 4Men' (80, 20 HP) -> 'Armor Infantry 6Men' (82, 30 HP), the vanilla 6-man row. AK-74 120 rounds per carrier (pool follows).
- Price 40 unchanged. The RPO-M loadout (358: 4 men, 2 RPO-M rounds each) is unchanged.
Adds rows, so it runs in the plb scope."""
OG, MROZ, AK74, A4, A6 = 122, 668, 156, 80, 82


def apply(t, g, ok, rec):
    U, W, SM, SW, WA, UA, AR = (t[k] for k in ('Units', 'WeaponsJson', 'SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson', 'UnitArmorsJson', 'ArmorsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    kit = lambda: sorted(W[m['PrimaryWeaponId']]['HUDName'] + (' + ' + W[m['SpecialWeaponId']]['HUDName'] if m.get('SpecialWeaponId') else '') for m in rows('SquadMembersJson', UnitId=OG))
    ammo = lambda: {W[r['WeaponId']]['HUDName']: r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=OG)}
    ok(U[OG]['HUDName'] == 'Ognemetchiki' and U[OG]['Cost'] == 40 and W[MROZ]['HUDName'] == 'MRO-Z' and W[MROZ]['Type'] == 63 and W[MROZ]['MagazineSize'] == 4, 'Ognemetchiki 122 at 40, MRO-Z 668 type 63 mag 4')
    before = {'kit': kit(), 'ammo': ammo()}
    ok(before == {'kit': ['AK-74', 'AK-74', 'AK-74 + MRO-Z', 'AK-74 + MRO-Z'], 'ammo': {'AK-74': 120, 'MRO-Z': 4}}, ('Ognemetchiki before', before))
    ok({m['UnitId'] for m in SM.values() if m and m.get('SpecialWeaponId') == MROZ} == {OG} and {r['UnitId'] for r in WA.values() if r and r['WeaponId'] == MROZ} == {OG}, 'MRO-Z only on Ognemetchiki')
    ua = rows('UnitArmorsJson', UnitId=OG)
    ok([r['ArmorId'] for r in ua] == [A4] and AR[A4]['Name'] == 'Armor Infantry 4Men' and AR[A6]['Name'] == 'Armor Infantry 6Men' and AR[A6]['MaxHealthPoints'] == 30
       and {k: v for k, v in AR[A4].items() if k not in ('Id', 'Name', 'MaxHealthPoints')} == {k: v for k, v in AR[A6].items() if k not in ('Id', 'Name', 'MaxHealthPoints')}, '4Men -> 6Men rows differ only in HP')
    men = rows('SquadMembersJson', UnitId=OG)
    for m in men:
        if not m.get('SpecialWeaponId'): g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': MROZ})
    for m in [m for m in men if m['DeathPriority'] == 2]: g.add('SquadMembersJson', SM[m['Id']], {})
    (wa,) = rows('WeaponAmmunitionsJson', UnitId=OG, WeaponId=MROZ)
    g.put('WeaponAmmunitionsJson', wa['Id'], {'Quantity': 1})
    g.put('WeaponsJson', MROZ, {'MagazineSize': 1, 'TimeBetweenBurstsMin': 0.0, 'TimeBetweenBurstsMax': 0.0})
    g.put('UnitArmorsJson', ua[0]['Id'], {'ArmorId': A6})
    after = {'kit': kit(), 'ammo': ammo()}
    ok(after == {'kit': ['AK-74 + MRO-Z'] * 6, 'ammo': {'AK-74': 120, 'MRO-Z': 1}}, ('Ognemetchiki after', after))
    ok(sorted(m['DeathPriority'] for m in rows('SquadMembersJson', UnitId=OG)) == [1, 1, 2, 2, 2, 2] and {r['WeaponId'] for r in rows('SquadWeaponsJson', UnitId=OG)} == {AK74, MROZ}, 'death priority, card weapons')
    rec['osama_ognemetchiki_1128'] = {'before': before, 'after': after, 'men': [4, 6], 'mroz_rounds': [8, 6], 'armour': [A4, A6], 'hp': [20, 30]}
    print('OGNEMETCHIKI', rec['osama_ognemetchiki_1128'])
