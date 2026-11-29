"""Rangers (Osama 28 Nov 2026 21:2x PST, thread 1567745029781454889: "Rangers MAAWS loadout should be +0", "M3 Rangers RAWS should have sprint too").
- Rangers RAWS card (74, 40 pts), loadout slot 517: 'M4 Carl Gustaf' option 1848 -> Rangers MAAWS (410) +5 -> +0; the swap row 410 follows base + option,
  45 -> 40 (audit_swap_prices).
- M3 (the card unit 74) gets sprint: its UnitAbilities row links 2000198 'Sprint Smoke' (an FA copy of vanilla 11 with IsInfantrySprint False);
  it links vanilla 11 'Sprint Smoke' again, as the MAAWS loadout (410) does. 11 = 2000198 apart from the sprint flag. Row 2000198 and its other
  units are unchanged (ability-row-reuse rule: link an existing row).
Osama 28 Nov 21:2x "Tank hunters 40, Rangers RAAWS 35 pts" (prices(), after apply()):
- Rangers RAWS 40 -> 35, with its MAAWS loadout row (410, +0) 40 -> 35.
- Tank Hunters 坦克杀手 (1139, PLAAF Airborne card, the squad that got 8 rounds on 28 Nov) 55 -> 40. The other 'Tank Hunters' rows are the
  PF-98 Tank Hunters (1155, no card) and its hidden Designer 79 copy (1207); unchanged.
Osama 28 Nov 21:3x "PF-98 team for rocket force to 50": PF-98 Team (1172, the PLARF card 2012802, no loadouts) 45 -> 50."""
RAWS, MAAWS, OPT, FA, VAN = 74, 410, 1848, 2000198, 11
TH = 1139
PF98T = 1172


def apply(t, g, ok, rec):
    U, O, UA, AB = t['Units'], t['OptionsJson'], t['UnitAbilitiesJson'], t['AbilitiesJson']
    DIFF = lambda a, b: {k: (a.get(k), b.get(k)) for k in set(a) | set(b) if k != 'Id' and a.get(k) != b.get(k)}
    ok(U[RAWS]['HUDName'] == 'Rangers RAWS' and U[RAWS]['Cost'] == 40 and U[MAAWS]['HUDName'] == 'Rangers MAAWS' and U[MAAWS]['Cost'] == 45, ('Rangers RAWS 40 / MAAWS 45', U[RAWS]['Cost'], U[MAAWS]['Cost']))
    ok(O[OPT]['ReplaceUnitId'] == MAAWS and O[OPT]['Cost'] == 5, ('MAAWS option 1848 +5', O[OPT].get('Cost')))
    ok(not [o for o in O.values() if o and o.get('ReplaceUnitId') == MAAWS and o['Id'] != OPT], 'one option swaps to MAAWS')
    rows = [r for r in UA.values() if r and r['UnitId'] == RAWS]
    ok([r['AbilityId'] for r in rows] == [FA] and DIFF(AB[FA], AB[VAN]) == {'IsInfantrySprint': (False, True)}, ('RAWS one row -> 2000198; 11 = 2000198 + sprint', [r['AbilityId'] for r in rows]))
    ok([r['AbilityId'] for r in UA.values() if r and r['UnitId'] == MAAWS] == [VAN], 'MAAWS already on 11')
    g.put('OptionsJson', OPT, {'Cost': 0})
    g.put('Units', MAAWS, {'Cost': 40})
    g.put('UnitAbilitiesJson', rows[0]['Id'], {'AbilityId': VAN})
    ok(U[MAAWS]['Cost'] == U[RAWS]['Cost'] + O[OPT]['Cost'] == 40, 'MAAWS 40 = 40 + 0')
    ok([AB[r['AbilityId']].get('IsInfantrySprint') for r in UA.values() if r and r['UnitId'] in (RAWS, MAAWS)] == [True, True], 'M3 and M4 sprint')
    rec['osama_rangers_1128'] = {'maaws_option': [5, 0], 'maaws_cost': [45, 40], 'raws_ability': [FA, VAN], 'unit_ability_row': rows[0]['Id']}
    print('RANGERS', rec['osama_rangers_1128'])


def prices(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    ok(U[RAWS]['Cost'] == U[MAAWS]['Cost'] == 40 and O[OPT]['Cost'] == 0, ('Rangers RAWS / MAAWS 40 before', U[RAWS]['Cost'], U[MAAWS]['Cost']))
    ok(U[TH]['HUDName'] == 'Tank Hunters 坦克杀手' and U[TH]['Cost'] == 55 and not U[TH].get('OriginalCost'), ('Tank Hunters 1139 at 55', U[TH].get('Cost')))
    ok(not [o for o in O.values() if o and o.get('ReplaceUnitId') == TH] and not [m for m in t['ModificationsJson'].values() if m and m.get('UnitId') == TH and any(o and o.get('ModificationId') == m['Id'] and o.get('ReplaceUnitId') for o in O.values())], 'Tank Hunters: no loadout swaps')
    ok(U[PF98T]['HUDName'] == 'PF-98 Team' and U[PF98T]['Cost'] == 45 and not U[PF98T].get('OriginalCost') and [r['SpecializationId'] for r in t['SpecializationAvailabilitiesJson'].values() if r and r['UnitId'] == PF98T] == [19], ('PF-98 Team 1172, PLARF card, 45', U[PF98T].get('Cost')))
    ok(not [o for o in O.values() if o and o.get('ReplaceUnitId') == PF98T], 'PF-98 Team: no loadout swaps')
    g.put('Units', PF98T, {'Cost': 50})
    g.put('Units', RAWS, {'Cost': 35}); g.put('Units', MAAWS, {'Cost': 35}); g.put('Units', TH, {'Cost': 40})
    ok(U[MAAWS]['Cost'] == U[RAWS]['Cost'] + O[OPT]['Cost'] == 35 and U[TH]['Cost'] == 40, 'RAWS 35 / MAAWS 35 / Tank Hunters 40')
    rec['osama_rangers_1128_prices'] = {'rangers_raws': [40, 35], 'rangers_maaws': [40, 35], 'tank_hunters_1139': [55, 40], 'pf98_team_1172': [45, 50]}
    print('RANGERS / TANK HUNTERS PRICES', rec['osama_rangers_1128_prices'])
