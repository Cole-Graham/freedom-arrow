"""Two faults from the log of 1.0.0-dev.10 (Lateralus 28 Dec 2026 20:14 PST, thread Lateralus2 1572962048705429598: "yes" to the fixes; match 10348626).
1. FB-10 (PGL-625): the game wrote "Seeker activation delay is too big" at each of its 5 launches. fb10_hq17a_1125.py took the engine delay of the HQ-17A (0.15 s) but
   kept the turning speed before ignition at 0. With an engine delay longer than the aim delay the game divides the launch angle (30) by that speed
   (ProjectileSpawnerHelper.SpawnMissile, build 27569374), so the time was infinite. Engine delay 0: it takes the normal turning speed, 30 / 90 = 0.33 s.
2. JRVG-1 76 mm HE (proximity): its effect AMMUNITION_VFX_PRESET_ROUND_57mm_HE has nothing for a burst by proximity fuse ("Impact effect collection for
   hitType=RadioFuseHit is null or empty"), so the burst was not seen. Now the effect of the vanilla 57 mm proximity round (Derivatsiya, XM30). The size stays."""
FB10, PGL, JRVG = 2009373, 920, 2009953
OLD_FX, NEW_FX = 'AMMUNITION_VFX_PRESET_ROUND_57mm_HE', 'AMMUNITION_VFX_PRESET_ROUND_DERIVATSIYA_57mm_HE'


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    f, j = A[FB10], A[JRVG]
    ok((f['HUDName'], f['AimStartDelay'], f['MainEngineIgnitionDelay'], f['PreEgnitionRotationSpeed'], f['LaunchMarginAngle'], f['RotationSpeed'])
       == ('FB-10 ammunition', 0, 0.15, 0, 30, 90), 'FB-10 before')
    ok((j['FXPreset'], j['RadioFuseDistance']) == (OLD_FX, 7) and (A[201]['FXPreset'], A[201]['RadioFuseDistance']) == (NEW_FX, 7), 'JRVG-1 round and the vanilla 57 mm proximity round')
    g.put('AmmunitionsJson', FB10, {'MainEngineIgnitionDelay': 0.0})
    g.put('AmmunitionsJson', JRVG, {'FXPreset': NEW_FX})
    ok(not [i for i, a in A.items() if a and a.get('FXPreset') == OLD_FX and (a.get('RadioFuseDistance') or 0) > 0], 'no proximity round with the effect that has no proximity burst')
    rec['dev10_log_fixes_1228'] = {'fb10_engine_delay': [0.15, 0.0], 'jrvg_fx': [OLD_FX, NEW_FX]}
    return rec['dev10_log_fixes_1228']
