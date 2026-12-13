"""ROC infantry casualty order (Tim Gery 13 Dec 2026 17:32 UTC #roc: "the first two casualties must be riflemen, followed by personnel armed
with other weapons"; 17:3x "A X"). SquadMembers.DeathPriority: the alive soldier with the HIGHEST value dies first, ties random
(docs/engine/infantry-casualty-and-weapon-order.md).
A: a rifleman is any man whose main gun is a rifle (RIFLES), with or without an extra weapon. Riflemen with no extra weapon are picked first,
then riflemen with one, in squad order. X: those two get 3; everyone else gets 2 (random among themselves). A squad with one rifleman gives him 3.
Every ROC infantry unit (cards and loadout swap units, unit IDs 5000-5999). Changes DeathPriority only; adds no rows. Runs after every other ROC row."""
RIFLES = {'T91', 'T91K1', 'T91 CQC', 'T-112', 'T65K2', 'M4A1'}
FIRST, REST = 3, 2


def apply(t, g, ok, rec):
    W, SM = t['WeaponsJson'], t['SquadMembersJson']
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    units = sorted({m['UnitId'] for m in SM.values() if m and 5000 <= m['UnitId'] < 6000})
    out = {}
    for u in units:
        ms = sorted([m for m in SM.values() if m and m['UnitId'] == u], key=lambda m: m['Id'])
        rifle = [m for m in ms if hud(m['PrimaryWeaponId']) in RIFLES]
        ok(rifle, (u, t['Units'][u]['HUDName'], 'ROC squad without a rifleman'))
        first = sorted(rifle, key=lambda m: (bool(m['SpecialWeaponId']), m['Id']))[:2]
        ids = {m['Id'] for m in first}
        for m in ms:
            v = FIRST if m['Id'] in ids else REST
            if m['DeathPriority'] != v: g.put('SquadMembersJson', m['Id'], {'DeathPriority': v})
        got = sorted(((SM[m['Id']]['DeathPriority'], hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId'])) for m in ms), key=lambda x: -x[0])
        ok([x[0] for x in got].count(FIRST) == min(2, len(rifle)) and all(x[1] in RIFLES for x in got if x[0] == FIRST)
           and {x[0] for x in got} <= {FIRST, REST}, (u, 'casualty order readback', got))
        out[t['Units'][u]['HUDName'].strip()] = [f'{p}+{s}' if s else p for d, p, s in got if d == FIRST]
    ok(len(out) == 23 and sum(len(v) < 2 for v in out.values()) == 2, ('23 ROC squad units, 2 with one rifleman (the SF Snipers)', len(out), {k: v for k, v in out.items() if len(v) < 2}))
    rec['roc_death_order_1213'] = out
    return out
