"""Italian Spike LR2 team with a second round, Osama 30 Dec 2026 01:0x PST (thread 1573418243715113213): "Italy gets a Spike LR2 that has the atgms as normal but also has an HE round 4 man team", "4 ATGM 4 Multipurpose (HE)".
The squad itself is in eurocorp_infantry_1224.py (last in CARDS). This adds its multipurpose round, for this team only: the Dutch and German Spike teams keep the anti-tank missile alone.
The round is the Spike LR2 (seeker, speed, 1,600 m) with the warhead that every high explosive missile of the game has, taken from the TOW-BB: 15 damage, 60 mm, 44 m blast, infantry as a target, no top attack.
The real one: Rafael's multipurpose warhead for the Spike LR2. Price 80: the German MELLS-Trupp with four missiles and the same line troops costs 75."""
UNIT, WEAPON, ROUND, QTY = 'EU IT Spike', 'EU Spike LR2', 'EU Spike LR2', (4, 4)
BLAST = 2000185   # 'Missile AT TOW BunkerBuster HE': the row the TOW vehicles fire (458 has the same name and no user)
WARHEAD = ('Damage', 'StressDamage', 'IgnoreCover', 'TargetType', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'TopArmorAttack', 'IsTopArmorArmorAttack', 'HealthAOERadius', 'StressAOERadius', 'OverflyHeight', 'CriticMultiplier', 'SupplyCost', 'HUDIcon')


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and r.get('Name') == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    u, w, at, bb = one('Units', UNIT), one('WeaponsJson', WEAPON), one('AmmunitionsJson', ROUND), BLAST; ok(A[bb]['Name'] == 'Missile AT TOW BunkerBuster HE', 'TOW-BB row')
    rows = lambda **kw: sorted([r for r in t['WeaponAmmunitionsJson'].values() if r and all(r[k] == v for k, v in kw.items())], key=lambda r: r['Order'])
    ok([(r['AmmunitionId'], r['Quantity']) for r in rows(UnitId=u, WeaponId=w)] == [(at, QTY[0])], 'four anti-tank missiles')
    ok((A[bb]['Damage'], A[bb]['PenetrationAtMinRange'], A[bb]['HealthAOERadius'], A[bb]['TargetType'], A[bb]['TopArmorAttack']) == (15.0, 60.0, 20.0, 38, False), ('TOW-BB warhead', {k: A[bb][k] for k in WARHEAD}))
    mp = g.add('AmmunitionsJson', A[at], {**{k: A[bb][k] for k in WARHEAD}, 'Name': 'EU Spike LR2 MP', 'HUDName': 'Spike LR2 MP'})
    g.add('WeaponAmmunitionsJson', rows(UnitId=u, WeaponId=w)[0], {'AmmunitionId': mp, 'Order': 1, 'Quantity': QTY[1]})
    ok([(r['AmmunitionId'], r['Quantity']) for r in rows(UnitId=u, WeaponId=w)] == [(at, QTY[0]), (mp, QTY[1])] and A[mp]['GroundRange'] == A[at]['GroundRange'] and A[mp]['Seeker'] == A[at]['Seeker'], 'both rounds, one range')
    ok({r['UnitId'] for r in rows(AmmunitionId=mp)} == {u}, 'the Italian team only')
    men = [m for m in t['SquadMembersJson'].values() if m and m['UnitId'] == u]; ok(len(men) == 4 and sum(m['SpecialWeaponId'] == w for m in men) == 1, 'four men, one launcher')
    rec['osama_spike_it_1230'] = {'unit': u, 'weapon': w, 'rounds': {A[at]['HUDName']: QTY[0], A[mp]['HUDName']: QTY[1]}, 'mp_round': mp, 'range_m': A[mp]['GroundRange'] * 2, 'cost': U[u]['Cost']}; return rec['osama_spike_it_1230']
