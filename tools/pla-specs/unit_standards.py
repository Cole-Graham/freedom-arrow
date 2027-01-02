"""Freedom Arrow unit standards, enforced on every batch run (Lateralus 26 Nov 2026 17:1x PST, thread 1572962048705429598: "implement the fixes,
and do it in a way that these things are automatically maintained from now on. When Osama is making new units they should use all the mod's design
standards for reloading, etc."). The rules are listed in docs/development/UNIT-STANDARDS.md; each one is a check here or in the module it names.

squad_reload_table(): the disposable-launcher squad rate table (squad-reload.json, read by SquadReload.cs and the unit card), rebuilt from the
current data each build. Before 26 Nov it was carried unchanged from the 0.9.3 base, so 56 squads made later had no entry (they fired at their data
reload) and Ukrainian squad 354 kept 4 carriers in the table with 6 in the data. Rule (mod/squad-rof-contract.json, Lateralus 0.5 dev.35):
squad rate = k x carriers^exponent per minute, reload = 60 x carriers / rate, for every squad and every disposable (type 63, magazine 1) its soldiers
carry.

check(): fails the batch when a squad in a deck breaks a rule:
- a reusable launcher (type 62, magazine 1) with 3+ carriers in one squad: SquadReload.cs fixes the rate only for 1 (10/min) and 2 (15/min);
- one infantry weapon name firing one round name at different damage on different squads in decks (Lateralus 26 Nov: "one name, one set of
  stats"). No exceptions: after the 26 Nov standardisation every deck squad already passes. Squads in no deck are not checked (vanilla keeps
  hidden tier variants there, e.g. Ksp 58B 2.25 on Gelezinis Vilkas 434, M249 Para 2.05/3.1 on 435/437).
The one-round-per-carrier rule for disposables is disposable_launchers_1123.check; weapon rows need ammo rows: weapon_coverage_check."""
import collections
import json
from pathlib import Path

CONTRACT = Path(__file__).resolve().parents[2] / 'mod/squad-rof-contract.json'
REUSABLE_TYPE, REUSABLE_RATES = 62, (1, 2)


def _live(t, tab):
    return [r for r in t[tab].values() if r]


def _carriers(t):
    c = collections.Counter()
    for m in _live(t, 'SquadMembersJson'):
        for k in ('PrimaryWeaponId', 'SpecialWeaponId'):
            if m.get(k):
                c[(m['UnitId'], m[k])] += 1
    return c


def deck_units(t):
    """Cards in a specialization shown in the hangar, their transports and the units their loadout options swap in (same rule as the DPM site)."""
    hangar = {s['Id'] for s in _live(t, 'SpecializationsJson') if s.get('ShowInHangar')}
    units, cards = set(), set()
    for r in _live(t, 'SpecializationAvailabilitiesJson'):
        if r['SpecializationId'] in hangar:
            units.add(r['UnitId']); cards.add(r['Id'])
    for r in _live(t, 'TransportAvailabilitiesJson'):
        if r.get('SpecializationAvailabilityId') in cards:
            units.add(r['UnitId'])
    mods = {m['Id']: m['UnitId'] for m in _live(t, 'ModificationsJson')}
    for o in _live(t, 'OptionsJson'):
        if o.get('ReplaceUnitId') and mods.get(o.get('ModificationId')) in units:
            units.add(o['ReplaceUnitId'])
    return units


def squad_reload_table(t):
    sr = json.loads(CONTRACT.read_text())
    W, table = t['WeaponsJson'], {}
    for (u, w), n in sorted(_carriers(t).items()):
        if W.get(w) and W[w]['Type'] == sr['disposable_type'] and W[w]['MagazineSize'] == 1:
            rate = sr['k'] * n ** sr['exponent']
            table[f'{u}:{w}'] = {'carriers': n, 'rate': round(rate, 3), 'reload': round(60 * n / rate, 3)}
    return {'k': sr['k'], 'exponent': sr['exponent'], 'disposableType': sr['disposable_type'], 'squads': table}


