"""ZBD-86G 30 mm autocannon fires its burst all at once (Lateralus 13 Dec 2026 22:4x PST, thread 1568104480459722894: "the ZBD-86G autocannon is
firing four bullets at once at a slow frequency ... we'll fix that in 0.9.14"; 22:46 "work on ... zbd-86g now").
The weapon is the same row as on the ZSL-92 (2011271: 4-8 shots a burst, 0.45 s apart, 2.1-4.1 s between bursts, same ammunition). The only
difference is the mount: osama_zbd86g_1201 copied the 73 mm gun's mount, which uses the game's UAZ-469 SPG-9 recoilless-rifle turret model
(RU_UAZ469/RU_UAZ469_SPG), a single-shot launcher; the ZSL-92 carries the same gun on the BMD-2 turret model (RU_BMD-2/RU_BMD_2_base_tower, an
autocannon turret). The ZBD-86G mount now uses the ZSL-92 mount's model and turn speed. Not yet tested in game."""
MOUNT = 'PLA ZBD-86G 30 mm autocannon mount'
ZSL92 = 'PLA ZSL-92 package 30 mm'


def apply(t, g, ok, rec):
    T = t['TurretsJson']
    by = lambda n: [r for r in sorted(T.values(), key=lambda r: r['Id']) if r and r.get('Name') == n]
    m, z = by(MOUNT), by(ZSL92)
    ok(len(m) == 1 and len(z) == 1, ('ZBD-86G / ZSL-92 30 mm mounts', [r['Id'] for r in m], [r['Id'] for r in z]))
    ok(m[0]['ModelFileName'] == 'RU_UAZ469/RU_UAZ469_SPG', ('ZBD-86G mount model', m[0]['ModelFileName']))
    g.put('TurretsJson', m[0]['Id'], {'ModelFileName': z[0]['ModelFileName'], 'HorizontalRotationSpeed': z[0]['HorizontalRotationSpeed']})
    rec['lateralus_zbd86g_ac_1213'] = {'mount': m[0]['Id'], 'model': z[0]['ModelFileName']}
    print('ZBD-86G autocannon mount 1213', rec['lateralus_zbd86g_ac_1213'])
