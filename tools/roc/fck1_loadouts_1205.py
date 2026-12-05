"""ROC IDF variant loadouts (Tim Gery 4 Dec 2026 21:2x, #roc, load_out_1.pdf). Runs after fck1_split_1204.py, which makes two identical cards.

F-CK-1 C:     CAP 2x TC-1, 4x TC-2C, 2x Drop Tank (was Heavy CAP); Super Air Superiority 2x TC-1, 4x TC-3, 2x Drop Tank (new).
F-CK-1 A MLU: CAP 4x TC-1, 2x TC-2C (was Light CAP; Tim 5 Dec 08:4x load_out_2.pdf drops its 2 drop tanks: -20 pts, the vanilla
              Custom_Option_2xFuel price aircraft_loadouts.py charged, and base fuel); SEAD 2x TC-1, 4x TC-2A; Standoff Strike 2x TC-1, 2x Wan Chien, 2x TC-2A.
TC-3 = "like AIM260 but 9000m range, 30% faster than the AIM-120": AIM-260 ammunition 531 with LowAltRange/HighAltRange 5500 -> 4500
(card shows 2x: 9000 m), MaxSpeed = AIM-120 1150 x 1.3 = 1495 (card 2990), Acceleration 300 x 1.3 = 390 so it reaches top speed in the same
3.8 s of its 5 s burn as the AIM-260 (same rule as the TC-2C). Launcher = the TC-2C single pylon with the AIM-260 launcher flash (2.2).
Price (provisional, Tim gave none): existing donor option prices as aircraft_loadouts.py does: vanilla 2x AIM-260 = 60 (F-22/YF-23), so
4x TC-3 = 120 in place of 4x TC-2C = 60: 105 + 60 = 165. Base card, upgrades (ECM pod, stealth coating) and card count stay the same on both."""
from collections import Counter

C_NAME, MLU_NAME = 'ROC F-CK-1', 'ROC F-CK-1 A MLU'
FIELDS = tuple(f'Turret{i}Id' for i in range(21))
WANT = {
    C_NAME: [('CAP', 'Heavy CAP', {'TC-1': 2, 'TC-2C': 4, 'Drop Tank': 2}),
             ('Super Air Superiority', None, {'TC-1': 2, 'TC-3': 4, 'Drop Tank': 2})],
    MLU_NAME: [('CAP', 'Light CAP', {'TC-1': 4, 'TC-2C': 2}),
               ('SEAD', 'SEAD', {'TC-1': 2, 'TC-2A': 4}),
               ('Standoff Strike', 'Standoff Strike', {'TC-1': 2, 'Wan Chien': 2, 'TC-2A': 2})],
}
TANK, TANK_PRICE_DONOR = 528, 834


