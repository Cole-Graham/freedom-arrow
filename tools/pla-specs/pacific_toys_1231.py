"""Prototypes and special versions for Korea Marines and the Japanese special forces spec, dev builds only. Osama 31 Dec 2026: 22:17 "we need some more hypothetical weapons from them", 22:25 "There should be a K-2 and a K-2 PIP,
they're the same model", 22:27 "the armored spec is whatever basic units is fine, but marines and Japan SF they need all the hypotheical shit and cool toys"; choices and prices Virgil V812 to V814.
Every card is a copy of one finished row (pacific_union_1230.vehicles, so after every section that tunes its source); what differs stands here and nowhere else.
- K2 PIP: the K2 with one hard-kill system, row 82 (Iron Fist / Trophy / Arena of the base game all have its numbers: 2 shots, 10 s between shots; the real KAPS has four interceptors). 255 + 70, what the Trophy option costs on an Abrams. 1 card, in the armored spec (Osama 1 Jan 2027 02:11: "K-2 pip obviously is in the korean armored", Virgil V859).
- F-35A (ROKAF): no card any more (Osama 1 Jan 2027 02:11: "remove the F-35A from Korea marines"); the row stays.
- KF-21 Block 2: the Marines' "Block 1" card, renamed only; it has the F-16V's ground loads. KF-21 Boramae in the armored spec stays.
- KF-21EJ: the EA-18G's rows on the KF-21. Hornet and F-16 number their weapon points differently, so its wing tip Sidewinders go to points 7 and 8 and the fuselage missiles to 5 and 6 (outer pylons). The jammer pods are the tank-shaped
  pylon item the EA-18G shows.
- KF-21EX: the F-35A's rows with its two bays. It waits until a native set has a model of this name: the same body with points 1 to 4 inside the belly, 0.28 m left and right of the middle, 2.0 m up, 0.7 m behind the origin (MOUNTS in tools/native-models/mkset.py); on the plain KF-21 the bombs would hang under the wings. Keep WAITS the last units made in the 'pacific' block: a card that comes later must not move the numbers of the others.
- Chu-MPM (HMV): the Baltic Humvee with Spike LR under the Japanese name. F-35B (JASDF): its card comes back from the hidden units.
- F-15J: one more choice, two JASSM on the inner wing points in place of the tanks (the F-15EX's option: 130 points, its mobility is that of "internal fuel only").
Icons: each has a file of its own (V814, 3), so that a new picture for one card never changes another; the picture in it is still the base game's stand-in."""
from pathlib import Path
import pacific_union_1230 as PU
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'
M, S = PU.MARINES, PU.SOG
TOYS = {   # internal name: (card name, the unit it copies, spec, cards)
    'KR K2 PIP': ('K2 PIP', 'K2 Black Panther', PU.ARMORED, 1), 'KR KF-21EJ': ('KF-21EJ', 'FA EA-18G Growler', M, 2), 'JP HMV Chu-MPM': ('Chu-MPM (HMV)', 'BALT Humvee', S, 4),
}
WAITS = {'KR KF-21EX': ('KF-21EX', 'F-35A', M, 2)}   # until the newest native set has its model
NAMES = {*TOYS, *WAITS}
ICON = {'KR K2 PIP': 'FA_PLA_VEH_KR_K2PIP', 'KR KF-21EJ': 'FA_PLA_VEH_KR_KF21EJ', 'KR KF-21EX': 'FA_PLA_VEH_KR_KF21EX', 'JP HMV Chu-MPM': 'FA_PLA_VEH_JP_CHUMPM'}
KF21, FIRST, MODEL = 'KF-21 Block 1', 'KF-21 Block 2', ('ModelFileName', 'PortraitFileName', 'AudioPreset', 'Length', 'Width', 'Height')
APS, JASSM, SPIKE = 82, 568, 716
KEEP = {'JP HMV Chu-MPM': {'Custom_Slot_Weapon_package': ('Spike',)}}


