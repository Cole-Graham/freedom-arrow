"""TY-90 time between shots 12-16 s -> 3-4 s, like the other helicopter AA missiles (Osama 6 Dec 2026 16:1x PST, thread 1573561286803980289:
"Ok let's make it 3-4 seconds like the singer [Stinger]"). SteelPlate reported Z-9 / Z-10 TY-90s firing once and stopping; his 6 Dec logs show
the second shot came 15.1 s after the first. The 12-16 s matched the drone Stinger and plane AAMs; every vanilla helicopter AAM (Stinger, AIM-9,
R-60, R-73, Igla, Verba) uses 3-4 s. All TY-90 weapon rows; magazine, reload and the missile itself unchanged."""


def apply(t, g, ok, rec):
    W = t['WeaponsJson']
    rows = sorted(i for i, w in W.items() if 'TY-90' in (w.get('Name') or ''))
    ok(len(rows) >= 8, ('TY-90 weapon rows', rows))
    for i in rows:
        ok(W[i]['TimeBetweenBurstsMin'] == 12.0 and W[i]['TimeBetweenBurstsMax'] == 16.0, (i, W[i]['Name'], W[i]['TimeBetweenBurstsMin'], W[i]['TimeBetweenBurstsMax']))
        g.put('WeaponsJson', i, {'TimeBetweenBurstsMin': 3.0, 'TimeBetweenBurstsMax': 4.0})
        ok(W[i]['TimeBetweenBurstsMin'] == 3.0 and W[i]['TimeBetweenBurstsMax'] == 4.0, (i, 'TY-90 gap 3-4 s'))
    rec['osama_ty90_gap_1206'] = {'weapons': rows, 'gap_s': [3.0, 4.0]}
    print('TY-90 GAP 1206', rec['osama_ty90_gap_1206'])
