"""ROC changes (Tim Gery 20 Dec 2026 04:04 PST, #roc 1576878890939453490): "Remove the FIM92F from the Reserve Marine unit. Remove the FIM92F from
the Combined Arms Team and rename the unit to "SMAW Team." Reduce the ammunition damage of the TC113 Canister to 12."

1. Reserve Marine: the FIM-92F Stinger and its 2 rounds go; its carrier keeps his M4A1. The unit has no deck card since osama_infantry_1220.py
   (Osama 20 Dec: "Reserve Marine removed"); this script does not bring the card back.
2. Combined Arms Team (card 'ROC SMAW Team'): its Stinger went in osama_infantry_1220.py; the card name is 'SMAW Team' again (Shawn's 9 Dec name
   'Combined Arms Team', shawn_1209.py, ends here). HUDName only; the internal Name stays.
3. TC113 105mm Canister damage 14 -> 12 (11 since Osama's word of 30 Dec 2026): set at its source, cheetah105_1209.py (one shared round: Cheetah 105, Yongwu, Yongwu v2). Checked here.
4. M60A3 TTS upgrade option "Yongwu v2" -> "M60A3 MLU" (Tim Gery 20 Dec 04:3x: "Changes to M60A3 TTS Upgrade Options: "Yongwu V2" renamed to
   "M60A3 MLU""). Option label and card name (UIName, ReplaceUnitName). The internal Name 'ROC M60A3 Yongwu v2' stays: roc-models.json and
   stage_roc.py select its model by that name. The "Yongwu" option keeps its name.
Runs last in the ROC scope: it adds no row and changes no casualty order."""
RM, CAT, STINGER = 'ROC Reserve Marine', 'ROC SMAW Team', 65


def apply(t, g, ok, rec):
    W, A, U = t['WeaponsJson'], t['AmmunitionsJson'], t['Units']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    uid = lambda n: rec['roc']['cards'][n]['unit']
    def kit(u):
        ms = rows('SquadMembersJson', UnitId=u)
        return sorted(hud(m['PrimaryWeaponId']) for m in ms), sorted(hud(m['SpecialWeaponId']) for m in ms if m['SpecialWeaponId'])
    carries = lambda u: bool(rows('SquadMembersJson', UnitId=u, SpecialWeaponId=STINGER) or rows('SquadWeaponsJson', UnitId=u, WeaponId=STINGER)
                             or rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=STINGER))
    out = {}

    # 1. Reserve Marine: no Stinger
    u = uid(RM); mains, extras = kit(u); order = [m['DeathPriority'] for m in rows('SquadMembersJson', UnitId=u)]
    ms = rows('SquadMembersJson', UnitId=u, SpecialWeaponId=STINGER); plain = [m for m in rows('SquadMembersJson', UnitId=u) if not m['SpecialWeaponId']]
    sw, wa = rows('SquadWeaponsJson', UnitId=u, WeaponId=STINGER), rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=STINGER)
    ok(hud(STINGER) == 'FIM-92F Stinger' and len(ms) == 1 and plain and len(sw) == 1 and [x['Quantity'] for x in wa] == [2]
       and sw[0]['Order'] == max(r['Order'] for r in rows('SquadWeaponsJson', UnitId=u)), (RM, 'before: 1 FIM-92F carrier, 2 rounds, last weapon row', extras))
    g.put('SquadMembersJson', ms[0]['Id'], {'SpecialWeaponId': plain[0]['SpecialWeaponId']})
    g.remove('SquadWeaponsJson', sw[0]['Id']); g.remove('WeaponAmmunitionsJson', wa[0]['Id'])
    left = list(extras); left.remove('FIM-92F Stinger')
    ok(kit(u) == (mains, left) and not carries(u) and [m['DeathPriority'] for m in rows('SquadMembersJson', UnitId=u)] == order
       and [r['Order'] for r in rows('SquadWeaponsJson', UnitId=u)] == list(range(len(rows('SquadWeaponsJson', UnitId=u))))
       and not rows('SpecializationAvailabilitiesJson', UnitId=u), (RM, 'readback: no Stinger, same men and casualty order, still no deck card', kit(u)))
    out[RM] = {'unit': u, 'hud': U[u]['HUDName'], 'mains': mains, 'extras': left, 'deck_card': False}

    # 2. Combined Arms Team -> SMAW Team
    u = uid(CAT)
    ok(U[u]['HUDName'] == 'Combined Arms Team' and not carries(u), (CAT, 'before: card name Combined Arms Team, no Stinger', U[u]['HUDName'], kit(u)))
    g.put('Units', u, {'HUDName': 'SMAW Team'})
    ok(U[u]['HUDName'] == 'SMAW Team' and U[u]['Name'] == CAT, (CAT, 'card name SMAW Team'))
    out[CAT] = {'unit': u, 'rename': ['Combined Arms Team', 'SMAW Team'], 'mains': kit(u)[0], 'extras': kit(u)[1]}

    # 3. TC113 105mm Canister 11 damage (value in cheetah105_1209.py)
    can = [a for a in A.values() if a and a['Id'] >= 2900000 and a['HUDName'].strip() == 'TC113 105mm Canister']
    ok(len(can) == 1 and can[0]['Damage'] == 11.0, ('one TC113 105mm Canister round, 11 damage', [(a['Id'], a['Damage']) for a in can]))
    out['TC113 105mm Canister'] = {'ammo': can[0]['Id'], 'damage': can[0]['Damage'],
                                   'users': sorted({U[r['UnitId']]['HUDName'].strip() for r in rows('WeaponAmmunitionsJson', AmmunitionId=can[0]['Id'])})}

    # 4. M60A3 TTS option "Yongwu v2" -> "M60A3 MLU"
    O = t['OptionsJson']; oid = rec['roc']['yongwu_v2_1211']['option']; o = O[oid]
    names = lambda: [x['UIName'] for x in sorted(rows('OptionsJson', ModificationId=o['ModificationId']), key=lambda x: x['Order'])]
    ok(o['Name'] == 'ROC M60A3 Yongwu v2' and o['UIName'] == o['ReplaceUnitName'] == 'Yongwu v2' and names() == ['M60A1', 'Yongwu', 'Yongwu v2'],
       ('ROC M60A3 TTS', 'before: options M60A1, Yongwu, Yongwu v2', names()))
    g.put('OptionsJson', oid, {'UIName': 'M60A3 MLU', 'ReplaceUnitName': 'M60A3 MLU'})
    ok(O[oid]['UIName'] == O[oid]['ReplaceUnitName'] == 'M60A3 MLU' and O[oid]['Name'] == 'ROC M60A3 Yongwu v2' and names() == ['M60A1', 'Yongwu', 'M60A3 MLU'],
       ('ROC M60A3 TTS', 'readback: options M60A1, Yongwu, M60A3 MLU', names()))
    out['ROC M60A3 TTS'] = {'option': oid, 'rename': ['Yongwu v2', 'M60A3 MLU'], 'options': names()}
    rec['roc_tim_1220'] = out
    return out
