"""Cheetah 105 autoloader reload 3.5-4.5 s since 1 Jan 2027 (Osama: "cheetah 105 experimental autoloader should be 4-5 second reload", a minute later "ok lets make it 3.5-4.5 seconds"; Virgil V887).
Before: 3-4 s (Osama 20 Dec 2026 22:4x PST, thread 1567745029781454889: "cheetah 105 autoloader reload is 3-4 seconds
not 3 seconds").
The "Experimental Autoloader" option's gun (Tim Gery 10 Dec, cheetah105_autoloader_1210.py: a flat 3.0 s) gets that time here. The manual
XT112 keeps 4-5 s; the option's price and the rounds do not change. Only the Cheetah 105 mounts this gun. Runs last in the ROC scope."""
UNIT, GUN = 'ROC Cheetah 105', 'ROC MainGun 105 Cheetah XT112 Experimental Autoloader'
KEYS, RELOAD = ('MagazineReloadTimeMin', 'MagazineReloadTimeMax'), [3.5, 4.5]


def apply(t, g, ok, rec):
    W, U = t['WeaponsJson'], t['Units']
    u = rec['roc']['cards'][UNIT]['unit']
    guns = [w for w in W.values() if w and w.get('Name') == GUN]
    ok(len(guns) == 1 and guns[0].get('AutoLoaded') is True, (GUN, 'one autoloaded gun row', len(guns)))
    w = guns[0]['Id']
    users = sorted({r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w})
    ok(U[u]['Name'] == UNIT and users == [u], (GUN, 'only the Cheetah 105 mounts it', users))
    ok([W[w][k] for k in KEYS] == [3.0, 3.0], (GUN, 'before: 3.0 - 3.0 s', [W[w][k] for k in KEYS]))
    g.put('WeaponsJson', w, dict(zip(KEYS, RELOAD)))
    ok([W[w][k] for k in KEYS] == RELOAD, (GUN, 'reload'))
    rec['roc_osama_cheetah_reload_1220'] = {'unit': u, 'weapon': w, 'reload': RELOAD}
    return rec['roc_osama_cheetah_reload_1220']
