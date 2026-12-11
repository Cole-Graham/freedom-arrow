"""M60A3 TTS engine upgrade (Tim Gery 11 Dec 2026 08:5x #roc: "Upgrade and adjust the M60A3's engine to 20 points; set the forward speed to 60
and the reverse speed to 30."). The card's Custom_Slot_Engine (copied from the M60A1) has "Engine M60 Base" (free, vanilla mobility 9, road 50,
reverse 15) and "Engine M60 Upgraded" (+15, vanilla mobility 234 Tracks M60A1 SLEP, road 60, reverse 20; also used by the US M60A1).
Upgraded: +15 -> +20, and it now points at the card's own SLEP copy (the UnitPropulsions row made when the card was copied), set to road 60,
reverse 30. Off-road (45) and the Base engine stay. Applies with every turret option (M60A1, Yongwu, Yongwu v2). Runs after every other ROC row."""
CARD, COST, SPEED = 'ROC M60A3 TTS', 20, {'MaxSpeedRoad': 60.0, 'MaxSpeedReverse': 30.0}


def apply(t, g, ok, rec):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    M, O = t['MobilityJson'], t['OptionsJson']
    uid = rec['roc']['cards'][CARD]['unit']
    (eng,) = rows('ModificationsJson', UnitId=uid, UIName='Custom_Slot_Engine')
    os_ = rows('OptionsJson', ModificationId=eng['Id'])
    ok([(o['UIName'], o['Cost'], o['MobilityId']) for o in os_] == [('Custom_Option_Default_Engine', 0, 9), ('Custom_Option_Upgraded_engine', 15, 234)],
       (CARD, 'engine slot: Base 0 (mobility 9) + Upgraded +15 (mobility 234)'))
    up = os_[1]
    own = [r['MobilityId'] for r in rows('UnitPropulsionsJson', UnitId=uid) if M[r['MobilityId']]['Name'] == M[234]['Name'] + ' ' + CARD]
    ok(len(own) == 1 and {r['UnitId'] for r in t['UnitPropulsionsJson'].values() if r and r['MobilityId'] == own[0]} == {uid}
       and not any(o and o.get('MobilityId') == own[0] for o in O.values()), (CARD, 'own SLEP copy, used by this card only', own))
    m = own[0]; was = {k: M[m][k] for k in SPEED}
    g.put('MobilityJson', m, SPEED)
    g.put('OptionsJson', up['Id'], {'Cost': COST, 'MobilityId': m})
    ok(O[up['Id']]['Cost'] == COST and O[up['Id']]['MobilityId'] == m and all(M[m][k] == v for k, v in SPEED.items())
       and M[234]['MaxSpeedRoad'] == 60.0 and M[234]['MaxSpeedReverse'] == 20.0 and O[os_[0]['Id']]['MobilityId'] == 9 and O[os_[0]['Id']]['Cost'] == 0,
       (CARD, 'readback: Upgraded +20, own row road 60 / reverse 30; vanilla 234 and Base engine unchanged'))
    out = {'unit': uid, 'option': up['Id'], 'cost': f"+15 -> +{COST}", 'mobility': f"234 -> own {m} {M[m]['Name']}", 'speed': f"{was} -> {SPEED}",
           'offroad': M[m]['MaxCrossCountrySpeed']}
    rec['roc']['cards'][CARD]['engine_upgrade_1211'] = out
    return out
