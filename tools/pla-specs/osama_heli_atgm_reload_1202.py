"""Helicopter ATGM reload (Osama 2 Dec 2026 00:28 PST, thread 1567745029781454889: "This needs to be fixed too, all the helicopter atgm reload rates").
Every vanilla helicopter ATGM launcher waits 1.5-2 s between missiles (Hellfire, TOW, Ataka, Kokon, Vikhr, LMUR, JAGM ...). The PLA helicopter
AKD-9 and HJ-8 launchers carried the fixed-wing 'Hellfire x4 Aircraft' pause (24-32 s), and the AR-2000 AKD-11 48-64 s (doubled for its
2 merged pylons on 22 Nov). They get the vanilla helicopter timing: 1.5-2 s, one missile per shot. Only launchers whose every user is a
helicopter (Unit Type 8) are changed; the Wing Loong (drone plane) and CR-500B (UAV, vanilla UAV 6-8 s) keep theirs.
Runs after osama_z20_akd9_1202 (Z-20KA / Z-20T already on 1.5-2 s)."""
SLOW = {2017069: 'PLA air AKD-9 x4', 2017931: 'PLA air AKD-9 x2', 2019132: 'PLA air AKD-9 x4 (2 pylons)', 2019168: 'PLA air AKD-9 x2 (2 pylons)',
        2017075: 'PLA air HJ-8 x4', 2017252: 'PLA air HJ-8 x8', 2017918: 'PLA air HJ-8 x2', 2019158: 'PLA air HJ-8 x2 (2 pylons)',
        2019087: 'PLA AR-2000 AKD-11 x4'}
HELI_HELLFIRE = 12   # vanilla 'ATGM Hellfire x4' (AH-64D / AH-1Z)
FIRE = ('TimeBetweenBurstsMin', 'TimeBetweenBurstsMax', 'ShotsPerBurstMin', 'ShotsPerBurstMax', 'TimeBetweenShotsInBurst')


def apply(t, g, ok, rec):
    U, W, A, WA = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    ok(W[HELI_HELLFIRE]['Name'] == 'ATGM Hellfire x4' and [W[HELI_HELLFIRE][k] for k in FIRE] == [1.5, 2.0, 1, 1, 0.0], 'vanilla heli Hellfire timing')
    heli = {u['Id'] for u in U.values() if u and u['Type'] == 8}
    # every guided ground-attack launcher on a helicopter that waits longer than vanilla
    users = {}
    for r in WA.values():
        if r: users.setdefault(r['WeaponId'], set()).add(r['UnitId'])
    slow = sorted(w for w, us in users.items() if us & heli and W[w]['TimeBetweenBurstsMin'] > 6.0
                  and any((A[r['AmmunitionId']].get('Seeker') or A[r['AmmunitionId']].get('LaserGuided') or 'HJ-8' in A[r['AmmunitionId']]['Name'])
                          and A[r['AmmunitionId']]['GroundRange'] > 0 for r in WA.values() if r and r['WeaponId'] == w))
    ok(slow == sorted(SLOW) and all(W[w]['Name'] == n for w, n in SLOW.items()), ('slow helicopter ATGM launchers', [(w, W[w]['Name']) for w in slow]))
    ok(all(users[w] <= heli for w in SLOW), ('launchers used only by helicopters', {w: sorted(users[w] - heli) for w in SLOW}))
    before = {w: (W[w]['TimeBetweenBurstsMin'], W[w]['TimeBetweenBurstsMax']) for w in SLOW}
    for w in SLOW: g.put('WeaponsJson', w, {k: W[HELI_HELLFIRE][k] for k in FIRE})
    ok(all([W[w][k] for k in FIRE] == [1.5, 2.0, 1, 1, 0.0] for w in SLOW), 'helicopter ATGM 1.5-2 s')
    rec['osama_heli_atgm_reload_1202'] = {'before': before, 'units': sorted({U[u]['HUDName'] for w in SLOW for u in users[w]})}
    print('HELI ATGM RELOAD 1202', rec['osama_heli_atgm_reload_1202'])
