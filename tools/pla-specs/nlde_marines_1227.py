"""Netherlands / Germany: Korps Mariniers and Seebataillon (Preview), spec 92: vehicles (Osama 27 Dec 2026 12:20 PST, Virgil's channel: "I want you to build the
Dutch German marine spec. Infantry and put in some vehicles (preferably vehicles that fit and are easy to find models for)"; 12:2x "Remember you can add near
hypothetical weapons"). The ten squads and the spec row are in eurocorp_infantry_1224.py; this module runs after it and gives the squads their rides.

His plan of the same day: "elite infantry, wheeled vehicles, maybe not the heaviest tanks, or I don't know if they'll have tanks at all"; "The 2A6 makes more sense";
and "Okay, this is perfect" to RCH 155, Skyranger 30 and Caracal. So: wheeled, medium, and what both countries have on order.
Every unit is a full copy of a unit whose model the game or the mod already has, so each one is drawn right away:
- Schakal (Boxer with the Puma's 30 mm turret; 185 ordered by Germany and 106 by the Netherlands, first German vehicles late 2027): the base game's Lithuanian Vilkas,
  which is a Boxer with a 30 mm turret and Spike LR. Six seats.
- GTK Boxer A2 (the plain carrier, eight seats): the model of the Boxer MIV card. Gun or GMW; no Javelin and no 30 mm, which is the Schakal's.
- CV9035NL (the Dutch army's infantry fighting vehicle): the base game's CV-9035, which is the ex-Dutch vehicle of Estonia. Seven seats.
- Fennek LVB (the Dutch reconnaissance car, .50): the model of the Fennek MG3 card.
- Skyranger 30 (30 mm revolver gun with airburst rounds and Stinger on a Boxer; 19 ordered by Germany for 2027-28): the Stryker M-SHORAD without Hellfire and coaxial gun.
- RCH 155 (the PzH 2000's 155 mm L/52 in an unmanned turret on a Boxer; 84 ordered by Germany in December 2025): the Stryker SPH with the PzH 2000's gun and rounds
  in place of the 105 mm. The real one fires on the move; the gun row says so (CanShootOnTheMove), not tried in a match.
- Caracal (the air assault 4x4 of both countries, 3,058 ordered, first series vehicles October 2026): the Flyer GMV. Four seats.
- Kaaiman DXPV (the marines' new patrol vehicle, a JLTV without armour; 150 ordered, from 2028): the M-ATV, which already stands in for the JLTV.
- Leopard 2A6MA2 (the 18 tanks the Netherlands leases from Germany, 4th company of Panzerbataillon 414): one card, the Germany preview's Leopard 2A6 as it is.
Only the MAN HX77 truck stands in two specs (one unit, one spec). Weapons that carried a name of another army get their own name on a copy of the row (the numbers stay):
MK30-2/ABM, MG5, FN MAG, GMW. Not here: BvS10 Viking (no model, and nothing in the game looks like it), helicopters and planes (not asked for yet).
Dev builds only: every new unit is in dev-only-units.json. Rows from the 'uk' reserved block, after euro_packages_1225, so that no older row moves and the options are pinned
in mod/option-ids.json. First proposal, nothing fired."""
from pathlib import Path

