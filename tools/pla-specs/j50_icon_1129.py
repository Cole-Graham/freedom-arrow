"""J-50 card label icon (Osama 29 Nov 2026 00:0x, thread "blue dragons": "you made the J-50 picture the unit CARD not the unit ICON").
ThumbnailFileName (the small white icon on the card) = FA_CN_J50-Label: a white silhouette from the J-50 battle model, nose left in the file and
mirrored to face right by CardIcons.cs like the other FA aircraft labels (tools/icons-src/make_j50_label.py 15 25). Set on the card and its own
loadout rows (Name = 'PLA J-50' or 'PLA J-50 ...')."""
import os
ICON = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons', 'FA_CN_J50-Label.png')


def apply(t, g, ok, rec):
    U = t['Units']; ok(os.path.isfile(ICON), 'FA_CN_J50-Label.png in runtime-qa/icons')
    ids = sorted(i for i, u in U.items() if u and (u.get('Name') == 'PLA J-50' or (u.get('Name') or '').startswith('PLA J-50 ')))
    ok(any(U[i]['Name'] == 'PLA J-50' for i in ids), 'PLA J-50 card exists')
    before = {i: U[i].get('ThumbnailFileName') for i in ids}
    for i in ids: g.put('Units', i, {'ThumbnailFileName': 'FA_CN_J50-Label'})
    ok(all(U[i]['ThumbnailFileName'] == 'FA_CN_J50-Label' for i in ids), 'J-50 label set')
    rec['j50_icon_1129'] = {'units': ids, 'before': before}
    print('J-50 ICON', ids, 'before', before)
