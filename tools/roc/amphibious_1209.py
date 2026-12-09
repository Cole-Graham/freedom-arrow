"""ROC swimming infantry (Tim Gery 9 Dec 2026 14:4x PST, #roc): "ROC Marine, Marine Frogmen, and ASSC require swimming skills".
Vanilla swimming infantry is mobility 191 'Infantry 18kmh Airdrop Amphibious' (PDSS, pilots): IsAmphibious, MaxSpeedWater 18 (other infantry
not amphibious, 9). Each ROC card has its own mobility row (roc.py), so those rows get the two 191 values and keep everything else.
Cards: ROC Marine with its AT loadout, Marine Frogmen with its CQC card and Fire Support loadout, ASSC with its Stand-off loadout.
Runs inside g.scope('roc') after every other ROC row; it adds no rows."""
MOB = 191
NAMES = ('ROC Marine', 'ROC Marine AT', 'ROC Marine Frogmen', 'ROC Marine Frogmen CQC', 'ROC Marine Frogmen Fire Support', 'ROC ASSC', 'ROC ASSC Stand-off')
SWIM = ('IsAmphibious', 'MaxSpeedWater')


def apply(t, g, ok, rec):
    U, M, UP = t['Units'], t['MobilityJson'], t['UnitPropulsionsJson']
    ok(M[MOB]['IsAmphibious'] and M[MOB]['MaxSpeedWater'] == 18.0 and M[MOB]['Name'].startswith('Infantry'), ('mobility 191 amphibious infantry', M[MOB]['Name']))
    us = {u['Name']: i for i, u in U.items() if u and i >= 5000 and u.get('Name') in NAMES}
    ok(set(us) == set(NAMES) and all(U[i]['Type'] == 2 for i in us.values()), ('ROC swimming cards', sorted(set(NAMES) - set(us))))
    mob = {}
    for n, i in sorted(us.items()):
        ps = [r['MobilityId'] for r in UP.values() if r and r['UnitId'] == i]
        ok(len(ps) == 1 and ps[0] >= 2900000, (n, 'one own ROC mobility row', ps))
        mob.setdefault(ps[0], []).append(n)
    users = {m: sorted(U[r['UnitId']]['Name'] for r in UP.values() if r and r['MobilityId'] == m) for m in mob}
    ok(all(set(users[m]) <= set(NAMES) for m in mob), ('ROC swimming mobility rows not shared with other units', users))
    out = {}
    for m, ns in sorted(mob.items()):
        before = {k: M[m][k] for k in SWIM}
        ok(before == {'IsAmphibious': False, 'MaxSpeedWater': 9.0}, (m, 'not amphibious before', before))
        g.put('MobilityJson', m, {k: M[MOB][k] for k in SWIM})
        out[m] = {'cards': ns, 'name': M[m]['Name'], 'before': before, 'after': {k: M[m][k] for k in SWIM}}
    rec['roc_amphibious_1209'] = out
    return out
