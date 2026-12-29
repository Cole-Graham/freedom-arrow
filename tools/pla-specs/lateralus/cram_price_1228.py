"""Centurion C-RAM 90 -> 110 points, the SeaRAM loadout stays 160 (Lateralus 28 Dec 2026 22:43 PST, thread 1580640410185764885: "make the C-RAM 110 points, but keep the
SeaRAM loadout at 160 points"). SeaRAM option 2111 +70 -> +50. Runs after aa_price_1207.py. No swap row points at the unit (checked in cram_tier3_1128.py and here)."""
CRAM, SEARAM = 250, 2111


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    ok(U[CRAM]['HUDName'].strip() == 'Centurion C-RAM' and U[CRAM]['Cost'] == 90 and not U[CRAM].get('OriginalCost') and O[SEARAM]['Cost'] == 70, ('C-RAM price before', U[CRAM]['Cost'], O[SEARAM]['Cost']))
    ok(not any(o and o.get('ReplaceUnitId') == CRAM for o in O.values()), 'no swap row points at the C-RAM')
    g.put('Units', CRAM, {'Cost': 110})
    g.put('OptionsJson', SEARAM, {'Cost': 50})
    ok(U[CRAM]['Cost'] == 110 and U[CRAM]['Cost'] + O[SEARAM]['Cost'] == 160, 'C-RAM 110, SeaRAM loadout 160')
    rec['cram_price_1228'] = {'Centurion C-RAM': '90 -> 110', 'SeaRAM option': '+70 -> +50 (loadout stays 160)'}
    print('CRAM PRICE 1228', rec['cram_price_1228'])
