"""QN-202 launcher icon (Osama 27 Dec 2026 23:08 PST, Virgil's channel: "whisling arrows their launcher needs a new icon", "its a javelin right now but it should be super skinny").
FA_PLA_WP_QN202 is redrawn as the real, thin launcher (tools/icons-src/make_qn202.py). Three other weapons borrowed that picture and get their own: the CH-901 of the Blood Wolves
(FA_PLA_WP_CH901) and of the Type 100 CSV (FA_PLA_CH901), the QN-502 of the QN-506 (FA_PLA_QN502). Pictures only."""
OLD = 'FA_PLA_WP_QN202'
MOVE = {'PLA Blood Wolves NLOS launcher': ('CH-901', 'FA_PLA_WP_CH901'), 'PLA ZBD-100 CH-901 launcher': ('CH-901', 'FA_PLA_CH901'), 'PLA QN-506 QN-502 guided missile': ('QN-502 guided missile', 'FA_PLA_QN502')}


def apply(t, g, ok, rec):
    W = t['WeaponsJson']; out = {}
    for name, (hud, new) in MOVE.items():
        ids = [w['Id'] for w in W.values() if w and w['Name'] == name]; ok(len(ids) == 1 and (W[ids[0]]['HUDName'], W[ids[0]]['HUDIcon']) == (hud, OLD), (name, 'one row with the QN-202 picture', ids))
        g.put('WeaponsJson', ids[0], {'HUDIcon': new}); out[name] = ids[0]
    ok({w['HUDName'] for w in W.values() if w and w['HUDIcon'] == OLD} == {'QN-202'}, 'the QN-202 picture is on the QN-202 only')
    rec['osama_qn202_icon_1227'] = out
    return out
