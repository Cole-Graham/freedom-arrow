"""PTL-02 card 45 -> 35 (Osama 30 Nov 2026 23:2x PST, thread 1567745029781454889: "PTL-02 35 pts"). Unit 1059 has no loadouts and no OriginalCost,
so Cost is the card price. Was 60 -> 45 on 29 Nov (osama_ptl02_1129.py)."""
PTL = 1059


def apply(t, g, ok, rec):
    U, M = t['Units'], t['ModificationsJson']
    u = U[PTL]
    ok(u['HUDName'].strip() == 'PTL-02' and u['Cost'] == 45 and not u.get('OriginalCost') and not any(m and m['UnitId'] == PTL for m in M.values()), ('PTL-02', u['Cost']))
    g.put('Units', PTL, {'Cost': 35})
    rec['ptl02_cost_1130'] = [45, 35]
    print('PTL-02 45 -> 35')
