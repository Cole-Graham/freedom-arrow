"""QBZ-192 as a suppressed rifle (Lateralus 9 Dec 2026 12:1x PST, thread Lateralus3: "add suppressed trait to QBZ-192 and make sure its
configured properly as a suppressed rifle").
Weapon 2013087 'QBZ-192' (8 squads). Set up like the vanilla AK-74 SSO (weapon 124), the suppressed short rifle with the same round stats:
- Silent False -> True (the suppressed trait on the card; the game reads Weapon.Silent).
- AudioPreset AK74M -> the AK-74 SSO suppressed sound.
Round 2013088 (Damage 1.8, GroundRange 250) unchanged: the SSO's 5.45 T3 round is also 1.8 / 250. CQC is already on. Weapon model unchanged.
QBZ-192 MLOK (2021554) is a separate weapon and unchanged."""
W_ID, DONOR = 2013087, 124


def apply(t, g, ok, rec):
    W = t['WeaponsJson']
    w, d = W[W_ID], W[DONOR]
    ok(w['HUDName'] == 'QBZ-192' and d['HUDName'] == 'AK-74 SSO' and d['Silent'] and 'Suppressed' in d['AudioPreset'], ('QBZ-192 / AK-74 SSO rows', w['HUDName'], d['HUDName']))
    ok(w.get('CQC') is True, ('QBZ-192 CQC', w.get('CQC')))
    before = {'Silent': w.get('Silent'), 'AudioPreset': w.get('AudioPreset')}
    g.put('WeaponsJson', W_ID, {'Silent': True, 'AudioPreset': d['AudioPreset']})
    rec['qbz192_suppressed_1209'] = {'weapon': W_ID, 'before': before, 'after': {'Silent': True, 'AudioPreset': d['AudioPreset']}}
    return rec['qbz192_suppressed_1209']
