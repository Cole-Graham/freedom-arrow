"""VDV PKP sprint (Lateralus 29 Nov 2026 09:1x PST, thread 1568104480459722894: "can you please give sprint ability to VDV PKP").
VDV PKP (108, the VDV DSh card) links ability 2000198 'Sprint Smoke' (an FA copy of vanilla 11 with IsInfantrySprint False) on UnitAbilities
row 68. It links vanilla 11 'Sprint Smoke' instead, as its other loadouts VDV DSh (640) and VDV Shturm (645) already do. 11 = 2000198 apart from
the sprint flag. Row 2000198 and its other units are unchanged (ability-row-reuse rule: link an existing row), as for Rangers RAWS on 28 Nov."""
VDV, ROW, FA, VAN = 108, 68, 2000198, 11


def apply(t, g, ok, rec):
    U, UA, AB = t['Units'], t['UnitAbilitiesJson'], t['AbilitiesJson']
    DIFF = lambda a, b: {k: (a.get(k), b.get(k)) for k in set(a) | set(b) if k != 'Id' and a.get(k) != b.get(k)}
    rows = sorted([r for r in UA.values() if r and r['UnitId'] == VDV], key=lambda r: r['Id'])
    ok(U[VDV]['HUDName'] == 'VDV PKP' and [(r['Id'], r['AbilityId']) for r in rows] == [(ROW, FA)] and DIFF(AB[FA], AB[VAN]) == {'IsInfantrySprint': (False, True)},
       ('VDV PKP one ability row 68 -> 2000198; 11 = 2000198 + sprint', [(r['Id'], r['AbilityId']) for r in rows]))
    ok([r['AbilityId'] for r in UA.values() if r and r['UnitId'] in (640, 645)] == [VAN, VAN], 'VDV DSh and VDV Shturm already on 11')
    g.put('UnitAbilitiesJson', ROW, {'AbilityId': VAN})
    ok([AB[r['AbilityId']].get('IsInfantrySprint') for r in UA.values() if r and r['UnitId'] in (VDV, 640, 645)] == [True] * 3, 'all three VDV DSh loadouts sprint')
    rec['vdv_pkp_sprint_1129'] = {'unit_ability_row': ROW, 'ability': [FA, VAN]}
    print('VDV PKP SPRINT', rec['vdv_pkp_sprint_1129'])
