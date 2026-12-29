"""Rafale variants for France and planes for the Netherlands (Osama 28 Dec 2026 17:52 "netherlands needs a couple more planes", 17:53 "we need more rafale variants", and his answers in thread
1567745029781454889 at 18:17: "2. Yes ... 3. I don't have two seater model. F5 is good to add"). Dev only. One job per card, as the game splits its F-15s and F-16s; the Rafale C stays the all-rounder.
- Rafale C F3-R: air superiority. 130 as the Typhoon F2.
- Rafale F5: SEAD, which France lacks. Hypothetical: planned for the 2030s; its anti-radar missile (RJ10) is a copy of the AGM-88E here. 160.
- F-16AM (MLU): the cheap Dutch plane, retired in 2024. 100 as the F-16C Block 50 ASF. MQ-9 Reaper: the game's own, 100. C-130H: the game's C-130J, 100; every squad of the spec may jump from it.
Loadout prices: the table of euro_packages_1225 (the MQ-9 keeps the game's prices). No model of our own is needed: the Rafales show our Rafale C (native_hook.MODEL_OF), the others the base game's aircraft.
Runs last in the 'euro' block, so that no number moves. Nothing here was tried in play."""
from euro_packages_1225 import PRICE, FAMILY, F16, FIELDS, EMPTY, GUNS
FR, NL, EURO = 24, 92, 5
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
# key: (turret's name, family, rounds on it); RJ10 is made here
PYLON = {'micair_tip': 'EU PylonTurret AIM9 Wingtip MICA IR', 'micaem': 'EU PylonTurret AMRAAM x1 MICA EM', 'gbu49': 'EU PylonTurret GBU54 x1 GBU-49', 'gbu24': 'EU PylonTurret GBU56 x1 GBU-24',
         'aim9_tip': 'PylonTurret AIM9 Wingtip', 'amraam': 'PylonTurret AMRAAM x1', 'maverick2': 'PylonTurret AGM65 x2'}
