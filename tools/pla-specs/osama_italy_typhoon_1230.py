"""Two Typhoons for Italy (Osama 30 Dec 2026 03:1x: "Italians should get 2 Typhoon variants"; Virgil V445). Spec 90, dev only.
- 'IT Typhoon T1' (F-2000A Typhoon T1): every number of the UK Typhoon F2, 130 points, two cards; air-to-air loads only.
- 'IT Typhoon T3' (F-2000A Typhoon T3): every number of the UK Typhoon FGR4, 160 points, two cards.
Cards of their own, so that no unit is in two specs. The loads are Italy's own in the CMO database (DB3K_519): aircraft 437 (F-2000A, 2007) and 3228 (F-2000A, 2021, with the Meteor); its loadout
number stands beside each. CMO gives the 2021 aircraft no AMRAAM: from then on the Meteor flies beside the IRIS-T. Left out: the GBU-16 (17293), here the same numbers and price as the GBU-48; the Opher
(no weapon in the game to copy); the short-range loads with twelve Mk.82 or six Mk.83 (17296, 17298: the same with more bombs). No anti-radar load: CMO has none.
Weapons: rows that are there (the mod's copies for the other European planes, else the base game's own pylons). One new row: a pylon for the IRIS-T under the wing, the base game's Sidewinder pylon with
the IRIS-T of the wingtip. Prices by the table of euro_packages_1225 (a pair of Meteor 60, a pair of IRIS-T 25, Storm Shadow as the FGR4's); eight 500 lb bombs 40, at the 5 a bomb of that table.
Model: the Eurofighter we have, in the Italian sheet of its seller's pack (37th Wing, 37-12; the seller calls that file RAF, so the paint's key is 'RAF'): tools/native-models/native_hook.py MODEL_OF, PAINT_FIRST. Nothing here has been seen in the game."""
import osama_mars_1228
from euro_packages_1225 import EMPTY, F16, FIELDS, GAME, PRICE
SPEC, PACKAGE = 90, 'Custom_Slot_Weapon_package'
# pylon: (turret's name, weapon family of the price table)
PYLON = {'tip': ('EU PylonTurret AIM9 Wingtip IRIS-T', 'ir'), 'iris': ('EU PylonTurret AIM9 x1 IRIS-T', 'ir'), 'amraam': ('PylonTurret AMRAAM x1', 'amraam'), 'meteor': ('UK PylonTurret AMRAAM x1 Meteor', 'meteor'),
         'gbu49': ('EU PylonTurret GBU54 x1 GBU-49', 'lgb500'), 'gbu48': ('EU PylonTurret GBU55 x1 GBU-48', 'lgb1000'), 'storm': ('UK PylonTurret JSM Storm Shadow', 'jassm'),
         'mk82': ('PylonTurret MK82 x2', 'bomb500'), 'mk83': ('PylonTurret Mk83 x1', 'bomb1000')}
PRICES = {**PRICE, 'bomb500': {**PRICE['bomb500'], 8: 40}}
# card: (HUDName, the British card, packages: (name, picture, CMO loadout, {place on the F-16 body: pylon}, price))
CARDS = {
    'IT Typhoon T1': ('F-2000A Typhoon T1', 'UK Typhoon F2', [
        ('Light CAP (AIM-120)', 'AMRAAM_MISSILE', 3778, {'tip': 'tip', 'out': 'amraam', 'mid': 'amraam'}, 95),
        ('Heavy CAP (AIM-120)', 'AMRAAM_MISSILE', 3779, {'tip': 'tip', 'out': 'amraam', 'mid': 'amraam', 'in': 'amraam'}, 130),
        ('Heavy CAP (AIM-120, IRIS-T)', 'AMRAAM_MISSILE', 13969, {'tip': 'tip', 'out': 'iris', 'mid': 'amraam', 'in': 'amraam'}, 110)]),
    'IT Typhoon T3': ('F-2000A Typhoon T3', 'UK Typhoon FGR4', [
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', 17291, {'tip': 'tip', 'out': 'meteor', 'mid': 'meteor', 'in': 'meteor'}, 205),
        ('Light CAP (Meteor)', 'AMRAAM_MISSILE', 17292, {'tip': 'tip', 'out': 'meteor', 'mid': 'meteor'}, 145),
        ('Heavy CAP (Meteor, IRIS-T)', 'AMRAAM_MISSILE', 17290, {'tip': 'tip', 'out': 'iris', 'mid': 'meteor', 'in': 'meteor'}, 160),
        ('Light strike (GBU-49)', 'GBU54', 31011, {'tip': 'tip', 'mid': 'gbu49', 'in': 'gbu49'}, 65),
        ('Heavy strike (GBU-48)', 'GBU55', 17294, {'tip': 'tip', 'out': 'meteor', 'in': 'gbu48'}, 115),
        ('Light strike (Mk.82 500lb)', 'MK82_BOMB', 17295, {'tip': 'tip', 'out': 'meteor', 'mid': 'mk82', 'in': 'mk82'}, 125),
        ('Heavy strike (Mk.83 1000lb)', 'MK83_BOMB', 17297, {'tip': 'tip', 'out': 'meteor', 'mid': 'mk83', 'in': 'mk83'}, 125),
        ('Standoff strike (Storm Shadow)', 'JSM', 19043, {'tip': 'tip', 'out': 'meteor', 'in': 'storm'}, 215)]),
}
BANNED = {'ASRAAM', 'ALARM', 'SPEAR 3', 'Brimstone 3', 'Paveway IV'}   # British weapons, and the radar killer nobody ordered


