"""HQ-11 as a PAC-3 with its own range; HQ-22 / HQ-9A spec swap (Osama 28 Nov 2026 22:4x PST, thread 1567745029781454889: "HQ-11 should be modeled
like a PAC 3 except its range is 1850. That means terminal guidance, 3 multi target, 16 damage, 60m blast, speed 2880, etc. 0.5 second aim time.",
"HQ-22 moved to Rocket force, HQ-9A moved to PLAN").
HQ-11 (1046, Light CAB): its round 'HQ-11 ammunition' (2010587, HQ-11 only) takes every flight / damage value of the vanilla PAC-3 round
'MIM-104F' (263): Damage 20 -> 16 (card 16), stress 668 -> 510, penetration 215 -> 170, blast 35 -> 30 raw (card 60 m), radio fuse 28 -> 24,
MaxSpeed 700 -> 800 (card 2880 km/h), acceleration 350 -> 600, muzzle 50 -> 100, burn 2.0 -> 1.5 s, launch margin 25 -> 45, Seeker 100 -> 50
(the PAC-3's terminal / active seeker). Range stays 925 raw low / high (card 1850; PAC-3 975 = 1950). Its name, icon, model, sound and effects stay.
Launcher 'HQ-11' (2010583, HQ-11 only): MultiTargetTracking 2 -> 3, aim time 1.0 -> 0.5 s (the PAC-3 8-round launcher 366: 3 targets,
SimultaneousTracking 1, 0.5 s; HQ-11 also has 8 rounds and the same 1.5-2.0 s between shots).
Cards: HQ-22 (6000) PLAN & PLAGF Amphibious CAB (20) -> PLARF (19), count unchanged; HQ-9A (1233) PLARF (19) -> PLAN & PLAGF Amphibious CAB (20),
2 -> 3 cards (Osama 29 Nov 00:0x "HQ-9A should have 3 availability").
Runs at the end."""
HQ11, HQ11_W, HQ11_A, PAC3_A, PAC3_W = 1046, 2010583, 2010587, 263, 366
COPY = ('Damage', 'StressDamage', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'HealthAOERadius', 'StressAOERadius', 'RadioFuseDistance',
        'MuzzleVelocity', 'MaxSpeed', 'Acceleration', 'BurnTime', 'LaunchMarginAngle', 'Seeker', 'SeekerAngle', 'MaxSeekerDistance', 'CanReaquire',
        'RotationSpeed', 'MinimalRange', 'TrajectoryType', 'TargetType', 'ArmorTargeted', 'CriticMultiplier', 'DispersionHorizontalRadius')
HQ22, HQ9A, CARD22, CARD9A, PLARF, PLAN = 6000, 1233, 3000000, 2014533, 19, 20


def apply(t, g, ok, rec):
    U, W, A, WA, SA, S = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson', 'SpecializationAvailabilitiesJson', 'SpecializationsJson'))
    ok(U[HQ11]['HUDName'] == 'HQ-11' and W[HQ11_W]['HUDName'] == 'HQ-11' and A[HQ11_A]['HUDName'] == 'HQ-11 ammunition', 'HQ-11 rows')
    ok(A[PAC3_A]['HUDName'] == 'MIM-104F' and A[PAC3_A]['Damage'] == 16 and A[PAC3_A]['HealthAOERadius'] == 30 and A[PAC3_A]['MaxSpeed'] == 800 and A[PAC3_A]['Seeker'] == 50, 'PAC-3 MIM-104F 16 / 30 / 800 / seeker 50')
    ok(W[PAC3_W]['MultiTargetTracking'] == 3 and W[PAC3_W]['AimTimeMin'] == W[PAC3_W]['AimTimeMax'] == 0.5 and W[PAC3_W]['MagazineSize'] == 8, 'PAC-3 8-round launcher 3 targets, 0.5 s')
    ok({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == HQ11_A} == {HQ11} and {r['UnitId'] for r in WA.values() if r and r['WeaponId'] == HQ11_W} == {HQ11}, 'HQ-11 round and launcher only on HQ-11')
    ok((A[HQ11_A]['LowAltRange'], A[HQ11_A]['HighAltRange']) == (925.0, 925.0), 'HQ-11 range 925 raw = card 1850')
    before = {k: A[HQ11_A].get(k) for k in COPY}
    g.put('AmmunitionsJson', HQ11_A, {k: A[PAC3_A].get(k) for k in COPY})
    g.put('WeaponsJson', HQ11_W, {'MultiTargetTracking': 3, 'SimultaneousTracking': 1, 'AimTimeMin': 0.5, 'AimTimeMax': 0.5})
    ok(all(A[HQ11_A].get(k) == A[PAC3_A].get(k) for k in COPY) and (A[HQ11_A]['LowAltRange'], A[HQ11_A]['HighAltRange']) == (925.0, 925.0), 'HQ-11 = PAC-3 except range')
    ok(S[PLARF]['Id'] == PLARF and S[PLAN]['Id'] == PLAN, 'specs 19 / 20')
    ok(SA[CARD22]['UnitId'] == HQ22 and SA[CARD22]['SpecializationId'] == PLAN and U[HQ22]['HUDName'] == 'HQ-22', 'HQ-22 card in PLAN')
    ok(SA[CARD9A]['UnitId'] == HQ9A and SA[CARD9A]['SpecializationId'] == PLARF and U[HQ9A]['HUDName'] == 'HQ-9A', 'HQ-9A card in PLARF')
    ok(len([r for r in SA.values() if r and r['UnitId'] in (HQ22, HQ9A)]) == 2, 'one card each')
    g.put('SpecializationAvailabilitiesJson', CARD22, {'SpecializationId': PLARF})
    ok(SA[CARD9A]['MaxAvailabilityXp0'] == 2, ('HQ-9A 2 cards before', SA[CARD9A].get('MaxAvailabilityXp0')))
    g.put('SpecializationAvailabilitiesJson', CARD9A, {'SpecializationId': PLAN, 'MaxAvailabilityXp0': 3})   # Osama 29 Nov 00:0x "HQ-9A should have 3 availability"
    rec['osama_hq11_pac3_1128'] = {'hq11_round_before': before, 'hq11_round_after': {k: A[HQ11_A].get(k) for k in COPY},
                                   'hq11_launcher': {'MultiTargetTracking': [2, 3], 'AimTime': [1.0, 0.5]},
                                   'cards': {'HQ-22': [S[PLAN]['UIName'], S[PLARF]['UIName']], 'HQ-9A': [S[PLARF]['UIName'], S[PLAN]['UIName']]}}
    print('HQ-11 PAC-3', rec['osama_hq11_pac3_1128'])
