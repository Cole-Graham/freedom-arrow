"""SRAW (Lateralus 1 Dec 2026 23:4x PST, thread 1568104480459722894: "SRAW MPV base damage 14 -> 9, both SRAW team loadouts +10", "queue it up").
- SRAW MPV round (ammo 392 'InfRocket 140 SRAW HE', weapon 534 'Disposable SRAW MPV'): Damage 14 -> 9.
- Assaultmen SRAW card (1442): its two loadouts SRAW (option 31418, the card's own row) and SRAW MPV (option 31419, swap row 332) +0 -> +10.
  Swap row 332 = card 65 + 10 = 75 (audit_swap_prices.py rule); the card shows 65 + 10 = 75 either way."""
AMMO, CARD, MPV_ROW = 392, 1442, 332
OPTS = {31418: 'Squad Assaultmen SRAW A', 31419: 'Squad Assaultmen SRAW B'}


def apply(t, g, ok, rec):
    A, U, O, SW, WA = t['AmmunitionsJson'], t['Units'], t['OptionsJson'], t['SquadWeaponsJson'], t['WeaponAmmunitionsJson']
    ok(A[AMMO]['Name'] == 'InfRocket 140 SRAW HE' and A[AMMO]['Damage'] == 14, ('SRAW MPV round before', A[AMMO].get('Damage')))
    g.put('AmmunitionsJson', AMMO, {'Damage': 9})
    weapons = sorted({r['WeaponId'] for r in WA.values() if r and r.get('AmmunitionId') == AMMO})
    carriers = sorted({U[r['UnitId']]['HUDName'].strip() for r in SW.values() if r and r['WeaponId'] in weapons and r['UnitId'] in U})
    ok(U[CARD]['HUDName'].strip() == 'Assaultmen SRAW A' and U[CARD]['Cost'] == 65 and U[MPV_ROW]['Cost'] == 65, ('Assaultmen SRAW before', U[CARD]['Cost'], U[MPV_ROW]['Cost']))
    for oid, name in OPTS.items():
        ok(O[oid]['Name'] == name and O[oid]['Cost'] == 0, ('SRAW loadout before', oid, O[oid].get('Cost')))
        g.put('OptionsJson', oid, {'Cost': 10})
    g.put('Units', MPV_ROW, {'Cost': 75})
    rec['sraw_1201'] = {'SRAW MPV damage': [14, 9], 'weapons': weapons, 'carriers': carriers, 'loadouts': ['+0 -> +10', '+0 -> +10'], 'card with loadout': [65, 75]}
    print('SRAW 1201', rec['sraw_1201'])
