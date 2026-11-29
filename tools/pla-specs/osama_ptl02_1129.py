"""PTL-02 10 HP, 45 pts (Osama 29 Nov 2026 00:1x PST, thread 1567745029781454889: "PTL-02 to 10 hp and 45 pts").
'PLA Catalogue PTL-02' (1059, Light CAB card, no loadouts): Cost 60 -> 45; its own armour row 2010781 (no other unit) MaxHealthPoints 12 -> 10.
Runs at the end."""
PTL, ARMOR = 1059, 2010781


def apply(t, g, ok, rec):
    U, UA, AR, O = t['Units'], t['UnitArmorsJson'], t['ArmorsJson'], t['OptionsJson']
    ok(U[PTL]['HUDName'] == 'PTL-02' and U[PTL]['Cost'] == 60 and not U[PTL].get('OriginalCost'), ('PTL-02 1059 at 60', U[PTL].get('Cost')))
    ok([r['UnitId'] for r in UA.values() if r and r['ArmorId'] == ARMOR] == [PTL] and AR[ARMOR]['MaxHealthPoints'] == 12, ('own armour row 12 HP', AR[ARMOR].get('MaxHealthPoints')))
    ok(not any(o and o.get('ReplaceUnitId') == PTL for o in O.values()), 'no loadout swaps to PTL-02')
    g.put('Units', PTL, {'Cost': 45}); g.put('ArmorsJson', ARMOR, {'MaxHealthPoints': 10})
    rec['osama_ptl02_1129'] = {'cost': [60, 45], 'hp': [12, 10]}
    print('PTL-02', rec['osama_ptl02_1129'])