def apply(t, g, ok, rec):
    U, W, A, T = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson')); out = {}
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name, key='Name'): ids = [i for i, r in t[tab].items() if r and (r.get(key) or '').strip() == name]; ok(len(ids) == 1, (name, 'one row in', tab, ids)); return ids[0]
    weapon = lambda tid: rows('TurretWeaponsJson', TurretId=tid)
    tip, x1 = one('TurretsJson', PYLON['tip'][0]), GAME['aim9'][0]; link, = weapon(tip); ok(T[x1]['Name'].strip() == GAME['aim9'][1], 'the base game\'s Sidewinder pylon under the wing')
    ok({k for k in T[tip] if T[tip][k] != T[x1][k]} == {'Id', 'Name', 'ModelFileName'}, 'the wing pylon of the Sidewinder is the wingtip one with another body')
    wing = g.add('TurretsJson', T[x1], {'Name': PYLON['iris'][0]}); g.add('TurretWeaponsJson', link, {'TurretId': wing})
    load = {}
    for key, (name, family) in PYLON.items():
        tid = one('TurretsJson', name); w, = [r['WeaponId'] for r in weapon(tid)]
        have = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w)}   # none where the last plane that carried it has left: then the round with the weapon's name
        if not have: have = {one('AmmunitionsJson', W[w]['HUDName'], 'HUDName')}
        ok(len(have) == 1, (key, 'one round', have)); load[key] = (tid, w, have.pop(), W[w]['MagazineSize'], family)
    for name, (hud, src, packages) in CARDS.items():
        c = osama_mars_1228.clone(t, g, ok, src, name, hud, SPEC); u, p = c['unit'], one('Units', src)
        slot, = rows('ModificationsJson', UnitId=u); opts = rows('OptionsJson', ModificationId=slot['Id']); ok(slot['UIName'] == PACKAGE, (name, 'one package slot')); like = dict(opts[0])
        hung = {o[k] for o in opts for k in FIELDS if o.get(k)} - {EMPTY}; tu, wa = rows('TurretUnitsJson', UnitId=u)[-1], rows('WeaponAmmunitionsJson', UnitId=u)[-1]
        off = {r['WeaponId'] for x in hung for r in weapon(x)}
        for o in opts: g.remove('OptionsJson', o['Id'])
        for r in rows('TurretUnitsJson', UnitId=u):
            if r['TurretId'] in hung: g.remove('TurretUnitsJson', r['Id'])
        for r in rows('WeaponAmmunitionsJson', UnitId=u):
            if r['WeaponId'] in off: g.remove('WeaponAmmunitionsJson', r['Id'])
        res = {}; on, armed = set(), set()
        for n, (ui, picture, cmo, what, price) in enumerate(packages):
            at, count, named = {i: EMPTY for i in range(1, 10)}, {}, {}
            for place, key in what.items():
                tid, w, a, q, family = load[key]
                if tid not in on: g.add('TurretUnitsJson', tu, {'UnitId': u, 'TurretId': tid}); on.add(tid)
                if w not in armed: g.add('WeaponAmmunitionsJson', wa, {'UnitId': u, 'WeaponId': w, 'AmmunitionId': a, 'Quantity': q}); armed.add(w)
                for i in F16[place]: ok(at[i] == EMPTY, (name, ui, i)); at[i] = tid; count[family] = count.get(family, 0) + q; named[W[w]['HUDName']] = named.get(W[w]['HUDName'], 0) + q
            cost = sum(PRICES[f][q] for f, q in count.items()); ok(cost == price, (name, ui, 'the price of the table', cost, price))
            g.add('OptionsJson', like, {**{k: 0 for k in FIELDS}, **{f'Turret{i}Id': x for i, x in at.items()}, 'ModificationId': slot['Id'], 'Name': f'EU {name} {ui}', 'UIName': ui, 'Cost': cost, 'OptionPicture': picture, 'IsDefault': n == 0, 'Order': n})
            res[ui] = {'cost': cost, 'total': U[u]['Cost'] + cost, 'weapons': named, 'cmo_loadout': cmo}
        mounted = {r['WeaponId'] for x in rows('TurretUnitsJson', UnitId=u) for r in weapon(x['TurretId'])}; rounds = rows('WeaponAmmunitionsJson', UnitId=u)
        ok(mounted == {r['WeaponId'] for r in rounds} and len(rounds) == len(mounted), (name, 'every weapon has its one round')); ok(not {W[w]['HUDName'] for w in mounted} & BANNED, (name, 'no British weapon'))
        same = {k for k in U[p] if U[u][k] != U[p][k]}; ok(same <= {'Id', 'Name', 'HUDName', 'PortraitFileName'}, (name, 'every number of', src, same))
        ok(all(sorted(r[f] for r in rows(tab, UnitId=u)) == sorted(r[f] for r in rows(tab, UnitId=p)) for tab, f in (('UnitArmorsJson', 'ArmorId'), ('UnitPropulsionsJson', 'MobilityId'), ('UnitAbilitiesJson', 'AbilityId'), ('SensorUnitsJson', 'SensorId'))), (name, 'armour, flight, ECM and sensors of', src))
        out[name] = {'unit': u, 'hud': hud, 'copy_of': c['copy_of'], 'cost': U[u]['Cost'], 'cards': c['cards'], 'packages': res}
    rec['osama_italy_typhoon_1230'] = out; return out
