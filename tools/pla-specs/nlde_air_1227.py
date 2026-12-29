"""Netherlands / Germany: Korps Mariniers and Seebataillon (Preview), spec 92: the air wing (Osama 27 Dec 2026 17:24 PST, Virgil's channel: "Planes and helos....yes do it";
17:27 "Make sure you price similar units"). Four aircraft, the core he approved; H145M and F-16 are held, no tanks. Runs after nlde_marines_1227 and is the last section
of the uk block, so that no older row moves.

Each one is a copy of the released unit it is priced by (PARENT). Model: the same aircraft of the base game, except the NH90, which shows the UH-60M: the NH90 of the French
pack (work/french-assets-20261122, "NH90 Bundesmarine", CC BY 4.0) is in no native set. Card pictures of their own: FA_PLA_VEH_EU_* (docs/credits/nlde-aircraft-icons.md).
- NH90: 80 points, as the UH-60M Blackhawk (13 seats, 4 t, 280). CMO 654 NH90 NTH Sea Lion, Germany 2020: "Troops, 14x" (26445) and "Cargo, 4 tons" (26444). CMO's armed loads of
  the naval NH90 are torpedoes and Marte ER against ships: nothing to fire at here.
- CH-47F Chinook: 110, as the CH-47 Chinook, all numbers the same. CMO 4070 CH-47F, Netherlands 2014: "Troops, 33x" (20198), "Cargo, 10 tons" (20196).
- AH-64E Apache: 115, as the AH-64E Guardian of the Special Operations Forces. CMO 5813 AH-64E V6, Netherlands 2024. No Stinger: CMO has none on a Dutch Apache.
- F-35A Lightning II: 265, as the F-35A. CMO 3902, Netherlands 2020, and 5705, Germany 2025. In the bays only; the two AMRAAM that come with every load and the Sidewinders hang on
  bay mounts without a model, as Osama asked for the F-35s of the base game (osama_f35_sidewinders_1227).
Door guns: the M3M is the GAU-21 and the FN MAG the M240 under their European makers' names, so the numbers stay. The German NH90 crews fire the M3M
(bundeswehr.de, "Doorgunner"); for the Dutch Chinook no source was found.
Package prices: euro_packages_1225.PRICE, the China planes' level. The eight GBU-53 cost what the released F-35A pays for them (20 a bay).
Dev builds only: the units are on dev-only-units.json. Not seen in the game, nothing fired."""
import os
import euro_packages_1225 as E

SPEC, EURO, EMPTY = 92, 5, 160
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
F = [f'Turret{i}Id' for i in range(21)]
ICON, LOADOUT = 'FA_PLA_AARGMER', 'FA_PLA_LOADOUT_AARGMER'
# name: (HUDName, released unit it copies and is priced by, that unit's Name, cost, cards, card picture, unit fields)
UNITS = {
    'NLDE NH90': ('NH90', 81, 'UH-60M Blackhawk', 80, 3, 'FA_PLA_VEH_EU_NH90', {'InfantrySlots': 14}),
    'NL CH-47F Chinook': ('CH-47F Chinook', 17, 'CH-47 Chinook', 110, 2, 'FA_PLA_VEH_EU_CH47F', {}),
    'NL AH-64E Apache': ('AH-64E Apache', 270, 'AH-64E Guardian', 115, 2, 'FA_PLA_VEH_EU_AH64E', {}),
    'NLDE F-35A Lightning II': ('F-35A Lightning II', 294, 'F-35A', 265, 2, 'FA_PLA_VEH_EU_F35A', {}),
}
# door guns: weapon to copy: (its HUDName, new HUDName, fields)
GUNS = {251: ('M240', 'FN MAG', {'HUDIcon': 'VEH_FN_MAG'}), 227: ('GAU-21', 'M3M', {})}
# transports: options (UIName, price in the released unit, the unit's option with that gun, weapon)
DOOR = [('2x FN MAG', 0, 251), ('2x M3M', 10, 227)]
# pylons and bay mounts: key: (turret, its name, weapon, round, on it, price family)
LOAD = {'amraam': (173, 'PylonTurret AMRAAM x1', 118, 89, 1, 'amraam'), 'gbu56': (533, 'PylonTurret GBU56 x1', 377, 291, 1, 'lgb2000'),
        'jsm': (911, 'PylonTurret JSM', 655, 502, 1, 'cruise'), 'sdb': (550, 'PylonTurret GBU53 SDBII', 392, 297, 4, 'sdb')}
