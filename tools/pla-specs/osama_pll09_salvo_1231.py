"""PLL-09: smaller salvo. Osama 31 Dec 2026, 21:52 and 21:55: "Pll-09 we gotta fix that", "No the fucking salvo is too big on the pll" (Virgil V803). A short, medium and long fire mission is 3 / 6 / 9 shells instead of 10 / 20 / 30: the base game's row for the M109A6, M109A7,
2S19M1 and every mortar, and the salvo of the PLL-05, PLZ-10 and PLZ-25, which got the same 8 smoke shells on 27 Nov. He named the fault, the number is Virgil's. The gun has one weapon row, so explosive and smoke missions change together. Reload, 40 explosive and 8 smoke shells
and the price stay. Only the PLL-09 uses this row. The other Chinese 122 mm guns keep 10 / 20 / 30 until he says so."""
GUN, UNIT, LIKE = 2010461, 1037, 'Howitzer 155 M284 M109A6'
KEYS = ('ShortGroundAttackBurst', 'NormalGroundAttackBurst', 'LongGroundAttackBurst')


def apply(t, g, ok, rec):
    W, WA = t['WeaponsJson'], t['WeaponAmmunitionsJson']; salvo = lambda w: [w[k] for k in KEYS]; was = salvo(W[GUN]); new = salvo(next(w for w in W.values() if w and w['Name'].strip() == LIKE))
    ok(W[GUN]['Name'] == 'PLA PLL-09 122 mm howitzer' and was == [10, 20, 30] and new == [3, 6, 9], ('PLL-09 salvo', was, new)); ok({r['UnitId'] for r in WA.values() if r and r['WeaponId'] == GUN} == {UNIT}, 'only the PLL-09 fires this gun')
    g.put('WeaponsJson', GUN, dict(zip(KEYS, new))); rec['osama_pll09_salvo_1231'] = [was, new]
    return f'{was} -> {new}'