SPEC, EURO = 92, 5
SLOTS = [f'Turret{i}Id' for i in range(21)]
# key: (weapon row to copy instead of the swapped one or None, HUDName, weapon fields, rounds or None). rounds: [(round to carry, round fields or None, quantity)];
# None = the rounds and quantities the swapped weapon had.
NEWW = {
    'MK30': (None, 'MK30-2/ABM', {}, None),     # the Puma's and the Schakal's 30 mm; the Bushmaster II's numbers (the same 30x173 mm round)
    'MG5V': (None, 'MG5', {}, None),
    'FNMAGV': (None, 'FN MAG', {}, None),       # the base game calls the row by its Swedish name, Ksp 58B
    'GMWV': (260, 'GMW', {}, [(279, None, 320)]),   # 40 mm grenade machine gun with airburst rounds: the Mk 47 row
    # Oerlikon KCE revolver gun, 30x173 mm AHEAD airburst: the M-SHORAD's gun row with more reach against aircraft (750 against 600; the American gun fires the
    # short 30x113 mm round).
    'KCE': (None, 'KCE 30mm', {}, [(454, {'HUDName': '30x173mm AHEAD', 'LowAltRange': 750.0, 'HighAltRange': 600.0}, 252)]),
    'FLF2': (None, 'Fliegerfaust 2 Stinger', {'MagazineSize': 2, 'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1}, [(18, None, 4)]),   # two ready, two more inside
    # The PzH 2000's gun in the automatic turret: 30 rounds, laid faster than by a crew, and it may fire while the vehicle drives.
    'L52R': (646, 'L52 (RCH 155)', {'CanShootOnTheMove': True, 'AimTimeMin': 10.0, 'AimTimeMax': 10.0}, [(4, None, 24), (152, None, 6)]),
}
# Name: (HUDName, parent unit, parent's Name, cost, cards, weapon swaps {weapon: key or None = taken off}, options kept {part of the slot's name: UINames},
#        options renamed {UIName: new}, option prices {UIName: cost}, unit fields)
M2, MK19, DEFAULT = 'Custom_Option_M2_HMG', 'Custom_Option_Mk19_AGL', 'Custom_Option_Default'
UNITS = {
    'NL Leopard 2A6MA2': ('Leopard 2A6MA2', 1302, 'DE Leopard 2A6', 260, 1, {}, {}, {}, {}, {}),
    'DE Schakal': ('Schakal RCT30', 444, 'BALT Vilkas', 75, 4, {23: 'MK30', 708: 'MG5V'}, {}, {}, {}, {'InfantrySlots': 8}),   # 6 until 1 Jan 2027 02:46: "make Schakal RCT 8 passengers" (V881)
    'DE GTK Boxer': ('GTK Boxer A2', 7005, 'TEST UK Boxer MIV', 40, 4, {21: 'GMWV'}, {'Weapons': (M2, MK19), 'Armor': (DEFAULT,)}, {MK19: 'GMW 40 mm'}, {}, {'InfantrySlots': 8}),
    'NL CV9035NL': ('CV9035NL', 443, 'BALT CV-9035', 70, 3, {713: 'FNMAGV'}, {}, {}, {}, {}),
    'NL Fennek LVB': ('Fennek LVB', 7012, 'TEST DE Fennek MG3', 50, 3, {}, {'Weapons': (M2,), 'Armor': (DEFAULT,)}, {}, {M2: 0}, {}),
    'DE Skyranger 30': ('Skyranger 30', 20, 'Stryker M-SHORAD', 120, 2, {40: 'KCE', 27: None, 16: 'FLF2'}, {'Weapons': ('Custom_Option_Double_stinger_pod',), 'Armor': (DEFAULT,)},
                        {'Custom_Option_Double_stinger_pod': 'KCE 30 mm, Stinger'}, {'Custom_Option_Double_stinger_pod': 0}, {}),
    'DE RCH 155': ('RCH 155', 452, 'Stryker SPH', 210, 2, {656: 'L52R'}, {'Weapons': ('Custom_Option_HE_rounds',), 'Armor': (DEFAULT,)}, {'Custom_Option_HE_rounds': '155 mm L/52'}, {}, {}),
    'NL Caracal': ('Caracal', 49, 'Flyer GMV', 30, 6, {260: 'GMWV'}, {'Weapons': (M2, 'Custom_Option_MK47_AGL')}, {'Custom_Option_MK47_AGL': 'GMW 40 mm'}, {}, {'InfantrySlots': 4}),
    'NL Kaaiman DXPV': ('Kaaiman DXPV', 467, 'M-ATV', 30, 6, {}, {'Weapons': (M2,), 'Armor': (DEFAULT,)}, {}, {}, {}),
}
SHARED = {'DE MAN HX77': 6}   # the supply truck of the Germany preview: the one kind of unit that may stand in two specs
RIDES = ('DE GTK Boxer', 'NL CV9035NL', 'DE Schakal', 'NL Caracal', 'NL Kaaiman DXPV')   # what the squads of the spec ride in, by seats
# Units that show another unit's model (tools/native-models/native_hook.py MODEL_OF must list the same pairs)
MODEL_OF = {'NL Leopard 2A6MA2': 'DE Leopard 2A6', 'NL Fennek LVB': 'TEST DE Fennek MG3', 'DE Schakal': 'DE Boxer CRV'}


def apply(t, g, ok, rec, dev):
    U, W, A, T, S = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'SpecializationsJson'))

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(SPEC in S and S[SPEC]['Name'] == 'EU Netherlands Germany Marines Preview' and S[SPEC]['CountryId'] == EURO, 'spec 92 made by eurocorp_infantry_1224')
    hook = (Path(__file__).resolve().parents[1] / 'native-models/native_hook.py').read_text()
    ok(all(f"'{k}': '{v}'" in hook for k, v in MODEL_OF.items()), 'native_hook.MODEL_OF lists the three units that show another unit\'s model')
    byname = {u['Name']: i for i, u in U.items() if u}
    on = {}   # weapons per turret
    for r in t['TurretWeaponsJson'].values():
        if r: on.setdefault(r['TurretId'], []).append(r['WeaponId'])
    wnew, anew, tnew = {}, {}, {}

    def weapon(old, key):
        src, hud, fields, _ = NEWW[key]; src = src or old
        if (src, key) not in wnew: wnew[(src, key)] = g.add('WeaponsJson', W[src], {'Name': f"NLDE {hud} ({W[src]['Name'].strip()})", 'HUDName': hud, **fields})
        return wnew[(src, key)]

    def round_(aid, fields):
        if fields is None: return aid
        k = (aid, tuple(sorted(fields.items())))
        if k not in anew: anew[k] = g.add('AmmunitionsJson', A[aid], {'Name': f"NLDE {fields['HUDName']} ({A[aid]['Name'].strip()})", **fields})
        return anew[k]

    def turret(tid, swap):
        """The turret itself when none of its weapons changes, else a copy that carries the new weapons."""
        keys = tuple(sorted((w, swap[w] or '') for w in on.get(tid, ()) if w in swap))
        if not keys: return tid
        if (tid, keys) not in tnew:
            ok(not T[tid].get('ParentTurretId') and not any(x and x.get('ParentTurretId') == tid for x in T.values()), ('turret stands alone', tid))
            new = g.add('TurretsJson', T[tid], {'Name': f"NLDE {T[tid]['Name'].strip()} {'+'.join(NEWW[k][1] if k else 'less' for _, k in keys)}"})
            for r in rows('TurretWeaponsJson', TurretId=tid):
                if r['WeaponId'] in swap and swap[r['WeaponId']] is None: continue
                g.add('TurretWeaponsJson', r, {'TurretId': new, 'WeaponId': weapon(r['WeaponId'], swap[r['WeaponId']]) if r['WeaponId'] in swap else r['WeaponId']})
            tnew[(tid, keys)] = new
        return tnew[(tid, keys)]

    card = rows('SpecializationAvailabilitiesJson', UnitId=byname['DE Leopard 2A6'])[0]
    out = {}
    for name, (hud, parent, pname, cost, cards, swap, keep, rename, price, fields) in UNITS.items():
        ok(U[parent]['Name'].strip() == pname and name not in byname and U[parent]['ContentMembership'] == -1, (name, 'parent of the base game or the mod, no DLC', U[parent]['Name']))
        d = dict(U[parent]); d.pop('Id')
        d.update({'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO, 'ContentMembership': -1, **fields})
        uid = g.add('Units', d)
        for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson'):
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid})
        # which options stay, and with them which turrets
        mods = rows('ModificationsJson', UnitId=parent)
        stay = {}
        for m in mods:
            want = next((v for k, v in keep.items() if k.lower() in m['Name'].lower()), None)
            opts = rows('OptionsJson', ModificationId=m['Id'])
            stay[m['Id']] = [o for o in opts if want is None or o.get('UIName') in want]
            ok(stay[m['Id']] and (want is None or len(stay[m['Id']]) == len(want)), (name, m['Name'], 'the options to keep are there', want))
        named = {o[k] for m in mods for o in rows('OptionsJson', ModificationId=m['Id']) for k in SLOTS if o.get(k)}
        kept = {o[k] for os_ in stay.values() for o in os_ for k in SLOTS if o.get(k)}
        tu = [r for r in rows('TurretUnitsJson', UnitId=parent) if (r['TurretId'] in kept) or (r['TurretId'] not in named and not (keep and on.get(r['TurretId'])))]
        ok(tu, (name, 'keeps a turret'))
        tmap = {}
        for r in tu:
            tmap[r['TurretId']] = turret(r['TurretId'], swap)
            g.add('TurretUnitsJson', r, {'UnitId': uid, 'TurretId': tmap[r['TurretId']]})
        done = set()
        for tid in tmap:
            for w in on.get(tid, ()):
                if w in done: continue
                done.add(w)
                old = rows('WeaponAmmunitionsJson', UnitId=parent, WeaponId=w)
                ok(old, (name, 'the parent has rounds for', W[w]['HUDName']))
                if w not in swap:
                    for r in old: g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
                elif swap[w] is not None:
                    new, rounds = weapon(w, swap[w]), NEWW[swap[w]][3]
                    if rounds is None:
                        for r in old: g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': new})
                    else:
                        for i, (aid, af, q) in enumerate(rounds):
                            ok(aid in A, (name, 'round', aid))
                            g.add('WeaponAmmunitionsJson', old[0], {'UnitId': uid, 'WeaponId': new, 'AmmunitionId': round_(aid, af), 'Quantity': q, 'Order': i})
        nopt = 0
        for m in mods:
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            had = any(o.get('IsDefault') for o in rows('OptionsJson', ModificationId=m['Id']))
            made = []
            again = len(stay[m['Id']]) < len(rows('OptionsJson', ModificationId=m['Id']))   # only some options stay: their Order is counted again from 0, the game takes IsDefault or Order 0 for a fresh card
            for n, o in enumerate(sorted(stay[m['Id']], key=lambda o: o.get('Order') or 0) if again else stay[m['Id']]):
                ui = o.get('UIName')
                made.append(g.add('OptionsJson', o, {'ModificationId': nm, 'UIName': rename.get(ui, ui), 'IsDefault': bool(o.get('IsDefault')), **({'Cost': price[ui]} if ui in price else {}), **({'Order': n} if again else {}),
                                                     **{k: tmap[o[k]] for k in SLOTS if o.get(k)}})); nopt += 1
            if had and not any(t['OptionsJson'][i].get('IsDefault') for i in made): g.put('OptionsJson', made[0], {'IsDefault': True})   # its default option went
        g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid, 'SpecializationId': SPEC, 'MaxAvailabilityXp0': cards})
        byname[name] = uid
        guns = sorted({W[r['WeaponId']]['HUDName'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)})
        mounted = {w for r in rows('TurretUnitsJson', UnitId=uid) for x in rows('TurretWeaponsJson', TurretId=r['TurretId']) for w in [x['WeaponId']]}
        ok(mounted == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}, (name, 'every weapon on a turret has its rounds, and no rounds without a weapon'))
        out[name] = {'unit': uid, 'hud': hud, 'parent': pname, 'cost': cost, 'cards': cards, 'seats': U[uid].get('InfantrySlots') or 0, 'options': nopt, 'weapons': guns}
    ok(not {'Bushmaster II', 'Ksp 58B', 'Mk19 AGL', 'Mk 47 ALGL', 'Javelin', 'Hellfire', 'LEO 105mm'} & {w for n in UNITS if n != 'NL Leopard 2A6MA2' for w in out[n]['weapons']}, 'no weapon under another army\'s name')
    rch = [W[r['WeaponId']] for r in rows('WeaponAmmunitionsJson', UnitId=byname['DE RCH 155'])]
    ok(len(rch) == 2 and all(w['HUDName'] == 'L52 (RCH 155)' and w['CanShootOnTheMove'] for w in rch), 'RCH 155: the 155 mm gun, HE and smoke')
    for name, n in SHARED.items():
        c = rows('SpecializationAvailabilitiesJson', UnitId=byname[name])
        ok(len(c) == 1 and U[byname[name]]['Role'] == 14, (name, 'a supply truck with one card (a release takes it out later: release_content_1128)'))
        g.add('SpecializationAvailabilitiesJson', c[0], {'SpecializationId': SPEC, 'MaxAvailabilityXp0': n})
    # the squads ride what seats them
    ride = rows('TransportAvailabilitiesJson')[0]
    seats = {n: U[byname[n]]['InfantrySlots'] for n in RIDES}
    ok(seats == {'DE GTK Boxer': 8, 'NL CV9035NL': 7, 'DE Schakal': 8, 'NL Caracal': 4, 'NL Kaaiman DXPV': 4}, ('seats', seats))
    squads = {}
    for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC):
        if U[c['UnitId']]['Type'] != 2: continue
        men = len(rows('SquadMembersJson', UnitId=c['UnitId']))
        mine = [n for n in RIDES if seats[n] >= men]
        ok(mine, (U[c['UnitId']]['Name'], men, 'a vehicle of the spec seats the squad'))
        for n in mine: g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': c['Id'], 'UnitId': byname[n]})
        squads[U[c['UnitId']]['Name']] = {'men': men, 'rides': mine}
    ok(len(squads) == 11, ('the eleven squads of eurocorp_infantry_1224 (the M-Squadron since 29 Dec 2026)', sorted(squads)))
    kinds = {}
    for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC): kinds[U[c['UnitId']]['Type']] = kinds.get(U[c['UnitId']]['Type'], 0) + 1
    rec['nlde_marines'] = {'units': out, 'shared': SHARED, 'squads': squads, 'new_weapons': sorted({NEWW[k][1] for _, k in wnew}), 'cards_by_type': kinds, 'model_of': MODEL_OF}
    return {'new_units': len(out), 'cards': sum(kinds.values()), 'by_type': kinds, 'new_weapons': rec['nlde_marines']['new_weapons']}