PRICE = {**E.PRICE, 'sdb': {8: 40}}
F35 = {'bay': (1, 2), 'side': (3,), 'rail': (4,)}   # the main stations of the two bays, the second station of the port and of the starboard bay
rk = E.rk
PACKAGES = {
    'NL AH-64E Apache': (E.HELI, range(1, 7), {'Ability1Id': 2000767}, [
        ('Multirole (Hellfire, Hydra)', 'HELLFIRE_X4', 30919, {'out': 'hellfire4', **rk('in', 'hydra')}),
        ('Multirole (Hellfire, APKWS)', 'HELLFIRE_X4', 30925, {'out': 'hellfire4', **rk('in', 'apkws')}),
        ('Heavy anti-armor (Hellfire)', 'HELLFIRE_X4', 30918, {'in': 'hellfire4', 'out': 'hellfire4'}),
        ('Light anti-armor (Hellfire)', 'HELLFIRE_X4', 30922, {'out': 'hellfire4'}),                       # with two tanks in CMO
        ('Fire support (Hydra)', 'HYDRA_x19_PYLON', 5817, {**rk('in', 'hydra'), **rk('out', 'hydra')})]),  # CMO 504, the Dutch AH-64D
    'NLDE F-35A Lightning II': (F35, range(1, 5), {}, [
        ('Light CAP (AIM-120)', 'AMRAAM_MISSILE', 28630, {'bay': 'amraam', 'side': 'amraam2'}),
        ('Heavy CAP (AIM-120, AIM-9)', 'AMRAAM_MISSILE', 28629, {'bay': 'amraam', 'side': 'amraam2', 'rail': 'aim9x2'}),
        ('Light strike (GBU-49)', 'GBU54', 28635, {'bay': 'gbu49', 'side': 'amraam2'}),
        ('Light strike (GBU-53)', 'GBU53', 28637, {'bay': 'sdb', 'side': 'amraam2'}),                      # CMO: eight GBU-39; the base game has only its successor
        ('Heavy strike (GBU-56)', 'GBU56', 28633, {'bay': 'gbu56', 'side': 'amraam2'}),                    # CMO: GBU-31, the same bomb without the laser head
        ('Light SEAD (AGM-88G AARGM-ER)', LOADOUT, 33103, {'bay': 'aargmer', 'side': 'amraam2'}),          # the Dutch F-35A; without the four under the wings
        ('Standoff strike (JSM)', 'JSM', 34956, {'bay': 'jsm', 'side': 'amraam2'})]),                      # the German F-35A
}


