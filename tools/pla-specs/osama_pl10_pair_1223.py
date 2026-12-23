"""PL-10 pair on one mount fires like two mounts (Osama 23 Dec 2026 03:20 PST, thread 1567745029781454889: "Why should swapping other parts of your loadout change pl-10 speed").
The game merges equal pylons: magazines are added and the pause is divided by the number of pylons. J-20, J-20S and J-50 carry their two PL-10 on two pylons in the PL-15
loadout (12-13 s / 2 = 6-6.5 s), but on one wingtip mount in the PL-12 and PL-16 loadouts, where all six other pylons hold a long-range missile: 12-13 s. The two weapon rows of
that mount get the merged values (magazine 2, pause 6-6.5 s). Missiles, count, prices and pylon models stay."""
PAIRS, UNITS = (2016378, 2017951), {'J-20', 'J-20S', 'J-50'}


def apply(t, g, ok, rec):
    U, W, WA, TW, O, M = t['Units'], t['WeaponsJson'], t['WeaponAmmunitionsJson'], t['TurretWeaponsJson'], t['OptionsJson'], t['ModificationsJson']
    single = W[2016402]; used = []
    for w in PAIRS:
        r = W[w]; ok(r['HUDName'] == 'PL-10' and r['MagazineSize'] == 1 and (r['TimeBetweenBurstsMin'], r['TimeBetweenBurstsMax']) == (single['TimeBetweenBurstsMin'], single['TimeBetweenBurstsMax']) == (12.0, 13.0), ('PL-10 pair row', w, r))
        turrets = {x['TurretId'] for x in TW.values() if x and x['WeaponId'] == w}
        for o in O.values():
            m = o and M.get(o['ModificationId'])
            n = sum(v in turrets for k, v in o.items() if k.startswith('Turret') and k.endswith('Id')) if m else 0
            if not n: continue
            u = U[m['UnitId']]['HUDName']; q = sum(x['Quantity'] for x in WA.values() if x and x['WeaponId'] == w and x['UnitId'] == m['UnitId'])
            ok(u in UNITS and n == 1 and q == 2, ('one mount with two PL-10', u, o['UIName'], n, q)); used.append(f"{u} {o['UIName']}")
        g.put('WeaponsJson', w, {'MagazineSize': 2, 'TimeBetweenBurstsMin': 6.0, 'TimeBetweenBurstsMax': 6.5})
    ok(len(used) == 6, ('six loadouts', used))
    rec['osama_pl10_pair_1223'] = {'weapons': list(PAIRS), 'pause': '12-13 s -> 6-6.5 s', 'magazine': '1 -> 2', 'loadouts': sorted(used)}
    return rec['osama_pl10_pair_1223']
