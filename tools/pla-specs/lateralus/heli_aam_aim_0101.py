"""Helicopter air-to-air missiles aim in 1 to 2 s, never 0 (Lateralus 1 Jan 2027, thread 1568104480459722894: "some Chinese helicopters have 0 second aim time on their air-to-air missiles, it should be 1-2 s").
Cause: PL-5E, PL-9 and PL-10 were made from the plane launchers, which have no aim time. The fixes of 13 and 20 Dec (lateralus_heli_aam_1213.py, osama_heli_aam_1220.py) gave them the helicopter reload but kept the 0 s.
A rule, not a list: each launcher of a helicopter whose seeking missiles hit aircraft only. All others had 1 to 2 s already, in every country. Runs on the final tables."""
from shorad_aim_1231 import carriers
AIM, HELI = (1.0, 2.0), 8


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; on, rounds, done = carriers(t), {}, {}
    for r in t['WeaponAmmunitionsJson'].values():
        if r and A.get(r['AmmunitionId']): rounds.setdefault(r['WeaponId'], []).append(A[r['AmmunitionId']])
    mine = {}
    for i, units in on.items():
        units = {u for u in units if U.get(u)}
        if W.get(i) and rounds.get(i) and any(U[u]['Type'] == HELI for u in units) and all(a['Seeker'] and a['GroundRange'] <= 0 and max(a['LowAltRange'], a['HighAltRange']) > 0 for a in rounds[i]): mine[i] = units
    for i, units in sorted(mine.items()):
        if (W[i]['AimTimeMin'], W[i]['AimTimeMax']) != (0.0, 0.0): continue
        ok({U[u]['Type'] for u in units} == {HELI}, (i, W[i]['HUDName'], 'carried by helicopters only: a plane needs its own row'))
        g.put('WeaponsJson', i, dict(zip(('AimTimeMin', 'AimTimeMax'), AIM))); done[i] = (W[i]['HUDName'].strip(), sorted({U[u]['HUDName'].strip() for u in units}))
    ok(len(mine) >= 25 and all((W[i]['AimTimeMin'], W[i]['AimTimeMax']) == AIM for i in mine), ('every helicopter air-to-air missile aims in 1 to 2 s', len(mine), {i: (W[i]['HUDName'], W[i]['AimTimeMin'], W[i]['AimTimeMax']) for i in mine if (W[i]['AimTimeMin'], W[i]['AimTimeMax']) != AIM}))
    rec['heli_aam_aim_0101'] = {str(i): x for i, x in done.items()}
    return {'launchers': len(mine), 'changed': done}
