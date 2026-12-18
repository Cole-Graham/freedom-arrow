"""ROC aircraft loadouts: fill unused pylon slots with the game's empty pylon (Tim Gery 18 Dec 2026, #roc: "the weapon loadout displayed on the
aircraft's unit panel fails to update after switching loadouts; instead, multiple weapons appear to overlap on the panel").
Cause, read from data: aircraft_loadouts.py and the copies made from it leave a pylon slot at 0 when a package does not use it, while another
package of the same selector fills that slot. Vanilla fills such slots with 'Turret Empty' (160), e.g. the F-16C outer-pylon 2x AIM-9 option
(slots 5/6) and the A-10C 42x Hydra option (slots 9-11). With 0 the slot is not replaced, so the previous package's pylon stays on the panel.
Only ROC planes and helicopters change; only slots that a sibling option fills; no option is added, moved or repriced. Runs after every other ROC
row, so no ROC ID moves; it may add one TurretUnits link to 160 per aircraft (vanilla aircraft carry that link)."""
FIELDS = tuple(f'Turret{i}Id' for i in range(21))
EMPTY = 160
AIRCRAFT = (8, 16)   # Units.Type: helicopter, plane


def apply(t, g, ok, rec):
    U, M, O, T, TU = (t[k] for k in ('Units', 'ModificationsJson', 'OptionsJson', 'TurretsJson', 'TurretUnitsJson'))
    ok(T[EMPTY]['Name'] == 'Turret Empty' and not [r for r in t['TurretWeaponsJson'].values() if r and r['TurretId'] == EMPTY], ('turret 160 is the weaponless empty pylon',))
    air = {i for i, u in U.items() if u and str(u.get('Name', '')).startswith('ROC ') and u.get('Type') in AIRCRAFT}
    out = {}
    for mid, m in sorted(M.items()):
        if not m or m['UnitId'] not in air:continue
        opts = sorted((o for o in O.values() if o and o['ModificationId'] == mid), key=lambda o: o['Id'])
        used = {f for o in opts for f in FIELDS if o.get(f)}
        for o in opts:
            fill = [f for f in FIELDS if f in used and not o.get(f)]
            if not fill:continue
            g.put('OptionsJson', o['Id'], {f: EMPTY for f in fill})
            out.setdefault(U[m['UnitId']]['Name'], {})[o['UIName']] = [int(f[6:-2]) for f in fill]
        if any(EMPTY in (O[o['Id']].get(f) for f in FIELDS) for o in opts) and not [r for r in TU.values() if r and r['UnitId'] == m['UnitId'] and r['TurretId'] == EMPTY]:
            tpl = next(r for r in TU.values() if r and r['TurretId'] == EMPTY)
            g.add('TurretUnitsJson', tpl, {'UnitId': m['UnitId'], 'TurretId': EMPTY, 'Order': 0})
    # Readback: every selector on a ROC aircraft now sets the same slots in all its options.
    for mid, m in M.items():
        if not m or m['UnitId'] not in air:continue
        opts = [o for o in O.values() if o and o['ModificationId'] == mid]
        sets = {tuple(f for f in FIELDS if o.get(f)) for o in opts}
        ok(len(sets) <= 1, ('ROC aircraft options set the same pylon slots', U[m['UnitId']]['Name'], m['UIName'], sets))
        if any(EMPTY in (o.get(f) for f in FIELDS) for o in opts):
            ok(bool([r for r in TU.values() if r and r['UnitId'] == m['UnitId'] and r['TurretId'] == EMPTY]), ('empty pylon linked to the aircraft', m['UnitId']))
    rec['roc_air_empty_pylons_1218'] = out
    return out