def apply(t, g, ok, rec, dev, heli):
    if not dev: return 'dev builds only'
    import osama_looks_1230
    U, W, A, O, T, AB = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'OptionsJson', 'TurretsJson', 'AbilitiesJson')); rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): l = [i for i, u in U.items() if u and (u.get('Name') or '').strip() == n]; ok(len(l) == 1, (n, 'one unit', l)); return l[0]
    def options(u): return [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
    def icon(n):
        ok(all((ICONS / f'{ICON[n]}{x}.png').is_file() for x in ('', '_OUTLINE')), (n, 'an icon file of its own', ICON[n])); return ICON[n]
    PU.KEEP.update(KEEP); ready = set(WAITS) <= osama_looks_1230.native(); made = PU.vehicles(t, g, ok, rec, dev, heli, {**TOYS, **(WAITS if ready else {})}); out = {'cards': made, 'waits for a native model': [] if ready else sorted(WAITS)}
    # K2 PIP
    k2, pip = unit('K2 Black Panther'), unit('KR K2 PIP'); own = rows('UnitAbilitiesJson', UnitId=pip); ok(len(own) == 1 and not options(k2), ('K2: one ability row, no loadouts', own)); a = AB[own[0]['AbilityId']]; aps = {k: v for k, v in AB[APS].items() if 'APS' in k}
    ok(AB[APS]['IsAPS'] and not a.get('IsAPS') and (aps['APSQuantity'], aps['APSCooldown']) == (2, 10.0) and all(r['APSQuantity'] == 2 and r['APSCooldown'] == 10.0 for r in (AB[i] for i in (2, 13, 14, 15, 93))), ('every hard-kill row of the base game: 2 shots, 10 s', aps))
    price = [o['Cost'] for o in O.values() if o and o.get('Ability1Id') == APS and o['UIName'] == 'Custom_Option_Trophy_APS' and (t['ModificationsJson'].get(o['ModificationId']) or {}).get('UnitId') == unit('M1A2 SEP v3')]; ok(price == [70], ('Trophy on the M1A2 SEP v3', price))
    want = {**a, **aps}; same = sorted(i for i, r in AB.items() if r and all(r.get(k) == v for k, v in want.items() if k not in ('Id', 'Name')) and all(k in want or not v for k, v in r.items()))   # queued_checks.py: no two rows with the same values (Virgil V820)
    row = same[0] if same else g.add('AbilitiesJson', a, {**aps, 'Name': f"{a['Name']} + {AB[APS]['Name']}"}); out['K2 PIP ability'] = [row, AB[row]['Name'], 'linked' if same else 'new']; g.put('UnitAbilitiesJson', own[0]['Id'], {'AbilityId': row}); g.put('Units', pip, {'Cost': U[k2]['Cost'] + price[0], 'ThumbnailFileName': icon('KR K2 PIP')})
    ok(U[pip]['Cost'] == 325 and {k for k in U[k2] if U[k2][k] != U[pip].get(k)} <= {'Id', 'Name', 'HUDName', 'Cost', 'ThumbnailFileName'}, 'K2 PIP = the K2 but for name, price, icon and the hard-kill system')
    # KF-21
    kf = unit(KF21); g.put('Units', kf, {'HUDName': FIRST}); ok(unit('KF-21 Boramae') and not any(u and u['HUDName'] == KF21 for u in U.values()), 'Block 2 on the Marines card only')
    ej = unit('KR KF-21EJ'); g.put('Units', ej, {**{k: U[kf][k] for k in MODEL}, 'ThumbnailFileName': icon('KR KF-21EJ')}); n = 0
    for o in options(ej):
        v = {k: o.get(k) for k in ('Turret5Id', 'Turret6Id', 'Turret7Id', 'Turret8Id')}
        if any(v.values()): g.put('OptionsJson', o['Id'], {'Turret7Id': v['Turret5Id'], 'Turret8Id': v['Turret6Id'], 'Turret5Id': v['Turret7Id'], 'Turret6Id': v['Turret8Id']}); n += 1
    ok(n == 3 and all('Wingtip' in T[o['Turret7Id']]['Name'] for o in options(ej) if o.get('Turret7Id')) and U[ej]['Cost'] == 220, ('KF-21EJ: wing tip missiles on points 7 and 8', n))
    if ready:
        ex = unit('KR KF-21EX'); g.put('Units', ex, {**{k: U[kf][k] for k in MODEL}, 'ThumbnailFileName': icon('KR KF-21EX')}); ok(U[ex]['Stealth'] == .5 and U[ex]['Cost'] == 265 and max(int(k[6:-2]) for o in options(ex) for k, v in o.items() if k.startswith('Turret') and v) <= 4, 'KF-21EX: points 1 to 4 only, all inside')
    # Chu-MPM on the HMV: the Spike LR's numbers under its own name
    h = unit('JP HMV Chu-MPM'); (o,) = options(h); mount = o['Turret0Id']; (tw,) = rows('TurretWeaponsJson', TurretId=mount); (wa,) = rows('WeaponAmmunitionsJson', UnitId=h); ok(tw['WeaponId'] == wa['WeaponId'] == SPIKE and wa['Quantity'] == 6, ('the Baltic Humvee with Spike LR, 6 missiles', tw, wa))
    w = g.add('WeaponsJson', W[SPIKE], {'Name': 'PU Chu-MPM', 'HUDName': 'Chu-MPM'}); m = g.add('AmmunitionsJson', A[wa['AmmunitionId']], {'Name': 'PU Chu-MPM missile', 'HUDName': 'Chu-MPM'}); new = g.add('TurretsJson', T[mount], {'Name': 'MainTurret HMV Chu-MPM', 'IsDefault': True}); g.add('TurretWeaponsJson', tw, {'TurretId': new, 'WeaponId': w})
    for r in rows('TurretUnitsJson', UnitId=h, TurretId=mount): g.put('TurretUnitsJson', r['Id'], {'TurretId': new})
    g.put('OptionsJson', o['Id'], {'Turret0Id': new, 'UIName': 'Chu-MPM', 'IsDefault': True}); g.put('WeaponAmmunitionsJson', wa['Id'], {'WeaponId': w, 'AmmunitionId': m}); hmv = U[unit('JP HMV')]; g.put('Units', h, {'ModelFileName': hmv['ModelFileName'], 'ThumbnailFileName': icon('JP HMV Chu-MPM')}); ok(U[h]['Cost'] == 35, 'the Baltic Humvee: 35 points')
    # F-35B (JASDF)
    b = unit('F-35B (JASDF)'); (c,) = rows('SpecializationAvailabilitiesJson', UnitId=b); g.put('SpecializationAvailabilitiesJson', c['Id'], {'SpecializationId': S}); g.put('Units', b, {'CountryId': PU.COUNTRY, 'DisplayInArmory': True}); ok(U[b]['Cost'] == 265 and c['MaxAvailabilityXp0'] == 2, 'F-35B (JASDF): 265, 2 cards')
    # F-15J with two JASSM
    j, e = unit('JP F-15J'), unit('F-15EX Eagle II'); (src,) = [o for o in options(e) if o['Name'] == 'InnerPylons F15EX 2xJASSM']; slot, = [m for m in rows('ModificationsJson', UnitId=j) if m['UIName'] == 'Custom_Slot_Fuel']; fuel = rows('OptionsJson', ModificationId=slot['Id'])
    (dry,) = [o for o in fuel if o['UIName'] == 'Custom_Option_Internal_fuel_only']; (tanks,) = [o for o in fuel if o['UIName'] == 'Custom_Option_2xFuel']; ok(src['Cost'] == 130 and (src['Turret9Id'], src['Turret10Id']) == (JASSM, JASSM) and tanks['Turret9Id'] and tanks['Turret10Id'] and not dry['IsDefault'], 'JASSM sits on points 9 and 10, where the tanks hang')
    g.add('OptionsJson', dry, {'Name': 'Fuselage F15J 2xJASSM', 'UIName': src['UIName'], 'Cost': src['Cost'], 'OptionPicture': src.get('OptionPicture'), 'Turret9Id': JASSM, 'Turret10Id': JASSM, 'Order': max(o['Order'] for o in fuel) + 1, 'IsDefault': False})
    link, = rows('TurretUnitsJson', UnitId=e, TurretId=JASSM); g.add('TurretUnitsJson', link, {'UnitId': j}); (r,) = [r for r in rows('WeaponAmmunitionsJson', UnitId=e) if r['WeaponId'] == rows('TurretWeaponsJson', TurretId=JASSM)[0]['WeaponId']]; g.add('WeaponAmmunitionsJson', r, {'UnitId': j})
    a = unit('KR F-35A'); (c,) = rows('SpecializationAvailabilitiesJson', UnitId=a); ok(c['SpecializationId'] == M, 'F-35A (ROKAF): in the Marines only'); g.remove('SpecializationAvailabilitiesJson', c['Id']); g.put('Units', a, {'DisplayInArmory': False})
    rec['pacific_toys_1231'] = out; return out
