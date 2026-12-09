"""LY-1 pulse: no proximity fuse (Lateralus 8 Dec 2026 22:0x PST, thread Lateralus: "yeah lets test the LY-1 fix"; Osama's report that the LY-1
lets SEAD missiles through, bugs thread 1573561286803980289). The pulse 2019446 had RadioFuseDistance > 0 with HealthAOE 0: it is the only
anti-missile round with that mix. If the fuse fires as a missile passes close, the pulse bursts with a zero blast radius and does no damage, which
looks like "it fired but missed". The SPAAG gun rounds have no fuse, so the pulse gets RadioFuseDistance 0 like them; every pulse then needs a
direct hit. Hypothesis, to be tested in the dev build; not proven in the game."""
A_ID = 2019446


def apply(t, g, ok, rec):
    a = t['AmmunitionsJson'][A_ID]
    before = a.get('RadioFuseDistance')
    ok(a['HUDName'] == 'LY-1 laser pulse' and (before or 0) > 0, ('LY-1 pulse has a fuse', before, a.get('HealthAOE')))
    g.put('AmmunitionsJson', A_ID, {'RadioFuseDistance': 0.0})
    rec['ly1_nofuse_1208'] = {'ammo': A_ID, 'RadioFuseDistance': [before, 0.0], 'HealthAOE': a.get('HealthAOE')}
    return rec['ly1_nofuse_1208']
