"""Osama 4 Dec 2026 06:3x PST (thread 1567745029781454889): "LSDW for ZTZ-99G and ztz-99-ii to +80 pts".
LSDW protection options 29023 (ZTZ-99G, unit 948, modification 3000007) and 31102 (ZTZ-99-II, unit 1083, modification 2019401): Cost 60 -> 80.
The other protection options (none, JD-3 jammer +20) and the base unit costs are unchanged; the options replace no unit, so no swap row."""
OPTS = {29023: (948, 3000007), 31102: (1083, 2019401)}


def apply(t, g, ok, rec):
    O, M, U = t['OptionsJson'], t['ModificationsJson'], t['Units']
    for oid, (uid, mid) in OPTS.items():
        o = O[oid]
        ok(o['Name'] == 'PLA ZTZ-99 LSDW' and o['ModificationId'] == mid and M[mid]['UnitId'] == uid and o['Cost'] == 60 and not o.get('ReplaceUnitId'), ('LSDW option before', oid, o.get('Name'), o.get('Cost')))
        g.put('OptionsJson', oid, {'Cost': 80})
        ok(O[oid]['Cost'] == 80, ('LSDW option after', oid))
    rec['osama_lsdw_99g_99ii_1204'] = {f"{U[uid]['HUDName']} option {oid}": 'LSDW +60 -> +80' for oid, (uid, mid) in OPTS.items()}
    print('LSDW 99G / 99-II 1204', rec['osama_lsdw_99g_99ii_1204'])
