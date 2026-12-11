"""Yongwu and Yongwu v2: 20% ECM and price +45 (Tim Gery 11 Dec 2026 08:5x #roc: "Increase the ECM of both Yongwu versions by 20%; change
the price to 45."). Neither option had ECM (M60A3 TTS abilities: Empty 4 and Smoke 2000195, both ECM 0), so +20% = 20% ECM
(ECMAccuracyMultiplier 0.8). Ability-row reuse: the existing row 'ECM Ground 20 NoModel Passive IR' (cheetah105_ecm_1210.py, Shtora shape,
no model, not default, no decoy). It goes in Ability2Id of both turret options: Ability1 is the smoke slot's. It is linked once in
UnitAbilities. Price: "+45" as Tim's earlier "+30", so option Cost = default (M60A1, 10) + 45 = 55; card 70 -> 115 (was 100).
Runs after yongwu_1211.py and yongwu_v2_1211.py."""
CARD, NAMES, ROW, PLUS, ECM = 'ROC M60A3 TTS', ('Yongwu', 'Yongwu v2'), 'ECM Ground 20 NoModel Passive IR', 45, 0.8


def apply(t, g, ok, rec):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    A, O, U = t['AbilitiesJson'], t['OptionsJson'], t['Units']
    uid = rec['roc']['cards'][CARD]['unit']
    (ab,) = [i for i, a in A.items() if a and a['Name'] == ROW]
    ok(A[ab]['ECMAccuracyMultiplier'] == ECM and not A[ab]['IsDefault'] and not A[ab]['IsDecoy'] and not A[ab]['ModelFileName'], (ROW, '20% ECM, not default, no decoy, no model'))
    ok(not any(0 < (A[r['AbilityId']].get('ECMAccuracyMultiplier') or 0) < 1 for r in rows('UnitAbilitiesJson', UnitId=uid)), (CARD, 'no ECM yet'))
    (slot,) = [m for m in rows('ModificationsJson', UnitId=uid) if m['UIName'] == 'Custom_Slot_Unit_variant']
    os_ = rows('OptionsJson', ModificationId=slot['Id']); dflt = [o for o in os_ if o['IsDefault']]; yw = {o['UIName']: o for o in os_ if o['UIName'] in NAMES}
    ok(len(dflt) == 1 and set(yw) == set(NAMES) and all(o['Cost'] == dflt[0]['Cost'] + 30 and not (o['Ability1Id'] or o['Ability2Id'] or o['Ability3Id']) for o in yw.values())
       and not any(o.get('Ability2Id') for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])),
       (CARD, 'Yongwu options at +30 with no abilities; Ability2 free on the card'))
    for o in yw.values(): g.put('OptionsJson', o['Id'], {'Ability2Id': ab, 'Cost': dflt[0]['Cost'] + PLUS})
    g.add('UnitAbilitiesJson', rows('UnitAbilitiesJson', UnitId=uid)[0], {'UnitId': uid, 'AbilityId': ab})
    ok(all(O[o['Id']]['Ability2Id'] == ab and O[o['Id']]['Cost'] == dflt[0]['Cost'] + PLUS for o in yw.values()) and O[dflt[0]['Id']]['Ability2Id'] == 0
       and [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=uid)].count(ab) == 1,
       (CARD, 'readback: both Yongwu options 20% ECM and +45; M60A1 option unchanged; ECM linked once'))
    out = {n: {'option': o['Id'], 'cost': O[o['Id']]['Cost'], 'card': f"{U[uid]['Cost'] + dflt[0]['Cost'] + 30} -> {U[uid]['Cost'] + O[o['Id']]['Cost']}",
               'ecm': f"0 -> {round((1 - ECM) * 100)}%"} for n, o in yw.items()}
    out['ability'] = ab
    rec['roc']['cards'][CARD]['yongwu_ecm_1211'] = out
    return out
