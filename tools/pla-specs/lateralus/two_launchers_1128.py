"""Two launchers (Lateralus 28 Nov 2026 23:0x PST, thread 1568104480459722894: "We want to give Rangers RAWS and Rangers MAAWS 2 launchers,
as well as VDV PKP. They should keep the same overall amount of ammo").
Infantry ammo is one pool per weapon = WeaponAmmunitions.Quantity x carriers (docs/engine/infantry-ammo.md), so the rows per carrier halve.
A squad may carry 1 or 2 of one reusable launcher (UNIT-STANDARDS.md); with 2 carriers SquadReload.cs fires 15 per minute instead of 10.
Head count and HP stay (a weapon change, not a manpower change). The second carrier is a "_Weapon" model soldier, as in vanilla two-launcher
squads (Shturmoviki, Ingenery-Shturmoviki).
- Rangers RAWS (74): rifleman 149 (US_Ranger_Weapon, priority 1) also carries RAWS (202). RAWS 10 rounds x 1 -> 5 x 2 (row 598); its
  FST copy row 3173 (weapon 787, carried by no one) follows, 10 -> 5, as it always matched 598 (vanilla 5 and 5).
- Rangers MAAWS (410, the RAWS loadout): rifleman 816 (US_Ranger_Weapon, priority 1) also carries M3E1 MAAWS (505). 10 x 1 -> 5 x 2 (row 2274);
  FST row 3174 (weapon 788) follows, 10 -> 5.
- VDV PKP (108): every rifleman already has an underbarrel GP-34, and no vanilla squad gives a machine gunner a reusable launcher. Rifleman 199
  (priority 3) swaps GP-34 for RPG-7D3 (143) and takes the RPG carrier's model (RU_VDV_Weapon, as member 201). RPG-7D3 6 x 1 -> 3 x 2
  (row 4129). GP-34 keeps its overall 96 grenades on the one carrier left: 48 x 2 -> 96 x 1 (row 466). The RPG-7V FST row 3175 (weapon 789,
  RPG-7V, not RPG-7D3) is unchanged.
Prices unchanged. Rows are edited in place (no new rows)."""
RAWS_U, MAAWS_U, VDV_U = 74, 410, 108
RAWS_W, MAAWS_W, RPG7D3_W, GP34_W = 202, 505, 143, 137
PLAN = {RAWS_U: (149, RAWS_W, 598, 3173), MAAWS_U: (816, MAAWS_W, 2274, 3174)}


def apply(t, g, ok, rec):
    U, W, SM, WA = t['Units'], t['WeaponsJson'], t['SquadMembersJson'], t['WeaponAmmunitionsJson']
    rows = lambda uid: sorted([m for m in SM.values() if m and m['UnitId'] == uid], key=lambda m: m['Id'])
    carriers = lambda uid, w: [m['Id'] for m in rows(uid) if w in (m.get('PrimaryWeaponId'), m.get('SpecialWeaponId'))]
    pool = lambda uid, w: sum(r['Quantity'] for r in WA.values() if r and r['UnitId'] == uid and r['WeaponId'] == w) * len(carriers(uid, w))
    ok(U[RAWS_U]['HUDName'] == 'Rangers RAWS' and U[MAAWS_U]['HUDName'] == 'Rangers MAAWS' and U[VDV_U]['HUDName'] == 'VDV PKP', 'Rangers RAWS 74, Rangers MAAWS 410, VDV PKP 108')
    ok(all(W[w]['Type'] == 62 and W[w]['MagazineSize'] == 1 for w in (RAWS_W, MAAWS_W, RPG7D3_W)), 'RAWS, MAAWS, RPG-7D3 reusable, magazine 1')
    before = {}
    for uid, (mid, w, row, fst) in PLAN.items():
        ok(carriers(uid, w) != [mid] and len(carriers(uid, w)) == 1 and not SM[mid].get('SpecialWeaponId') and SM[mid]['ModelFileName'] == 'US_Ranger_Weapon'
           and SM[mid]['PrimaryWeaponId'] == 70 and WA[row]['UnitId'] == WA[fst]['UnitId'] == uid and WA[row]['WeaponId'] == w and WA[row]['Quantity'] == WA[fst]['Quantity'] == 10,
           (uid, 'one launcher carrier, plain M4 rifleman free, 10 rounds + FST 10'))
        before[uid] = pool(uid, w)
        g.put('SquadMembersJson', mid, {'SpecialWeaponId': w})
        g.put('WeaponAmmunitionsJson', row, {'Quantity': 5})
        g.put('WeaponAmmunitionsJson', fst, {'Quantity': 5})
        ok(len(carriers(uid, w)) == 2 and pool(uid, w) == before[uid] == 10, (uid, 'two carriers, same 10 rounds'))
    ok(carriers(VDV_U, RPG7D3_W) == [201] and carriers(VDV_U, GP34_W) == [197, 199] and SM[201]['ModelFileName'] == 'RU_VDV_Weapon'
       and SM[199]['ModelFileName'] == 'RU_VDV_rifle_2' and WA[4129]['Quantity'] == 6 and WA[466]['WeaponId'] == GP34_W and WA[466]['Quantity'] == 48, 'VDV PKP before')
    vb = {'rpg7d3': pool(VDV_U, RPG7D3_W), 'gp34': pool(VDV_U, GP34_W)}
    g.put('SquadMembersJson', 199, {'SpecialWeaponId': RPG7D3_W, 'ModelFileName': 'RU_VDV_Weapon'})
    g.put('WeaponAmmunitionsJson', 4129, {'Quantity': 3})
    g.put('WeaponAmmunitionsJson', 466, {'Quantity': 96})
    va = {'rpg7d3': pool(VDV_U, RPG7D3_W), 'gp34': pool(VDV_U, GP34_W)}
    ok(vb == va == {'rpg7d3': 6, 'gp34': 96} and carriers(VDV_U, RPG7D3_W) == [199, 201] and len(rows(VDV_U)) == 5, ('VDV PKP same ammo, 2 RPG-7D3, 5 men', vb, va))
    ok(all(len(rows(u)) == n for u, n in ((RAWS_U, 6), (MAAWS_U, 6))), 'Rangers head count unchanged')
    rec['two_launchers_1128'] = {'rangers_raws': {'carriers': [1, 2], 'rounds_per_carrier': [10, 5], 'total': 10},
                                 'rangers_maaws': {'carriers': [1, 2], 'rounds_per_carrier': [10, 5], 'total': 10},
                                 'vdv_pkp': {'rpg7d3_carriers': [1, 2], 'rpg7d3_per_carrier': [6, 3], 'gp34_carriers': [2, 1], 'gp34_per_carrier': [48, 96], 'totals': va}}
    print('TWO LAUNCHERS', rec['two_launchers_1128'])
