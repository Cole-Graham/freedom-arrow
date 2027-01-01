"""Loadout looks as unit rows of their own, so that these cards can leave FAModels (Osama 30 Dec 2026 19:42 "So the 17 models don't use FA native?", 19:48 "Convert those and we'll check to see if it's good"; Virgil V552, V553).
FAModels changed the whole model with a loadout. A native model belongs to one unit row, and the looks of these seven cards are separate models. The base game swaps the unit row then (option field
ReplaceUnitId: Buk M2 / M3, 2S43 / 2S44; ours: Abrams X / M1E3, the two Tien Kung III). Its rule, true for all 147 vanilla swap options: every option of such a slot swaps (the plain one to the card
itself), carries no other value, the card has no second slot and the new row has none.
So every other option gets a row: a copy of the card with the values the option had (turret, armour row, optics, abilities), at card + option price. Option numbers and prices stay: saved decks keep working.
Every row must end with the numbers the loadout has today; checked field by field below. Lists of ours that name a unit by number get the new rows too (twins).
It waits for its models, card by card: until the newest native set has all looks of a card nothing changes for that card. Last change of the tables (its checks need the final values)."""
import json, sys
from pathlib import Path
CARDS = ['PLA ZTZ-99A', 'PLA ZTZ-96B', 'PLA ZTZ-100', 'PLA HQ-9', 'PLA ZSL-92 MG', 'PLA Lynx CS/VP16B', 'PLA Airborne Tracked Carrier']
NAME = {'MainTurret ZSL-92 ZSL-92B': 'PLA ZSL-92B', 'MainTurret ZSL-92 ZSL-92B HJ-73D': 'PLA ZSL-92B HJ-73D', 'MainTurret Airborne Tracked Carrier HJ-8H': 'PLA Airborne Tracked Carrier HJ-8H'}   # a row is called as its option, these three better: the general reads this name
LINKS = {'UnitArmorsJson': 'ArmorId', 'UnitPropulsionsJson': 'MobilityId', 'SensorUnitsJson': 'SensorId', 'UnitAbilitiesJson': 'AbilityId'}
EMPTY = ('AbilitiesJson', 4)                            # the base game's 'Empty ability': does nothing, no default there either
KINDS = {'UnitArmorsJson': 'ArmorsJson', 'UnitPropulsionsJson': 'MobilityJson', 'SensorUnitsJson': 'SensorsJson', 'UnitAbilitiesJson': 'AbilitiesJson'}
VALUES = {'ArmorId': 'UnitArmorsJson', 'MobilityId': 'UnitPropulsionsJson', 'MainSensorId': 'SensorUnitsJson'}


def rows(t, tab, **kw): return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def native():
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'native-models')); import native_hook
    n = set(json.loads((native_hook.newest_set() / 'native-map.json').read_text())['units'])
    return n | {k for k, v in native_hook.MODEL_OF.items() if v in n}


def tree(t, top):
    """a mount and the mounts on it"""
    out = [top]
    for i in out: out += [r['Id'] for r in rows(t, 'TurretsJson', ParentTurretId=i)]
    return out