FAM = {**FAMILY, 'rj10': 'arm', 'maverick2': 'maverick'}
AIR = {'tip': 'micair_tip', 'out': 'micaem'}
# Name: (card, source unit's Name, cost, cards, spec, changed fields, packages (name, picture, {place: pylon}))
PLANES = {
    'FR Rafale C F3-R': ('Rafale C F3-R', 'FR Rafale C', 130, 2, FR, {}, [
        ('Light CAP (Meteor)', 'AMRAAM_MISSILE', {**AIR, 'mid': 'meteor'}),
        ('Heavy CAP (MICA EM)', 'AMRAAM_MISSILE', {**AIR, 'mid': 'micaem', 'in': 'micaem'}),
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', {**AIR, 'mid': 'meteor', 'in': 'meteor'})]),
    'FR Rafale F5': ('Rafale F5', 'FR Rafale C', 160, 2, FR, {}, [
        ('Light SEAD (RJ10)', 'AGM88_HARM', {**AIR, 'in': 'rj10'}),
        ('Heavy SEAD (RJ10)', 'AGM88_HARM', {**AIR, 'mid': 'rj10', 'in': 'rj10'})]),
    'NL F-16AM': ('F-16AM', 'F-16C Fighting Falcon', 100, 3, NL, {}, [
        ('Light CAP (AIM-120)', 'AMRAAM_MISSILE', {'tip': 'aim9_tip', 'out': 'amraam'}),
        ('Heavy CAP (AIM-120)', 'AMRAAM_MISSILE', {'tip': 'aim9_tip', 'out': 'amraam', 'mid': 'amraam'}),
        ('Light strike (GBU-49)', 'GBU54', {'tip': 'aim9_tip', 'mid': 'gbu49'}),
        ('Heavy strike (GBU-24)', 'GBU56', {'tip': 'aim9_tip', 'in': 'gbu24'}),
        ('Anti-armor (AGM-65)', 'AGM_65_MISSILE', {'tip': 'aim9_tip', 'mid': 'maverick2'})]),   # 21:44: "F-16AM maverick loadout should have 4 Mavericks": two on the rack of each middle wing pylon (stations 3 and 7)
    'NL MQ-9 Reaper': ('MQ-9 Reaper', 'MQ-9 Reaper', 100, 2, NL, {}, None),
    'NL C-130H': ('C-130H Hercules', 'C-130J-30 Hercules', 100, 2, NL, {}, None),
}
# MQ-9: one slot. (name, option of the inner pylons, option of the outer pylons): the game's options and prices added up
REAPER = [('Anti-armor (AGM-114)', 'Custom_Option_4xHellfire', 'Custom_Option_4xHellfire'), ('Light strike (GBU-54)', '2x GBU-54 LJDAM 500lb', '2x GBU-54 LJDAM 500lb'),
          ('CAS (AGM-114, GBU-54)', 'Custom_Option_4xHellfire', '2x GBU-54 LJDAM 500lb')]


def apply(t, g, ok, rec):
    U, W, A, T, O = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'OptionsJson'))
    def rows(tab, **kw): return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name):
        ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row in', tab, ids)); return ids[0]
    weapons = lambda tid: [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]
    load = {}
    for key, name in PYLON.items():
        tid = one('TurretsJson', name); w, = weapons(tid); a = min(r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w)); load[key] = (tid, w, a, W[w]['MagazineSize'])
    rafale = one('Units', 'FR Rafale C'); heavy, = [o for m in rows('ModificationsJson', UnitId=rafale) for o in rows('OptionsJson', ModificationId=m['Id']) if o['UIName'] == 'Heavy CAP (Meteor)']
    tid = heavy['Turret1Id']; w, = weapons(tid); ok(W[w]['HUDName'] == 'Meteor' and W[w]['MagazineSize'] == 1, 'one Meteor on a pylon'); load['meteor'] = (tid, w, rows('WeaponAmmunitionsJson', UnitId=rafale, WeaponId=w)[0]['AmmunitionId'], 1)
    src = one('TurretsJson', 'EU PylonTurret HARM AGM-88E AARGM'); w, = weapons(src); a, = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w)}
    na = g.add('AmmunitionsJson', A[a], {'Name': 'EU RJ10 (AGM-88E AARGM)', 'HUDName': 'RJ10'}); nw = g.add('WeaponsJson', W[w], {'Name': 'EU RJ10 x1 (AGM-88E AARGM)', 'HUDName': 'RJ10'}); nt = g.add('TurretsJson', T[src], {'Name': 'EU PylonTurret RJ10'})
    for r in rows('TurretWeaponsJson', TurretId=src): g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw})
    load['rj10'] = (nt, nw, na, W[nw]['MagazineSize']); out = {}
    card = rows('SpecializationAvailabilitiesJson', UnitId=rafale)[0]; ride = rows('TransportAvailabilitiesJson', UnitId=one('Units', 'UK A400M Atlas'))[0]
    for name, (hud, source, cost, cards, spec, fields, packages) in PLANES.items():
        p = one('Units', source); ok(not any(u and u.get('Name') == name for u in U.values()) and U[p]['ContentMembership'] == -1 and U[p]['Type'] == 16, (name, 'name free; the source is a plane without DLC'))
        d = dict(U[p]); d.pop('Id'); d.update({'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO, **fields}); uid = g.add('Units', d)
        for tab in LINKS:
            for r in rows(tab, UnitId=p): g.add(tab, r, {'UnitId': uid})
        g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': cards}); mods = rows('ModificationsJson', UnitId=p); res = {}; new = []
        if name == 'NL MQ-9 Reaper':
            inner, outer = ({o['UIName']: o for o in rows('OptionsJson', ModificationId=m['Id'])} for m in mods); new = [(ui, inner[i]['Cost'] + outer[o]['Cost'], inner[i]['OptionPicture'], {k: x[k] for x in (inner[i], outer[o]) for k in FIELDS if x.get(k)}, inner[i]) for ui, i, o in REAPER]
        elif packages:
            tmpl = [o for m in mods for o in rows('OptionsJson', ModificationId=m['Id'])][0]
            for ui, picture, what in packages:
                at = {f'Turret{i}Id': EMPTY for i in range(1, 10)}; count = {}
                for where, key in what.items():
                    for i in F16[where]: at[f'Turret{i}Id'] = load[key][0]; count[FAM[key]] = count.get(FAM[key], 0) + load[key][3]
                ok(all(q in PRICE[f] for f, q in count.items()), (name, ui, 'prices', count)); new.append((ui, sum(PRICE[f][q] for f, q in count.items()), picture, at, {**tmpl, 'MobilityId': 136, **{f'Ability{i}Id': 0 for i in (1, 2, 3)}}))
        if new:
            nm = g.add('ModificationsJson', mods[0], {'UnitId': uid, 'Name': f'EU loadout {name}', 'UIName': 'Custom_Slot_Weapon_package', 'Order': 0}); used = {EMPTY}
            for n, (ui, price, picture, at, tmpl) in enumerate(new):
                g.add('OptionsJson', tmpl, {**{k: 0 for k in FIELDS}, **at, 'ModificationId': nm, 'Name': f'EU {name} {ui}', 'UIName': ui, 'Cost': price, 'OptionPicture': picture, 'IsDefault': n == 0, 'Order': n}); used |= set(at.values()); res[ui] = price
            have = {r['TurretId']: r for r in rows('TurretUnitsJson', UnitId=uid)}; first = next(iter(have.values()))
            for tid, r in have.items():   # pylons no loadout hangs leave, the gun stays
                if tid not in used and not any(W[x]['HUDName'] in GUNS for x in weapons(tid)): g.remove('TurretUnitsJson', r['Id'])
            for tid in sorted(used - set(have)): g.add('TurretUnitsJson', first, {'UnitId': uid, 'TurretId': tid, 'Order': 0})
            keep = {x for r in rows('TurretUnitsJson', UnitId=uid) for x in weapons(r['TurretId'])}; wa = rows('WeaponAmmunitionsJson', UnitId=uid)
            for r in wa:
                if r['WeaponId'] not in keep: g.remove('WeaponAmmunitionsJson', r['Id'])
            got = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
            for tid, w, a, q in load.values():
                if tid in used and w not in got: g.add('WeaponAmmunitionsJson', wa[0], {'UnitId': uid, 'WeaponId': w, 'AmmunitionId': a, 'Order': 0, 'Quantity': q}); got.add(w)
            ok(keep <= got, (name, 'every weapon has its round', sorted(W[x]['HUDName'] for x in keep - got)))
        riders = 0
        if name == 'NL C-130H':
            for c in rows('SpecializationAvailabilitiesJson', SpecializationId=NL):
                men = len(rows('SquadMembersJson', UnitId=c['UnitId'])) if U[c['UnitId']]['Type'] == 2 else 0
                if 0 < men <= U[uid]['InfantrySlots']: g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': c['Id'], 'UnitId': uid}); riders += 1
            ok(riders >= 8, (name, 'squads that jump from it', riders))
        out[name] = {'unit': uid, 'cost': cost, 'cards': cards, 'spec': spec, 'loadouts': res, 'squads': riders}
    rec['osama_planes_1228'] = out; return out
