"""Mortar HE Ignore Cover -> 0 (Osama 9 Dec 2026 19:1x PST, thread 1567745029781454889: "we should remove mortar ignore cover now", "after we
reworked the damage system we forgot to remove ignore cover from mortars", "cue up the ignore cover removal on mortars for Dev but again does not go
live before being checked"). 0.6 dev.85 (arty-cover-contract.json) raised mortar HE IgnoreCover to 0.304/0.335/0.433 to match vanilla building
damage before FA's building floor (0.3) and forest (0.55) existed; with them, mortars hit buildings 12-20% harder than vanilla.
Only the IgnoreCover field on mortar HE / HE-RAP / guided rounds (81, 82, 120, 240 mm and the China 82/120 mm rows). Smoke, cluster, HEAT (already 0),
tube artillery and every other field stay. Dev only until checked; approved for release by Lateralus 10 Dec 2026."""
import re
VANILLA = (6, 71, 133, 134, 183, 190, 191, 404, 405, 409, 410, 415, 416, 417, 418, 422, 623, 624)
CHINA = (2009463, 2020596, 2020598, 2021523, 2021525)


def mortar(r):
    n = r.get('Name') or ''
    return (re.match(r'Obus (81|82|120|240) ', n) and 'SMK' not in n and 'Cluster' not in n) or r['Id'] in CHINA


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    rows = sorted(i for i, r in A.items() if r and mortar(r) and (r.get('IgnoreCover') or 0) > 0)
    ok(set(VANILLA) | set(CHINA) <= set(rows), ('mortar HE rows', sorted(set(VANILLA) | set(CHINA) - set(rows))))
    ok(all('Obus' in (A[i].get('Name') or '') or 'PLA' in (A[i].get('Name') or '') for i in rows), 'only mortar rows')
    before = {i: (A[i]['Name'], A[i]['IgnoreCover']) for i in rows}
    for i in rows: g.put('AmmunitionsJson', i, {'IgnoreCover': 0.0})
    ok(all(A[i]['IgnoreCover'] == 0 for i in rows), 'mortar IgnoreCover 0')
    rec['osama_mortar_ic_1209'] = {'rows': len(rows), 'before': {str(i): v for i, v in before.items()}, 'after': 0.0, 'gate': 'approved for release (Lateralus 10 Dec)'}
    return before
