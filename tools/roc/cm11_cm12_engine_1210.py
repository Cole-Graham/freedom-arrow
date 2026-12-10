"""CM-11 and CM-12: engine upgrade option removed (Tim Gery 10 Dec 2026 05:4x #roc: "Remove the engine upgrade option for CM11 and CM12").
Each card's Custom_Slot_Engine (copied from the M60A1) had "Engine M60 Base" (Order 0, free, mobility 9 Tracks M60A1, road 50) and
"Engine M60 Upgraded" (Order 1, +15, mobility 234 Tracks M60A1 SLEP, road 60). The Upgraded option goes; the Base option stays as the only
(Order 0, default) choice, so both tanks keep their current speed. Mobility rows 9 and 234 are vanilla and stay. Runs after every other ROC row."""
CARDS = ('ROC CM-11', 'ROC CM-12')
BASE = ('Custom_Option_Default_Engine', 0, 0, 9)
UP = ('Custom_Option_Upgraded_engine', 15, 1, 234)


def apply(t, g, ok, rec):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    key = lambda o: (o['UIName'], o['Cost'], o['Order'], o['MobilityId'])
    out = {}
    for n in CARDS:
        uid = rec['roc']['cards'][n]['unit']
        eng = rows('ModificationsJson', UnitId=uid, UIName='Custom_Slot_Engine')
        ok(t['Units'][uid]['Name'] == n and len(eng) == 1 and [key(o) for o in rows('OptionsJson', ModificationId=eng[0]['Id'])] == [BASE, UP],
           (n, 'engine slot: Base 0 (mobility 9) + Upgraded +15 (mobility 234)'))
        up = rows('OptionsJson', ModificationId=eng[0]['Id'])[1]
        g.remove('OptionsJson', up['Id'])
        left = rows('OptionsJson', ModificationId=eng[0]['Id'])
        ok([key(o) for o in left] == [BASE] and t['OptionsJson'].get(up['Id']) is None,
           (n, 'engine slot readback: Base only'))
        ok(not any(o.get('MobilityId') == 234 for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])),
           (n, 'no SLEP engine left on the card'))
        out[n] = {'unit': uid, 'slot': eng[0]['Id'], 'removed_option': up['Id'], 'kept_option': left[0]['Id'], 'road_speed': t['MobilityJson'][9]['MaxSpeedRoad']}
        rec['roc']['cards'][n]['engine_upgrade_removed'] = out[n]
    return out