def apply(t, g, ok, rec):
    U, A, W, T, TW, TU, WA, M, O = (t[k] for k in ('Units', 'AmmunitionsJson', 'WeaponsJson', 'TurretsJson', 'TurretWeaponsJson',
                                                     'TurretUnitsJson', 'WeaponAmmunitionsJson', 'ModificationsJson', 'OptionsJson'))

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    uid = {n: next(i for i, u in U.items() if u and u.get('Name') == n) for n in WANT}
    pkg = lambda u: [o for m in rows('ModificationsJson', UnitId=u, Type=3) for o in rows('OptionsJson', ModificationId=m['Id'])]
    by_name = lambda u: {o['UIName'].split(':')[0]: o for o in pkg(u)}
    ok(all(sorted(by_name(u)) == ['Heavy CAP', 'Light CAP', 'SEAD', 'Standoff Strike'] for u in uid.values()), ('F-CK-1 variants start with the 4 shared packages', uid))
    keep_before = {u: [(o['UIName'], o['Cost'], o['IsDefault'], o['OptionPicture'], [o[f] for f in FIELDS])
                       for m in rows('ModificationsJson', UnitId=u) if m['Type'] != 3 for o in rows('OptionsJson', ModificationId=m['Id'])] for u in uid.values()}

    # TC-3: AIM-260 ammunition, +30% over the AIM-120, 9000 m card range.
    aim120, aim260, tc2c_w = A[89], A[531], next(r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid[C_NAME]) if W[r['WeaponId']]['HUDName'] == 'TC-2C')
    ok((aim120['HUDName'], aim120['MaxSpeed'], aim260['HUDName'], aim260['MaxSpeed'], aim260['Acceleration'], aim260['LowAltRange']) == ('AMRAAM', 1150.0, 'AIM-260', 1150.0, 300.0, 5500.0),
       ('TC-3 donors: AIM-120 89 and AIM-260 531', aim120['MaxSpeed'], aim260['MaxSpeed'], aim260['Acceleration'], aim260['LowAltRange']))
    tc3 = {'MaxSpeed': round(aim120['MaxSpeed'] * 1.3, 3), 'Acceleration': round(aim260['Acceleration'] * 1.3, 3), 'LowAltRange': 4500.0, 'HighAltRange': 4500.0}
    aid = g.add('AmmunitionsJson', aim260, {'Name': 'ROC aircraft TC-3', 'HUDName': 'TC-3', **tc3})
    wid = g.add('WeaponsJson', W[tc2c_w], {'Name': 'ROC aircraft TC-3', 'HUDName': 'TC-3', 'HUDIcon': W[675]['HUDIcon'], 'FlashPerShot': W[675]['FlashPerShot']})
    (tc2c_tw,) = [r for r in TW.values() if r and r['WeaponId'] == tc2c_w]
    tid = g.add('TurretsJson', T[tc2c_tw['TurretId']], {'Name': 'ROC aircraft TC-3 pylon'})
    g.add('TurretWeaponsJson', tc2c_tw, {'TurretId': tid, 'WeaponId': wid})
    a = A[aid]
    ok({k: v for k, v in a.items() if k not in {'Id', 'Name', 'HUDName', *tc3}} == {k: v for k, v in aim260.items() if k not in {'Id', 'Name', 'HUDName', *tc3}}
       and (a['MaxSpeed'], a['Acceleration'], a['LowAltRange'], a['HighAltRange']) == (1495.0, 390.0, 4500.0, 4500.0),
       ('TC-3 = AIM-260 with 1495 / 390 / 4500 (Tim 4 Dec: 30% faster than AIM-120, 9000 m)', a['MaxSpeed'], a['Acceleration'], a['LowAltRange']))

    c = uid[C_NAME]
    (tc2c_wa,) = rows('WeaponAmmunitionsJson', UnitId=c, WeaponId=tc2c_w)
    g.add('WeaponAmmunitionsJson', tc2c_wa, {'WeaponId': wid, 'AmmunitionId': aid})
    g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=c, TurretId=tc2c_tw['TurretId'])[0], {'TurretId': tid})
    heavy = by_name(c)['Heavy CAP']
    ok((O[839]['UIName'], O[839]['Cost'], O[1977]['UIName'], O[1977]['Cost']) == ('4x AIM-120 AMRAAM', 60, '2x AIM-260 JATM', 60), 'TC-3 price donors: F-16C 4x AIM-120 60, F-22 2x AIM-260 60')
    sas = {k: (tid if k in FIELDS and v == tc2c_tw['TurretId'] else v) for k, v in heavy.items() if k != 'Id'}
    sas.update(Name=f'ROC {c} Super Air Superiority', UIName='Super Air Superiority: 2x TC-1, 4x TC-3, 2x Drop Tank', IsDefault=False, Order=1,
               Cost=heavy['Cost'] - O[839]['Cost'] + 2 * O[1977]['Cost'], OptionPicture=O[1977]['OptionPicture'])
    g.add('OptionsJson', heavy, sas)

    report = {}
    for name, wants in WANT.items():
        u = uid[name]
        old = by_name(u)
        used = {w[1] for w in wants if w[1]}
        for k, o in old.items():
            if k not in used and k not in {w[0] for w in wants}: g.remove('OptionsJson', o['Id'])
        for order, (new, src, stores) in enumerate(wants):
            if src:
                o = old[src]
                g.put('OptionsJson', o['Id'], {'Name': f'ROC {u} {new}', 'UIName': new + ': ' + ', '.join(f'{q}x {s}' for s, q in stores.items()),
                                               'Order': order, 'IsDefault': order == 0})
                tanks = [f for f in FIELDS if o.get(f) == TANK]
                if tanks and 'Drop Tank' not in stores:
                    # load_out_2.pdf (Tim 5 Dec): no tanks. Take off the 2 tank pylons, their 2xFuel price and the 2-tank fuel row.
                    d = O[TANK_PRICE_DONOR]
                    ok((len(tanks), d['UIName'], d['Cost'], o['MobilityId'] > 0) == (2, 'Custom_Option_2xFuel', 20, True), ('F-CK-1 tank removal donor', name, new, tanks, o['MobilityId']))
                    g.put('OptionsJson', o['Id'], {**{f: 0 for f in tanks}, 'Cost': o['Cost'] - d['Cost'], 'MobilityId': 0})
        # Drop mounts and ammunition the removed packages alone used (orphan option turrets fail the SP/MP guard).
        opts = pkg(u) + [o for m in rows('ModificationsJson', UnitId=u) if m['Type'] != 3 for o in rows('OptionsJson', ModificationId=m['Id'])]
        live = {o[f] for o in opts for f in FIELDS if o.get(f)}
        for r in rows('TurretUnitsJson', UnitId=u):
            if not T[r['TurretId']]['IsDefault'] and r['TurretId'] not in live: g.remove('TurretUnitsJson', r['Id'])
        mounted = {r['WeaponId'] for tu in rows('TurretUnitsJson', UnitId=u) for r in rows('TurretWeaponsJson', TurretId=tu['TurretId'])}
        for r in rows('WeaponAmmunitionsJson', UnitId=u):
            if r['WeaponId'] not in mounted: g.remove('WeaponAmmunitionsJson', r['Id'])
        # Read back every package through the turret -> weapon -> ammunition graph.
        got = []
        for o in sorted(pkg(u), key=lambda o: o['Order']):
            inv = Counter()
            for f in FIELDS:
                if not o.get(f): continue
                ok(bool(rows('TurretUnitsJson', UnitId=u, TurretId=o[f])), ('F-CK-1 option turret registered', name, o[f]))
                if o[f] == TANK: inv['Drop Tank'] += 1
                for tw in rows('TurretWeaponsJson', TurretId=o[f]):
                    wa = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=tw['WeaponId'])
                    ok(len(wa) == 1, ('F-CK-1 one ammo row per mounted weapon', name, tw['WeaponId']))
                    inv[W[tw['WeaponId']]['HUDName']] += wa[0]['Quantity']
            ok((o['MobilityId'] > 0) == ('Drop Tank' in inv), ('F-CK-1 2-tank fuel row only with tanks', name, o['UIName'], o['MobilityId']))
            got.append((o['UIName'].split(':')[0], dict(inv), o['IsDefault'], o['Cost']))
        ok([(n, st, i == 0) for i, (n, _, st) in enumerate(wants)] == [g_[:3] for g_ in got], ('F-CK-1 packages = load_out_2.pdf', name, got))
        ok(all(r['WeaponId'] in mounted for r in rows('WeaponAmmunitionsJson', UnitId=u)), ('F-CK-1 no unmounted ammo rows', name))
        report[name] = {'unit': u, 'packages': got}
    ok([o[3] for o in report[C_NAME]['packages']] == [105, 165], ('F-CK-1 C prices 105 / 165', report[C_NAME]['packages']))
    ok([o[3] for o in report[MLU_NAME]['packages']] == [75, 105, 100], ('F-CK-1 A MLU prices 75 / 105 / 100', report[MLU_NAME]['packages']))
    ok(all([(o['UIName'], o['Cost'], o['IsDefault'], o['OptionPicture'], [o[f] for f in FIELDS])
            for m in rows('ModificationsJson', UnitId=u) if m['Type'] != 3 for o in rows('OptionsJson', ModificationId=m['Id'])] == keep_before[u] for u in uid.values()),
       'F-CK-1 ECM pod and stealth coating upgrades unchanged on both')
    ok({k: v for k, v in U[uid[MLU_NAME]].items() if k not in ('Id', 'Name', 'HUDName')} == {k: v for k, v in U[c].items() if k not in ('Id', 'Name', 'HUDName')},
       'F-CK-1 C / A MLU base cards still the same')
    ok([u for u, r in ((r['UnitId'], r) for r in WA.values() if r) if r['WeaponId'] == wid] == [c], 'TC-3 only on the F-CK-1 C')
    rec['roc_fck1_loadouts_1205'] = {'source': 'Tim Gery 4 Dec 2026 #roc load_out_1.pdf; 5 Dec load_out_2.pdf (MLU CAP without drop tanks)', 'tc3': {'ammunition': aid, 'weapon': wid, 'turret': tid, **tc3},
                                     'variants': report, 'verified': 'data only; not game tested', 'pricing': 'provisional donor-option price'}
    print('ROC F-CK-1 LOADOUTS', report)
