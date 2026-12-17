"""ROC infantry casualty order (Tim Gery 13 Dec 2026 17:32 UTC #roc: "the first two casualties must be riflemen, followed by personnel armed
with other weapons"; 17:3x "A X"). SquadMembers.DeathPriority: the alive soldier with the HIGHEST value dies first, ties random
(docs/engine/infantry-casualty-and-weapon-order.md).
A: a rifleman is any man whose main gun is a rifle (RIFLES), with or without an extra weapon. Riflemen with no extra weapon are picked first,
then riflemen with one, in squad order. X: those two get 3; everyone else gets 2 (random among themselves). A squad with one rifleman gives him 3.\nPICK / LAST_GUNS: Tim's 17:4x per-squad corrections (Riflemen, Frogmen CQC, Frogmen Fire Support; Mobile AT Task Force crews last at 1).
Every ROC infantry unit (cards and loadout swap units, unit IDs 5000-5999). Changes DeathPriority only; adds no rows. Runs after every other ROC row."""
RIFLES = {'T91', 'T91K1', 'T91 CQC', 'T-112', 'T65K2', 'T65K2 (Reserve)', 'M4A1'}
FIRST, REST, LAST = 3, 2, 1
VERY_FIRST = 4   # ORDERED squads: the first pick dies before the second
# Tim Gery 13 Dec 17:4x UTC (#roc) picks per squad (card HUD name): the two first casualties as (main gun, extra) in pick order, and the guns
# whose men die last ("Operators of the TOW-2A and Mk 19 ... will be the last ones to die").
PICK = {'ROC Riflemen': [('T-112', 'Kestrel-1')] * 2, 'ROC Riflemen T112': [('T-112', 'Kestrel-1')] * 2,
        'Marine Frogmen CQC': [('T91 CQC', 'M72A10 LAW')] * 2, 'Frogmen Fire Support': [('T91K1', None), ('REPR-20', None)],
        # Tim Gery 13 Dec 17:5x UTC (#roc): "Reserver The first two to die are now T65K2 + T85 men" (both Reserve squad units).
        # 17:5x replaced 18:1x UTC: "Reserver The first to die are now T65K2 + T85 men the second is T65K2+Kestrel-1" (ordered).
        'Reserver': [('T65K2 (Reserve)', 'T85'), ('T65K2 (Reserve)', 'Kestrel-1')], 'Reserver Kestrel': [('T65K2 (Reserve)', 'T85'), ('T65K2 (Reserve)', 'Kestrel-1')]}
# Squads whose two picks die in order (pick 1 at VERY_FIRST, pick 2 at FIRST): Tim's "first ... the second" (Reserver) and "then" (Fire Support).
ORDERED = {'Reserver', 'Reserver Kestrel', 'Frogmen Fire Support'}
LAST_GUNS = {'Mobile AT Task Force': {'TOW-2A', 'Mk19 AGL'}}


def apply(t, g, ok, rec):
    W, SM = t['WeaponsJson'], t['SquadMembersJson']
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    units = sorted({m['UnitId'] for m in SM.values() if m and 5000 <= m['UnitId'] < 6000})
    out = {}
    for u in units:
        ms = sorted([m for m in SM.values() if m and m['UnitId'] == u], key=lambda m: m['Id'])
        rifle = [m for m in ms if hud(m['PrimaryWeaponId']) in RIFLES]
        ok(rifle, (u, t['Units'][u]['HUDName'], 'ROC squad without a rifleman'))
        name = t['Units'][u]['HUDName'].strip()
        if name in PICK:
            first, left = [], list(ms)
            for want in PICK[name]:
                hit = [m for m in left if (hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId'])) == want]
                ok(hit, (name, 'casualty pick not in squad', want)); first.append(hit[0]); left.remove(hit[0])
        else:
            first = sorted(rifle, key=lambda m: (bool(m['SpecialWeaponId']), m['Id']))[:2]
        ids = {m['Id'] for m in first}
        for m in ms:
            v = VERY_FIRST if name in ORDERED and m['Id'] == first[0]['Id'] else FIRST if m['Id'] in ids else LAST if hud(m['PrimaryWeaponId']) in LAST_GUNS.get(name, ()) else REST
            if m['DeathPriority'] != v: g.put('SquadMembersJson', m['Id'], {'DeathPriority': v})
        got = sorted(((SM[m['Id']]['DeathPriority'], hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId'])) for m in ms), key=lambda x: -x[0])
        ok(sum(x[0] > REST for x in got) == min(2, len(rifle)) and [x[0] for x in got].count(VERY_FIRST) == (name in ORDERED)
           and (name in PICK or all(x[1] in RIFLES for x in got if x[0] == FIRST)) and {x[0] for x in got} <= {VERY_FIRST, FIRST, REST, LAST} and sorted(x[1] for x in got if x[0] == LAST) == sorted(m_ for m_ in (hud(m['PrimaryWeaponId']) for m in ms) if m_ in LAST_GUNS.get(name, ())),
           (u, 'casualty order readback', got))
        out[name] = [f'{p}+{s}' if s else p for d, p, s in got if d > REST] + [f'last: {p}' for d, p, s in got if d == LAST]
    ok(len(out) == 23 and sum(len(v) < 2 for v in out.values()) == 2, ('23 ROC squad units, 2 with one rifleman (the SF Snipers)', len(out), {k: v for k, v in out.items() if len(v) < 2}))
    rec['roc_death_order_1213'] = out
    return out
