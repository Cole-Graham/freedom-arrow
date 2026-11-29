"""Chinese Airborne 空降兵 (1136): 6 PF-89B rounds (Osama 29 Nov 2026 04:2x PST, thread 1567745029781454889: "hotfix time...Chinese airborne need 6
ammo to their disposable PF-89B at weapons"). 0.9.8 had 1 (the leader's PF-89B, which replaced the PF-98 with 6 rounds, osama_pf89b_1128.py).
A disposable is one round per carrier (disposable_launchers_1123.py), so 6 rounds = 6 carriers x 1: the leader plus the 4 QMK riflemen and the
QBU-191 marksman (all without a special weapon) carry one PF-89B each. The 4 riflemen move to death priority 3 like every rifleman with a
disposable AT weapon (infantry_order_1122.py); the leader (1) and marksman (2) keep theirs. Men, primary weapons, price (80) and armour unchanged."""
UID = 1136
RIFLE = (2014861, 2014862, 2014863, 2014864)
DMR = 2014858


def apply(t, g, ok, rec):
    U, W, SM, WA = t['Units'], t['WeaponsJson'], t['SquadMembersJson'], t['WeaponAmmunitionsJson']
    men = lambda: [m for m in SM.values() if m and m['UnitId'] == UID]
    pf = rec['osama_pf89b_1128']['weapon']
    ok(U[UID]['HUDName'] == 'Airborne 空降兵' and W[pf]['HUDName'] == 'PF-89B', 'Airborne 1136, PF-89B')
    ok(sum(m.get('SpecialWeaponId') == pf for m in men()) == 1 and all(not SM[i].get('SpecialWeaponId') and SM[i]['DeathPriority'] == 4 for i in RIFLE)
       and not SM[DMR].get('SpecialWeaponId') and W[SM[DMR]['PrimaryWeaponId']]['HUDName'] == 'QBU-191', ('Airborne: 1 PF-89B carrier before', [(m['Id'], m.get('SpecialWeaponId'), m['DeathPriority']) for m in men()]))
    for i in RIFLE: g.put('SquadMembersJson', i, {'SpecialWeaponId': pf, 'DeathPriority': 3})
    g.put('SquadMembersJson', DMR, {'SpecialWeaponId': pf})
    (wa,) = [r for r in WA.values() if r and r['UnitId'] == UID and r['WeaponId'] == pf]
    ok(wa['Quantity'] == 1, 'PF-89B ammo row 1 per carrier')
    ok(sum(m.get('SpecialWeaponId') == pf for m in men()) == 6 and len(men()) == 8, 'Airborne: 8 men, 6 PF-89B carriers x 1 = 6 rounds')
    rec['osama_airborne_pf89b6_1129'] = {'unit': UID, 'carriers': 6, 'rounds': (1, 6)}