def check(t, ok, rec):
    W, A, U = t['WeaponsJson'], t['AmmunitionsJson'], t['Units']
    car, deck = _carriers(t), deck_units(t)
    bad = [(u, U[u]['HUDName'], W[w]['HUDName'], n) for (u, w), n in car.items()
           if u in deck and W.get(w) and W[w]['Type'] == REUSABLE_TYPE and W[w]['MagazineSize'] == 1 and n not in REUSABLE_RATES]
    ok(not bad, ('reusable launcher: 1 or 2 carriers per squad (SquadReload.cs 10/15 per minute)', bad))
    dmg = collections.defaultdict(set)
    for r in _live(t, 'WeaponAmmunitionsJson'):
        if r['UnitId'] in deck and car.get((r['UnitId'], r['WeaponId'])):
            dmg[(W[r['WeaponId']]['HUDName'], A[r['AmmunitionId']].get('HUDName'))].add(A[r['AmmunitionId']]['Damage'])
    tiered = {k: sorted(v) for k, v in dmg.items() if len(v) > 1}
    ok(not tiered, ('infantry weapon: one name, one damage on every squad in a deck', tiered))
    table = squad_reload_table(t)
    rec['unit_standards'] = {'deck_units': len(deck), 'disposable_squad_rates': len(table['squads']), 'tiered': tiered}
    return table


# One unit, one spec (Osama 25 Dec 2026 18:56 PST: "we have so many shared units between SAS And the UK Mech spec, we never share unless its a logistic truck").
TRUCK = 14   # Units.Role of a supply truck
# Shared units the check found on its first day outside the United Kingdom: the base game's own and older ones. He has not said yet what happens to them; nothing may join this list
FOUND_1225 = frozenset((
    '2S19M1 Msta-S', 'Hawkeye MWS', 'M109A6 Paladin', 'SLAMRAAM', 'TOW-2A',                                                                          # the base game's
    'FA Razvedka', 'FA Scouts', 'FA Ka-60 Razvedchik', 'FA Mi-8AMTSh Razvedchik', 'FA OH-58D Recon',                                                  # recon, Russia and USA
    'PLA Z-11WB', 'PLA Catalogue Z-8L', 'PLA SF Z-20', 'PLA Z-20S', 'PLA PLAGF Z-20', 'PLA Z-20T', 'PLA Mengshi Recon', 'PLA Z-18'))                   # China


def one_spec(t, ok, rec):
    """No unit has a card in two specs of its country, except a supply truck, and no squad rides a vehicle whose card stands in another spec only. On the final tables."""
    U, S, specs = t['Units'], t['SpecializationsJson'], {}
    for r in _live(t, 'SpecializationAvailabilitiesJson'): specs.setdefault(r['UnitId'], set()).add(r['SpecializationId'])
    shared = {U[u]['Name']: sorted(s) for u, s in specs.items() if U[u]['Role'] != TRUCK and any(a != b and S[a]['CountryId'] == S[b]['CountryId'] for a in s for b in s)}
    new = {n: s for n, s in sorted(shared.items()) if n not in FOUND_1225}
    ok(not new, ('a unit has a card in two specs; only a supply truck may (docs/development/UNIT-STANDARDS.md, One unit, one spec)', new))
    # A ride without any card is a transport of its squads, as most IFVs and APCs of the base game are; one with a card belongs to the spec of that card (25 Dec: the Special Air Service rode the
    # Mastiff PPV and Land Rover 101 of the Iron Division)
    cards = t['SpecializationAvailabilitiesJson']; lent = {}
    for r in _live(t, 'TransportAvailabilitiesJson'):
        a, u = cards.get(r['SpecializationAvailabilityId']), r.get('UnitId')
        if not a or u not in U or U[u]['Role'] == TRUCK: continue
        home = {s for s in specs.get(u, ()) if S[s]['CountryId'] == S[a['SpecializationId']]['CountryId']}
        if home and a['SpecializationId'] not in home: lent.setdefault(U[u]['Name'], {'card in': sorted(home), 'ridden in': set()})['ridden in'].add(a['SpecializationId'])
    ok(not lent, ('a squad rides a vehicle that has its card in another spec only (docs/development/UNIT-STANDARDS.md, One unit, one spec)', lent))
    rec['one_spec'] = {'waiting for Osama': {n: s for n, s in sorted(shared.items())}}
    return len(shared)


