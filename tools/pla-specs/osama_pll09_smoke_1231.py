"""PLL-09: 20 smoke shells instead of 8. Osama 31 Dec 2026, 21:52: "Pll-09 we gotta fix that" (Virgil V801). Its shortest fire mission is 10 shells (the base game's row for a 122 mm howitzer, 2S1), so 8 did not fill one salvo; it was the only unit for which that is so. 20 = two salvos, as its
sister guns PLZ-70 and PLZ-07B with the same calibre and salvo, and as it was before his "PLL-09 8 smoke" of 27 Nov (osama_arty_smoke_1127.py). Explosive shells, price and weight stay. A full load of smoke needs 800 supply instead of 320 (40 a shell)."""
ROW, UNIT, WAS, NOW = 2018960, 1037, 8, 20
SISTERS = {2018962: 1040, 2018964: 931}      # PLZ-70, PLZ-07B


def apply(t, g, ok, rec):
    U, A, W, WA = t['Units'], t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson']; r = WA[ROW]; burst = lambda x: W[x['WeaponId']]['ShortGroundAttackBurst']
    ok(r['UnitId'] == UNIT and U[UNIT]['HUDName'].strip() == 'PLL-09' and A[r['AmmunitionId']].get('GenerateSmoke') and r['Quantity'] == WAS and burst(r) == 10, ('PLL-09 smoke row', r))
    ok(all(WA[i]['UnitId'] == u and WA[i]['Quantity'] == NOW and burst(WA[i]) == 10 for i, u in SISTERS.items()), 'PLZ-70 and PLZ-07B carry 20 at a salvo of 10')
    g.put('WeaponAmmunitionsJson', ROW, {'Quantity': NOW}); rec['osama_pll09_smoke_1231'] = [WAS, NOW]
    return f'{WAS} -> {NOW}'
