"""Option turrets are not default turrets (Osama 28 Nov 2026 22:4x PST, thread 1567745029781454889: "ZSD-251 has an extra HJ-8, even in the base
loadout it has one and then when you equip the HJ-8 it adds a second one").
A loadout swaps the turret on a mount (option Turret0Id), and every swappable turret is linked to the unit (TurretUnits, audit_mp_equipment).
The game also shows every linked turret marked IsDefault, so a non-default option turret that is IsDefault True is shown on top of the default
one: the ZSD-251's HJ-8H turret (copied from the original mount, which was default) appeared in the base loadout, and twice with the option.
Vanilla pattern (Leopard 2A8 weapon package): base turret 1003 IsDefault True, option turret 1004 IsDefault False.
Rule, for shown FA units (option ids >= 20000): a turret chosen only by a non-default loadout option, linked to the unit and marked IsDefault,
is set IsDefault False, when no unit without loadouts relies on it. Found 28 Nov: ZSD-251 (HJ-8H), Lynx Troop Carrier (QJZ-89, QLZ-87),
ZSL-92 (ZSL-92B 30 mm, 30 mm + HJ-73D). Vanilla Stryker M-SHORAD (option 1938) has the same marking and is left as vanilla. Runs at the end."""
EXPECT = {6011: [3000003], 1431: [2021282, 2021286], 1232: [3000006, 3000007], 7234: [3000005]}   # 7234: Airborne 4x4, a copy of the hidden ZSL-92B (28 Dec 2026)


def apply(t, g, ok, rec):
    U, T, TU, O, M = t['Units'], t['TurretsJson'], t['TurretUnitsJson'], t['OptionsJson'], t['ModificationsJson']
    mods = {m['Id']: m['UnitId'] for m in M.values() if m}
    with_loadouts = set(mods.values())
    users = {}
    for r in TU.values():
        if r: users.setdefault(r['TurretId'], set()).add(r['UnitId'])
    found = {}
    for o in sorted((o for o in O.values() if o and not o.get('IsDefault') and o['Id'] >= 20000), key=lambda o: o['Id']):
        u = mods.get(o['ModificationId'])
        if u is None or not U.get(u, {}).get('DisplayInArmory'): continue
        for k in range(10):
            x = o.get(f'Turret{k}Id')
            if not x or x == 160 or not T.get(x, {}).get('IsDefault') or u not in users.get(x, set()): continue
            d = [oo.get(f'Turret{k}Id') for oo in O.values() if oo and oo['ModificationId'] == o['ModificationId'] and oo.get('IsDefault')]
            if not d or d[0] == x: continue
            ok(not (users[x] - with_loadouts), (x, T[x]['Name'], 'a unit without loadouts uses this turret', users[x]))
            found.setdefault(u, []).append(x)
    ok({u: sorted(v) for u, v in found.items()} == {u: sorted(v) for u, v in EXPECT.items()}, ('option turrets marked default', found))
    # 30 Dec 2026 (Bulldog v2: its remote station stood on the roof in every loadout): cards whose options mark none as the default were not looked at. One slot, one default turret; the Krokodil (102) is the base game's
    two = {}
    for o in O.values():
        u = o and mods.get(o['ModificationId'])
        if u is None or not o or not U.get(u, {}).get('DisplayInArmory'): continue
        for k in range(10):
            x = o.get(f'Turret{k}Id')
            if x and x != 160 and T.get(x, {}).get('IsDefault') and u in users.get(x, set()) and x not in found.get(u, []): two.setdefault((u, k), set()).add(x)
    two = {(U[u]['Name'], k): sorted(v) for (u, k), v in two.items() if len(v) > 1 and u >= 1000}; ok(not two, ('two default turrets for one slot: both are shown in every loadout', two))
    for u, xs in found.items():
        for x in xs: g.put('TurretsJson', x, {'IsDefault': False})
    rec['option_turret_default_1128'] = {U[u]['HUDName']: [(x, T[x]['Name']) for x in xs] for u, xs in found.items()}
    print('OPTION TURRETS NOT DEFAULT', rec['option_turret_default_1128'])
