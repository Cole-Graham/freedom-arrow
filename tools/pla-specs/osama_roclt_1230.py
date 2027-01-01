"""The ROCLT is a unit of its own (Osama 30 Dec 2026 03:4x: "the ROCLT should be its own unit", "also ROCLT should be 65 forward speed and 35 reverse"; Virgil V451). Until now it was the +40 choice in the
M41D's weapon-package slot (tools/roc/roclt_1211.py) that turned the card into unit 5077 and drew on the M41D's eight cards.
- 5077 gets a card in the M41D's spec and tab: 80 points as before, eight cards (four until 1 Jan 2027), and a copy of the M41D's smoke slot. No weapon slot. Gun, rounds, armour, optics
  and abilities as they were. Road 65 (was 80), reverse 35 (was 40), cross-country 55 kept.
- The M41D keeps the standard gun and the Fire Control and Optics Upgrade. Tim Gery's fix of 21 Dec (tools/roc/tim_1221.py, both options name the M41D itself so that the Arsenal switches back from the ROCLT)
  has no object any more: both options swap nothing again, as on every other card.
- A saved deck with an M41D that had the ROCLT choice: the number of that choice is gone, DeckLoadout.cs fills the slot with the standard gun, so it loads as a plain M41D; its smoke choice stays.
Nothing here has been seen in the game."""
CARD, LT, COST, CARDS, ROAD, REVERSE = 'ROC M41D', 'ROC ROCLT', 80, 8, 65.0, 35.0   # 4 cards until 1 Jan 2027: "M41D and ROCTL for taiwan all have 8 availability each" (Virgil V887)
SLOT, SMOKE = 'Custom_Slot_Weapon_package', 'Custom_Slot_Smoke_launchers'


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    U = t['Units']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): ids = [i for i, r in U.items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    m, lt = unit(CARD), unit(LT); slots = lambda u: {s['UIName']: s for s in rows('ModificationsJson', UnitId=u)}; options = lambda s: sorted(rows('OptionsJson', ModificationId=s['Id']), key=lambda o: o['Order'])
    a = slots(m); std, fco, swap = options(a[SLOT])
    ok(set(a) == {SLOT, SMOKE} and swap['ReplaceUnitId'] == lt and std['ReplaceUnitId'] == fco['ReplaceUnitId'] == m and std['IsDefault'] and U[lt]['Cost'] == U[m]['Cost'] + swap['Cost'] == COST and not slots(lt)
       and U[lt]['IsUnitModification'] and not rows('SpecializationAvailabilitiesJson', UnitId=lt), ('before: the ROCLT is a choice of the M41D', sorted(a), U[lt]['Cost']))
    g.remove('OptionsJson', swap['Id'])
    for o in (std, fco): g.put('OptionsJson', o['Id'], {'ReplaceUnitId': 0})
    g.put('Units', lt, {'IsUnitModification': False, 'DisplayInArmory': True}); (card,) = rows('SpecializationAvailabilitiesJson', UnitId=m)
    s = g.add('ModificationsJson', a[SMOKE], {'UnitId': lt, 'Order': 0})
    for o in options(a[SMOKE]): g.add('OptionsJson', o, {'ModificationId': s})
    g.add('SpecializationAvailabilitiesJson', card, {'UnitId': lt, 'MaxAvailabilityXp0': CARDS})
    (mob,) = rows('UnitPropulsionsJson', UnitId=lt); M = t['MobilityJson'][mob['MobilityId']]; ok({r['UnitId'] for r in rows('UnitPropulsionsJson', MobilityId=mob['MobilityId'])} == {lt}, 'the ROCLT has a speed row of its own')
    before = M['MaxSpeedRoad'], M['MaxSpeedReverse']; g.put('MobilityJson', mob['MobilityId'], {'MaxSpeedRoad': ROAD, 'MaxSpeedReverse': REVERSE})
    g.put('Units', lt, {'PortraitFileName': 'FA_ROC_VEH_ROCLT-Portrait'})   # its own card picture (Virgil V509); it showed the M41D's
    # readback
    bare = lambda s: [{k: v for k, v in o.items() if k not in ('Id', 'ModificationId')} for o in options(s)]; carried = lambda u: {r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=u)}
    ok(bare(slots(lt)[SMOKE]) == bare(a[SMOKE]) and carried(lt) == carried(m) and [o['UIName'] for o in options(a[SLOT])] == [std['UIName'], 'Fire Control and Optics Upgrade'] and all(U[lt][k] == U[m][k] for k in ('CategoryType', 'Role', 'CountryId'))
       and (M['MaxSpeedRoad'], M['MaxSpeedReverse'], M['MaxCrossCountrySpeed']) == (ROAD, REVERSE, 55.0) and not any(o and o.get('ReplaceUnitId') == lt for o in t['OptionsJson'].values()), ('ROCLT: own card, the M41D\'s smoke choices; nothing swaps to it', bare(slots(lt)[SMOKE])))
    own = t['MobilityJson'][rows('UnitPropulsionsJson', UnitId=m)[0]['MobilityId']]
    rec['osama_roclt_1230'] = {'unit': lt, 'cost': U[lt]['Cost'], 'cards': CARDS, 'road, reverse before': before, 'road, reverse, cross-country': (ROAD, REVERSE, M['MaxCrossCountrySpeed']), 'option gone': swap['Id'], 'smoke': [(o['UIName'], o['Cost']) for o in options(slots(lt)[SMOKE])],
                               'M41D': {'cost': U[m]['Cost'], 'cards': card['MaxAvailabilityXp0'], 'speeds': (own['MaxSpeedRoad'], own['MaxSpeedReverse'], own['MaxCrossCountrySpeed'])}}
    return rec['osama_roclt_1230']
