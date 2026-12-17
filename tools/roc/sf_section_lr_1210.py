"""SF Section "Long Range" squad loadout, +10 (Tim Gery 10 Dec 2026 09:5x #roc: "Added a new upgrade option for the SF Section (10 points): "Long
Range." Once upgraded, the unit is renamed "SF Section LR." Armor rating changed to 8. Weapon loadout: 4x T91K1 2x M320 2x T75SFAW 1x REPR-20
1x Carl-Gustaf M4"). Vanilla squad-loadout pattern as frogmen_fire_support_1205.py: a hidden copy 'ROC SF Section LR' (IsUnitModification, no deck
card, cost base + 10) and a "Squad loadout" slot on the SF Section card that swaps to it.
7 men (as the SF Section): main guns 4 T91K1, 2 T75 SFAW, 1 REPR-20; extras on T91K1 men: 2 M320 (under-barrel), 1 Carl Gustaf M4. The 5 APILAS go.
Armour 8 on its own Armor row (35 HP = 7 x 5); the SF Section keeps 10. Each gun's member model, squad-weapon row and ammo rows (per carrier) are
copied from a ROC squad that already carries it: T91K1 / REPR-20 / Carl Gustaf M4 from the Marine Frogmen, M320 from the ROC Marine, T75 SFAW
from the SF Section. Body and weapon models: tools/roc/models (next model build). Runs last inside g.scope('roc')."""
# Tim Gery 13 Dec 16:2x UTC (#roc): "Change the LR upgrade price for the SF section to 0 points": COST 10 -> 0 (LR costs the same as the SF Section).
BASE, VAR, VAR_HUD, LABEL, COST, ARMOUR = 'ROC SF Section', 'ROC SF Section LR', 'SF Section LR', 'Long Range', 0, 8
MAINS = [('T91K1', 4, 'ROC Marine Frogmen'), ('T75 SFAW', 2, 'ROC SF Section'), ('REPR-20', 1, 'ROC Marine Frogmen')]
EXTRAS = [('M320', 2, 'ROC Marine'), ('Carl Gustaf M4', 1, 'ROC Marine Frogmen')]
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson')


