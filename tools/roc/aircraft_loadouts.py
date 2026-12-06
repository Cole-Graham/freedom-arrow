"""Tim Gery's 1 December 2026 ROC fighter packages; PDF and confirmations in JSON.

Replace weapon slots only. Keep base aircraft, fixed guns, ECM and targeting slots.
Prices use existing donor option prices, with integer combinations rounded to 5 pts.
TC-2A copies AGM-88 HARM; TC-2C copies AIM-120 with 25% higher maximum speed and acceleration (Tim 4 Dec; was +10%) and range 3750 (7500 m on the card).
"""
import copy
import json
from collections import Counter
from pathlib import Path

SPEC = Path(__file__).with_name('aircraft-loadouts-20261201.json')
FIELDS = tuple(f'Turret{i}Id' for i in range(21))
# Store -> launcher per pylon count, source aircraft for ammo, price reference aircraft.
CAT = {
    'AIM-9': ({1: 113}, 285, 285),
    'AIM-7': ({1: 371}, 283, 5015),
    'AIM-120': ({1: 118, 2: 231}, 284, 284),   # 231 = vanilla twin rail (F-16V lists turret 223 AIM120_double)
    'Mk82': ({1: 384, 2: 87, 3: 385}, 285, 285),
    'Mk82 Snakeye': ({1: 388, 2: 402, 3: 389}, 285, 285),
    'Mk84': ({1: 373}, 285, 285),
    'CBU-78': ({1: 401, 2: 393, 3: 394}, 160, 160),
    'AGM-65': ({1: 230, 2: 386, 3: 387}, 285, 285),
    'GBU-54': ({1: 375, 2: 379}, 284, 284),
    'GBU-56': ({1: 377}, 284, 284),
    'AGM-154': ({1: 391}, 284, 284),
    'AGM-84K': ({1: 634}, 292, 292),
    'Hydra 70mm': ({19: 604}, 291, 291),
    'AGM-88': ({1: 395}, 286, 286),
}
AA = {'AIM-9', 'AIM-7', 'AIM-120', 'TC-1', 'Magic II', 'MICA EM', 'TC-2C'}