# One main gun per soldier (Lateralus 26 Dec 2026 13:31: "I want to standardize all infantry so individual soldiers are never allowed to have more than 1 small arms weapon").
SMALL_ARMS = {1, 2, 3, 4, 5, 6, 25, 26, 28, 30, 40}   # Weapons.Type: rifles, DMRs, sniper and anti-materiel rifles, SMGs, machine guns, shotguns
MAIN_LAUNCHERS = {'M32 MGL', 'MGL-140', 'RBG-6', 'RG-6 MGL', 'M-25 CDTE', 'MTL-30'}   # magazine-fed: count as a main gun; GM-94, TKB-0257 and ARWEN 37 do not
# Small elite teams whose two-gun men keep both, with half the ammunition for each (infantry_main_guns_1226.py). A new one needs Lateralus or Osama and the half ammunition.
TWO_GUNS = {470: 'Green Berets', 276: 'Pararescue', 527: 'SUV', 137: 'FSB Snaipery', 345: 'FSB Snaipery', 1187: 'Flying Tigers SDU 飞虎队',
            7461: 'Navy SEALs HICAR'}   # dev only; "It's basically going to be a copy of the Para rescue loadout anyways. Just with different rifles" (Osama 1 Jan 2027 17:45, Virgil V1026): laid out as Pararescue, its rounds
HEAVY = {62, 63, 80, 85}   # rocket launchers, anti-tank missiles, MANPADS; the M202 Flash is allowed


def main_guns(t, ok, rec):
    W, U, deck = t['WeaponsJson'], t['Units'], deck_units(t)
    main = lambda i: bool(i) and (W[i]['Type'] in SMALL_ARMS or W[i]['HUDName'].strip() in MAIN_LAUNCHERS)
    squads = collections.defaultdict(list)
    for m in _live(t, 'SquadMembersJson'):
        if m['UnitId'] in deck:
            squads[m['UnitId']].append(m)
    two = {u: sum(main(m['PrimaryWeaponId']) and main(m.get('SpecialWeaponId')) for m in ms) for u, ms in squads.items()}
    bad = [(u, U[u]['HUDName'], n) for u, n in two.items() if n and u not in TWO_GUNS]
    ok(not bad, ('one main gun per soldier (docs/development/UNIT-STANDARDS.md)', bad))
    heavy = [(u, U[u]['HUDName']) for u in TWO_GUNS if u in squads and (len(squads[u]) > 6 or any(
        W[m[k]]['Type'] in HEAVY and W[m[k]]['HUDName'].strip() != 'M202 Flash' for m in squads[u] for k in ('PrimaryWeaponId', 'SpecialWeaponId') if m.get(k)))]
    ok(not heavy, ('two-gun team: 6 men or less, no MANPADS or anti-tank launcher', heavy))
    rec['main_guns'] = {U[u]['HUDName'].strip() + f' {u}': n for u, n in two.items() if n}
    return rec['main_guns']


# No unit is stealthier than 3 on its card (Lateralus 28 Dec 2026, #Website: "add a build check for stealth values that are too high, we would never use anything higher than 3 stealth").
MAX_STEALTH = 3