def apply(t, g, ok, rec):
    U, W, M, O, A = t['Units'], t['WeaponsJson'], t['ModificationsJson'], t['OptionsJson'], t['ArmorsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    card = lambda n: rec['roc']['cards'][n]['unit']
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    src = card(BASE)
    ok(U[src]['HUDName'].strip() == 'SF Section' and not rows('ModificationsJson', UnitId=src) and len(rows('SquadMembersJson', UnitId=src)) == 7
       and not any(u and u.get('Name') == VAR for u in U.values()), (BASE, '7 men, no slots, variant name free'))
    d = dict(U[src]); d.pop('Id'); d.update({'Name': VAR, 'HUDName': VAR_HUD, 'Cost': U[src]['Cost'] + COST, 'IsUnitModification': True})
    vu = g.add('Units', d)
    # tools/roc/models/infantry-bodies-roc.json and roc-weapon-rules.json give unit 5076 the SF Section body (5045) and the T91K1 model (5037)
    ok(vu == 5076, ('SF Section LR unit ID 5076 (FAModels body / weapon rules)', vu))
    for tab in LINKS:
        for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': vu})
    ua = rows('UnitArmorsJson', UnitId=vu); ok(len(ua) == 1, (VAR, 'one armour link'))
    na = g.add('ArmorsJson', A[ua[0]['ArmorId']], {'MaxHealthPoints': 35, 'ArmorValue': ARMOUR})
    g.put('UnitArmorsJson', ua[0]['Id'], {'ArmorId': na})
    # squad: donor member rows per gun (model, death priority); one squad-weapon row and the donor's ammo rows per gun
    def donor(name, unit, slot):
        ms = [m for m in rows('SquadMembersJson', UnitId=card(unit)) if hud(m[slot]) == name]
        ok(ms, (name, 'carrier in', unit)); return ms[0]
    tmpl = rows('SquadMembersJson', UnitId=src)[0]
    members = []
    for name, n, unit in MAINS:
        dm = donor(name, unit, 'PrimaryWeaponId')
        for _ in range(n): members.append({**tmpl, 'UnitId': vu, 'PrimaryWeaponId': dm['PrimaryWeaponId'], 'SpecialWeaponId': 0,
                                           'ModelFileName': dm['ModelFileName'], 'DeathPriority': dm['DeathPriority']})
    i = 0
    for name, n, unit in EXTRAS:
        dm = donor(name, unit, 'SpecialWeaponId')
        for m in members[i:i + n]:
            ok(hud(m['PrimaryWeaponId']) == 'T91K1', (name, 'extra on a T91K1 man'))
            m.update({'SpecialWeaponId': dm['SpecialWeaponId'], 'ModelFileName': dm['ModelFileName'], 'DeathPriority': dm['DeathPriority']})
        i += n
    for m in members: m.pop('Id', None); g.add('SquadMembersJson', m)
    sw0 = rows('SquadWeaponsJson', UnitId=src)[0]
    for order, (name, n, unit) in enumerate(MAINS + EXTRAS):
        slot = 'PrimaryWeaponId' if (name, n, unit) in MAINS else 'SpecialWeaponId'
        wid = donor(name, unit, slot)[slot]
        g.add('SquadWeaponsJson', sw0, {'UnitId': vu, 'WeaponId': wid, 'Order': order})
        wa = rows('WeaponAmmunitionsJson', UnitId=card(unit), WeaponId=wid); ok(wa, (name, 'ammo rows in', unit))
        for r in wa: g.add('WeaponAmmunitionsJson', r, {'UnitId': vu})
    # the vanilla squad-loadout slot, as roc.py MERGES / frogmen_fire_support_1205.py
    tm, to0, to1 = M[815], O[3347], O[3348]
    ok(tm['UIName'] == 'Custom_Slot_Squad_loadout' and to0['ReplaceUnitId'] == 146 and to1['ReplaceUnitId'] == 708, 'loadout slot template')
    nm = g.add('ModificationsJson', tm, {'UnitId': src, 'Name': 'Squad ' + BASE})
    g.add('OptionsJson', to0, {'ModificationId': nm, 'Name': BASE + ' standard', 'ReplaceUnitId': src, 'Cost': 0, 'Order': 0})
    g.add('OptionsJson', to1, {'ModificationId': nm, 'Name': VAR, 'UIName': LABEL, 'ReplaceUnitId': vu, 'ReplaceUnitName': VAR_HUD, 'Cost': COST, 'Order': 1,
                               'OptionPicture': 'INF_Carl_M3'})   # the vanilla Carl Gustaf option icon
    # readback
    sm = rows('SquadMembersJson', UnitId=vu)
    mains = sorted(hud(m['PrimaryWeaponId']) for m in sm); extras = sorted(hud(m['SpecialWeaponId']) for m in sm if m['SpecialWeaponId'])
    qty = {hud(r['WeaponId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=vu)}
    opts = [(o['UIName'], o['Cost'], o['ReplaceUnitId']) for o in rows('OptionsJson', ModificationId=nm)]
    ok(mains == ['REPR-20', 'T75 SFAW', 'T75 SFAW', 'T91K1', 'T91K1', 'T91K1', 'T91K1'] and extras == ['Carl Gustaf M4', 'M320', 'M320']
       and set(qty) == {'T91K1', 'T75 SFAW', 'REPR-20', 'M320', 'Carl Gustaf M4'} and U[vu]['Cost'] == U[src]['Cost'] + COST
       and A[rows('UnitArmorsJson', UnitId=vu)[0]['ArmorId']]['ArmorValue'] == ARMOUR
       and A[rows('UnitArmorsJson', UnitId=src)[0]['ArmorId']]['ArmorValue'] == 10
       and not rows('SpecializationAvailabilitiesJson', UnitId=vu) and opts[1][1:] == (COST, vu),
       (VAR, 'readback', mains, extras, qty, opts))
    out = {'base': src, 'variant': vu, 'cost': (U[src]['Cost'], U[vu]['Cost']), 'armour': ARMOUR, 'mains': mains, 'extras': extras,
           'rounds_per_carrier': qty, 'options': opts, 'models': [m['ModelFileName'] for m in sm]}
    rec['roc_sf_section_lr_1210'] = out
    return out
