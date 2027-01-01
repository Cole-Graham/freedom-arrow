"""One machine gun in each Taiwanese reserve squad. Osama 31 Dec 2026, 17:38: "ROC reserver should only have 1 mg" (Virgil V730). Three squads had three: ROC Reserver and Reserver Kestrel (T75), Reserve Marine (M240B). The first gunner keeps his gun; the two others
stay in the squad with its rifle (Osama 30 Dec: a removed weapon never removes the man). Price, cards, rounds and the order in which they fall stay. Reserve Scout has no machine gun. Dev builds only, as all of Taiwan."""
SQUADS = {5041: ('ROC Reserve Marine', 2900068, 50), 5042: ('ROC Reserver', 2900063, 2900067), 5043: ('ROC Reserver Kestrel', 2900063, 2900067)}      # unit: name, machine gun, rifle
GUNS = (26, 30)      # weapon types: machine gun, light machine gun


def apply(t, g, ok, rec):
    U, M, W = t['Units'], t['SquadMembersJson'], t['WeaponsJson']; n = {}
    for unit, (name, gun, rifle) in SQUADS.items():
        if unit not in U: continue
        ok(U[unit]['Name'] == name and W[gun]['Type'] in GUNS and W[rifle]['Type'] == 1, (unit, U[unit]['Name'], 'squad, machine gun and rifle'))
        men = sorted(i for i, m in M.items() if m and m['UnitId'] == unit); guns = [i for i in men if M[i]['PrimaryWeaponId'] == gun]; ok(len(guns) == 3 and any(M[i]['PrimaryWeaponId'] == rifle for i in men), (name, 'three machine guns and the rifle', guns))
        for i in guns[1:]: g.put('SquadMembersJson', i, {'PrimaryWeaponId': rifle})
        left = [i for i in men if W[M[i]['PrimaryWeaponId']]['Type'] in GUNS]; ok(left == guns[:1], (name, 'one machine gun', left)); n[name] = f'{len(men)} men, {len(guns)} machine guns -> {len(left)}'
    rec['osama_roc_reserve_mg_1231'] = n
    return n
