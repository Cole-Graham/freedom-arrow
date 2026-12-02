"""MLRS ignore cover removed (Osama 2 Dec 2026 01:0x PST, thread 1567745029781454889: "next patch the plan is to remove all ignore cover from mlrs as
their damage seems fine"). Every HE rocket fired by an MLRS gets IgnoreCover 0 (was 0.13-0.21). Thermobaric (TOS), the Grad incendiary and the PHL-191 Fire Dragon
ballistic missiles keep theirs (Osama 01:0x 'only the HE rockets').
Already 0 since 1 Dec: Grad / PHZ-11 HE (66) and Lynx MRL HE (2021527). Kept: Zubr hovercraft A-22 Ogon (535, never changed in MLRS passes)
and every infantry rocket. Runs after osama_phl16_bre_1202 (BRE3 takes the Smerch value first). Next patch only: 0.9.9b builds skip it."""
ROUNDS = {15: 'MLRS 227 HE Guided', 443: 'MLRS 227 HE', 928: 'MLRS 227 HE  HIMARS Guided', 67: 'MLRS 300 HE', 430: 'MLRS 300 HE Guided',
          930: 'MLRS 300 Uragan-S HE ', 932: 'MLRS 300 Kama HE ', 934: 'MLRS 300 Sarma HE Guided ', 214: 'MLRS 220 Uragan1M',
          2009397: None, 2010163: None, 2010439: None, 2017442: 'PLA BRE3 300 mm'
         , 2021360: None}
OGON = 535
# 01:0x 'wait don't touch thermobarics only the HE rockets. Ballistics are still the same': these keep their ignore cover.
KEEP = {178: 'MLRS 220 TOS1 Thermobaric', 179: 'MLRS 220 TOS1A Thermobaric', 215: 'MLRS 220 TOS2 Thermobaric', 432: 'MLRS 122 Grad Incendiary',
        2017443: 'PLA Fire Dragon 480', 2018727: 'PLA Fire Dragon 280A'}


def apply(t, g, ok, rec, V):
    if V.startswith('0.9.9b'): print('MLRS NO COVER 1202: next patch only, skipped in', V); return
    A, W, WA, U = t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson'], t['Units']
    ok(all(n is None or A[a]['Name'] == n for a, n in ROUNDS.items()) and all(A[a]['IgnoreCover'] > 0 for a in ROUNDS), 'MLRS rounds with ignore cover')
    users = {a: {U[r['UnitId']]['Type'] for r in WA.values() if r and r['AmmunitionId'] == a} for a in ROUNDS}
    ok(all(ts and ts <= {4} for ts in users.values()), ('MLRS rounds used by ground vehicles only', users))
    left = sorted(a['Id'] for a in A.values() if a and a['Id'] != OGON and a.get('IgnoreCover') and a['Id'] not in ROUNDS and a['Id'] not in KEEP
                  and any(r['AmmunitionId'] == a['Id'] and W[r['WeaponId']]['Name'].startswith(('MLRS ', 'PLA PHL', 'PLA PHZ', 'PLA Lynx 8x8 107'))
                          for r in WA.values() if r))
    ok(not left, ('other MLRS rounds with ignore cover', left))
    before = {a: A[a]['IgnoreCover'] for a in ROUNDS}
    for a in ROUNDS: g.put('AmmunitionsJson', a, {'IgnoreCover': 0.0})
    ok(all(A[a]['IgnoreCover'] == 0.0 for a in ROUNDS) and A[OGON]['IgnoreCover'] == 0.15 and all(A[a]['Name'] == n and A[a]['IgnoreCover'] == 1.0 for a, n in KEEP.items()), 'MLRS HE ignore cover 0, Ogon / thermobaric / incendiary / Fire Dragon kept')
    rec['osama_mlrs_no_cover_1202'] = before
    print('MLRS NO COVER 1202', before)
