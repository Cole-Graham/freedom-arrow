"""9K51 Grad HE rocket (ammo 66): damage 9 -> 12 (the 152 mm HE shell, rows 228/236/347/489/910), supply 85 -> 150 per rocket (Lateralus 11 Dec 2026
17:4x PST, thread Lateralus3: "Give it the damage of the 152mm shell and also increase its supply cost to 150 (I want MLRS systems that fire dumb
rockets to be powerful but also extremely supply inefficient ...). Do not give it any ignore cover though."). Dev test.
Blast 45 and overpressure 30 already match the 152 mm shell; IgnoreCover stays 0 (the shell has 0.3); penetration stays 25 (the shell has 45).
The 152 mm impact effects come from runtime code, not this data (Lateralus 17:5x "queue 1"): mod/source/runtime-qa/VfxImpactSwap.cs. The Grad HE
effect preset is shared by 6 other rockets and FA packages do not replace the game's effect bundle. Row 66 is fired by the 9K51 Grad and the PLA PHZ-11 (same row, both change; Grad 40 rockets: full reload 3,400 -> 6,000 supply). Not tested in a game."""
GRAD, SHELLS = 66, (228, 236, 347, 489, 910)


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    a = A[GRAD]
    ok(a['FXPreset'] == 'AMMUNITION_VFX_PRESET_MLRS_122mm_Grad_HE' and a['Damage'] == 9.0 and a['SupplyCost'] == 85.0 and a['IgnoreCover'] == 0.0,
       ('Grad HE 66 before', a['Damage'], a['SupplyCost'], a['IgnoreCover']))
    dmg = {A[i]['Damage'] for i in SHELLS}
    ok(dmg == {12.0} and all(A[i]['HealthAOERadius'] == a['HealthAOERadius'] and A[i]['OverpressureRadius'] == a['OverpressureRadius'] for i in SHELLS),
       ('152 mm HE shells', {i: (A[i]['Damage'], A[i]['HealthAOERadius'], A[i]['OverpressureRadius']) for i in SHELLS}))
    g.put('AmmunitionsJson', GRAD, {'Damage': 12.0, 'SupplyCost': 150.0, 'IgnoreCover': 0.0})
    wa = [x for x in t['WeaponAmmunitionsJson'].values() if x and x.get('AmmunitionId') == GRAD]
    users = sorted({t['Units'][x['UnitId']]['Name'] for x in wa if t['Units'].get(x['UnitId'])})
    ok(users == ['9K51 Grad', 'PLA PHZ-11'], ('units firing 66', users))
    rec['grad_152_1211'] = {'ammo': GRAD, 'damage': [9.0, 12.0], 'supply': [85.0, 150.0], 'ignore_cover': 0.0, 'units': users}
    return rec['grad_152_1211']
