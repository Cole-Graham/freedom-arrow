"""Centauro II and Ariete with the guided 120 mm Vulcano, second cards (Osama 1 Jan 2027, Virgil V871, V873, V897 9). Dev builds only.
The round is an exact copy of the 120 mm Kitolov-2 of the Nona-SVK, nine as there, and it stands FIRST in the gun's list: the button for a fire mission comes from the first round of a weapon, and only if that flies an arc (read from the game's code); the two direct rounds
follow. 30 points more than the plain card. NOT PROVEN: the gun goes up to 20 degrees only and the round flies a mortar's arc; a test map has to show whether the game fires it (the Vena's gun goes up to 85)."""
import osama_mars_1228
SOURCE, KITOLOV, GUN, SPEC, PRICE, CARDS, ROUNDS = '2S23 Nona-SVK', '120mm Kitolov-2', 'OTO Melara 120mm', 90, 30, 2, 9
# internal name: (card name, the unit it copies, points, icon)
UNITS = {'IT Centauro II Vulcano': ('Centauro II Vulcano', 'IT Centauro II', 125, 'FA_PLA_VEH_EU_CENTAUROII'), 'IT Ariete Vulcano': ('C1 Ariete Vulcano', 'IT Ariete', 190, 'FA_PLA_VEH_EU_ARIETE')}


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, A, W = t['Units'], t['AmmunitionsJson'], t['WeaponsJson']; rows = lambda u: sorted((r for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] == u), key=lambda r: r['Order']); out = {}
    nona, = [i for i, x in U.items() if x and x['HUDName'] == SOURCE]; kit, = {r['AmmunitionId'] for r in rows(nona) if A[r['AmmunitionId']]['HUDName'] == KITOLOV}; ok(A[kit]['TrajectoryType'] == 30 and A[kit]['LaserGuided'] and ROUNDS in {r['Quantity'] for r in rows(nona) if r['AmmunitionId'] == kit}, 'the guided mortar round')
    new = g.add('AmmunitionsJson', A[kit], {'Name': 'EU Round 120 Vulcano', 'HUDName': '120mm Vulcano'})
    for name, (hud, src, cost, icon) in UNITS.items():
        c = osama_mars_1228.clone(t, g, ok, src, name, hud, SPEC); u = c['unit']; pic, = [i for i, x in U.items() if x and x['Name'] == src]; card, = [r for r in t['SpecializationAvailabilitiesJson'].values() if r and r['UnitId'] == u]
        gun = [r for r in rows(u) if W[r['WeaponId']]['HUDName'].strip() == GUN]; ok(c['cost'] + PRICE == cost and len(gun) == 2 and len({r['WeaponId'] for r in gun}) == 1, (name, 'one gun, two rounds', gun))
        first = g.add('WeaponAmmunitionsJson', gun[0], {'AmmunitionId': new, 'Quantity': ROUNDS, 'Order': 0})
        for k, r in enumerate(gun): g.put('WeaponAmmunitionsJson', r['Id'], {'Order': k + 1})
        g.put('Units', u, {'Cost': cost, 'ThumbnailFileName': icon, 'PortraitFileName': f'FA_FOC_{pic}-Portrait'}); g.put('SpecializationAvailabilitiesJson', card['Id'], {'MaxAvailabilityXp0': CARDS})
        ok([A[r['AmmunitionId']]['HUDName'] for r in rows(u) if r['WeaponId'] == gun[0]['WeaponId']][0] == '120mm Vulcano', (name, 'the arc round first', first)); out[name] = {'unit': u, 'cost': cost, 'rounds': [(A[r['AmmunitionId']]['HUDName'], r['Quantity']) for r in rows(u) if r['WeaponId'] == gun[0]['WeaponId']]}
    rec['osama_vulcano_0101'] = out; return out
