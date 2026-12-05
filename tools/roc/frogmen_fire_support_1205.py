"""Marine Frogmen "Fire Support" upgrade (Tim Gery 5 Dec 2026, #roc: "Add a 15-point upgrade called "Fire Support" for Marine Frogmen, which
replaces one T91K1 with an M107."). Infantry weapons are keyed by unit, so the upgrade is the vanilla squad-loadout pattern (roc.py MERGES; Mech.
Engineers slot 815, options 3347/3348): a hidden copy of the Marine Frogmen ('ROC Marine Frogmen Fire Support', IsUnitModification, no deck card)
where one plain T91K1 man carries an M107, and a "Squad loadout" slot on the Marine Frogmen card that swaps to it for +15 (the copy costs base + 15,
audit_swap_prices). Ammunition rows are per carrier, so the second M107 man has the same 40 rounds as the first. Runs last inside g.scope('roc')."""
# VAR_HUD is the card name after the swap. 'Marine Frogmen Fire Support' (27 characters) left the card showing 'Marine Frogmen' (Tim Gery 5 Dec 05:5x,
# 06:0x: the only squad that does not rename). Every other squad-swap name is 17 or shorter and the longest vanilla card name in play is 22
# ('M1150 Assault Breacher'), so the long name probably wrapped and the card hid its second line (not proven in game). Kept under 22.
BASE, VAR, VAR_HUD, LABEL, COST = 'ROC Marine Frogmen', 'ROC Marine Frogmen Fire Support', 'Frogmen Fire Support', 'Fire Support', 15
NAME_MAX = 22
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U, W, M, O = t['Units'], t['WeaponsJson'], t['ModificationsJson'], t['OptionsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    (src,) = [i for i, u in U.items() if u and u.get('Name') == BASE]
    gun = lambda u: sorted(W[m['PrimaryWeaponId']]['HUDName'].strip() for m in rows('SquadMembersJson', UnitId=u))
    ok(gun(src) == ['M107', 'REPR-20', 'REPR-20', 'T91K1', 'T91K1', 'T91K1'] and not rows('ModificationsJson', UnitId=src)
       and not any(u and u.get('Name') == VAR for u in U.values()), (BASE, '3 T91K1 / 2 REPR-20 / 1 M107, no slots yet, variant name free', gun(src)))
    d = dict(U[src]); d.pop('Id'); d.update({'Name': VAR, 'HUDName': VAR_HUD, 'Cost': U[src]['Cost'] + COST, 'IsUnitModification': True})
    vu = g.add('Units', d)
    # tools/roc/models/infantry-bodies-roc.json and roc-weapon-rules.json give unit 5073 the Marine Frogmen body and T91K1 model (copies of 5037)
    ok(vu == 5073 and U[vu]['ThumbnailFileName'] == U[src]['ThumbnailFileName'] and U[vu]['PortraitFileName'] == U[src]['PortraitFileName'],
       ('Fire Support unit ID 5073 (FAModels body / weapon rules) and Marine Frogmen card art', vu, U[vu]['PortraitFileName']))
    for tab in LINKS:
        for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': vu})
    m107 = next(m for m in rows('SquadMembersJson', UnitId=vu) if W[m['PrimaryWeaponId']]['HUDName'].strip() == 'M107')
    swap = [m for m in rows('SquadMembersJson', UnitId=vu) if W[m['PrimaryWeaponId']]['HUDName'].strip() == 'T91K1' and not m['SpecialWeaponId']][-1]
    g.put('SquadMembersJson', swap['Id'], {'PrimaryWeaponId': m107['PrimaryWeaponId'], 'ModelFileName': m107['ModelFileName'], 'DeathPriority': m107['DeathPriority']})
    # the vanilla squad-loadout slot, as roc.py MERGES
    tm, to0, to1 = M[815], O[3347], O[3348]
    ok(tm['UIName'] == 'Custom_Slot_Squad_loadout' and to0['ReplaceUnitId'] == 146 and to1['ReplaceUnitId'] == 708, 'loadout slot template')
    nm = g.add('ModificationsJson', tm, {'UnitId': src, 'Name': 'Squad ' + BASE})
    g.add('OptionsJson', to0, {'ModificationId': nm, 'Name': BASE + ' standard', 'ReplaceUnitId': src, 'Cost': 0, 'Order': 0})
    g.add('OptionsJson', to1, {'ModificationId': nm, 'Name': VAR, 'UIName': LABEL, 'ReplaceUnitId': vu, 'ReplaceUnitName': VAR_HUD, 'Cost': COST, 'Order': 1,
                                  'OptionPicture': 'INF_M107'})   # the vanilla M107 option icon (1475/1483/1485); the template's is the M590A1 shotgun
    opts = [(o['UIName'], o['Cost'], o['ReplaceUnitId']) for o in rows('OptionsJson', ModificationId=nm)]
    qty = lambda u: {W[r['WeaponId']]['HUDName'].strip(): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}
    ok(gun(vu) == ['M107', 'M107', 'REPR-20', 'REPR-20', 'T91K1', 'T91K1'] and gun(src)[-3:] == ['T91K1'] * 3 and qty(vu) == qty(src)
       and U[vu]['Cost'] == U[src]['Cost'] + COST and not rows('SpecializationAvailabilitiesJson', UnitId=vu) and opts[1][1:] == (COST, vu)
       and all(len(rows(tab, UnitId=vu)) == len(rows(tab, UnitId=src)) for tab in LINKS)
       and U[vu]['HUDName'] == VAR_HUD and len(VAR_HUD) <= NAME_MAX and rows('OptionsJson', ModificationId=nm)[1]['OptionPicture'] == 'INF_M107',
       ('Marine Frogmen Fire Support: 2 T91K1 / 2 REPR-20 / 2 M107, +15 swap, no deck card', gun(vu), opts, qty(vu)))
    rec['roc_frogmen_fire_support_1205'] = {'base': src, 'variant': vu, 'cost': [U[src]['Cost'], U[vu]['Cost']], 'options': opts,
                                            'variant_guns': gun(vu), 'rounds_per_carrier': qty(vu)}
    print('ROC FROGMEN FIRE SUPPORT', rec['roc_frogmen_fire_support_1205'])
