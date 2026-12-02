"""M-25 CDTE carriers die later (Lateralus 1 Dec 2026 21:4x PST, thread 1568104480459722894: "some of the infantry with M-25 CDTE have bad
infantry death priority, where the soldier with the M-25 CDTE is dying first"). The CDTE replaced vanilla M203 grenadiers, who kept the
grenadier DeathPriority (3 or 4; the highest value dies first, ties at random: docs/engine/infantry-casualty-and-weapon-order.md). Every
CDTE carrier gets 2, the machine-gunner / marksman level: after plain riflemen (4) and grenadiers and disposable-AT riflemen (3), before the
squad's keeper (1). Troopers AA's carrier is already 2."""
CDTE, WANT = 2002020, 2
BEFORE = {59: (62, 3), 933: (449, 3), 1613: (701, 4), 1638: (706, 2)}   # SquadMembers row: (unit, DeathPriority before)


def apply(t, g, ok, rec):
    SM, U = t['SquadMembersJson'], t['Units']
    rows = sorted(r['Id'] for r in SM.values() if r and CDTE in (r.get('PrimaryWeaponId'), r.get('SpecialWeaponId')))
    ok(rows == sorted(BEFORE), ('M-25 CDTE carriers', rows))
    out = {}
    for rid, (uid, dp) in BEFORE.items():
        r = SM[rid]; ok(r['UnitId'] == uid and r.get('DeathPriority') == dp, ('CDTE carrier before', rid, r.get('DeathPriority')))
        if dp != WANT: g.put('SquadMembersJson', rid, {'DeathPriority': WANT}); out[U[uid]['HUDName'].strip()] = [dp, WANT]
    rec['cdte_death_priority_1201'] = out
    print('CDTE DEATH PRIORITY', out)
