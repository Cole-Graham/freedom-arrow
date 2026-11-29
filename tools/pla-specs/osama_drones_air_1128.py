"""Stealth drones, S-70 tab, J-50 speed, FH-97A / XQ-58A CAP loadouts (Osama 28 Nov 2026 22:3x PST, thread 1567745029781454889:
"X-47B, XQ-58A, FH-97A 2.2 stealth, S-70 moved to air tab and 2.2 stealth, MD-22", "J-50 810 speed", "FH-97A remove HEAVY CAP loadout (with
PL-16s) and make the PL-15 the HEAVY CAP", "XQ-58A HEAVY CAP removed, light cap with 4x AIM-260 JATM is the new Heavy CAP").
- Card stealth 2.0 -> 2.2 (raw Stealth / CurrentStealth 0.5 -> 0.4545, the J-50's value; card = 1 / raw): X-47B 969, XQ-58A 1307, FH-97A 1253,
  S-70 Okhotnik 633, MD-22 976.
- S-70 Okhotnik: CategoryType 0 (recon tab) -> 6 (air tab).
- J-50: its own mobility row 3000002 MaxSpeedRoad 900 -> 810.
- FH-97A: option 'Heavy CAP (PL-16)' (31034, 2x3 PL-16) removed; 'Light CAP (PL-15)' (31030, 2x2 PL-15, +70) renamed 'Heavy CAP (PL-15)'.
- XQ-58A: option 'Heavy CAP (3x AIM-260 JATM)' (31266) removed; 'Light CAP (2x AIM-260 JATM)' (31263, two bays x 2 = 4 AIM-260, +70) renamed
  'Heavy CAP (4x AIM-260 JATM)'. Option prices unchanged. The MD-22 20% size cut is a model change (model-rework-096/stage.py, scale 3.0 -> 2.4).
Runs at the end."""
DRONES = {969: 'X-47B', 1307: 'XQ-58A Valkyrie', 1253: 'FH-97A', 633: 'S-70 Okhotnik', 976: 'MD-22'}
S70, J50, J50_MOB = 633, 944, 3000002
RAW = 0.4545
REMOVE = {1253: (31034, 'Heavy CAP (PL-16)'), 1307: (31266, 'Heavy CAP (3x AIM-260 JATM)')}
RENAME = {1253: (31030, 'Light CAP (PL-15)', 'Heavy CAP (PL-15)'), 1307: (31263, 'Light CAP (2x AIM-260 JATM)', 'Heavy CAP (4x AIM-260 JATM)')}


def apply(t, g, ok, rec):
    U, MO, UP, O, M = t['Units'], t['MobilityJson'], t['UnitPropulsionsJson'], t['OptionsJson'], t['ModificationsJson']
    for i, h in DRONES.items():
        ok(U[i]['HUDName'] == h and U[i]['Type'] == 16 and U[i]['Stealth'] == U[i]['CurrentStealth'] == 0.5, (i, h, 'plane at raw 0.5', U[i].get('Stealth')))
        g.put('Units', i, {'Stealth': RAW, 'CurrentStealth': RAW})
    ok(U[J50]['Stealth'] == RAW, 'J-50 raw 0.4545 = card 2.2')
    ok(U[S70]['CategoryType'] == 0, 'S-70 in the recon tab');g.put('Units', S70, {'CategoryType': 6})
    ok([r['UnitId'] for r in UP.values() if r and r['MobilityId'] == J50_MOB] == [J50] and MO[J50_MOB]['MaxSpeedRoad'] == 900.0, 'J-50 own mobility row at 900')
    g.put('MobilityJson', J50_MOB, {'MaxSpeedRoad': 810.0})
    out = {}
    for u in (1253, 1307):
        (rid, rname), (nid, old, new) = REMOVE[u], RENAME[u]
        mods = [m['Id'] for m in M.values() if m and m.get('UnitId') == u]
        ok(O[rid]['UIName'] == rname and O[nid]['UIName'] == old and O[rid]['ModificationId'] in mods and O[nid]['ModificationId'] in mods and not O[rid].get('IsDefault'), (u, 'CAP options'))
        g.remove('OptionsJson', rid);g.put('OptionsJson', nid, {'UIName': new})
        opts = sorted((o for o in O.values() if o and o['ModificationId'] in mods), key=lambda o: o['Order'])
        ok(sum(1 for o in opts if o['UIName'].startswith('Heavy CAP')) == 1 and sum(1 for o in opts if o.get('IsDefault')) == 1, (u, 'one Heavy CAP, one default'))
        out[DRONES[u]] = [(o['UIName'], o['Cost']) for o in opts]
    rec['osama_drones_air_1128'] = {'stealth_card': [2.0, 2.2], 'units': list(DRONES.values()), 's70_tab': [0, 6], 'j50_speed': [900, 810], 'loadouts': out}
    print('DRONES AIR', rec['osama_drones_air_1128'])
