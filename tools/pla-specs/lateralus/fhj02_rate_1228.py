"""FHJ-02 rate and ammunition (Lateralus 28 Dec 2026 10:32 PST, thread Lateralus4 1580640410185764885): "FHJ-02: 1.0s between shots, 12s reload, ammo 28 -> 21
(4 -> 3 salvos)". Replaces the values of osama_fhj84_fhj02_1227.py: 0.5 -> 1.0 s between shots, reload 20 -> 12 s. The salvo of 7 takes 6 s (was 3), a cycle 18 s
(was 23), so 18.3 -> 23.3 rockets per minute. FHJ-02 Team (1177): 28 -> 21 rockets. The hidden FHJ-02 Incendiary Team (1180) fires the same weapon and keeps its 14."""
FHJ02, TEAM = 2013057, 1177


def apply(t, g, ok, rec):
    w = t['WeaponsJson'][FHJ02]
    ok((w['HUDName'], w['MagazineSize'], w['ShotsPerBurstMin'], w['ShotsPerBurstMax'], w['TimeBetweenShotsInBurst'], w['MagazineReloadTimeMin'], w['MagazineReloadTimeMax'])
       == ('FHJ-02', 7, 7, 7, 0.5, 20.0, 20.0), 'FHJ-02 before')
    rows = [r for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] == TEAM and r['WeaponId'] == FHJ02]
    ok(t['Units'][TEAM]['HUDName'].strip() == 'FHJ-02 Team' and [r['Quantity'] for r in rows] == [28], 'FHJ-02 Team with 28 rockets')
    g.put('WeaponsJson', FHJ02, {'TimeBetweenShotsInBurst': 1.0, 'MagazineReloadTimeMin': 12.0, 'MagazineReloadTimeMax': 12.0})
    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'Quantity': 21})
    ok(rows[0]['Quantity'] == 3 * w['MagazineSize'], '3 full salvos')
    rec['fhj02_rate_1228'] = {'between_shots': [0.5, 1.0], 'reload': [20.0, 12.0], 'rockets': [28, 21]}
    return rec['fhj02_rate_1228']
