"""J-36: the loadout "Heavy SEAD (4x PL-16, 4x PL-17, 4x LD-8A)" costs +100 instead of +70 (Osama 31 Dec 2026 22:57: "J-36 HEAVY SEAD loadout to +100 instead of _70", Virgil V824).
This one price only. 70 is what 1.0.0d and 1.0.1-dev.9 have."""
OPTION, OLD, NEW = 24664, 70, 100


def apply(t, g, ok, rec):
    o = t['OptionsJson'][OPTION]; u = t['Units'][t['ModificationsJson'][o['ModificationId']]['UnitId']]
    ok(u['Name'] == 'PLA J-36' and '4x LD-8A' in o['UIName'] and o['Cost'] == OLD, ('J-36 Heavy SEAD at 70', u['Name'], o['UIName'], o['Cost']))
    g.put('OptionsJson', OPTION, {'Cost': NEW}); rec['osama_j36_heavy_sead_1231'] = {'option': OPTION, 'cost': [OLD, NEW]}; return rec['osama_j36_heavy_sead_1231']