def loadout(t, uid, o):
    """what a unit is with option o chosen, today: the option's value in place of the default row of the same kind"""
    one = lambda tab, key, dflt: sorted(r[key] for r in rows(t, tab, UnitId=uid) if t[dflt][r[key]]['IsDefault'])
    d = {'ArmorId': one('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), 'MobilityId': one('UnitPropulsionsJson', 'MobilityId', 'MobilityJson'), 'MainSensorId': one('SensorUnitsJson', 'SensorId', 'SensorsJson')}
    for k in d:
        if o.get(k): d[k] = [o[k]]
    ab = [o[k] for k in ('Ability1Id', 'Ability2Id', 'Ability3Id') if o.get(k)]
    d['abilities'] = sorted(ab) if ab else one('UnitAbilitiesJson', 'AbilityId', 'AbilitiesJson')
    own = {r['TurretId'] for r in rows(t, 'TurretUnitsJson', UnitId=uid)}; tops = [i for i in own if not t['TurretsJson'][i]['ParentTurretId'] and t['TurretsJson'][i]['IsDefault']]
    pick = [o[f'Turret{n}Id'] for n in range(21) if o.get(f'Turret{n}Id')]
    if pick: tops = pick + [i for i in tops if i != min(tops) and i not in pick]      # Turret0Id takes the place of the first mount, the others stay
    d['turrets'] = sorted(i for p in tops for i in tree(t, p) if i in own)
    return d


def apply(t, g, ok, rec, lists, go=None):
    U, T, O, M = t['Units'], t['TurretsJson'], t['OptionsJson'], t['ModificationsJson']; have = native() if go is None else go; out = {}; made = {}
    # A unit starts with the rows of its lists that are defaults; the others only come with an option (LoadUnits.LoadArmor, LoadAbility). An option's own row (ZTZ-99B2 armour, GL-6, LSDW, jammer) is no default,
    # so a unit row of ours gets a twin of it that is one. 1.0.1-dev.8 lacked this: the ZTZ-99B2 could not be made and the seven rows had no APS, laser or jammer (test map, Virgil V620, 31 Dec 2026).
    ok(t[EMPTY[0]][EMPTY[1]]['Name'] == 'Empty ability', 'ability 4 is the empty one'); twinned = {}
    def default(tab, v):
        kind = KINDS[tab]
        if t[kind][v]['IsDefault'] or (kind, v) == EMPTY: return v
        if (kind, v) not in twinned: twinned[kind, v] = g.add(kind, t[kind][v], {'IsDefault': True})
        return twinned[kind, v]
    # Of the abilities only the FIRST default row loads (LoadAbility, audit_mp_equipment.py), so smoke and APS in two rows lose one of them (found by the audit of 1.0.1-dev.9). As on the base game's T-14 ("Abilities T14 Armata"),
    # they stand in one row: the card's own row with what the option's rows add; what is neutral is read from the empty ability.
    joined = {}
    def one(vs):
        A = t['AbilitiesJson']; vs = tuple(sorted(vs, key=lambda v: (not A[v].get('IsSmoke'), v)))
        if vs not in joined:
            skip = ('Id', 'Name', 'IsDefault'); empty = A[EMPTY[1]]; says = lambda v: {k: x for k, x in A[v].items() if k not in skip and x not in (None, 0, False, '') and x != empty.get(k)}; new = {}
            for v in vs:
                for k, x in says(v).items(): ok(new.get(k, x) == x, ('two abilities of one unit disagree', vs, k, new.get(k), x)); new[k] = x
            want = {**A[vs[0]], **new, 'IsDefault': True}; same = [i for i, r in A.items() if r and all(r.get(k) == x for k, x in want.items() if k not in ('Id', 'Name'))]      # a row with these values is used again (queued_checks.py)
            joined[vs] = min(same) if same else g.add('AbilitiesJson', A[vs[0]], {**new, 'Name': ' + '.join(A[v]['Name'] for v in vs), 'IsDefault': True})
        return joined[vs]
    for name in CARDS:
        (uid,) = [i for i, u in U.items() if u and u.get('Name') == name]; slots = rows(t, 'ModificationsJson', UnitId=uid); ok(len(slots) == 1, (name, 'one slot', [m['UIName'] for m in slots])); slot = slots[0]['Id']
        opts = sorted(rows(t, 'OptionsJson', ModificationId=slot), key=lambda o: (o['Order'], o['Id'])); ok(not any(o['ReplaceUnitId'] for o in opts), (name, 'no swap yet'))
        base = next((o for o in opts if o['IsDefault']), opts[0]); new = {o['Id']: NAME.get(o['Name'], o['Name']) for o in opts if o is not base}
        if not {name, *new.values()} <= have: out[name] = 'waits for ' + ', '.join(sorted({name, *new.values()} - have)); continue
        ok(not any(u and u.get('Name') in new.values() for u in U.values()), (name, 'row names free')); was = {o['Id']: loadout(t, uid, o) for o in opts}; card = dict(U[uid]); links = {tab: [dict(r) for r in rows(t, tab, UnitId=uid)] for tab in (*LINKS, 'TurretUnitsJson', 'WeaponAmmunitionsJson')}
        weapons = lambda ids: {w['WeaponId'] for i in ids for w in rows(t, 'TurretWeaponsJson', TurretId=i)}
        for o in opts:
            w = was[o['Id']]; r = uid if o is base else g.add('Units', card, {'Name': new[o['Id']], 'HUDName': (o['ReplaceUnitName'] or card['HUDName'] + (o['ConcatenateWithUnitName'] or '')), 'Cost': card['Cost'] + o['Cost'], 'IsUnitModification': True,
                                                                                'ThumbnailFileName': o['ThumbnailOverride'] or card['ThumbnailFileName'], 'PortraitFileName': o['PortraitOverride'] or card['PortraitFileName']})
            # one default row of each kind, as vanilla's swapped rows have it
            for tab, key in LINKS.items():
                want = w['abilities'] if tab == 'UnitAbilitiesJson' else w[next(k for k, v in VALUES.items() if v == tab)]; src = {x[key]: x for x in links[tab]}
                if o is base:
                    for x in links[tab]:
                        if x[key] not in want: g.remove(tab, x['Id'])
                real = [v for v in want if (KINDS[tab], v) != EMPTY]
                if tab == 'UnitAbilitiesJson' and o is not base and len(real) > 1: g.add(tab, links[tab][0], {'UnitId': r, key: one(real)}); continue
                for v in want:
                    if o is not base: g.add(tab, src.get(v) or links[tab][0], {'UnitId': r, key: default(tab, v)})
                    else: ok(v in src and default(tab, v) == v, (name, tab, v, 'the card itself has default rows only'))
            twin = {}
            for i in sorted(w['turrets'], key=lambda i: (tree(t, i)[0] != i, bool(T[i]['ParentTurretId']), i)):      # the mounts: a default one stays as it is, an option's one gets a twin that is a default
                j = i
                if not T[i]['IsDefault']:
                    j = twin[i] = g.add('TurretsJson', T[i], {'IsDefault': True, 'ParentTurretId': twin.get(T[i]['ParentTurretId'], T[i]['ParentTurretId'])})
                    for x in rows(t, 'TurretWeaponsJson', TurretId=i): g.add('TurretWeaponsJson', x, {'TurretId': j})
                src = next(x for x in links['TurretUnitsJson'] if x['TurretId'] == i)
                if o is not base: g.add('TurretUnitsJson', src, {'UnitId': r, 'TurretId': j})
                elif j != i: g.put('TurretUnitsJson', src['Id'], {'TurretId': j})
            guns = weapons(w['turrets'])
            for x in links['WeaponAmmunitionsJson']:
                if o is base and x['WeaponId'] not in guns: g.remove('WeaponAmmunitionsJson', x['Id'])
                elif o is not base and x['WeaponId'] in guns: g.add('WeaponAmmunitionsJson', x, {'UnitId': r})
            if o is base:
                for x in links['TurretUnitsJson']:
                    if x['TurretId'] not in w['turrets']: g.remove('TurretUnitsJson', x['Id'])
            clear = {k: 0 for k in O[o['Id']] if k.endswith('Id') and k not in ('Id', 'ModificationId', 'ReplaceUnitId') and O[o['Id']][k]}
            g.put('OptionsJson', o['Id'], {**clear, 'ReplaceUnitId': r, 'ReplaceUnitName': o['ReplaceUnitName'] or U[r]['HUDName'], 'ConcatenateWithUnitName': None}); made[o['Id']] = r
            # the row is what the loadout was
            sig = lambda i: (T[i]['Name'], T[i]['ModelFileName'], T[i]['HorizontalRotationSpeed'], T[i]['LeftHorizontalAngle'], T[i]['RightHorizontalAngle'], T[i]['FullRotation'], tuple((x['WeaponId'], x.get('Order'), x.get('Quantity')) for x in rows(t, 'TurretWeaponsJson', TurretId=i)))
            now = {'ArmorId': [x['ArmorId'] for x in rows(t, 'UnitArmorsJson', UnitId=r)], 'MobilityId': [x['MobilityId'] for x in rows(t, 'UnitPropulsionsJson', UnitId=r)], 'MainSensorId': [x['SensorId'] for x in rows(t, 'SensorUnitsJson', UnitId=r)], 'abilities': sorted(x['AbilityId'] for x in rows(t, 'UnitAbilitiesJson', UnitId=r))}
            ok(all(t[KINDS[tab]][x[key]]['IsDefault'] or (KINDS[tab], x[key]) == EMPTY for tab, key in LINKS.items() for x in rows(t, tab, UnitId=r)), (o['Name'], 'every row of the unit is a default'))
            for (kind, v), n in twinned.items(): ok({k for k in t[kind][v] if t[kind][n].get(k) != t[kind][v][k]} == {'Id', 'IsDefault'}, (kind, v, n, 'the twin differs in the default mark only'))
            plain = {(kind, n): v for (kind, v), n in twinned.items()}; now = {k: sorted(plain.get((KINDS[VALUES.get(k, 'UnitAbilitiesJson')], i), i) for i in now[k]) for k in now}
            parts = {n: [v for v in vs] for vs, n in joined.items()}; now['abilities'] = sorted(v for i in now['abilities'] for v in parts.get(i, [i])); real = lambda L: sorted(v for v in L if ('AbilitiesJson', v) != EMPTY)
            ok(sum(bool(t['AbilitiesJson'][x['AbilityId']]['IsDefault']) for x in rows(t, 'UnitAbilitiesJson', UnitId=r)) <= 1, (o['Name'], 'one default ability row at most')); w = {**w, 'abilities': real(w['abilities'])}; now['abilities'] = real(now['abilities'])
            ok(all(now[k] == w[k] for k in now), (o['Name'], 'armour, speed, optics, abilities as the loadout', now, w)); mine = [x['TurretId'] for x in rows(t, 'TurretUnitsJson', UnitId=r)]
            ok(sorted(map(sig, mine), key=repr) == sorted(map(sig, w['turrets']), key=repr) and all(T[i]['IsDefault'] for i in mine) and all(T[i]['ParentTurretId'] in (None, 0, *mine) for i in mine), (o['Name'], 'mounts as the loadout', mine, w['turrets']))
            amm = lambda u, L: sorted((x['WeaponId'], x['AmmunitionId'], x['Quantity'], x.get('Order') or 0) for x in L); ok(amm(r, rows(t, 'WeaponAmmunitionsJson', UnitId=r)) == amm(uid, [x for x in links['WeaponAmmunitionsJson'] if x['WeaponId'] in guns]) and guns == weapons(mine), (o['Name'], 'rounds as the loadout'))
            ok({k for k in card if U[r].get(k) != card[k]} <= ({'Id', 'Name', 'HUDName', 'Cost', 'IsUnitModification', 'ThumbnailFileName', 'PortraitFileName'} if o is not base else set()), (o['Name'], 'the rest of the row is the card', [k for k in card if U[r].get(k) != card[k]]))
        ok(not rows(t, 'SpecializationAvailabilitiesJson', UnitId=uid) or all(not rows(t, 'SpecializationAvailabilitiesJson', UnitId=made[i]) and not rows(t, 'ModificationsJson', UnitId=made[i]) for i in new), (name, 'only the card is in the deck'))
        out[name] = {'card': uid, 'rows': {U[made[i]]['Name']: (made[i], U[made[i]]['HUDName'], U[made[i]]['Cost']) for i in new}}; twins(uid, [made[i] for i in new], lists)
    lone = [(i, u['Name']) for i, u in U.items() if u and not any(t['ArmorsJson'][r['ArmorId']]['IsDefault'] for r in rows(t, 'UnitArmorsJson', UnitId=i))]
    ok(not lone, ('units without a default armour row: the game cannot make them (UnitEcsBuilder.InitUnitHealth)', lone))
    out['twins'] = {f'{k} {v}': n for (k, v), n in twinned.items()}; out['one ability row'] = {' + '.join(map(str, vs)): (n, t['AbilitiesJson'][n]['Name']) for vs, n in joined.items()}
    rec['osama_looks_1230'] = out
    return out


PARTS = {'ROC CM-11': {'ROC CM-11 ERA': 'ERA'}, 'ROC M60A3 TTS': {'ROC M60A3 Yongwu': 'Yongwu', 'ROC M60A3 Yongwu v2': 'YongwuV2'}}   # card: {option: node of the native prefab}


def parts(t, g, ok, rec, go=None):
    """CM-11 and M60A3 TTS have three slots, so no unit rows: their looks are armour parts of one model, as the bar armour of the Ajax. The armour row of the option names the node (ModelFileName) and stands among
    the unit's armour rows, as all 187 such options of the base game do. No number changes. The CM-11's default choice still read "M60A1": text only (Virgil V556 E)."""
    U, O, M, AR = t['Units'], t['OptionsJson'], t['ModificationsJson'], t['ArmorsJson']; have = native() if go is None else go; out = {}
    for name, looks in PARTS.items():
        (uid,) = [i for i, u in U.items() if u and u.get('Name') == name]; opts = {o['Name']: o for o in O.values() if o and (M.get(o['ModificationId']) or {}).get('UnitId') == uid}; ok(set(looks) <= set(opts), (name, 'options', sorted(opts)))
        if name == 'ROC CM-11':
            base = opts['Vairant M60 A1']; ok(base['UIName'] == 'M60A1' and base['IsDefault'], (name, 'default choice', base['UIName'])); g.put('OptionsJson', base['Id'], {'UIName': 'CM-11'})
        if name not in have: out[name] = 'waits for its native model'; continue
        ok(all(not AR[o['ArmorId']].get('ModelFileName') for o in opts.values() if o.get('ArmorId')), (name, 'no armour row names a node yet')); mine = rows(t, 'UnitArmorsJson', UnitId=uid)
        for opt, node in looks.items():
            a = opts[opt]['ArmorId']; users = {o['Name'] for o in O.values() if o and o.get('ArmorId') == a}; ok(users == {opt} and {r['UnitId'] for r in rows(t, 'UnitArmorsJson', ArmorId=a)} <= {uid}, (opt, 'an armour row of its own', users))
            g.put('ArmorsJson', a, {'ModelFileName': node, 'IsDefault': False})
            if a not in {r['ArmorId'] for r in mine}: g.add('UnitArmorsJson', mine[0], {'UnitId': uid, 'ArmorId': a})
        ok(sum(bool(AR[r['ArmorId']]['IsDefault']) for r in rows(t, 'UnitArmorsJson', UnitId=uid)) == 1, (name, 'one default armour row')); out[name] = {opts[k]['ArmorId']: v for k, v in looks.items()}
    rec['osama_looks_parts_1230'] = out
    return out


def twins(card, new, lists):
    """our own lists that the game reads and that know a unit by its number: the new rows go wherever the card is. dazzler.json (units with the laser), china-voices.json (voice of a unit), helicopter-range.json
    (units with a helicopter range circle; "ammo" there holds numbers of rounds, not of units). card-order.json is about cards: the new rows are none."""
    for f, k in (('dazzler.json', 'units'), ('helicopter-range.json', 'heliUnits')):
        l = lists[f][k]
        if card in l: l += [n for n in new if n not in l]
    v = lists['china-voices.json']['units']
    if str(card) in v: v.update({str(n): dict(v[str(card)]) for n in new})
    for x in ('silent',):
        l = lists['china-voices.json'].get(x)
        if l and card in l: l += [n for n in new if n not in l]


FILES = {'dazzler.json': 2, 'china-voices.json': 1}   # our source files with unit numbers that no other section writes -> their indent
ROWS = range(7400, 7450)                              # the 'looks' block of id-reservations.json


def read(folder):
    """without the numbers of an earlier build: they are given again each time"""
    d = {f: json.loads((folder / f).read_text()) for f in FILES}; d['dazzler.json']['units'] = [i for i in d['dazzler.json']['units'] if i not in ROWS]
    d['china-voices.json']['units'] = {k: v for k, v in d['china-voices.json']['units'].items() if int(k) not in ROWS}
    return d


def write(folder, lists):
    for f, n in FILES.items():
        b = json.dumps(lists[f], indent=n, ensure_ascii=False) + '\n'
        if json.loads((folder / f).read_text()) != lists[f]: (folder / f).write_text(b)
