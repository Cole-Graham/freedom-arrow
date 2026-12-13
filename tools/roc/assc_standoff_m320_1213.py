"""ROC ASSC Stand-off: 2 M320 under-barrel grenade launchers (Tim Gery 13 Dec 2026 16:1x UTC #roc: "ASSC Stand-off Equipment Configuration
3x T91K1, 2x T75 SFAW, 2x REPR-20, 2x M320, 1x FGM-148(2 ammo)"). roc.py SQUADS gives the two T91K1 carriers the vanilla M203 58 (48 rounds of
round 29 each, as the ROC Marine); this swaps it to the ROC M320 copy from marine_m320_1210.py (same stats and rounds, M320 name and icon).
Runs after marine_m320_1210.py; adds no rows, so no ROC ID moves."""
CARD, M203 = 'ROC ASSC Stand-off', 58


def apply(t, g, ok, rec):
    W = t['WeaponsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    m320 = [w['Id'] for w in W.values() if w and w.get('Name') == 'ROC M320 (M4A1)']
    ok(len(m320) == 1 and W[m320[0]]['IsUnderbarrel'] is True, ('one ROC M320 copy', m320))
    wid, uid = m320[0], rec['roc']['cards'][CARD]['unit']
    sm = rows('SquadMembersJson', UnitId=uid, SpecialWeaponId=M203)
    sw = rows('SquadWeaponsJson', UnitId=uid, WeaponId=M203)
    wa = rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=M203)
    ok(len(sm) == 2 and all(hud(m['PrimaryWeaponId']) == 'T91K1' for m in sm) and len(sw) == 1
       and [(r['AmmunitionId'], r['Quantity']) for r in wa] == [(29, 48)], (CARD, '2 M203 carriers on T91K1 men, 48 x round 29'))
    for r in sm: g.put('SquadMembersJson', r['Id'], {'SpecialWeaponId': wid})
    for r in sw: g.put('SquadWeaponsJson', r['Id'], {'WeaponId': wid})
    for r in wa: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': wid})
    all_ = rows('SquadMembersJson', UnitId=uid)
    mains = sorted(hud(m['PrimaryWeaponId']) for m in all_)
    extras = sorted(hud(m['SpecialWeaponId']) for m in all_ if m['SpecialWeaponId'])
    qty = {hud(r['WeaponId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
    ok(mains == ['REPR-20'] * 2 + ['T75 SFAW'] * 2 + ['T91K1'] * 3 and extras == ['Javelin', 'M320', 'M320']
       and not any(r['WeaponId'] == M203 for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson') for r in rows(tab, UnitId=uid))
       and qty.get('M320') == 48 and qty.get('Javelin') == 2, (CARD, 'readback', mains, extras, qty))
    out = {'unit': uid, 'mains': mains, 'extras': extras, 'rounds_per_carrier': qty}
    rec['roc_assc_standoff_m320_1213'] = out
    return out
