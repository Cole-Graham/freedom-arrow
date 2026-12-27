"""Infantry rebalance, items 1 and 2 (Lateralus 26 Dec 2026, thread 1568104480459722894; sheet 1sZBtoXzO7sL27HBw4ruFi2Nf08AeTL8SZSep7H0lwIU, tabs Squads
and Weapons; go 21:14).
1. One main gun per soldier. 13:31: "individual soldiers are never allowed to have more than 1 small arms weapon"; 14:44: "Remove rifles, don't remove
   the shotguns". Main guns are all small arms and the magazine launchers M32, MGL-140, RBG-6 and M-25; GM-94, TKB-0257 and ARWEN 37 are secondary.
   The man keeps the special gun (it becomes his primary weapon) and loses the rifle. No squad loses men, HP or price. Delta Force CQC: the 3 M1014 go
   from the M32 men to 3 riflemen, who lose the HK 416.
   Small elite teams (6 men or less, no MANPADS or powerful anti-tank weapon) keep both guns, and each two-gun man brings half the ammunition for both.
   The game has one ammunition value per weapon and squad, so Quantity = round(Quantity x (carriers - two-gun men / 2) / carriers). Pararescue keep 40
   M1014 rounds per man ("Just keep it at 40").
2. The slugs buffed to 7.0 in 0.6 go down to 5.5 (21:14: "only lower their damage to 5.5 instead of 4.8"): M1014, Benelli M4 / M3T, L128A1, SPAS-12 (359),
   KS-K (363), QBS-09 (2012132). Penetration at max range stays 8; KS-23 stays 3.5.
Weapon list (22:30: "the weapon order on stat card of marine raiders CQC changed ... make sure the weapon order didn't change for the other units either"): a
squad with every SquadWeapons.Order at 0 lists its weapons in member order, so the men who lost their rifles moved the shotgun or launcher to the top.
Such a squad gets Order 1..n in the order it had before.
unit_standards.main_guns checks rule 1 on every later build."""
# unit: (name, men, rifle that goes, how many, gun that stays)
REMOVE = {
    70: ('Marine Raiders', 14, 'Mk18 CQBR', 4, 'M1014'), 518: ('Zaliukai', 9, 'HK 416A5', 2, 'Benelli M4'), 130: ('SSO', 8, 'AK-15', 2, 'KS-K'),
    129: ('Rosgvardia', 7, 'AK-105', 2, 'KS-23'), 613: ('BARS Igla', 8, 'AK-74M', 2, 'MR-155'), 1191: ('Sea Dragons 蛟龙', 8, 'QBZ URGI', 2, 'QBS-09'),
    62: ('Troopers AT', 9, 'M4A1', 1, 'M-25 CDTE'), 701: ('Troopers', 9, 'M4A1', 1, 'M-25 CDTE'), 706: ('Troopers AA', 9, 'M4A1', 1, 'M-25 CDTE'),
    449: ('Combat Engineers', 9, 'M4A1', 1, 'M-25 CDTE'), 1012: ('SF Assault', 8, 'QBZ-191', 2, 'KS-K'),
    5056: ('ASSC', 7, 'T91 CQC', 2, 'M1014'), 5036: ('Marine Frogmen CQC', 7, 'T91 CQC', 2, 'MGL-140'), 5040: ('ROC Riflemen', 7, 'T-112', 1, 'MGL-140'),
    5039: ('ROC Riflemen T112', 7, 'T-112', 1, 'MGL-140')}
DELTA, DELTA_MEN = 150, 12
# unit: (name, two-gun men, {weapon: (rounds per man before, after)})
HALF = {
    470: ('Green Berets', 2, {'HK 416 D10RS': (160, 107), 'M1014': (80, 40)}), 276: ('Pararescue', 2, {'HK 416 D10RS': (200, 150)}),
    527: ('SUV', 2, {'RBG-6': (120, 60), 'Benelli M4': (96, 48)}), 137: ('FSB Snaipery', 2, {'PPK-20': (180, 135), 'VSSK': (60, 30)}),
    345: ('FSB Snaipery', 1, {'AK-12K': (180, 135), 'T-5000': (60, 30)}), 1187: ('Flying Tigers SDU 飞虎队', 1, {'SIG 516': (160, 133), 'SPAS-12': (96, 80)})}
SLUGS, OLD, NEW = (359, 363, 2012132), 7.0, 5.5


