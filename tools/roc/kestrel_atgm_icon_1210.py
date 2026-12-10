"""ROC Kestrel ATGM Team card icon = the Assaultmen SRAW B card icon (Tim Gery 10 Dec 2026 09:4x #roc: "the icon for the Kestrel ATGM Team has
been changed to that of the Assaultmen SRAWB", screenshot of the FA 'Assaultmen SRAW B' card). Copies that card's ThumbnailFileName; the
portrait, FGM-148 Team and Spike Team are not changed."""
CARD, DONOR = 'ROC Kestrel ATGM Team', 'Assaultmen SRAW B'


def apply(t, g, ok, rec):
    U = t['Units']
    uid = rec['roc']['cards'][CARD]['unit']
    d = [u for u in U.values() if u and (u.get('HUDName') or '').strip() == DONOR]
    ok(len(d) == 1 and d[0]['ThumbnailFileName'], ('one Assaultmen SRAW B card', [u['Id'] for u in d]))
    icon = d[0]['ThumbnailFileName']; before = U[uid]['ThumbnailFileName']
    ok(U[uid]['Name'] == CARD and before != icon, (CARD, 'icon before', before))
    g.put('Units', uid, {'ThumbnailFileName': icon})
    ok(U[uid]['ThumbnailFileName'] == icon, (CARD, 'readback icon'))
    out = {'unit': uid, 'donor': d[0]['Id'], 'ThumbnailFileName': (before, icon)}
    rec['roc']['cards'][CARD]['srawb_icon'] = out
    return out
