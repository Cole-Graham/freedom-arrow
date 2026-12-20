"""ROC infantry changes (Osama 20 Dec 2026 03:5x PST, blue dragons thread 1573418243715113213):
"Kestrel ATGM team should be removed. ASSC Standoff gets the 4x Kestral ATGM instead of the Javelin, Combine Arms Team remove stingers.
Kestral is split into Kestral HEAT and Kestral HESH. Kestral HEAT is a stat clone of the AT4CS-RS, can't target infantry. This is given to ROC
Rifleman and Reserve Marines replacing thier current Kestrals. Reserver and Reserve Scout should have Kestral HESH. Reserve Marine removed"

1. Kestrel split. The Kestrel-1 launcher row and the vanilla AT4CS-RS row 59 differ only in name, icon and model, so the launcher stats are the
   same already; the round decides.
   - Kestrel HESH = the Kestrel-1 launcher and its round, renamed (round '66mm HESH (Kestrel)'). Stats unchanged (7 damage, 350 mm, 20-400 m,
     infantry target): Osama gave no HESH numbers. Carriers: Reserver (and its off-deck twin Reserver Kestrel), Reserve Scout.
   - Kestrel HEAT = a new launcher row, a copy of 59 with the Kestrel name, icon and model. It fires the AT4CS-RS's own round (shared row, so it
     follows every later AT4CS-RS change; 10 damage, 450 mm, no infantry target). Carriers: ROC Riflemen (and its off-deck twin Riflemen T112)
     and Reserve Marine; one round a carrier, same carriers as before.
2. ASSC Stand-off: the Javelin (1 carrier, 2 rounds) goes; 4 men carry one Kestrel ATGM each (the Kestrel ATGM Team's launcher and round): the
   former Javelin man and the three men without an extra weapon, in squad order. Price unchanged.
3. Combined Arms Team (card 'ROC SMAW Team'): the FIM-92F Stinger and its 2 rounds go; its carrier keeps his M4A1.
4. Kestrel ATGM Team and Reserve Marine: the deck card goes (spec row and its transport rows). The unit rows stay, so no ROC unit ID moves.
Runs last in the ROC scope: it adds one weapon row and changes no casualty order (death_order_1213.py ran before it)."""
import json
from pathlib import Path
AT4 = 59
HEAT_CARDS = {'ROC Mech. Riflemen': 6, 'ROC Mech. Riflemen T112': 6, 'ROC Reserve Marine': 4}   # card: Kestrel carriers
HESH_CARDS = {'ROC Reserver': 3, 'ROC Reserver Kestrel': 3, 'ROC SF Scout': 3}
NO_CARD = ('ROC Kestrel ATGM Team', 'ROC Reserve Marine')
STANDOFF, CAT, STINGER, JAVELIN = 'ROC ASSC Stand-off', 'ROC SMAW Team', 65, 62
LOOK = ('Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName')