def apply(t, g, ok, rec):
    U, W, A, T, S = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'SpecializationsJson'))

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    on = lambda tid: [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]
    ok(S[SPEC]['Name'] == 'EU Netherlands Germany Marines Preview' and S[SPEC]['CountryId'] == EURO and 'nlde_marines' in rec, 'spec 92 with its squads and vehicles')
    byname = {u['Name']: i for i, u in U.items() if u}

    # ---------- mounts and weapons
    def mount(tid, name, weapon, fields):
        new = g.add('TurretsJson', T[tid], {'Name': name, **fields}); g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=tid)[0], {'TurretId': new, 'WeaponId': weapon}); return new
    load = {}
    for key, (tid, name, w, a, n, fam) in LOAD.items():
        ok(T[tid]['Name'].strip() == name and on(tid) == [w] and W[w]['MagazineSize'] == n and rows('WeaponAmmunitionsJson', WeaponId=w, AmmunitionId=a), (key, 'pylon of the game', T[tid]['Name'], on(tid)))
        load[key] = (tid, w, a, n, fam)
    for key in ('hellfire4', 'hydraL', 'hydraR', 'apkwsL', 'apkwsR'):
        tid, name, hud, a = E.GAME[key]; w, = on(tid); ok(T[tid]['Name'].strip() == name and W[w]['HUDName'] == hud, (key, 'pylon of the game', T[tid]['Name'])); load[key] = (tid, w, a, W[w]['MagazineSize'], E.FAMILY[key])
    tid, = [i for i, x in T.items() if x and x['Name'] == 'EU PylonTurret GBU54 x1 GBU-49']; w, = on(tid)
    load['gbu49'] = (tid, w, rows('WeaponAmmunitionsJson', WeaponId=w)[0]['AmmunitionId'], 1, 'lgb500')
    ok(T[573]['Name'] == 'PylonTurret AMRAAM x2 Alt' and on(573) == [231] and W[231]['MagazineSize'] == 2 and T[172]['Name'] == 'PylonTurret AIM9 x2' and on(172) == [378] and W[378]['MagazineSize'] == 2, 'the pairs of AMRAAM and Sidewinders')
    load['amraam2'] = (mount(573, 'NLDE BayTurret F35 AMRAAM x2 NoModel', 231, {'ModelFileName': ''}), 231, 89, 2, 'amraam')
    load['aim9x2'] = (mount(172, 'NLDE BayTurret F35 AIM9 x2 NoModel', 378, {'ModelFileName': ''}), 378, 59, 2, 'ir')
    ok(T[554]['Name'].strip() == 'PylonTurret HARM' and on(554) == [395] and W[395]['HUDName'] == 'AGM-88 HARM' and A[298]['HUDName'] == 'AGM-88 HARM', 'the HARM')
    ew = g.add('WeaponsJson', W[395], {'Name': 'NLDE AGM-88G AARGM-ER x1 (ARM HARM x1)', 'HUDName': 'AGM-88G AARGM-ER', 'HUDIcon': ICON})
    ea = g.add('AmmunitionsJson', A[298], {'Name': 'NLDE AGM-88G AARGM-ER (HARM)', 'HUDName': 'AGM-88G AARGM-ER'})
    load['aargmer'] = (mount(554, 'NLDE PylonTurret HARM AARGM-ER', ew, {}), ew, ea, 1, 'arm')
    gun = {}
    for w, (hud, new, fields) in GUNS.items():
        ok(W[w]['HUDName'] == hud, ('door gun', w, W[w]['HUDName'])); gun[w] = g.add('WeaponsJson', W[w], {'Name': f"NLDE {new} ({W[w]['Name'].strip()})", 'HUDName': new, **fields})

    # ---------- units
    out = {}
    for name, (hud, parent, pname, cost, cards, icon, fields) in UNITS.items():
        p = U[parent]
        ok(p['Name'].strip() == pname and name not in byname and p['ContentMembership'] == -1 and p['Type'] in (8, 16), (name, 'copy of a unit of the base game, no DLC', p['Name']))
        ok(cost == p['Cost'], (name, 'priced as the released unit it copies', cost, p['Cost']))
        ok(all(os.path.isfile(os.path.join(ICONS, icon + x + '.png')) for x in ('', '_OUTLINE')), (name, 'card picture', icon))
        d = dict(p); d.pop('Id')
        d.update({'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO, 'ThumbnailFileName': icon, **fields})
        uid = byname[name] = g.add('Units', d)
        for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson'):
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid})
        tu, wa = rows('TurretUnitsJson', UnitId=parent), rows('WeaponAmmunitionsJson', UnitId=parent)
        mods = rows('ModificationsJson', UnitId=parent); popts = [o for m in mods for o in rows('OptionsJson', ModificationId=m['Id'])]
        nm = g.add('ModificationsJson', mods[0], {'UnitId': uid, 'Name': f'NLDE loadout {name}', 'UIName': 'Custom_Slot_Weapon_package' if name in PACKAGES else 'Custom_Slot_Door_guns', 'Order': 0})
        res = {}
        if name not in PACKAGES:   # transports: a pair of door guns
            ok(len(mods) == 1, (name, 'one slot, the door guns'))
            for n, (ui, price, w) in enumerate(DOOR):
                src, = [o for o in popts if {x for k in F if o.get(k) for x in on(o[k])} == {w}]
                ok(src['Cost'] == price, (name, ui, 'price of the released unit', src['Cost']))
                hung = {}
                for k in F:
                    if not src.get(k): continue
                    hung[k] = mount(src[k], f"NLDE {T[src[k]]['Name'].strip()} {GUNS[w][1]}", gun[w], {})
                    g.add('TurretUnitsJson', next(r for r in tu if r['TurretId'] == src[k]), {'UnitId': uid, 'TurretId': hung[k]})
                ok(len(hung) == 2, (name, ui, 'left and right'))
                for r in wa:
                    if r['WeaponId'] == w: g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': gun[w]})
                g.add('OptionsJson', src, {**hung, 'ModificationId': nm, 'Name': f'NLDE {name} {ui}', 'UIName': ui, 'IsDefault': n == 0, 'Order': n})
                res[ui] = {'cost': price, 'weapons': {GUNS[w][1]: 2}}
        else:
            place, points, extra, packages = PACKAGES[name]
            named = {o[k] for o in popts for k in F if o.get(k)}
            for r in tu:   # the gun of the airframe stays
                if r['TurretId'] not in named and on(r['TurretId']) and all(W[w]['HUDName'] in E.GUNS for w in on(r['TurretId'])):
                    g.add('TurretUnitsJson', r, {'UnitId': uid})
                    for a in wa:
                        if a['WeaponId'] in on(r['TurretId']): g.add('WeaponAmmunitionsJson', a, {'UnitId': uid})
            ok(len(rows('TurretUnitsJson', UnitId=uid)) == 1, (name, 'its own gun'))
            have = set()

            def hang(tid):
                if tid not in have: g.add('TurretUnitsJson', tu[0], {'UnitId': uid, 'TurretId': tid, 'Order': 0}); have.add(tid)
            hang(EMPTY)
            for f, v in extra.items(): ok(any(o.get(f) == v for o in popts), (name, f, v, 'an option of the released unit has it'))
            for n, (ui, picture, cmo, what) in enumerate(packages):
                at = {i: EMPTY for i in points}; count, arms = {}, {}
                for where, key in what.items():
                    tid, w, a, q, fam = load[key]; hang(tid)
                    if not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w): g.add('WeaponAmmunitionsJson', wa[0], {'UnitId': uid, 'WeaponId': w, 'AmmunitionId': a, 'Order': 0, 'Quantity': q})
                    for i in place[where]:
                        ok(at.get(i) == EMPTY, (name, ui, 'one pylon per point', i)); at[i] = tid
                        count[fam] = count.get(fam, 0) + q; arms[W[w]['HUDName']] = arms.get(W[w]['HUDName'], 0) + q
                ok(all(q in PRICE[f] for f, q in count.items()), (name, ui, 'prices', count)); price = sum(PRICE[f][q] for f, q in count.items())
                g.add('OptionsJson', popts[0], {**{k: 0 for k in F}, **{f'Turret{i}Id': x for i, x in at.items()}, 'MobilityId': 0, **{f'Ability{i}Id': 0 for i in (1, 2, 3)}, **extra, 'ModificationId': nm,
                                                'Name': f'NLDE {name} {ui}', 'UIName': ui, 'Cost': price, 'OptionPicture': picture, 'IsDefault': n == 0, 'Order': n})
                res[ui] = {'cost': price, 'weapons': arms, 'cmo_loadout': cmo}
        # an ability that no option brings any more (the Apache's LAIRCM)
        opts = rows('OptionsJson', ModificationId=nm); used = {o.get(f'Ability{i}Id') for o in opts for i in (1, 2, 3)} - {0, None}
        for r in rows('UnitAbilitiesJson', UnitId=uid):
            if any(o.get(f'Ability{i}Id') == r['AbilityId'] for o in popts for i in (1, 2, 3)) and r['AbilityId'] not in used: g.remove('UnitAbilitiesJson', r['Id'])
        linked = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)}; armed = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
        ok({o[k] for o in opts for k in F if o.get(k)} <= linked and {w for x in linked for w in on(x)} == armed, (name, 'every mount is linked, every weapon has its rounds'))
        ok(not {'M240', 'GAU-21', 'GAU-17', 'AGM-88 HARM'} & {W[w]['HUDName'] for w in armed}, (name, 'no weapon under another army\'s name'))
        card = rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC)[0]
        g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid, 'SpecializationId': SPEC, 'MaxAvailabilityXp0': cards})
        out[name] = {'unit': uid, 'hud': hud, 'priced_as': pname, 'cost': cost, 'cards': cards, 'seats': U[uid]['InfantrySlots'], 'model': U[uid]['ModelFileName'], 'icon': icon, 'packages': res}

    # ---------- every squad may come by helicopter, as the squads of the other specs
    ride = rows('TransportAvailabilitiesJson')[0]; flown = 0
    for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC):
        if U[c['UnitId']]['Type'] != 2: continue
        men = len(rows('SquadMembersJson', UnitId=c['UnitId']))
        for n in ('NLDE NH90', 'NL CH-47F Chinook'):
            ok(U[byname[n]]['InfantrySlots'] >= men, (n, 'seats', men)); g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': c['Id'], 'UnitId': byname[n]}); flown += 1
    ok(flown == 22, ('eleven squads (the M-Squadron since 29 Dec 2026), two helicopters', flown))
    rec['nlde_air'] = {'units': out, 'new_weapons': sorted([GUNS[w][1] for w in gun] + ['AGM-88G AARGM-ER'])}
    return {n: {'unit': x['unit'], 'cost': x['cost'], 'packages': {k: v['cost'] for k, v in x['packages'].items()}} for n, x in out.items()}
