"""Cheetah 105 passive IR countermeasures, +10, 20% ECM (Tim Gery 10 Dec 2026 05:32 #roc: "Added a 10-point passive infrared missile
countermeasure system: 20ECM. to Cheetah 105").
Vanilla soft-kill pattern (Bradley A2 modification 482, M1A1 FEP 397): a Custom_Slot_Protection_system slot (Type 6), a free "None" option
(picture EMPTY) and a paid option (picture ECM) whose ability is also linked in UnitAbilities. The game's ECM is one accuracy multiplier
(ECMAccuracyMultiplier) on the ability row; 20% = 0.8. No row has 0.8 without flares, so one new row: a copy of vanilla 6 "ECM Shtora NoModel"
(ECM 0.7, no model, not default, no decoy) with 0.8. The ability goes in Ability2Id: the armour option already fills Ability1 (4 Empty ability),
and the game keeps only the first option ability per slot. Runs after every other ROC row."""
# Tim Gery 11 Dec 04:0x (#roc): "Change the cost of the passive infrared countermeasure system for the Cheetah 105 to 15 points" (was 10).
NAME, COST, ECM = 'ROC Cheetah 105', 15, 0.8
SHTORA = 6   # vanilla 'ECM Shtora NoModel'
SLOT = {'Name': 'Ability ROC Cheetah 105', 'Type': 6, 'UIName': 'Custom_Slot_Protection_system', 'ThumbnailFileName': None}
NONE = {'Name': 'ECM ROC Cheetah 105 none', 'UIName': 'Custom_Option_None', 'Order': 0, 'Cost': 0, 'IsDefault': True, 'OptionPicture': 'EMPTY'}
IR = {'Name': 'ECM ROC Cheetah 105 passive IR', 'UIName': 'Passive IR Countermeasures', 'Order': 1, 'Cost': COST, 'IsDefault': False, 'OptionPicture': 'ECM'}


def apply(t, g, ok, rec):
    c = rec['roc']['cards'][NAME]; uid = c['unit']
    A, O, M, UA = t['AbilitiesJson'], t['OptionsJson'], t['ModificationsJson'], t['UnitAbilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    mods = rows('ModificationsJson', UnitId=uid)
    opts = [o for m in mods for o in rows('OptionsJson', ModificationId=m['Id'])]
    ok(t['Units'][uid]['Name'] == NAME and sorted(m['UIName'] for m in mods) == ['Custom_Slot_Armor', 'Custom_Slot_Weapon_package']
       and not any(o.get('Ability2Id') for o in opts) and not any(0 < (A[r['AbilityId']].get('ECMAccuracyMultiplier') or 0) < 1 for r in rows('UnitAbilitiesJson', UnitId=uid)),
       (NAME, 'armour + weapon slots only, Ability2 free, no ECM yet'))
    s = A[SHTORA]
    ok(s['Name'].startswith('ECM Shtora NoModel') and s['ECMAccuracyMultiplier'] == 0.7 and not s['IsDefault'] and not s['IsDecoy'] and not s['ModelFileName'],
       (NAME, 'vanilla Shtora NoModel row'))
    want = {**{k: v for k, v in s.items() if k not in ('Id', 'Name')}, 'ECMAccuracyMultiplier': ECM}
    same = sorted(i for i, a in A.items() if a and all(a.get(k) == v for k, v in want.items()))
    ab = same[0] if same else g.add('AbilitiesJson', s, {'Name': 'ECM Ground 20 NoModel Passive IR', 'ECMAccuracyMultiplier': ECM})
    template = O[opts[0]['Id']]
    # Number fields get 0 and text fields None (check_field_types: options.json int fields may not be None; dev.2 build 501 failed on 28110-28113).
    blank = {k: (None if k in ('ConcatenateWithUnitName', 'ReplaceUnitName', 'ThumbnailOverride', 'PortraitOverride', 'AudioPresetOverride') else 0)
             for k in template if k.startswith('Turret') or k.startswith('Ability') or k in ('ArmorId', 'MobilityId', 'MainSensorId',
             'ExtraSensorId', 'ConcatenateWithUnitName', 'ReplaceUnitName', 'ReplaceUnitId', 'ThumbnailOverride', 'PortraitOverride', 'AudioPresetOverride')}
    blank.update({'StealthOverride': template.get('StealthOverride'), 'IsDynamicTurretOption': False})
    mod = g.add('ModificationsJson', mods[0], {'UnitId': uid, **SLOT, 'Order': 1 + max(m['Order'] for m in mods)})
    on = g.add('OptionsJson', template, {**blank, **NONE, 'ModificationId': mod})
    oi = g.add('OptionsJson', template, {**blank, **IR, 'ModificationId': mod, 'Ability2Id': ab})
    g.add('UnitAbilitiesJson', rows('UnitAbilitiesJson', UnitId=uid)[0], {'UnitId': uid, 'AbilityId': ab})
    # readback
    a = A[ab]
    ok(a['ECMAccuracyMultiplier'] == ECM and all(a[k] == s[k] for k in s if k not in ('Id', 'Name', 'ECMAccuracyMultiplier'))
       and sum(1 for x in A.values() if x and all(x.get(k) == a[k] for k in a if k not in ('Id', 'Name'))) == 1, (NAME, '20% ECM row, Shtora shape, unique'))
    got = rows('OptionsJson', ModificationId=mod)
    ok([(o['UIName'], o['Cost'], bool(o['IsDefault']), o['Order'], o['Ability1Id'], o['Ability2Id'], o['Ability3Id'], o['OptionPicture']) for o in got]
       == [('Custom_Option_None', 0, True, 0, 0, 0, 0, 'EMPTY'), ('Passive IR Countermeasures', COST, False, 1, 0, ab, 0, 'ECM')]
       and all(not o.get('ArmorId') and not o.get('Turret0Id') for o in got), (NAME, 'protection slot options'))
    ok(sorted(r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=uid)).count(ab) == 1 and M[mod]['Type'] == 6, (NAME, 'ECM ability linked once'))
    out = {'slot': mod, 'options': {'none': on, 'passive_ir': oi}, 'ability': ab, 'new_row': not same, 'ecm': round(1 - ECM, 2), 'cost': COST,
           'card_total': {'base': t['Units'][uid]['Cost'], 'with_ir': t['Units'][uid]['Cost'] + COST, 'with_ir_autoloader': t['Units'][uid]['Cost'] + COST + next(o['Cost'] for o in t['OptionsJson'].values() if o and o.get('Name') == 'MainTurret ROC Cheetah 105 XT112 autoloader')}}
    c['passive_ir'] = out
    return out
