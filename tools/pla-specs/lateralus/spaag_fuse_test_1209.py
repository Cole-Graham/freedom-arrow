"""Intercept-gun proximity fuse test (Lateralus 9 Dec 2026 11:0x PST, thread Lateralus3: "go and build the next dev build", on BA Codex's
revised plan). Online, SPAAG guns miss SEAD missiles much more than in the editor; the M230LF (fuse 3, blast 3) is the steady exception.
Game code (BA 27085931, ShellHitSystem.InternalUpdate 0x8BC01C): a fuse hit does damage x clamp01(1 - distance / HealthAOERadius), so a fuse
needs a blast radius larger than the burst distance. Read from game code; not proven in a game.
- Every direct-fire round that can target projectiles (TrajectoryType 10/400, TargetType & 128|256|512|1024), except the LY-1 pulse:
  RadioFuseDistance -> max(current, 5), HealthAOERadius -> max(current, 10).
- Comparison pair in 0.9.12-dev.4: Pantsir 30 mm (60) fuse 5 / blast 10; Tunguska 30 mm (231) fuse 5 / blast 5. Standardized for
  0.9.12-rc.1 (Lateralus 9 Dec 14:1x 'The fuse fix worked great, standardize the test units'): Tunguska 5 / 10 like every other gun.
- LY-1 pulse 2019446: fuse 15, blast 20 (ly1_nofuse_1208 set its fuse 0 in dev.2)."""
LY1, PANTSIR, TUNGUSKA = 2019446, 60, 231
FUSE, BLAST, LY1_FUSE, LY1_BLAST = 5.0, 10.0, 15.0, 20.0


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    ok(A[PANTSIR]['HUDName'] == A[TUNGUSKA]['HUDName'] == '30x165mm', ('Pantsir/Tunguska rounds', A[PANTSIR]['HUDName'], A[TUNGUSKA]['HUDName']))
    ok(A[LY1]['HUDName'] == 'LY-1 laser pulse', 'LY-1 pulse row')
    out = {}
    for i, a in sorted(A.items()):
        if a.get('TrajectoryType') not in (10, 400) or not (a.get('TargetType') or 0) & (128 | 256 | 512 | 1024):
            continue
        f0, b0 = a.get('RadioFuseDistance') or 0.0, a.get('HealthAOERadius') or 0.0
        if i == LY1:
            f, b = LY1_FUSE, LY1_BLAST
        else:
            f, b = max(f0, FUSE), max(b0, BLAST)
        g.put('AmmunitionsJson', i, {'RadioFuseDistance': f, 'HealthAOERadius': b})
        out[i] = {'name': a.get('HUDName'), 'fuse': [f0, f], 'blast': [b0, b]}
    ok(len(out) >= 15 and PANTSIR in out and TUNGUSKA in out and LY1 in out, ('intercept guns found', len(out)))
    rec['spaag_fuse_test_1209'] = out
    return out