def max_stealth(t, ok):
    """Every unit, planes and dev-only units included, and every loadout option that changes stealth. The tables hold 1 / card value; the game's own 3 is 0.333. 0 = no value of its own."""
    high = {(r.get('HUDName') or r.get('Name') or r.get('UIName'), i, k): round(1 / r[k], 2) for tab, keys in (('Units', ('Stealth', 'CurrentStealth')), ('OptionsJson', ('StealthOverride',)))
            for i, r in t[tab].items() if r for k in keys if (r.get(k) or 0) > 0 and round(1 / r[k], 2) > MAX_STEALTH}
    ok(not high, (f'stealth above {MAX_STEALTH}: no unit or loadout may have it (docs/development/UNIT-STANDARDS.md, Stealth)', high))
    return max(1 / u['Stealth'] for u in t['Units'].values() if u and (u.get('Stealth') or 0) > 0)


def default_options(t, ok):
    """Every category of a unit has an option the game can give a fresh card: one marked IsDefault, or one with Order 0 (UnitsCache.GetDefaultOptions, build 27569374). Without it the card has nothing there, no gun for a weapon category.
    Virgil, V209 of 28 Dec 2026: NL Fennek LVB kept only the second option of the copied Fennek card, Order 1."""
    left = {}
    for o in t['OptionsJson'].values():
        if o: left.setdefault(o['ModificationId'], []).append(o)
    units = {u: r for u, r in t['Units'].items() if r}
    mods = [(i, m) for i, m in t['ModificationsJson'].items() if m and m['UnitId'] in units and left.get(i)]
    bad = {(units[m['UnitId']]['Name'].strip(), m['Name']): [(o['Id'], o.get('Order')) for o in left[i]] for i, m in mods if not any(o.get('IsDefault') or not o.get('Order') for o in left[i])}
    ok(not bad, ('a loadout category without a standard option: a fresh card gets nothing there. Mark one IsDefault or give it Order 0', bad))
    return len(mods)


"""Osama 28 Dec 2026, 21:46 PST: "SEAD MISSILES ARE ALL HARM STAT COPIES", "THEY ALL FOLLOW HARM stats". Seeker 200 = homes on a radar. The European missiles had the base game's 4,000 m: the range rework of
3 Dec (lateralus/range_rework_1203.py, HARM 4,000 -> 4,400) names its rows one by one, and they were made after it."""
HARM, ARM, OWN = 298, 200, ('Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName', 'FXPreset', 'AudioPreset')
SEAD_EXCEPT = {271: 'Kh-31P, base game', 301: 'AGM-122 Sidearm, base game', 2016701: 'PLA Kh-31P, a copy of 271; Osama decides', 2016729: 'PLA YJ-91, a copy of 271; Osama decides'}
SEAD_COPIES = ('AGM-88E AARGM', 'ALARM', 'AGM-88G AARGM-ER', 'RJ10', 'ARMAT')


def sead_apply(t, g, ok, rec):
    A = t['AmmunitionsJson']; out = {}
    for hud in SEAD_COPIES:
        ids = [i for i, r in A.items() if r and r['HUDName'] == hud and r.get('Seeker') == ARM]; ok(len(ids) == 1, (hud, 'one missile', ids)); d = {k: v for k, v in A[HARM].items() if k not in OWN and A[ids[0]].get(k) != v}
        out[hud] = {k: [A[ids[0]].get(k), v] for k, v in d.items()}
        if d: g.put('AmmunitionsJson', ids[0], d)
    rec['sead_harm_1228'] = out; return out


def sead(t, ok):
    """Every anti-radar missile a plane carries has the HARM's numbers; name, picture, model, sound and effect are its own."""
    A, planes = t['AmmunitionsJson'], {i for i, u in t['Units'].items() if u and u.get('Type') == 16}; ids = {r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in planes and A[r['AmmunitionId']].get('Seeker') == ARM}
    bad = {A[i]['HUDName']: {k: (A[i].get(k), v) for k, v in A[HARM].items() if k not in OWN and A[i].get(k) != v} for i in ids if i not in SEAD_EXCEPT}; bad = {k: v for k, v in bad.items() if v}
    ok(not bad, ('an anti-radar missile of a plane that is not a copy of the AGM-88 HARM (docs/development/UNIT-STANDARDS.md, Aircraft)', bad)); return len(ids)
