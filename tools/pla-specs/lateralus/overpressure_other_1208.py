"""Overpressure and blast radius for the high-explosive rounds outside the rework list (Lateralus 8 Dec 2026 21:2x, thread 1568104480459722894:
"I want these weapons to have appropriate overpressure radius and blast for their yield as well"). These 36 rounds already use the 25% HEAT + KE armour
basis (option A). Same rule as overpressure_rework_1208 + overpressure_x2_1208:
- OverpressureRadius: 155 mm class and smaller (kg None) = 3 x current (vanilla x 1.5, x 2); heavier = 8.0 x (explosive kg)^(1/3) (the rework cube root,
  anchored on 155 mm 6.6 kg, x 2), never below 3 x current; nearest 5 card metres (stored to 2.5, Lateralus 8 Dec 21:4x); never above the blast radius.
- HealthAOERadius (blast): 10.5 x kg^(1/3) (the vanilla bombs: Mk82 48, FAB-500 65, Mk84 75, FAB-1500 90 fit within 6%), never below the current value.
- Damage and penetration unchanged. Nuclear cruise missiles (AGM-181A, AGM-86B, Kh-102) keep 175 / 350. ROC rows exist only in dev builds.
Explosive masses are public figures or estimates (about 50% of warhead weight); see work/overpressure-prop-20261208/other36.py and the sheet."""
import math
ROUNDS = {57:('105mm HE (AC-130)',None,'105 mm shell ~2.1 kg: small-round rule'),
 917:('240mm S-24 (Yak-38M)',23.5,'S-24B: 123 kg warhead, 23.5 kg explosive'),918:('240mm S-24 (Mi-24VP)',23.5,'S-24B: 23.5 kg explosive'),
 314:('340mm S-25',27.0,'S-25-OF: ~27 kg explosive (estimate)'),
 2009157:('155 mm howitzer ammunition (unused row)',None,'155 mm class: small-round rule'),2010427:('155 mm howitzer ammunition (unused row)',None,'155 mm class'),
 2900017:('ROC 107mm mortar HE',None,'107 mm mortar: small-round rule'),
 2900011:('ROC 117mm HE (Kung Feng VI, Thunderbolt-2000)',8.0,'117 mm rocket ~8 kg (estimate)'),
 2900014:('ROC 180mm HE (Thunderbolt-2000)',25.0,'180 mm rocket ~25 kg (estimate)'),2900013:('ROC 230mm HE (Thunderbolt-2000)',45.0,'227/230 mm rocket ~45 kg (estimate, cf. M31 23 kg unitary)'),
 2009169:('PHL-03 300 mm rockets (unused row)',95.0,'as rework 300 mm 9M55F 95 kg'),2010451:('PHL-191 370 mm rockets (unused row)',80.0,'as rework 370 mm 80 kg'),
 91:('Kh-29ML',116.0,'Kh-29: 317 kg warhead, 116 kg explosive'),2016905:('Kh-29T (JH-7A)',116.0,'116 kg explosive'),539:('Kh-29TD',116.0,'116 kg explosive'),
 752:('9M728 (Iskander, 2nd row)',240.0,'as rework 9M728 240 kg'),2900019:('HF-IIE (ROC, 2nd row)',112.0,'as rework HF-IIE 112 kg'),
 461:('Kh-35U (Ka-52K)',72.0,'as rework Kh-35U 72 kg'),2010559:('SY-400 guided rocket',100.0,'~200 kg warhead, ~50% (estimate)'),
 427:('400mm HE PrSM (HIMARS)',45.0,'PrSM ~90 kg warhead, ~50% (estimate)'),903:('400mm HE PrSM (M270A2)',45.0,'as above'),
 218:('9M723-1F (Iskander)',240.0,'480 kg warhead, ~50% (estimate)'),439:('9M79-1F (Tochka-U)',162.5,'9N123F: 162.5 kg explosive'),
 2020150:('CHGB (Dark Eagle)',250.0,'modelled as a 500 kg warhead, ~50% (Lateralus 8 Dec 21:4x: no bunker-busting role in game)'),
 2010363:('DF-15',250.0,'500 kg warhead, ~50% (estimate)'),2010351:('DF-17',250.0,'~500 kg warhead, ~50% (estimate)'),
 2010375:('DF-21',300.0,'600 kg warhead, ~50% (estimate)'),2010387:('DF-21D',300.0,'600 kg warhead, ~50% (estimate)'),
 2018727:('Fire Dragon 280A',70.0,'~150 kg warhead, ~50% (estimate)'),2017443:('Fire Dragon 480',240.0,'480 kg warhead, ~50% (estimate)'),2017463:('Fire Dragon 480 (2nd row)',240.0,'as above'),
 2010263:('LS-6 glide bomb (unused row)',89.0,'as rework LS-6 250 kg 89 kg')}

