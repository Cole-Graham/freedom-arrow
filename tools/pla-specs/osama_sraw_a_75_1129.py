"""Assaultmen SRAW A 65 -> 75 pts (Osama 29 Nov 2026 04:0x PST, thread 1567745029781454889: "Needs lateralus approval but SRAW A to 75 points").
Held on codex/batch/osama/sraw-a-75 until Lateralus approves; not on codex/development. Only the A card (anti-tank SRAW, 140mm HEAT top attack,
sraw_split_1124.py) changes; Assaultmen SRAW B and SMAW stay 65."""


def apply(t, g, ok, rec):
    U = t['Units']
    (a,) = [i for i, u in U.items() if u and u.get('HUDName') == 'Assaultmen SRAW A']
    (b,) = [i for i, u in U.items() if u and u.get('HUDName') == 'Assaultmen SRAW B']
    ok(U[a]['Cost'] == 65 and U[b]['Cost'] == 65, ('SRAW A / B 65 before', U[a]['Cost'], U[b]['Cost']))
    g.put('Units', a, {'Cost': 75})
    rec['osama_sraw_a_75_1129'] = {'unit': a, 'cost': (65, 75)}
