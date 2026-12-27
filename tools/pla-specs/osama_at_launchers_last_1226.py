"""AT launchers are among the last weapons a squad loses (Osama 26 Dec 2026 23:21 PST, thread 1567745029781454889: "AT launchers should be one if
not the last weapons to be lost in death priority"). SquadMembers.DeathPriority: the alive soldier with the HIGHEST value dies first, ties at random
(docs/engine/infantry-casualty-and-weapon-order.md).

A rule on the final tables, for every squad with cards, so new squads follow it too. The last group is every man with an AT launcher, plus the men who
already had a place there: priority 1 (the squad's keeper), an anti-air missile, an M-25 CDTE (Lateralus 1 Dec). Everyone else dies before them. The
order inside each group stays as it was. Squads that already follow the rule are not touched.
AT launcher: a rocket launcher or guided missile (weapon type 62, 63, 80) with a round of 100 or more penetration. Thermobaric and HE launchers
(PF-97, RShG, SMAW-D HIT) are below that and do not count."""
LAUNCHER, AA, CDTE, AT_PEN = (62, 63, 80), 85, 2002020, 100


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']
    cards = {r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values() if r}
    pen, men = {}, {}
    for r in t['WeaponAmmunitionsJson'].values():
        if r and A.get(r['AmmunitionId']):
            a, k = A[r['AmmunitionId']], (r['UnitId'], r['WeaponId'])
            pen[k] = max(pen.get(k, 0), a.get('PenetrationAtMinRange') or 0, a.get('PenetrationAtGroundRange') or 0)
    for m in t['SquadMembersJson'].values():
        if m and m['UnitId'] in cards: men.setdefault(m['UnitId'], []).append(m)
    guns = lambda m: [w for w in (m['PrimaryWeaponId'], m.get('SpecialWeaponId')) if w]
    at = lambda m: any(W[w].get('Type') in LAUNCHER and pen.get((m['UnitId'], w), 0) >= AT_PEN for w in guns(m))
    keeps = lambda m: m['DeathPriority'] == 1 or any(w == CDTE or W[w].get('Type') == AA for w in guns(m))
    follows = lambda last, rest: not last or not rest or max(m['DeathPriority'] for m in last) < min(m['DeathPriority'] for m in rest)
    out, rows = {}, 0
    for u, ms in sorted(men.items()):
        launchers = [m for m in ms if at(m)]
        rest = [m for m in ms if not at(m) and not keeps(m)]
        if follows(launchers, rest): continue
        first = {m['Id'] for m in rest}; before = {m['Id']: m['DeathPriority'] for m in ms}
        order = {k: i for i, k in enumerate(sorted({(i in first, p) for i, p in before.items()}), 1)}
        for i, p in before.items():
            new = order[i in first, p]
            if new != p: g.put('SquadMembersJson', i, {'DeathPriority': new}); rows += 1
        now = {m['Id']: t['SquadMembersJson'][m['Id']]['DeathPriority'] for m in ms}
        ok(max(p for i, p in now.items() if i not in first) < min(now[i] for i in first), ('men with AT launchers die last', U[u]['Name']))
        ok(all((now[a] > now[b]) == (before[a] > before[b]) for a in now for b in now if (a in first) == (b in first)), ('order inside the groups kept', U[u]['Name']))
        out[str(u)] = {'name': U[u]['HUDName'].strip(), 'before': [before[i] for i in sorted(before)], 'after': [now[i] for i in sorted(before)]}
    rec['at_launchers_last'] = out
    return {'squads': len(out), 'men': rows}