def apply(t, g, ok, rec):
    W, A, U, SM = t['WeaponsJson'], t['AmmunitionsJson'], t['Units'], t['SquadMembersJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    uid = lambda n: rec['roc']['cards'][n]['unit']
    stats = lambda w: {k: v for k, v in W[w].items() if k not in LOOK}
    users = lambda w: {r['UnitId'] for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson') for r in rows(tab, WeaponId=w)} | {m['UnitId'] for m in rows('SquadMembersJson', SpecialWeaponId=w)}
    def kit(u):
        ms = rows('SquadMembersJson', UnitId=u)
        return sorted(hud(m['PrimaryWeaponId']) for m in ms), sorted(hud(m['SpecialWeaponId']) for m in ms if m['SpecialWeaponId'])
    def swap(u, old, new, ammo=None, qty=None):   # every row of unit u: extra weapon old -> new
        n = 0
        for m in rows('SquadMembersJson', UnitId=u, SpecialWeaponId=old): g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': new}); n += 1
        sw, wa = rows('SquadWeaponsJson', UnitId=u, WeaponId=old), rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=old)
        ok(len(sw) == 1 and len(wa) == 1, (U[u]['Name'], 'one squad weapon row and one ammo row of', hud(old)))
        g.put('SquadWeaponsJson', sw[0]['Id'], {'WeaponId': new})
        g.put('WeaponAmmunitionsJson', wa[0]['Id'], {'WeaponId': new, **({'AmmunitionId': ammo} if ammo else {}), **({'Quantity': qty} if qty else {})})
        return n
    out = {}

    # 1. Kestrel HEAT / HESH
    k1 = [w['Id'] for w in W.values() if w and w['Id'] >= 2900000 and w['HUDName'].strip() == 'Kestrel-1']
    ok(len(k1) == 1 and not any(w and w['HUDName'].strip() in ('Kestrel HEAT', 'Kestrel HESH') for w in W.values()), ('one Kestrel-1 launcher, new names free', k1))
    (k1,) = k1
    ok(users(k1) == {uid(n) for n in {**HEAT_CARDS, **HESH_CARDS}}, ('Kestrel-1 carriers before', sorted(U[u]['Name'] for u in users(k1))))
    (hesh_round,) = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=k1)}
    (heat_round,) = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=AT4)}
    a, b = A[heat_round], A[hesh_round]
    ok(W[AT4]['HUDName'].strip() == 'AT4CS-RS' and stats(AT4) == stats(k1), 'AT4CS-RS 59 and the Kestrel-1 launcher differ only in name, icon and model')
    ok(not a['TargetType'] & 2 and b['TargetType'] & 2 and heat_round < 2900000 <= hesh_round
       and (b['Damage'], b['PenetrationAtGroundRange'], b['MinimalRange'], b['GroundRange']) == (7.0, 350.0, 10.0, 200.0),
       ('AT4CS-RS round: no infantry target; Kestrel-1 round: its own ROC row, infantry target, 7 damage, 350 mm', a['TargetType'], b['TargetType']))
    heat = g.add('WeaponsJson', W[AT4], {'Name': 'ROC Kestrel HEAT', 'HUDName': 'Kestrel HEAT', 'HUDIcon': W[k1]['HUDIcon'], 'ModelFileName': W[k1]['ModelFileName']})
    g.put('WeaponsJson', k1, {'Name': 'ROC Kestrel HESH', 'HUDName': 'Kestrel HESH'})
    g.put('AmmunitionsJson', hesh_round, {'Name': 'ROC 66mm HESH (Kestrel)', 'HUDName': '66mm HESH (Kestrel)'})
    for n, c in HEAT_CARDS.items():
        ok(len(rows('SquadMembersJson', UnitId=uid(n), SpecialWeaponId=k1)) == c, (n, 'Kestrel-1 carriers before', c))
        ok(swap(uid(n), k1, heat, heat_round) == c, (n, 'Kestrel HEAT carriers', c))
    for n, c in {**HEAT_CARDS, **HESH_CARDS}.items():
        w, r = (heat, heat_round) if n in HEAT_CARDS else (k1, hesh_round)
        ok(len(rows('SquadMembersJson', UnitId=uid(n), SpecialWeaponId=w)) == c
           and [(x['AmmunitionId'], x['Quantity']) for x in rows('WeaponAmmunitionsJson', UnitId=uid(n), WeaponId=w)] == [(r, 1)]
           and len(rows('SquadWeaponsJson', UnitId=uid(n), WeaponId=w)) == 1, (n, 'readback', hud(w), c, 'carriers, 1 round each'))
    ok(users(heat) == {uid(n) for n in HEAT_CARDS} and users(k1) == {uid(n) for n in HESH_CARDS} and stats(heat) == stats(AT4)
       and A[hesh_round] == {**b, 'Name': 'ROC 66mm HESH (Kestrel)', 'HUDName': '66mm HESH (Kestrel)'} and A[heat_round] == a,
       'Kestrel HEAT on the Riflemen and Reserve Marine units only, AT4CS-RS stats and round; Kestrel HESH on the Reserver and Reserve Scout units only, round stats unchanged')
    out['kestrel'] = {'HEAT': {'weapon': heat, 'copy_of': AT4, 'round': heat_round, 'round_name': a['HUDName'], 'damage': a['Damage'], 'penetration': a['PenetrationAtGroundRange'],
                               'card_range_m': [a['MinimalRange'] * 2, a['GroundRange'] * 2], 'infantry_target': False, 'carriers': HEAT_CARDS},
                      'HESH': {'weapon': k1, 'round': hesh_round, 'round_name': A[hesh_round]['HUDName'], 'damage': b['Damage'], 'penetration': b['PenetrationAtGroundRange'],
                               'card_range_m': [b['MinimalRange'] * 2, b['GroundRange'] * 2], 'infantry_target': True, 'carriers': HESH_CARDS}}
    # The Kestrel launcher model rules (FAModels infantry-weapons.json, tools/roc/models/roc-weapon-rules.json) are keyed by unit and weapon ID.
    rules = json.loads((Path(__file__).resolve().parent / 'models/roc-weapon-rules.json').read_text())
    have = {(r['unitId'], r['weaponId']) for r in rules if r.get('file') == 'w_roc_kestrel.fam'}
    want = {(uid(n), heat) for n in HEAT_CARDS} | {(uid(n), k1) for n in HESH_CARDS}
    ok(want <= have and not {(uid(n), k1) for n in HEAT_CARDS} & have, ('roc-weapon-rules.json: Kestrel launcher model rules follow the two weapon IDs', sorted(want - have)))

    # 2. ASSC Stand-off: Javelin -> 4 Kestrel ATGM
    u = uid(STANDOFF); mains = kit(u)[0]
    ka = [w['Id'] for w in W.values() if w and w['Id'] >= 2900000 and w['HUDName'].strip() == 'Kestrel ATGM']
    ok(len(ka) == 1 and hud(JAVELIN) == 'Javelin' and kit(u)[1] == ['Javelin', 'M320', 'M320']
       and [x['Quantity'] for x in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=JAVELIN)] == [2], (STANDOFF, 'before: 1 Javelin carrier, 2 rounds', kit(u)))
    (ka,) = ka
    (ka_round,) = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=ka)}
    ok(swap(u, JAVELIN, ka, ka_round, 1) == 1, (STANDOFF, 'Javelin man takes a Kestrel ATGM'))
    free = [m for m in rows('SquadMembersJson', UnitId=u) if not m['SpecialWeaponId']]
    ok(len(free) == 4, (STANDOFF, '4 men without an extra weapon', len(free)))
    for m in free[:3]: g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': ka})
    ok(kit(u) == (mains, ['Kestrel ATGM'] * 4 + ['M320'] * 2) and not users(JAVELIN) & {u}
       and [(x['AmmunitionId'], x['Quantity']) for x in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=ka)] == [(ka_round, 1)]
       and U[u]['Cost'] == rec['roc']['cards'][STANDOFF]['cost'], (STANDOFF, 'readback: 4 Kestrel ATGM, 1 missile each; no Javelin', kit(u)))
    out[STANDOFF] = {'unit': u, 'mains': mains, 'extras': kit(u)[1], 'kestrel_atgm': {'carriers': 4, 'missiles_each': 1}, 'cost': U[u]['Cost']}

    # 3. Combined Arms Team: no Stinger
    u = uid(CAT); mains, extras = kit(u)
    ms = rows('SquadMembersJson', UnitId=u, SpecialWeaponId=STINGER); plain = [m for m in rows('SquadMembersJson', UnitId=u) if not m['SpecialWeaponId']]
    sw, wa = rows('SquadWeaponsJson', UnitId=u, WeaponId=STINGER), rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=STINGER)
    ok(U[u]['HUDName'].strip() == 'Combined Arms Team' and len(ms) == 1 and plain and len(sw) == 1 and [x['Quantity'] for x in wa] == [2]
       and sw[0]['Order'] == max(r['Order'] for r in rows('SquadWeaponsJson', UnitId=u)), (CAT, 'before: 1 FIM-92F carrier, 2 rounds, last weapon row', extras))
    g.put('SquadMembersJson', ms[0]['Id'], {'SpecialWeaponId': plain[0]['SpecialWeaponId']})
    g.remove('SquadWeaponsJson', sw[0]['Id']); g.remove('WeaponAmmunitionsJson', wa[0]['Id'])
    ok(kit(u) == (mains, sorted(set(extras) - {'FIM-92F Stinger'})) and u not in users(STINGER)
       and [r['Order'] for r in rows('SquadWeaponsJson', UnitId=u)] == list(range(len(rows('SquadWeaponsJson', UnitId=u)))), (CAT, 'readback: no Stinger', kit(u)))
    out[CAT] = {'unit': u, 'hud': U[u]['HUDName'], 'mains': mains, 'extras': kit(u)[1]}

    # 4. Kestrel ATGM Team and Reserve Marine leave the deck
    for n in NO_CARD:
        u = uid(n); sas = rows('SpecializationAvailabilitiesJson', UnitId=u)
        ok(len(sas) == 1 and not U[u].get('IsUnitModification') and not [o for o in t['OptionsJson'].values() if o and o.get('ReplaceUnitId') == u], (n, 'one deck card, no loadout swaps onto it'))
        tas = rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=sas[0]['Id'])
        for r in tas: g.remove('TransportAvailabilitiesJson', r['Id'])
        g.remove('SpecializationAvailabilitiesJson', sas[0]['Id'])
        ok(not rows('SpecializationAvailabilitiesJson', UnitId=u) and not rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=sas[0]['Id']) and U[u]['Name'] == n, (n, 'no deck card; unit row kept'))
        out[n] = {'unit': u, 'hud': U[u]['HUDName'], 'deck_card': False, 'cards_before': sas[0]['MaxAvailabilityXp0'], 'transport_rows_removed': len(tas)}
        rec['roc']['cards'][n]['cards'] = 0
    rec['roc_osama_infantry_1220'] = out
    return out
