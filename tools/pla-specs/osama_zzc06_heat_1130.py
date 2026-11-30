"""ZZC-06 front HEAT armour 350 -> 200 (Osama 30 Nov 2026 15:5x PST, thread 1572407822849810463: "ZZC-06 front heat armor to 200").
Unit 1420 'PLA ZZC-06' has one armour row, 2021029, its own (no other unit uses it), so only the ZZC-06 changes. The ZSD-05 ZZC (6007) uses the
ZSD-05 family row 2020686 and is not touched. KE and every other value stay."""
ZZC06, ROW = 1420, 2021029


def apply(t, g, ok, rec):
    U, AR, UA = t['Units'], t['ArmorsJson'], t['UnitArmorsJson']
    users = sorted(r['UnitId'] for r in UA.values() if r and r['ArmorId'] == ROW)
    ok(U[ZZC06]['HUDName'] == 'ZZC-06' and users == [ZZC06] and AR[ROW]['HeatArmorFront'] == 350, ('ZZC-06 own armour row, HEAT front 350', users, AR[ROW]['HeatArmorFront']))
    g.put('ArmorsJson', ROW, {'HeatArmorFront': 200})
    ok(AR[ROW]['HeatArmorFront'] == 200, 'ZZC-06 HEAT front 200')
    rec['osama_zzc06_heat_1130'] = {'unit': ZZC06, 'armour_row': ROW, 'heat_front': [350, 200], 'ke_front': AR[ROW]['KinArmorFront']}
    print('ZZC-06 HEAT FRONT', rec['osama_zzc06_heat_1130'])
