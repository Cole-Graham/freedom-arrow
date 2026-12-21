"""ZTQ-15: the 40 mm grenade launcher before the 12.7 mm HMG (Osama 20 Dec 2026 21:1x PST, thread 1567745029781454889: "the ZTQ-15 does not
shoot its agl if its hmg is firing, you'd have to turn off the hmg for the agl to fire"; 21:2x: "if we priority swap the hmg and agl it should
let us shoot the agl and the hmg shoots when the agl can't right").
Cause (read from GameAssembly 1.5.0 and the ripped vanilla prefab, 20 Dec): the ZTQ-15's data turret uses the vanilla Kurganets 57 mm turret
prefab, whose four weapon points share one elevating part (weapon_0_1_2_3). On a shared part only the turret's active weapon (lowest
WeaponPriority with a target) elevates; the others take its pitch (WeaponRotationSystem) and fire only when that pitch is inside their round's
launch margin (IsWeaponWithingAimingMargin). The HMG (priority 2) shoots flat, the LG3 (priority 3) lobs, so the LG3 was never aimed while the
HMG had the lead.
Change: LG3 40 mm AGL priority 2, QJC-88 12.7 mm priority 3. The LG3 has more range (500 against 400), damage (2.0 with a 10 radius against
0.8) and far penetration (40 against 20). The 105 mm (0) and the coaxial MG (1) keep their places. One turret row, so the ZTQ-15, ZTQ-15
Recon, ZTQ-15 Light and the dev-only 1L test copy all change. A stopgap: the weapons still share the elevating part, so the HMG joins only when its pitch fits or the LG3 has no target, and the LG3 still
waits while the 105 mm or the coaxial MG has the lead. The full fix is a turret prefab with separate elevating parts."""
TURRET = 2019471
UNITS = {'PLA ZTQ-15', 'PLA ZTQ-15 Recon', 'PLA ZTQ-15 Light', 'PLA ZTQ-15 TEST 1L'}
BEFORE = [('105 mm high-pressure rifled gun', 0), ('Type 86 7.62 mm', 1), ('QJC-88 12.7 mm', 2), ('LG3 40 mm AGL', 3)]
WANT = {'105 mm high-pressure rifled gun': 0, 'Type 86 7.62 mm': 1, 'LG3 40 mm AGL': 2, 'QJC-88 12.7 mm': 3}


def apply(t, g, ok, rec):
    U, W, TW = t['Units'], t['WeaponsJson'], t['TurretWeaponsJson']
    users = {r['UnitId'] for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == TURRET}
    users |= {t['ModificationsJson'][o['ModificationId']]['UnitId'] for o in t['OptionsJson'].values() if o and any(o.get(f'Turret{i}Id') == TURRET for i in range(21))}
    names = {U[u]['Name'] for u in users}
    ok(names and names <= UNITS and t['TurretsJson'][TURRET]['ModelFileName'] == 'RU_Kurganets/RU_Kurganets57mm', (TURRET, 'ZTQ-15 family turret on the Kurganets 57 mm prefab', sorted(names)))
    rows = sorted([r for r in TW.values() if r and r['TurretId'] == TURRET], key=lambda r: r['Order'])
    ok([(W[r['WeaponId']]['HUDName'], r['WeaponPriority']) for r in rows] == BEFORE, ('ZTQ-15 before: HMG 2, AGL 3', [(W[r['WeaponId']]['HUDName'], r['WeaponPriority']) for r in rows]))
    for r in rows:
        if r['WeaponPriority'] != WANT[W[r['WeaponId']]['HUDName']]: g.put('TurretWeaponsJson', r['Id'], {'WeaponPriority': WANT[W[r['WeaponId']]['HUDName']]})
    got = {W[r['WeaponId']]['HUDName']: r['WeaponPriority'] for r in rows}
    ok(got == WANT and [r['Order'] for r in rows] == [0, 1, 2, 3], ('ZTQ-15: AGL 2, HMG 3, weapon points unchanged', got))
    rec['osama_ztq15_agl_priority_1220'] = {'turret': TURRET, 'units': sorted(names), 'priority': got}
    return rec['osama_ztq15_agl_priority_1220']
