"""Light MLRS pass (Osama 1 Dec 2026 23:2x PST: "Grad, PHL-11 and Lynx MLRS are the units I want to change right now, their range should be 2700,
penetration is 25mm, damage is 9, Grads to 160 pts and Lynx MRL to 100 pts and 2 availability").
- 9K51 Grad (92), PHZ-11 (6024, the Grad copy on the PHL-11 model; the old PHL-11 card 922 is hidden) and Lynx MRL (1437, Lynx 66 107 mm).
- Range 2700 m on the card = GroundRange 1350 stored (the card shows twice the stored value) on every rocket these three fire.
- HE rockets (Grad 122 HE 66, shared by Grad and PHZ-11 only; Lynx 107 mm HE 2021527): Damage 10.3 -> 9, penetration 45 -> 25.
- Grad and PHZ-11 100 -> 160 pts. Lynx MRL 60 -> 110 pts (23:3x 'Lynx MRL should be 110 actually'; was 100 at 23:2x), PLAAF card 4 -> 2.
- HE rockets IgnoreCover 0.21 -> 0 (23:4x 'remove its ignore cover' 'on the Grad-style MLRS'; vanilla Grad HE 0.12). Incendiary keeps vanilla 1.0.
- Tank Hunters 坦克杀手 (1139, PLAAF card, no loadouts) 55 -> 40 (23:3x 'tank hunters to 40 points').
Runs at the end of the plb block (after the PHZ-11 = Grad module)."""
GRAD, PHZ, LYNX, TH = 92, 6024, 1437, 1139
HE = (66, 2021527)
RANGE = 1350.0


def apply(t, g, ok, rec):
    U, WA, A, SA = t['Units'], t['WeaponAmmunitionsJson'], t['AmmunitionsJson'], t['SpecializationAvailabilitiesJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok([U[u]['HUDName'].strip() for u in (GRAD, PHZ, LYNX)] == ['9K51 Grad', 'PHZ-11', 'Lynx MRL'], 'Grad 92, PHZ-11 6024, Lynx MRL 1437')
    ammo = sorted({r['AmmunitionId'] for u in (GRAD, PHZ, LYNX) for r in rows('WeaponAmmunitionsJson', UnitId=u)})
    users = {a: {r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == a} for a in ammo}
    ok(all(us <= {GRAD, PHZ, LYNX} for us in users.values()), ('rocket rows used only by these three', {a: sorted(us) for a, us in users.items()}))
    ok(set(HE) <= set(ammo) and all(A[a]['IgnoreCover'] == 0.21 for a in HE) and all(A[a]['Damage'] == 10.3 and A[a]['PenetrationAtGroundRange'] == 45.0 for a in HE), 'HE rockets 10.3 dmg / 45 pen')
    before = {a: (A[a]['Name'], A[a]['GroundRange'], A[a]['Damage'], A[a]['PenetrationAtGroundRange']) for a in ammo}
    for a in ammo:
        f = {'GroundRange': RANGE}
        if a in HE: f.update({'Damage': 9.0, 'PenetrationAtGroundRange': 25.0, 'PenetrationAtMinRange': 25.0, 'IgnoreCover': 0.0})
        g.put('AmmunitionsJson', a, f)
    ok(U[TH]['HUDName'] == 'Tank Hunters 坦克杀手' and U[TH]['Cost'] == 55 and not U[TH].get('OriginalCost'), ('Tank Hunters 1139 at 55', U[TH].get('Cost')))
    for u, c in ((GRAD, 160), (PHZ, 160), (LYNX, 110), (TH, 40)): g.put('Units', u, {'Cost': c})
    card = rows('SpecializationAvailabilitiesJson', UnitId=LYNX)
    ok(len(card) == 1 and card[0]['MaxAvailabilityXp0'] == 4, ('Lynx MRL card', card))
    g.put('SpecializationAvailabilitiesJson', card[0]['Id'], {'MaxAvailabilityXp0': 2})
    ok(all(A[a]['GroundRange'] == RANGE for a in ammo) and all((A[a]['Damage'], A[a]['PenetrationAtGroundRange'], A[a]['IgnoreCover']) == (9.0, 25.0, 0.0) for a in HE)
       and [U[u]['Cost'] for u in (GRAD, PHZ, LYNX, TH)] == [160, 160, 110, 40] and SA[card[0]['Id']]['MaxAvailabilityXp0'] == 2, 'light MLRS values set')
    rec['osama_light_mlrs_1201'] = {'before': before, 'range_stored': RANGE, 'he': list(HE), 'cost': {'Grad': 160, 'PHZ-11': 160, 'Lynx MRL': 110, 'Tank Hunters': 40},
                                    'lynx_cards': 2}
    print('LIGHT MLRS 1201', rec['osama_light_mlrs_1201'])
