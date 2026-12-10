"""ROC FGM-148 Team card icon = the game's CAAT Javelin icon (Tim Gery 10 Dec 2026 09:3x #roc: "the icon for the FGM-148 TEAM has been changed
to 'CAAT Javelin Squad.'", screenshot of the CAAT Javelin card). ThumbnailFileName (US_TOW2-Label from its TOW-2A parent in dev data) -> US_JAVELIN-Label (vanilla
unit 408 CAAT Javelin). The Spike Team and Kestrel ATGM Team keep the ROC icon; the portrait is not changed."""
CARD, DONOR = 'ROC FGM-148 Team', 408


def apply(t, g, ok, rec):
    U = t['Units']
    uid = rec['roc']['cards'][CARD]['unit']
    icon = U[DONOR]['ThumbnailFileName']
    ok(U[DONOR]['HUDName'] == 'CAAT Javelin' and icon == 'US_JAVELIN-Label', ('vanilla CAAT Javelin icon', icon))
    before = U[uid]['ThumbnailFileName']
    ok(U[uid]['Name'] == CARD and before != icon, (CARD, 'icon before', before))
    g.put('Units', uid, {'ThumbnailFileName': icon})
    ok(U[uid]['ThumbnailFileName'] == icon, (CARD, 'readback icon'))
    out = {'unit': uid, 'ThumbnailFileName': (before, icon)}
    rec['roc']['cards'][CARD]['caat_icon'] = out
    return out
