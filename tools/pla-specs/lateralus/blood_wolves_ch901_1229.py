"""Blood Wolves (China, unit 1183): CH-901 12 -> 8 missiles (Lateralus 29 Dec 2026 11:49 PST, thread 1580640410185764885: "what is the magazine/burst/salvo length of CH-901 on Blood
wolves... I want to lower their ammo to 8"). One launcher, magazine 1, burst 1, so any number works. The Type 100 CSV has its own CH-901 rows (9 missiles) and is not changed."""
WOLVES, CH901 = 1183, 2018447


def apply(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']
    r = [x for x in t['WeaponAmmunitionsJson'].values() if x and x['WeaponId'] == CH901]
    ok(U[WOLVES]['HUDName'].startswith('Blood Wolves') and W[CH901]['HUDName'] == 'CH-901' and W[CH901]['MagazineSize'] == W[CH901]['ShotsPerBurstMax'] == 1
       and [(x['UnitId'], x['Quantity']) for x in r] == [(WOLVES, 12)], ('Blood Wolves CH-901 before', r))
    g.put('WeaponAmmunitionsJson', r[0]['Id'], {'Quantity': 8})
    ok(t['WeaponAmmunitionsJson'][r[0]['Id']]['Quantity'] == 8, 'Blood Wolves: 8 CH-901')
    rec['blood_wolves_ch901_1229'] = {'CH-901': '12 -> 8'}
    return rec['blood_wolves_ch901_1229']
