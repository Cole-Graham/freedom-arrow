"""Every PF-98 squad shows the PF-98 on its card and label (Osama 29 Dec 2026 15:04 PST, thread 1567745029781454889: "for the PF-98 team, can we make sure it uses the PF-98 icon not a spg,
that goes for all pf-98 units"). The teams stood in with the SPG-9, the tank hunters with the American SMAW. Pictures only, drawn by tools/icons-src/weapon_grid/unit_icons.py.
- Tripod PF-98: FA_PLA_INF_WPN_PF98T. Shoulder PF-98: FA_PLA_INF_WPN_PF98.
- Marines PF-98 (6005) keep their emblem; the launcher in its corner is now the PF-98 (tools/icons-src/make_marines_pf98.py).
Not touched: PF-98 squads with an emblem of their own (Pathfinders, Falcons, Sky Wolf...), and the SPG-9 of Russia."""
OLD = ('RU_SPG9-Label', 'US_SMAW_TEAM-Label')
ICON = {'FA_PLA_WP_PF98T': 'FA_PLA_INF_WPN_PF98T', 'FA_PLA_WP_PF98': 'FA_PLA_INF_WPN_PF98'}
TRIPOD, SHOULDER = {1172}, {1023, 1139, 1155, 1200, 1207}


def carried(t):
    W, out = t['WeaponsJson'], {}
    for r in t['WeaponAmmunitionsJson'].values():
        if r and W[r['WeaponId']] and W[r['WeaponId']]['HUDIcon'] in ICON: out.setdefault(r['UnitId'], set()).add(W[r['WeaponId']]['HUDIcon'])
    return out


def apply(t, g, ok, rec):
    U, done = t['Units'], {}
    for i, icons in sorted(carried(t).items()):
        if U.get(i) and U[i]['ThumbnailFileName'] in OLD:
            new = ICON['FA_PLA_WP_PF98T' if 'FA_PLA_WP_PF98T' in icons else 'FA_PLA_WP_PF98']; g.put('Units', i, {'ThumbnailFileName': new}); done[i] = (U[i]['HUDName'], new)
    rec['osama_pf98_labels_1229'] = done
    return done


def verify(t, ok, rec):
    """on the final tables"""
    U, c = t['Units'], carried(t)
    bad = {i: U[i]['HUDName'] for i in c if U.get(i) and U[i]['ThumbnailFileName'] in OLD}; ok(not bad, ('PF-98 squads with the label of another launcher', bad))
    for ids, icon in ((TRIPOD, ICON['FA_PLA_WP_PF98T']), (SHOULDER, ICON['FA_PLA_WP_PF98'])): ok(all(U[i]['ThumbnailFileName'] == icon for i in ids), (icon, {i: U[i]['ThumbnailFileName'] for i in ids}))
    return {i: (U[i]['HUDName'], U[i]['ThumbnailFileName']) for i in sorted(c) if U.get(i)}