def apply(t, g, ok, rec, cards):
    spec = json.loads(SPEC.read_text())
    U, W, T, TW, WA, TU, M, O = (t[k] for k in (
        'Units', 'WeaponsJson', 'TurretsJson', 'TurretWeaponsJson',
        'WeaponAmmunitionsJson', 'TurretUnitsJson', 'ModificationsJson', 'OptionsJson'))
    def rows(tab, **kw):
        return sorted((r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())), key=lambda r: r['Id'])
    # Read all donors before replacing any options. Stage 3 owns the named ROC weapons.
    cat = copy.deepcopy(CAT)
    for name, uid in [('TC-1', 5001), ('Magic II', 5021), ('MICA EM', 5021), ('Wan Chien', 5001)]:
        matches = [r for r in rows('WeaponAmmunitionsJson', UnitId=uid) if W[r['WeaponId']]['HUDName'] == name and r['Quantity'] == 1]
        ok(bool(matches), ('ROC aircraft named donor', name))
        cat[name] = ({1: matches[0]['WeaponId']}, uid, uid)
    wan_rows = rows('WeaponAmmunitionsJson', UnitId=5001, WeaponId=cat['Wan Chien'][0][1])
    ok(len(wan_rows) == 1 and wan_rows[0]['AmmunitionId'] == 477 and W[633]['HUDName'] == 'Kh-59MK2', 'Wan Chien uses plane Kh-59MK2 ammunition, not JSOW or UAV variant')
    weapon_store = {wid: name for name, (packs, _, _) in cat.items() for wid in packs.values()}
    weapon_store.update({wid: 'AIM-7' for wid, w in W.items() if w and w['HUDName'] == 'Sparrow'})
    donor_ammo, visual, prices = {}, {}, {}
    for name, (packs, src, price_src) in cat.items():
        for q, wid in packs.items():
            ammo = rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=wid)
            if not ammo:
                ammo = [r for r in WA.values() if r and r['WeaponId'] == wid]
            ok(bool(ammo) and len({r['AmmunitionId'] for r in ammo}) == 1, ('unambiguous store ammunition', name, q))
            donor_ammo[name, q] = copy.deepcopy(ammo[0])
            turrets = [r['TurretId'] for r in TW.values() if r and r['WeaponId'] == wid and not T[r['TurretId']].get('IsDefault')]
            # Prefer ordinary pylons; wingtip visuals are selected separately for AA.
            ordinary = [tid for tid in turrets if 'wingtip' not in T[tid]['Name'].lower()]
            ok(bool(turrets), ('store turret donor', name, q))
            visual[name, q] = min(ordinary or turrets)
        quotes = []
        # Mk82 Snakeye too (F-5E Strike, Tim 5 Dec): the F-16C quotes only 6x; the AV-8B's 2x 25 / 4x 50 / 6x 60 are the game's 4x price (F/A-18D 4x = 50).
        for m in [r for r in M.values() if r and r['UnitId'] in ({price_src, 160} if name in ('Mk82', 'Mk82 Snakeye') else {price_src}) and r['Type'] == 3]:
            for o in rows('OptionsJson', ModificationId=m['Id']):
                counts = Counter()
                for f in FIELDS:
                    for tw in rows('TurretWeaponsJson', TurretId=o.get(f, 0)):
                        wid = tw['WeaponId']
                        wa = rows('WeaponAmmunitionsJson', UnitId=m['UnitId'], WeaponId=wid)
                        counts[weapon_store.get(wid, '?')] += wa[0]['Quantity'] if wa else 0
                if set(counts) == {name} and counts[name] > 0 and not any(o.get(f) for f in ('MobilityId', 'Ability1Id', 'Ability2Id', 'Ability3Id')):
                    quotes.append((counts[name], o['Cost'], o['Id'], o['OptionPicture']))
        if name == 'AGM-88':
            # F-16CJ options also set two baseline HARM mounts. Their displayed
            # 2-missile quote prices the added pair, not all four mount fields.
            ref = O[882]
            ok(ref['UIName'] == '2x AGM-88 HARM', 'explicit two-HARM price donor')
            quotes = [(2, ref['Cost'], ref['Id'], ref['OptionPicture'])]
        ok(bool(quotes), ('existing price reference', name, price_src))
        prices[name] = sorted(set(quotes))
    # Tim 1 Dec: TC-2A = AGM-88. Tim 4 Dec 20:2x (#roc): "Adjust the speed of the TC2C carried by the IDF to be 25% faster than
    # the AIM-120" (was +10%, 1 Dec): MaxSpeed 1150 -> 1437.5 (card 2875). Acceleration x1.25 too (200 -> 250/s): at 200/s for the
    # 4.5 s burn it stops short of 1437.5 and, since coast loss is 0.13 x MaxSpeed/s, would fly less far than the AIM-120.
    # Tim 4 Dec 20:3x (#roc): "Change the range of the IDF's TC2C to 7,500m": the card shows 2x the stored range, so LowAltRange /
    # HighAltRange 4000 -> 3750 (card 8000 -> 7500 m). All other ammunition stats stay the AIM-120's.
    equivalents = {}
    for name, base_name, speed_scale in [('TC-2C', 'AIM-120', 1.25), ('TC-2A', 'AGM-88', 1.0)]:
        source_wa = donor_ammo[base_name, 1]
        source_ammo = t['AmmunitionsJson'][source_wa['AmmunitionId']]
        fields = {'Name': 'ROC aircraft ' + name, 'HUDName': name}
        if speed_scale != 1.0:fields.update({k: round(source_ammo[k] * speed_scale, 3) for k in ('MaxSpeed', 'Acceleration')})
        if name == 'TC-2C':fields.update(LowAltRange=3750.0, HighAltRange=3750.0)
        aid = g.add('AmmunitionsJson', source_ammo, fields)
        wid = g.add('WeaponsJson', W[cat[base_name][0][1]], {'Name': 'ROC aircraft ' + name, 'HUDName': name})
        old_tid = visual[base_name, 1]
        tid = g.add('TurretsJson', T[old_tid], {'Name': 'ROC aircraft ' + name + ' pylon'})
        source_tw = rows('TurretWeaponsJson', TurretId=old_tid)
        ok(len(source_tw) == 1, ('single missile donor turret', base_name))
        g.add('TurretWeaponsJson', source_tw[0], {'TurretId': tid, 'WeaponId': wid})
        cat[name] = ({1: wid}, 5001, cat[base_name][2])
        donor_ammo[name, 1] = {**source_wa, 'WeaponId': wid, 'AmmunitionId': aid}
        visual[name, 1] = tid
        prices[name] = prices[base_name]
        weapon_store[wid] = name
        actual = t['AmmunitionsJson'][aid]
        ok(all(actual[k] == v for k, v in source_ammo.items() if k not in {'Id', 'Name', 'HUDName', 'MaxSpeed', 'Acceleration'} | ({'LowAltRange', 'HighAltRange'} if name == 'TC-2C' else set())), ('missile donor stats unchanged', name))
        ok(all(actual[k] == round(source_ammo[k] * speed_scale, 3) for k in ('MaxSpeed', 'Acceleration')), ('missile maximum speed and acceleration', name))
        ok(name != 'TC-2C' or (source_ammo['Id'], actual['MaxSpeed'], actual['Acceleration'], actual['LowAltRange'], actual['HighAltRange']) == (89, 1437.5, 250.0, 3750.0, 3750.0),
           ('TC-2C = F-16C AIM-120 89 x1.25 speed, range 3750 = 7500 m card (Tim 4 Dec)', source_ammo['Id'], actual['MaxSpeed'], actual['Acceleration'], actual['LowAltRange'], actual['HighAltRange']))
        equivalents[name] = {'weapon': wid, 'ammunition': aid, 'donor_ammunition': source_ammo['Id'], 'donor_max_speed': source_ammo['MaxSpeed'], 'max_speed': actual['MaxSpeed'], 'speed_multiplier': speed_scale}
    active = [a for a in spec['aircraft'] if not a.get('status', '').startswith('held:')]
    targets = {a['unit'] for a in active}
    price_pictures = {oid: pic for quotes in prices.values() for _, _, oid, pic in quotes}
    before_other = {tab: {i: copy.deepcopy(r) for i, r in rs.items() if r and r.get('UnitId') not in targets}
                    for tab, rs in t.items() if tab in ('Units', 'WeaponAmmunitionsJson', 'TurretUnitsJson')}
    unit_before = {uid: copy.deepcopy(U[uid]) for uid in targets}
    fixed, kept_options, removed, tank_refs = {}, {}, {}, {}
    for a in active:
        uid = a['unit']
        ok(cards[a['key']]['unit'] == uid and U[uid]['ModelFileName'] in ('US_F16block52', 'US_F16block70'), ('ROC aircraft target', a['key'], uid))
        mods = rows('ModificationsJson', UnitId=uid)
        weapon_mods = [m for m in mods if m['Type'] == 3]
        kept_options[uid] = {o['Id']: copy.deepcopy(o) for m in mods if m['Type'] != 3 for o in rows('OptionsJson', ModificationId=m['Id'])}
        fuel = [o for m in weapon_mods for o in rows('OptionsJson', ModificationId=m['Id']) if o['UIName'] == 'Custom_Option_2xFuel']
        ok(len(fuel) == 1 and fuel[0]['MobilityId'] > 0, ('two-tank mobility donor', uid))
        tank_refs[uid] = copy.deepcopy(fuel[0])
        fixed[uid] = [copy.deepcopy(r) for r in rows('TurretUnitsJson', UnitId=uid) if T[r['TurretId']]['IsDefault'] and T[r['TurretId']]['ModelFileName'] is None]
        ok(len(fixed[uid]) == 1, ('one fixed gun turret', uid))
        fixed_weapons = {r['WeaponId'] for tu in fixed[uid] for r in rows('TurretWeaponsJson', TurretId=tu['TurretId'])}
        removed[uid] = [o['Id'] for m in weapon_mods for o in rows('OptionsJson', ModificationId=m['Id'])]
        for m in weapon_mods:
            for o in rows('OptionsJson', ModificationId=m['Id']):g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id'])
        # Keep fixed guns and mounts needed by the unchanged ECM/targeting slots.
        keep_turrets = {r['TurretId'] for r in fixed[uid]} | {o[f] for o in kept_options[uid].values() for f in FIELDS if o.get(f)}
        for r in rows('TurretUnitsJson', UnitId=uid):
            if r['TurretId'] not in keep_turrets:g.remove('TurretUnitsJson', r['Id'])
        for r in rows('WeaponAmmunitionsJson', UnitId=uid):
            if r['WeaponId'] not in fixed_weapons:g.remove('WeaponAmmunitionsJson', r['Id'])
    opt_template = copy.deepcopy(O[854])
    mod_template = next(m for m in M.values() if m['Type'] == 3)
    tu_template = next(iter(TU.values()))
    # Reuse the game's own launcher/turret rows and per-pylon ammunition quantities.
    # Loadouts marked "late" (added after 1 Dec) are made by the function apply returns, which roc.py calls last, so no ROC option ID moves.
    # Later still: "late": "<stage>" loadouts are made by the same function called with that stage, after every other ROC row (roc_hook.py),
    # so no option made after the 'late' ones moves either. STAGES gives the build order.
    STAGES = [False, True, 'after-aacv-1205']
    stage_of = lambda l: l.get('late', False)
    ok(all(stage_of(l) in STAGES for a in active for l in a['loadouts']), 'every ROC aircraft loadout stage is known')
    report, mids = {}, {}
    def build(late):
        for a in active:
            loads = [(i, l) for i, l in enumerate(a['loadouts']) if stage_of(l) == late]
            if not loads:continue
            uid = a['unit']
            if not late:mids[uid] = g.add('ModificationsJson', mod_template, {'UnitId': uid, 'Name': 'ROC complete aircraft loadout', 'UIName': 'Custom_Slot_Weapon_package', 'Order': 0, 'ThumbnailFileName': None})
            mid = mids[uid]
            used_turrets, used_ammo, packages = set(), {}, []
            for index, load in loads:
                stores = load['stores']
                slots, free = {}, [7, 8, 5, 6, 3, 4, 1, 2]
                for name, count in stores.items():
                    if name not in AA:continue
                    q = 1 if count <= len(free) else 2   # twin rails only when single rails do not fit (Tim 3 Dec: F-16V 8x AIM-120)
                    ok(count % (2 * q) == 0 and count // q <= len(free) and q in cat[name][0], ('AA pylon count', uid, name, count))
                    for s in free[:count // q]:slots[s] = (name, q)
                    free = free[count // q:]
                if stores.get('Drop Tank'):
                    ok(stores['Drop Tank'] == 2 and {1, 2} <= set(free), ('two inner tanks fit', uid, load['name']))
                    for s in (1, 2):slots[s] = ('Drop Tank', 1);free.remove(s)
                for name, count in stores.items():
                    if name in AA or name == 'Drop Tank':continue
                    pairs = [(x, y) for x, y in [(3, 4), (1, 2), (5, 6)] if x in free and y in free]
                    # Up to four heavy stores pylons; balance each left/right pair.
                    n = min(4, len(pairs) * 2, count)
                    ok(n >= 2 and count % 2 == 0, ('balanced store assignment', uid, name, count))
                    selected = [s for pair in pairs[:n // 2] for s in pair]
                    base, extra = divmod(count // 2, len(selected) // 2)
                    for pair_index in range(len(selected) // 2):
                        q = base + (pair_index < extra)
                        ok(q in cat[name][0], ('supported pylon pack', uid, name, q))
                        for s in selected[pair_index * 2:pair_index * 2 + 2]:slots[s] = (name, q);free.remove(s)
                option = {k: (0 if k in FIELDS else copy.deepcopy(v)) for k, v in opt_template.items() if k != 'Id'}
                quoted = []
                total_price = 0
                for name, count in stores.items():
                    if name == 'Drop Tank':total_price += tank_refs[uid]['Cost'];continue
                    # Exact integer combinations of existing same-aircraft pure-store prices.
                    dp = [(float('inf'), []) for _ in range(count + 1)];dp[0] = (0, [])
                    for q in range(1, count + 1):
                        for n, price, oid, picture in prices[name]:
                            if n <= q and dp[q - n][0] + price < dp[q][0]:dp[q] = (dp[q - n][0] + price, dp[q - n][1] + [oid])
                    ok(dp[count][0] != float('inf'), ('exact price combination', uid, name, count))
                    total_price += dp[count][0];quoted += dp[count][1]
                counted = Counter()
                for s, (name, q) in slots.items():
                    counted[name] += q
                    if name == 'Drop Tank':tid = tank_refs[uid][f'Turret{s}Id']
                    else:
                        wid = cat[name][0][q]
                        tid = visual[name, q]
                        if s in (7, 8):
                            tips = [r['TurretId'] for r in TW.values() if r and r['WeaponId'] == wid and 'wingtip' in T[r['TurretId']]['Name'].lower()]
                            if tips:tid = min(tips)
                        wa = donor_ammo[name, q]
                        used_ammo[wid, wa['AmmunitionId'], q] = wa
                    option[f'Turret{s}Id'] = tid;used_turrets.add(tid)
                ok(dict(counted) == stores, ('every requested store and quantity', uid, load['name'], counted, stores))
                desc = ', '.join(f'{q}x {name}' for name, q in stores.items())
                option.update(ModificationId=mid, Name=f'ROC {uid} {load["name"]}', UIName=f'{load["name"]}: {desc}', Order=index, IsDefault=index == 0,
                              Cost=int(5 * round(total_price / 5)), MobilityId=tank_refs[uid]['MobilityId'] if 'Drop Tank' in stores else 0,
                              OptionPicture='FUEL2' if not quoted else price_pictures[quoted[-1]])
                oid = g.add('OptionsJson', opt_template, option)
                packages.append({'option': oid, 'name': load['name'], 'stores': stores, 'cost': option['Cost'], 'price_reference_options': quoted,
                                 'mobility': option['MobilityId'], 'slots': {str(s): [name, q] for s, (name, q) in slots.items()}})
            for tid in sorted(used_turrets):
                if not rows('TurretUnitsJson', UnitId=uid, TurretId=tid):g.add('TurretUnitsJson', tu_template, {'UnitId': uid, 'TurretId': tid, 'Order': 0})
            for wid, aid, q in sorted(used_ammo):
                wa = used_ammo[wid, aid, q]
                if not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=wid):g.add('WeaponAmmunitionsJson', wa, {'UnitId': uid, 'Quantity': q})
            # Expand the actual graph, rather than trusting the requested slot plan.
            for package in packages:
                actual = Counter()
                o = O[package['option']]
                for f in FIELDS:
                    tid = o.get(f)
                    if not tid:continue
                    if tid == 528:actual['Drop Tank'] += 1
                    for tw in rows('TurretWeaponsJson', TurretId=tid):
                        ammo_rows = rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=tw['WeaponId'])
                        ok(len(ammo_rows) == 1, ('one ammo definition per mounted weapon', uid, package['name'], tw['WeaponId']))
                        actual[weapon_store[tw['WeaponId']]] += ammo_rows[0]['Quantity']
                    ok(bool(rows('TurretUnitsJson', UnitId=uid, TurretId=tid)), ('option turret registered on aircraft', uid, tid))
                ok(dict(actual) == package['stores'], ('readback exact PDF inventory', uid, package['name'], actual, package['stores']))
            ok(U[uid] == unit_before[uid], ('base aircraft unchanged', uid))
            ok(all(O[oid] == o for oid, o in kept_options[uid].items()), ('ECM and targeting choices unchanged', uid))
            mods = rows('ModificationsJson', UnitId=uid, Type=3)
            ok(len(mods) == 1 and len(rows('OptionsJson', ModificationId=mid)) == len([l for l in a['loadouts'] if STAGES.index(stage_of(l)) <= STAGES.index(late)]), ('single complete loadout selector', uid))
            ok(sum(bool(o['IsDefault']) for o in rows('OptionsJson', ModificationId=mid)) == 1, ('one default package', uid))
            report.setdefault(str(uid), {'aircraft': a['key'], 'removed_options': removed[uid], 'loadouts': [], 'base_cost': U[uid]['Cost']})['loadouts'] += packages
            if late not in (False, True):print('ROC AIRCRAFT LOADOUT', late, a['key'], packages)
    build(False)
    for tab, old in before_other.items():
        ok(all(t[tab].get(i) == r for i, r in old.items()), ('other aircraft/units unchanged', tab))
    late_n = sum(stage_of(l) is True for a in active for l in a['loadouts']);later_n = sum(stage_of(l) not in (False, True) for a in active for l in a['loadouts'])
    ok(late_n == 2 and later_n == 1 and sum(len(a['loadouts']) for a in active) == 24 + late_n + later_n and sum(len(r['loadouts']) for r in report.values()) == 24, ('all 24 + late ROC aircraft packages', late_n))
    rec['roc_aircraft_loadouts_20261201'] = {'source': spec['source'], 'verified': 'data only; not game tested', 'pricing': 'existing donor option combinations, provisional',
        'equivalents': equivalents, 'held': [a for a in spec['aircraft'] if a not in active], 'aircraft': report}
    print('ROC AIRCRAFT LOADOUTS: 24 packages + 2 late / 5 fighters; TC-2A = HARM, TC-2C speed +25%')
    return lambda late=True: build(late)
