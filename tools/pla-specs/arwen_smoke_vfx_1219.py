"""Lateralus 19 Dec 2026 (thread 1583991972694196339, "go on the rest"): live logs 15-19 Dec, 8 sessions: "Smoke collection is null or empty!
Ammo name=PLA infantry ARWEN 37 smoke". The round (3000004) makes smoke (GenerateSmoke, 10 m, 10 s) but uses the 40 mm HE grenade effect,
which has no smoke cloud. Vanilla's only 10 m smoke round (585, Special SmokeScreen Zombie) uses AMMUNITION_VFX_PRESET_Smoke_INFANTRY_Ability;
the ARWEN smoke round now uses that effect. Smoke radius, duration and damage are unchanged. Not yet tested in a game."""
SMOKE = 3000004
OLD = 'AMMUNITION_VFX_PRESET_GRENADE_40-45mm_HE'
NEW = 'AMMUNITION_VFX_PRESET_Smoke_INFANTRY_Ability'


def apply(t, g, ok, rec):
    a = t['AmmunitionsJson'].get(SMOKE)
    ok(a and a.get('HUDName') == '37 mm smoke' and a.get('GenerateSmoke') is True and a.get('FXPreset') == OLD,
       ('ARWEN 37 smoke round before', a and {k: a.get(k) for k in ('HUDName', 'GenerateSmoke', 'FXPreset')}))
    ok(any(r and r.get('FXPreset') == NEW for r in t['AmmunitionsJson'].values()), ('vanilla smoke effect exists', NEW))
    g.put('AmmunitionsJson', SMOKE, {'FXPreset': NEW})
    rec['arwen_smoke_vfx_1219'] = {'ammo': SMOKE, 'FXPreset': [OLD, NEW]}
    return f'ARWEN 37 smoke effect {OLD} -> {NEW}'
