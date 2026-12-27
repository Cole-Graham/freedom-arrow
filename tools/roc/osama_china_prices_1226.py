"""ROC plane loadouts at the price level of China's packages (Osama 26 Dec 2026 19:27 PST, #virgil: "Do it for ROC planes and load outs too", after
"make sure planes are priced similar to existing faction planes and price loadouts similarly to Chinese planes" for the European ones).
- Until now a package cost the sum of the American planes' option prices for its stores (aircraft_loadouts.py; "provisional", Tim gave none). Guided and plain
  bombs, anti-ship and anti-radiation missiles cost about twice what China's packages charge for the round with the same numbers; the Maverick cost less.
- Now: the sum of euro_packages_1225.PRICE (one table for the European and the ROC planes; what each family is compared with stands there), plus 20 for a
  package with drop tanks, which is what the tanks cost before. FAMILY names the family of each round by its HUDName. The Qingyun FAE has no round of
  China to compare with and keeps its 70 for two.
- The planes themselves: no change. Each is a copy of a released plane at its price (F-16V 145 as the F-16V; F-16A, F-CK-1 and Mirage 2000-5 115 as the F-16C;
  C-130HE 100 as the C-130J), the F-5E 100 and the unarmed MQ-9B 80 a little under theirs (Shawn 26 Nov). The MQ-9B and the helicopters pick their pylons
  one by one, at the base game's prices: not touched.
Cost only. Runs last in the ROC scope, after the names."""
import collections
TANKS = 20
FAMILY = {'AIM-9': 'ir', 'TC-1 Sky Sword I': 'ir', 'Magic II': 'ir', 'AMRAAM': 'amraam', 'TC-2C': 'amraam', 'TC-3': 'pl15', 'MICA EM': 'micaem', 'AIM-7M': 'sparrow',
          'GBU-54 500lb': 'lgb500', 'GBU-56 2000lb': 'lgb2000', 'Mk82 500lb': 'bomb500', 'Mk84 2000lb': 'bomb2000', 'CBU-78 500lb': 'cbu78', 'BLU-1 750lb': 'napalm',
          'JSOW 1000lb': 'glide', 'AGM-65H': 'maverick', 'AGM-84': 'antiship', 'TC-2A': 'arm', 'Wan Chien': 'akf', 'Qingyun FAE': 'fae', '70mm Hydra': 'crv7p'}
# unit Name: {UIName: (price before, price now)}: the check that nothing else moved a price in between
PRICES = {
    'ROC F-16A': {'Light CAP (AIM-9)': (65, 55), 'Heavy CAP (AIM-7)': (95, 85), 'Heavy strike (Mk82 Snakeye)': (145, 85), 'Heavy strike (Mk84)': (185, 75),
                  'Anti-armor (CBU-78)': (185, 125), 'Anti-armor (AGM-65)': (125, 180)},
    'ROC F-16V': {'Light CAP (AIM-120)': (60, 60), 'CAP (AIM-120)': (105, 115), 'Heavy CAP (AIM-120)': (165, 185), 'Light strike (GBU-54)': (125, 100),
                  'Heavy strike (GBU-56)': (225, 145), 'Anti-armor (AGM-154)': (205, 125), 'Anti-armor (AGM-65)': (125, 180), 'Standoff strike (AGM-84K)': (205, 165)},
    'ROC F-5F': {'Light CAP (AIM-9)': (40, 40), 'Heavy CAP (TC-1)': (60, 60), 'Light strike (BLU-1)': (105, 55), 'CAS (70 mm rocket)': (85, 80),
                 'Anti-armor (AGM-65)': (125, 130), 'Light strike (Mk82 Snakeye)': (75, 45)},
    'ROC F-CK-1': {'Heavy CAP (TC-2C)': (105, 115), 'Heavy CAP (TC-3)': (165, 135)},
    'ROC F-CK-1 A MLU': {'Heavy CAP (TC-2C)': (75, 75), 'Heavy SEAD (TC-2A)': (145, 110), 'Standoff strike (Wan Chien)': (140, 155), 'Light strike (Qingyun FAE)': (95, 95)},
    'ROC Mirage 2000-5': {'Light CAP (MICA EM)': (60, 50), 'CAP (MICA EM)': (85, 70), 'Heavy CAP (MICA EM)': (120, 90)},
}
FIELDS = tuple(f'Turret{i}Id' for i in range(21))


def apply(t, g, ok, rec):
    from euro_packages_1225 import PRICE
    U, M, O, W, A = (t[k] for k in ('Units', 'ModificationsJson', 'OptionsJson', 'WeaponsJson', 'AmmunitionsJson')); out = {}
    on = collections.defaultdict(list)
    for r in t['TurretWeaponsJson'].values():
        if r: on[r['TurretId']].append(r['WeaponId'])
    for name, prices in PRICES.items():
        (u,) = [i for i, x in U.items() if x and x.get('Name') == name]
        load = {r['WeaponId']: (A[r['AmmunitionId']]['HUDName'], r['Quantity']) for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] == u}
        packs = [o for o in O.values() if o and M[o['ModificationId']]['UnitId'] == u and M[o['ModificationId']].get('UIName') == 'Custom_Slot_Weapon_package']
        ok(sorted(o['UIName'] for o in packs) == sorted(prices), (name, 'every package has its price here', sorted(o['UIName'] for o in packs)))
        for o in packs:
            before, now = prices[o['UIName']]; n = collections.Counter()
            for f in FIELDS:
                for w in on.get(o.get(f) or 0, ()):
                    if w in load and load[w][0] in FAMILY: n[FAMILY[load[w][0]]] += load[w][1]
                    else: ok(w not in load or W[w]['Type'] in (1, 2, 3) or 'gun' in W[w]['Name'].lower() or 'M61' in W[w]['HUDName'] or 'M39' in W[w]['HUDName'], (name, o['UIName'], 'a store without a family', W[w]['HUDName']))
            for fam, q in n.items(): ok(q in PRICE.get(fam, {}), (name, o['UIName'], 'price of', q, fam))
            want = sum(PRICE[fam][q] for fam, q in n.items()) + (TANKS if o.get('MobilityId') else 0)
            ok(o['Cost'] == before and want == now, (name, o['UIName'], 'price before and by the table', o['Cost'], before, want, now, dict(n)))
            g.put('OptionsJson', o['Id'], {'Cost': now})
        out[U[u]['HUDName']] = {k: v for k, v in prices.items() if v[0] != v[1]}
    rec['roc']['osama_china_prices_1226'] = PRICES
    return {'planes': len(out), 'packages': sum(len(v) for v in PRICES.values()), 'changed': sum(len(v) for v in out.values())}
