"""VBM Freccia: four Spike LR, two at once (Osama 29 Dec 2026 02:36 PST, Virgil's channel): "freccia should have 4 spikes, shoots 2 fast, long reload then 2 more". It was the Vilkas' launcher
(two missiles, 5 s apart, 8-12 s reload) with two missiles in all. Its own row now, every other number is the Vilkas': the second missile follows after 1 s (as the XM30's TOW and Javelin pairs) and
the reload is the 15-20 s of the Kornet-D1 and the BRDM ATGM, the longest of the game's vehicle launchers. The turret is shared with the Vilkas and the Boxer CRV, so it gets a copy."""
NAME = 'IT Freccia'


def apply(t, g, ok, rec):
    U, W, A, T = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    (u,) = [i for i, x in U.items() if x and x['Name'] == NAME]
    (am,) = [r for r in rows('WeaponAmmunitionsJson', UnitId=u) if W[r['WeaponId']]['HUDName'] == 'Spike LR']; old = am['WeaponId']
    ok((am['Quantity'], W[old]['MagazineSize'], W[old]['TimeBetweenBurstsMin'], W[old]['MagazineReloadTimeMin']) == (2, 2, 5.0, 8.0), ('Freccia Spike before', am['Quantity']))
    like = W[2001831]; ok((like['HUDName'], like['MagazineSize'], like['TimeBetweenBurstsMin']) == ('Javelin', 2, 1.0) and (W[215]['MagazineReloadTimeMin'], W[215]['MagazineReloadTimeMax']) == (15.0, 20.0), 'XM30 pair, Kornet-D1 reload')
    new = g.add('WeaponsJson', W[old], {'Name': 'ATGM Spike LR x2 Freccia', 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 1.0, 'MagazineReloadTimeMin': 15.0, 'MagazineReloadTimeMax': 20.0})
    g.put('WeaponAmmunitionsJson', am['Id'], {'WeaponId': new, 'Quantity': 4})
    (link,) = rows('TurretUnitsJson', UnitId=u); src = link['TurretId']; ok(not rows('ModificationsJson', UnitId=u), 'Freccia: no option swaps the turret')
    turret = g.add('TurretsJson', T[src], {})
    for w in rows('TurretWeaponsJson', TurretId=src): g.add('TurretWeaponsJson', w, {'TurretId': turret, 'WeaponId': new if w['WeaponId'] == old else w['WeaponId']})
    g.put('TurretUnitsJson', link['Id'], {'TurretId': turret})
    ok({r['UnitId'] for r in rows('TurretUnitsJson', TurretId=turret)} == {u} and sorted(w['WeaponId'] for w in rows('TurretWeaponsJson', TurretId=turret)) == sorted({r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}), 'Freccia: own turret, every weapon has rounds')
    out = {'unit': u, 'weapon': new, 'turret': turret, 'missiles': 4, 'cost': U[u]['Cost']}
    rec['osama_freccia_1229'] = out
    return out
