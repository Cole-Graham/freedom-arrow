"""British F-35, Osama 28 Dec 2026, 22:00 PST: "F-35's for UK get wingtip sidewinders in CAP loadouts" (V257).
The two CAP loadouts get two of the game's own Sidewinders. The game's F-35 has no mount for a wingtip, and on 27 Dec he wanted these missiles not drawn (osama_f35_sidewinders_1227.py), so they hang as on every other F-35 of the
mod: the two single Meteors beside the bays share one mount without a model, the freed mount holds the double Sidewinder, also without a model. Price + 25, what two infrared missiles cost in every European package and on the
base game's F-16. The game changes nothing on the plane for outer stores; no stealth value is touched. Counts of the Meteor stay."""
PLANES = {'UK F-35A Lightning': ('Heavy CAP (Meteor)', 'Turret3Id', 'Turret4Id', 180, 205), 'UK F-35B Lightning': ('Light CAP (Meteor)', 'Turret2Id', 'Turret3Id', 120, 145)}
ONE, TWO, NOMODEL, AIM9 = 'UK PylonTurret AMRAAM x1 Meteor', 'UK PylonTurret AMRAAM x2 Alt Meteor', 'NLDE BayTurret F35 AMRAAM x2 NoModel', 'NLDE BayTurret F35 AIM9 x2 NoModel'


def apply(t, g, ok, rec):
    U, T, W = t['Units'], t['TurretsJson'], t['WeaponsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    from euro_packages_1225 import PRICE
    single, double, plain, aim9 = one('TurretsJson', ONE), one('TurretsJson', TWO), one('TurretsJson', NOMODEL), one('TurretsJson', AIM9); link = rows('TurretWeaponsJson', TurretId=double)[0]; w2, w9 = link['WeaponId'], rows('TurretWeaponsJson', TurretId=aim9)[0]['WeaponId']
    ok(W[w2]['HUDName'] == 'Meteor' and W[w2]['MagazineSize'] == 2 and W[w9]['Name'].strip() == 'AAM AIM9 x2 Plane' and not T[plain]['ModelFileName'] and not T[aim9]['ModelFileName'], 'the double Meteor and the game\'s double Sidewinder')
    meteor = g.add('TurretsJson', T[plain], {'Name': 'UK BayTurret F35 Meteor x2 NoModel'}); g.add('TurretWeaponsJson', link, {'TurretId': meteor}); out = {}
    a, b = one('Units', 'UK F-35A Lightning'), one('Units', 'NLDE F-35A Lightning II'); src = {w2: rows('WeaponAmmunitionsJson', UnitId=a, WeaponId=w2)[0], w9: rows('WeaponAmmunitionsJson', UnitId=b, WeaponId=w9)[0]}
    for name, (ui, x, y, was, now) in PLANES.items():
        u = one('Units', name); o, = [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id']) if o['UIName'] == ui]; ok(o['Cost'] == was and o[x] == o[y] == single and now == was + PRICE['ir'][2], (name, ui, 'as before', o['Cost']))
        g.put('OptionsJson', o['Id'], {x: meteor, y: aim9, 'Cost': now}); pat = rows('TurretUnitsJson', UnitId=u)[-1]
        for i in (meteor, aim9): g.add('TurretUnitsJson', pat, {'UnitId': u, 'TurretId': i})
        for w, r in src.items():
            if not rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w): g.add('WeaponAmmunitionsJson', r, {'UnitId': u})
        out[name] = {'loadout': ui, 'cost': [was, now], 'rounds': {W[r['WeaponId']]['HUDName']: r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u) if r['WeaponId'] in src}}
    rec['osama_uk_air_1228'] = out; return out
