"""CM-32 and CM-33 stations on the M1296 Dragoon turret (Tim Gery 10 Dec 2026 21:0x #roc: "modify the turrets of the CM33 and CM32 to use the
M1296's turret as a base", then "go CM-32 and CM-33").
The turret row's ModelFileName picks the stand-in turret prefab on US_STRYKER_ICV: the M2 and Mk19 stations have one weapon point, so the T74
was on a ' [shared mount]' row (SharedMount.cs copies the main gun's point). The Dragoon prefab (vanilla turret 29) has two points: the main gun
and the coax. Each card's own station row gets the Dragoon prefab and loses the tag, so the M2 / T91 fires from point 0 and the T74 from the
Dragoon's coax point 1. Guns, orders, priorities, turn speed and arcs stay. The CM-32 / CM-33 models are static meshes, so the hidden prefab
does not move them. The points are the Dragoon's, not the visible station guns'. Not yet tested in game."""
DRAGOON, TAG = 29, ' [shared mount]'
CARDS = {'ROC CM-32': 'M2 Browning', 'ROC CM-33': 'T91 40mm AGL'}


def apply(t, g, ok, rec):
    T, TW, W = t['TurretsJson'], t['TurretWeaponsJson'], t['WeaponsJson']
    prefab = T[DRAGOON]['ModelFileName']
    ok(prefab == 'US_Stryker_ICV/US_STRYKER_Dragoon', ('Dragoon turret prefab', prefab))
    out = {}
    for card, main in CARDS.items():
        uid = rec['roc']['cards'][card]['unit']
        mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == uid}
        tids = {r['TurretId'] for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == uid}
        tids |= {o.get(f'Turret{i}Id') for o in t['OptionsJson'].values() if o and o.get('ModificationId') in mods for i in range(21)} - {None, 0}
        st = [i for i in sorted(tids) if (T[i].get('Name') or '').endswith(TAG)]
        ok(len(st) == 1, (card, 'one shared-mount station', st)); tid = st[0]
        users = {r['UnitId'] for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == tid}
        ok(users == {uid}, (card, 'station row is the card own', users))
        guns = [(W[r['WeaponId']]['HUDName'].strip(), r['Order'], r['WeaponPriority']) for r in sorted((r for r in TW.values() if r and r['TurretId'] == tid), key=lambda r: r['WeaponPriority'])]
        ok([x[0] for x in guns] == [main, 'T74'] and [x[1] for x in guns] == [0, 0] and [x[2] for x in guns] == [0, 1], (card, 'station guns', guns))
        before = T[tid]['ModelFileName']
        g.put('TurretsJson', tid, {'ModelFileName': prefab, 'Name': T[tid]['Name'][:-len(TAG)] + ' [Dragoon]'})
        ok(T[tid]['ModelFileName'] == prefab and not T[tid]['Name'].endswith(TAG), (card, 'readback Dragoon station', T[tid]))
        out[card] = {'turret': tid, 'prefab': (before, prefab), 'name': T[tid]['Name'], 'guns': guns}
    rec['roc']['cm32_cm33_dragoon_1210'] = out
    return out
