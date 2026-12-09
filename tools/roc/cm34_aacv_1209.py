"""CM-34 AACV air defence (Tim Gery 9 Dec 2026 14:2x PST, #roc): "Add an IR/radar sensor to the CM34 AACV. Increase the range of PABM
ammunition to 1,300 meters. Enable PABM to intercept cruise missiles."
- Sensor: FA ability 2021461 'Radar IR SHORAD', the mobile radar of the M163 PIVADS, linked on the unit (as the Antelope's radar 60 in roc.py).
- Range: Tim 14:3x "It concerns the range of fire against helicopters for the PABM": card 1,600 -> 1,300 m = LowAltRange 800 -> 650 raw
  (card m = raw x 2). Low cruise missiles use the same LowAltRange. Ground range stays 1,000 m (GroundRange 500).
- Cruise missiles: TargetType bit 512 (docs/engine/missile-interception-range.md). A cruise missile is a Low target unless its LoftHeight ends in
  5-9, so the PABM's LowAltRange applies. lateralus/spaag_fuse_test_1209.py, later in the batch, then gives it the intercept-gun standard
  fuse 5 / blast 10 raw (card 10 m / 20 m; was 4 m / 12 m).
Runs inside g.scope('roc') after every other ROC row, so no earlier ROC ID moves."""
NAME, PABM, RADAR = 'ROC CM-34 AACV', '30x173mm PABM', 2021461
LOW_ALT, CRUISE = 650.0, 512


def apply(t, g, ok, rec):
    U, A, AB, UA, WA = t['Units'], t['AmmunitionsJson'], t['AbilitiesJson'], t['UnitAbilitiesJson'], t['WeaponAmmunitionsJson']
    (uid,) = [i for i, u in U.items() if u and u.get('Name') == NAME]
    ab = AB.get(RADAR) or {}
    ok(ab.get('IsRadar') and not ab.get('IsRadarStatic') and 'IR' in ab.get('Name', ''), ('Radar IR SHORAD row', RADAR, ab.get('Name')))
    ua = sorted([r for r in UA.values() if r and r['UnitId'] == uid], key=lambda r: r['Id'])
    ok(ua and not any(AB[r['AbilityId']].get('IsRadar') for r in ua), ('AACV has no radar yet', [AB[r['AbilityId']].get('Name') for r in ua]))
    g.add('UnitAbilitiesJson', ua[0], {'AbilityId': RADAR})
    pa = {r['AmmunitionId'] for r in WA.values() if r and r['UnitId'] == uid and A[r['AmmunitionId']]['HUDName'].strip() == PABM}
    ok(len(pa) == 1, ('one AACV PABM round', pa))
    (p,) = pa; a = A[p]; before = {k: a.get(k) for k in ('GroundRange', 'LowAltRange', 'TargetType', 'TrajectoryType')}
    ok(p >= 2900000 and a['LowAltRange'] == 800.0 and a['GroundRange'] == 500.0 and not a['TargetType'] & CRUISE, ('PABM before', before))
    g.put('AmmunitionsJson', p, {'LowAltRange': LOW_ALT, 'TargetType': a['TargetType'] | CRUISE})
    out = {'unit': uid, 'radar': f"{RADAR} {ab.get('Name')}", 'radar_mods': {k: ab.get(k) for k in ab if k.startswith('Radar') and ab.get(k)},
           'abilities': [AB[r['AbilityId']].get('Name') for r in UA.values() if r and r['UnitId'] == uid],
           'pabm': p, 'before': before, 'after': {k: A[p].get(k) for k in before}}
    rec['roc_cm34_aacv_1209'] = out
    return out
