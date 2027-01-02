"""SR-5 = a stat clone of the M142 HIMARS (Osama 1 Jan 2027 16:17, thread 1567745029781454889, with a picture of both cards: "China's SR-5 should be a stat clone of the himars"). Unit, armour, launchers, range, damage and spread were the same already. What was left is in its two
Fire Dragon 70 rounds, which only the SR-5 fires: supply per rocket 300 -> 660 kg (HE and cluster; it was set to the Uragan's on 3 Dec), and for the HE rocket ignore cover 16.2 % -> none and the overpressure radius 60 -> 45. All values are copied from the HIMARS' rows, so a later change there needs
this section after it. Names, pictures and sounds stay. The HIMARS' fourth load, two PrSM for +50, has no SR-5 counterpart (removed 6 Dec, Lateralus: the real SR-5 does not fire the Fire Dragon 480)."""
SR5, HIMARS = 934, 11
PAIRS = {2017460: 928, 2017461: 929, 2017462: 34}      # HE, cluster, ballistic missile
LOOK = ('Id', 'Name', 'HUDName', 'HUDIcon', 'HUDMultiplier', 'ModelFileName', 'AudioPreset', 'FXPreset', 'VfxCountPerShot', 'VfxCountPerShotMax')


def apply(t, g, ok, rec):
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']; out = {}
    ok((U[SR5]['Name'], U[HIMARS]['Name']) == ('PLA SR-5', 'M142 HIMARS') and U[SR5]['Cost'] == U[HIMARS]['Cost'], 'SR-5 and HIMARS')
    for mine, his in PAIRS.items():
        ok({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == mine} == {SR5}, ('only the SR-5 fires it', A[mine]['Name']))
        d = {k: A[his].get(k) for k in set(A[his]) | set(A[mine]) if k not in LOOK and (A[his].get(k) or 0) != (A[mine].get(k) or 0)}
        d = {k: (0 if v is None else v) for k, v in d.items()}; out[A[mine]['Name']] = {k: [A[mine].get(k), v] for k, v in d.items()}
        if d: g.put('AmmunitionsJson', mine, d)
    ok(set().union(*[set(v) for v in out.values()]) <= {'SupplyCost', 'IgnoreCover', 'OverpressureRadius'}, ('SR-5: no other difference than these', out))
    return out
