"""Osama 29 Nov 2026 13:3x PST, thread 1567745029781454889: "giving the Flying Tigers' smoke round 0.1 damage?" (QQ 29 Nov, 3-4 players: the ARWEN 37
smoke on Falcons / Flying Tigers will not fire, "pressing T does nothing"). The smoke round 3000004 has Damage 0.01; the game only uses a round
whose damage against the target comes out above 0 (docs/engine/target-and-ammo-selection.md), and 0.01 can come out as 0 after the armour
and range factors. The less-lethal round (3000002, Damage 0.1) is reported to fire. Smoke round 0.01 -> 0.1, the same as the less-lethal round;
smoke values unchanged. Not yet tested in a game."""
SMOKE = 3000004


def apply(t, g, ok, rec):
    a = t['AmmunitionsJson'].get(SMOKE)
    ok(a and a.get('HUDName') == '37 mm smoke' and a.get('GenerateSmoke') is True and a.get('Damage') == 0.01, ('ARWEN 37 smoke round before', a and {k: a.get(k) for k in ('HUDName', 'Damage', 'GenerateSmoke')}))
    g.put('AmmunitionsJson', SMOKE, {'Damage': 0.1})
    rec['osama_arwen_smoke_dmg_1129'] = {'ammo': SMOKE, 'damage': [0.01, 0.1]}
    print('ARWEN 37 smoke damage 0.01 -> 0.1')
