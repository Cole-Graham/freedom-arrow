"""M456A2 HEAT, a 105 mm round on the CM-11, CM-12 and M60A3 TTS (Tim Gery 10 Dec 2026 09:3x #roc: "Produce a type of ammunition designated
M456A2. Modified based on the M830A1. 350mm chemical energy penetration. Range: 1,200m. Damage: 9." then "The ammunition loadout for the CM11,
CM12, and M60A3 TTS has been changed to: 21 rounds of AP (using the existing loadout for each vehicle) 21 rounds of HEAT (M456A2) 21 rounds of
HE (using the existing loadout for each vehicle)").
One ROC copy of the game's M830A1 HEAT (2, M1A2C): penetration 400 -> 350 at both ranges, card range 1,400 -> 1,200 m (GroundRange raw x2: 700
-> 600), damage 9.5 -> 9. Icon, effects, blast radius, speed and target types stay the M830A1's. Each card's main gun keeps its own AP and HE
rounds; card counts (Quantity x HUDMultiplier) become 21 / 21 / 21."""
CARDS = ('ROC CM-11', 'ROC CM-12', 'ROC M60A3 TTS')
DONOR, COUNT = 2, 21
NEW = {'Name': 'ROC Round 105 M456A2 HEAT', 'HUDName': 'M456A2 HEAT', 'PenetrationAtMinRange': 350.0, 'PenetrationAtGroundRange': 350.0,
       'GroundRange': 600.0, 'Damage': 9.0}


def apply(t, g, ok, rec):
    A, W, WA, U = t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson'], t['Units']
    d = A[DONOR]
    ok(d['HUDName'].strip() == 'M830A1 HEAT' and d['PenetrationAtMinRange'] == 400.0 and d['GroundRange'] == 700.0 and d['Damage'] == 9.5,
       ('M830A1 donor row', DONOR))
    heat = g.add('AmmunitionsJson', d, NEW)
    mult = A[heat].get('HUDMultiplier') or 1
    ok(all(A[heat][k] == v for k, v in NEW.items()) and mult == 1, ('M456A2 row', heat))
    out = {'ammo': heat, 'cards': {}}
    for c in CARDS:
        uid = rec['roc']['cards'][c]['unit']
        ok(U[uid]['Name'] == c, (c, 'unit'))
        rows = [r for r in WA.values() if r and r['UnitId'] == uid]
        guns = {r['WeaponId'] for r in rows if '105' in W[r['WeaponId']]['HUDName']}
        ok(len(guns) == 1, (c, 'one 105 mm gun', guns)); gun = guns.pop()
        mine = [r for r in rows if r['WeaponId'] == gun]
        hud = lambda r: A[r['AmmunitionId']]['HUDName'].strip()
        ap = [r for r in mine if 'APFSDS' in hud(r)]
        he = [r for r in mine if 'HE' in hud(r) and 'HEAT' not in hud(r)]
        ok(len(ap) == 1 and len(he) == 1 and len(mine) == 2, (c, 'AP + HE rounds', [hud(r) for r in mine]))
        before = [(hud(r), r['Quantity'] * (A[r['AmmunitionId']].get('HUDMultiplier') or 1)) for r in mine]
        for r in ap + he:
            m = A[r['AmmunitionId']].get('HUDMultiplier') or 1
            ok(COUNT % m == 0, (c, hud(r), 'multiplier', m))
            g.put('WeaponAmmunitionsJson', r['Id'], {'Quantity': COUNT // m})
        g.add('WeaponAmmunitionsJson', ap[0], {'AmmunitionId': heat, 'Quantity': COUNT})
        after = sorted((hud(r), r['Quantity'] * (A[r['AmmunitionId']].get('HUDMultiplier') or 1))
                       for r in WA.values() if r and r['UnitId'] == uid and r['WeaponId'] == gun)
        ok(len(after) == 3 and all(n == COUNT for _, n in after) and ('M456A2 HEAT', COUNT) in after, (c, 'readback 21/21/21', after))
        out['cards'][c] = {'gun': W[gun]['HUDName'], 'before': before, 'after': after}
    ok({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == heat} == {rec['roc']['cards'][c]['unit'] for c in CARDS}, 'M456A2 on the 3 cards only')
    rec['roc_m456a2_1210'] = out
    return out