def apply(t, g, ok, rec):
    U, W, A, WA = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    name = lambda i: W[i]['HUDName'].strip() if i else None
    men = lambda u: sorted((m for m in t['SquadMembersJson'].values() if m and m['UnitId'] == u), key=lambda m: m['Id'])
    count = lambda u, gun: sum(name(m.get(k)) == gun for m in men(u) for k in ('PrimaryWeaponId', 'SpecialWeaponId'))
    def shown(u):
        # the card's weapon list: SquadWeapons.Order, then weapon Id; member order when every Order is 0 (docs/engine/infantry-casualty-and-weapon-order.md 2.1)
        guns = list(dict.fromkeys(m.get(k) for m in men(u) for k in ('PrimaryWeaponId', 'SpecialWeaponId') if m.get(k)))
        order = {r['WeaponId']: r.get('Order') or 0 for r in t['SquadWeaponsJson'].values() if r and r['UnitId'] == u}
        return sorted(guns, key=lambda i: (order.get(i, 10 ** 9), i)) if any(order.values()) else guns
    lists = {u: shown(u) for u in (*REMOVE, DELTA) if u in U}
    out = {'removed': {}, 'half_ammo': {}, 'weapon_order': {}}
    for u, (hud, n, rifle, k, keep) in REMOVE.items():
        if u not in U and u >= 5000:continue   # ROC: dev builds only
        squad = men(u); two = [m for m in squad if name(m['PrimaryWeaponId']) == rifle and name(m.get('SpecialWeaponId')) == keep]
        ok(U[u]['HUDName'].strip() == hud and len(squad) == n and len(two) == k, ('two-gun men', u, hud, len(squad), len(two)))
        was, kept = count(u, rifle), count(u, keep)
        for m in two:g.put('SquadMembersJson', m['Id'], {'PrimaryWeaponId': m['SpecialWeaponId'], 'SpecialWeaponId': 0})
        ok(count(u, rifle) == was - k > 0 and count(u, keep) == kept and len(men(u)) == n, ('after', hud))
        out['removed'][hud] = f'{rifle} {was} -> {was - k}'
    squad = men(DELTA)
    m32 = [m for m in squad if name(m['PrimaryWeaponId']) == 'M32 MGL' and name(m.get('SpecialWeaponId')) == 'M1014']
    rifles = [m for m in squad if name(m['PrimaryWeaponId']) == 'HK 416 D10RS' and not m.get('SpecialWeaponId')]
    ok(len(squad) == DELTA_MEN and len(m32) == 3 and len(rifles) == 5, ('Delta Force CQC', len(squad), len(m32), len(rifles)))
    shotgun = m32[0]['SpecialWeaponId']
    for m in m32:g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': 0})
    # the three who die last of the plain riflemen, so the shotguns stay in the squad about as long as before
    for m in sorted(rifles, key=lambda m: (m['DeathPriority'], m['Id']))[:3]:g.put('SquadMembersJson', m['Id'], {'PrimaryWeaponId': shotgun})
    ok([count(DELTA, x) for x in ('HK 416 D10RS', 'M1014', 'M32 MGL', 'Mk.46 sup.')] == [3, 3, 3, 3], 'Delta Force CQC: 3 each')
    out['removed']['Delta Force'] = 'HK 416 D10RS 6 -> 3'
    for u, before in lists.items():
        if shown(u) != before:
            rows = {r['WeaponId']: r for r in t['SquadWeaponsJson'].values() if r and r['UnitId'] == u}
            ok(set(rows) >= set(before) and not any(r.get('Order') for r in rows.values()), ('weapon list without an order', u, before))
            # rows of weapons nobody carries (SSO: GP-34 and RPO-M, base game) go last
            for i, w in enumerate(before + sorted(set(rows) - set(before)), 1):g.put('SquadWeaponsJson', rows[w]['Id'], {'Order': i})
            out['weapon_order'][U[u]['HUDName'].strip()] = [name(w) for w in before]
        ok(shown(u) == before, ('weapon list as before', u, [name(w) for w in shown(u)]))
    for u, (hud, k, guns) in HALF.items():
        ok(U[u]['HUDName'].strip() == hud and len(men(u)) <= 6, ('small team', u, U[u]['HUDName'], len(men(u))))
        for gun, (before, after) in guns.items():
            n = count(u, gun); rows = [r for r in WA.values() if r and r['UnitId'] == u and name(r['WeaponId']) == gun]
            ok(len(rows) == 1 and rows[0]['Quantity'] == before and after == round(before * (n - k / 2) / n), ('half ammo', hud, gun, n, rows))
            g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'Quantity': after})
        out['half_ammo'][f'{hud} {u}'] = {x: list(v) for x, v in guns.items()}
    slugs = sorted(a['Id'] for a in A.values() if a and a.get('Damage') == OLD and any(W[r['WeaponId']]['Type'] == 40 for r in WA.values() if r and r['AmmunitionId'] == a['Id']))
    ok(slugs == sorted(SLUGS), ('shotgun rounds at 7.0', slugs))
    for i in SLUGS:g.put('AmmunitionsJson', i, {'Damage': NEW})
    out['slugs'] = {'rounds': list(SLUGS), 'damage': [OLD, NEW]}
    rec['infantry_main_guns_1226'] = out
    return out