HUD = {57: '105mm HE', 917: '240mm S-24', 918: '240mm S-24', 314: '340mm S-25', 2009157: '155 mm howitzer ammunition', 2010427: '155 mm howitzer ammunition',
       2900017: '107mm HE', 2900011: '117mm HE', 2900014: '180mm HE', 2900013: '230mm HE', 2009169: 'PHL-03 300 mm rockets ammunition',
       2010451: 'PHL-191 370 mm rockets ammunition', 91: 'Kh-29ML', 2016905: 'Kh-29T', 539: 'Kh-29TD', 752: '9M728', 2900019: 'HF-IIE', 461: 'Kh-35U',
       2010559: 'SY-400 guided rockets ammunition', 427: '400mm HE PrSM', 903: '400mm HE PrSM', 218: '9M723-1F', 439: '9M79-1F', 2020150: 'CHGB',
       2010363: 'DF-15 conventional test missile ammunition', 2010351: 'DF-17 conventional test missile ammunition',
       2010375: 'DF-21 conventional test missile ammunition', 2010387: 'DF-21D conventional test missile ammunition', 2018727: 'Fire Dragon 280A',
       2017443: 'Fire Dragon 480', 2017463: 'Fire Dragon 480', 2010263: 'LS-6 guided glide bomb ammunition'}
r5 = lambda x: round(x * 2 / 5) * 2.5   # nearest 5 card metres, stored raw (Lateralus 8 Dec 21:4x: 'use increments of 5')


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']; done = {}
    for i, (name, kg, _) in ROUNDS.items():
        if i >= 2900000 and i not in A: continue   # ROC: dev builds only
        a = A[i]; op, bl = a['OverpressureRadius'], a['HealthAOERadius']
        ok(a['HUDName'].strip() == HUD[i] and a['ArmorTargeted'] == 2 and op > 0, ('other HE row', i, a.get('HUDName'), op))
        fit = None if kg is None else r5(10.5 * kg ** (1 / 3))
        newbl = bl if fit is None or fit <= bl else fit   # never smaller; unchanged values are not re-rounded
        newop = min(newbl, r5(3 * op) if kg is None else r5(max(3 * op, 8.0 * kg ** (1 / 3))))
        g.put('AmmunitionsJson', i, {'OverpressureRadius': float(newop), 'HealthAOERadius': float(newbl)})
        done[str(i)] = {'name': name, 'op': [op, newop], 'blast': [bl, newbl]}
    for i in (901, 902, 453): ok(A[i]['OverpressureRadius'] == 175 and A[i]['HealthAOERadius'] == 350, ('nuclear kept', i))
    ok(A[218]['OverpressureRadius'] == 50 and A[218]['HealthAOERadius'] == 65, 'Iskander 9M723: OP 100 m, blast 130 m card')
    rec['overpressure_other_1208'] = done
    print('OVERPRESSURE OTHER', len(done), 'rounds; Iskander', A[218]['OverpressureRadius'], A[218]['HealthAOERadius'], 'Kh-29T', A[2016905]['OverpressureRadius'], A[2016905]['HealthAOERadius'])
