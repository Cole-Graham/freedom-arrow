"""ROC Marine / Marine AT: M320 under-barrel grenade launcher (Tim Gery 10 Dec 2026 07:1x #roc: "Replace the T85 under-barrel grenade launcher on
the ROC Marine and ROC Marine AT with the M320 under-barrel grenade launcher").
Both cards carried the vanilla M203 (weapon 58 'UGL 40 M203 (M4A1)', 3 carriers, 48 rounds of 40x46 mm round 29 each); the ROC T85 copy
(2900011) is on the Reserver cards only, which keep it. The game's own under-barrel M320 (117 'UGL 40 M320 (M4 mod2)') is unused in vanilla
and uses the placeholder model 'm203' (the invisible weapon and zombie attacks use it too), and there is no M4A1 + M320 model. So the new
gun is one ROC copy of 58: same stats, rounds and M4A1_m203 model, under-barrel, named M320 with the game's M320 under-barrel icon
(INF_M4_MOD2_M320, from 117). 58, 117 and 533 have the same fire stats; only name, icon, model and the under-barrel flag differ.
Made last in apply so no other ROC ID moves."""
CARDS = ('ROC Marine', 'ROC Marine AT')
M203, M320 = 58, 117
NEW = {'Name': 'ROC M320 (M4A1)', 'HUDName': 'M320', 'HUDIcon': 'INF_M4_MOD2_M320'}


def apply(t, g, ok, rec):
    W, U = t['WeaponsJson'], t['Units']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    same = lambda a, b: {k: v for k, v in W[a].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName')} == \
                        {k: v for k, v in W[b].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName')}
    ok(W[M203]['HUDName'] == 'M203' and W[M203]['ModelFileName'] == 'M4A1_m203' and W[M203]['IsUnderbarrel'] is True
       and W[M320]['HUDName'] == 'M320' and W[M320]['HUDIcon'] == NEW['HUDIcon'] and same(M203, M320), 'vanilla M203 58 / M320 117 rows')
    wid = g.add('WeaponsJson', W[M203], NEW)
    ok(W[wid]['HUDName'] == 'M320' and W[wid]['IsUnderbarrel'] is True and W[wid]['ModelFileName'] == 'M4A1_m203' and same(wid, M203),
       ('M320 copy', wid))
    out = {'weapon': wid}
    for n in CARDS:
        uid = rec['roc']['cards'][n]['unit']
        ok(U[uid]['Name'] == n, (n, 'unit'))
        sm = rows('SquadMembersJson', UnitId=uid, SpecialWeaponId=M203)
        sw = rows('SquadWeaponsJson', UnitId=uid, WeaponId=M203)
        wa = rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=M203)
        ok(len(sm) == 3 and len(sw) == 1 and [(r['AmmunitionId'], r['Quantity']) for r in wa] == [(29, 48)], (n, '3 M203 carriers, 48 x round 29'))
        for r in sm: g.put('SquadMembersJson', r['Id'], {'SpecialWeaponId': wid})
        for r in sw: g.put('SquadWeaponsJson', r['Id'], {'WeaponId': wid})
        for r in wa: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': wid})
        ok(not any(r['WeaponId'] == M203 for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson') for r in rows(tab, UnitId=uid))
           and not rows('SquadMembersJson', UnitId=uid, SpecialWeaponId=M203)
           and len(rows('SquadMembersJson', UnitId=uid, SpecialWeaponId=wid)) == 3
           and [(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=wid)] == [(29, 48)],
           (n, 'readback: 3 M320 carriers, 48 x round 29, no M203 left'))
        out[n] = {'unit': uid, 'carriers': 3, 'rounds_each': 48}
        rec['roc']['cards'][n]['m320'] = out[n]
    ok(rows('SquadMembersJson', SpecialWeaponId=wid) and {r['UnitId'] for r in rows('SquadMembersJson', SpecialWeaponId=wid)} == {out[n]['unit'] for n in CARDS},
       'M320 copy on the two Marine cards only')
    ok({r['UnitId'] for r in rows('SquadMembersJson', SpecialWeaponId=2900011)} == {rec['roc']['cards'][n]['unit'] for n in ('ROC Reserver', 'ROC Reserver Kestrel')},
       'T85 stays on the Reserver cards')
    return out
