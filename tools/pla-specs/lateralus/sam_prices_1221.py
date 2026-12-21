"""Long-range SAM prices, 40N6 supply cost and the Dark Eagle's voice (Lateralus 21 Dec 2026 15:2x PST, thread 1580640410185764885).
Prices are base price (Units.Cost) and the missile option (OptionsJson.Cost), old -> new; every old value is checked first.
- 40N6 (ammo 220, S-400 only) SupplyCost 250 -> 350 kg.
- LRHW Dark Eagle (1305) used the Russian MAZ rocket-launcher voice preset; it now uses the M142 HIMARS one (US wheeled launcher).
Not tested in game."""
UNITS = {163: ('Patriot PAC-2', 110, 125), 251: ('Patriot PAC-3', 140, 160), 448: ('Patriot PAC-3 MSE', 125, 160),
         156: ('S-300V4 Antey', 135, 140), 466: ('S-300PM Favorit', 175, 160), 225: ('S-350 Vityaz', 145, 160), 227: ('S-400 Triumph', 235, 220)}
OPTIONS = {326: (163, 'MainWeapon Patriot PAC2 x4', 65, 45), 613: (251, 'MainTurret Patriot PAC3 x16', 70, 50),
           1907: (448, 'MainTurret PatriotMSE x8', 55, 40), 1908: (448, 'MainTurret PatriotMSE x12', 90, 60),
           516: (156, 'MainTurret S300 Small', 40, 30), 2046: (466, 'MainTurret S300PM Upgrade', 40, 30),
           2033: (225, 'MainTurret S350 Long', 50, 80)}
AMMO_40N6, SUPPLY = 220, (250.0, 350.0)
LRHW, VOICE = 1305, ('UNIT_SOUND_PRESET_RU_MLRS_MAZ', 'UNIT_SOUND_PRESET_M142_HIMARS')


def apply(t, g, ok, rec):
    U, O, A = t['Units'], t['OptionsJson'], t['AmmunitionsJson']
    for i, (name, old, new) in UNITS.items():
        ok(U[i]['HUDName'].strip() == name and U[i]['Cost'] == old, (i, name, 'base price before', U[i]['HUDName'], U[i]['Cost']))
        g.put('Units', i, {'Cost': new});ok(U[i]['Cost'] == new, (i, 'base price after'))
    for i, (unit, name, old, new) in OPTIONS.items():
        mod = t['ModificationsJson'][O[i]['ModificationId']]
        ok(mod['UnitId'] == unit and O[i]['Name'] == name and O[i]['Cost'] == old and not O[i].get('ReplaceUnitId'), (i, name, 'option before', O[i]['Cost']))
        g.put('OptionsJson', i, {'Cost': new});ok(O[i]['Cost'] == new, (i, 'option after'))
    a = A[AMMO_40N6];ok(a['HUDName'] == '40N6' and a['SupplyCost'] == SUPPLY[0], ('40N6 supply before', a['HUDName'], a['SupplyCost']))
    g.put('AmmunitionsJson', AMMO_40N6, {'SupplyCost': SUPPLY[1]});ok(A[AMMO_40N6]['SupplyCost'] == SUPPLY[1], '40N6 supply after')
    u = U[LRHW];ok(u['HUDName'] == 'LRHW Dark Eagle' and u['CountryId'] == 2 and u['AudioPreset'] == VOICE[0], ('Dark Eagle voice before', u['AudioPreset']))
    ok(any(x.get('AudioPreset') == VOICE[1] for x in U.values()), 'HIMARS voice preset exists')
    g.put('Units', LRHW, {'AudioPreset': VOICE[1]});ok(U[LRHW]['AudioPreset'] == VOICE[1], 'Dark Eagle voice after')
    rec['sam_prices_1221'] = {'units': {i: v[2] for i, v in UNITS.items()}, 'options': {i: v[3] for i, v in OPTIONS.items()},
                              '40N6_supply': SUPPLY[1], 'lrhw_voice': VOICE[1]}
    return rec['sam_prices_1221']
