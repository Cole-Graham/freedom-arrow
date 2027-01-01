"""Kampfschwimmer without the Enforcer: the German squads' own Panzerfaust 3 in its place. Osama 31 Dec 2026 22:39: "For the Seebatalion, make them a regular SF recon team with regular AT weapon", read by Virgil (V818) as the German Navy's
special forces card of spec 92, not the sniper card "Scharfschützen Seebataillon". Four rounds as in the Heimatschutz. Four men, optics, stealth and armour stay; 65 points instead of 100, what a Green Berets card with an AT weapon costs (Virgil V828). The Enforcer stays with the Verkenners and the NLMARSOF."""
CARD, LIKE, OUT, IN = 'EU DE Kampfschwimmer', 'EU DE Heimatschutz', 'Enforcer', 'Panzerfaust 3-IT'


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, W = t['Units'], t['WeaponsJson']; rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]; unit = lambda n: next(i for i, u in U.items() if u and u.get('Name') == n); u, like = unit(CARD), unit(LIKE)
    of = lambda x, tab, hud: [r for r in rows(tab, UnitId=x) if W[r['WeaponId']]['HUDName'] == hud]; (wa,), (sw,), (new,), (order,) = of(u, 'WeaponAmmunitionsJson', OUT), of(u, 'SquadWeaponsJson', OUT), of(like, 'WeaponAmmunitionsJson', IN), of(like, 'SquadWeaponsJson', IN); old = wa['WeaponId']; (man,) = rows('SquadMembersJson', UnitId=u, SpecialWeaponId=old)
    g.put('SquadMembersJson', man['Id'], {'SpecialWeaponId': new['WeaponId']}); g.put('SquadWeaponsJson', sw['Id'], {'WeaponId': new['WeaponId']}); g.put('WeaponAmmunitionsJson', wa['Id'], {'WeaponId': new['WeaponId'], 'AmmunitionId': new['AmmunitionId'], 'Quantity': new['Quantity']})
    ok(U[u]['Cost'] == 100, (CARD, 'price before', U[u]['Cost'])); g.put('Units', u, {'Cost': 65})
    left = sorted({U[r['UnitId']]['HUDName'] for r in rows('SquadMembersJson', SpecialWeaponId=old)}); ok(len(rows('SquadMembersJson', UnitId=u)) == 4 and not of(u, 'WeaponAmmunitionsJson', OUT) and left, (CARD, 'four men, no Enforcer; others keep it', left))
    rec['osama_kampfschwimmer_1231'] = {'rounds': new['Quantity'], 'cost': U[u]['Cost'], 'Enforcer left with': left}; return rec['osama_kampfschwimmer_1231']
