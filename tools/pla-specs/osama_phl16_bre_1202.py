"""PHL-16 rockets corrected (Osama 2 Dec 2026 01:0x PST, thread 1567745029781454889: "you changed the wrong PHL-16 loadout before (this is for next
patch ...) PHL-16 BRE3 loadout should be a smerch clone. BRE6 should be the one thats 38 damage.").
The 30 Nov 'PHL-16 damage to 38' went onto the 300 mm BRE3 round (osama_phl16_dmg_1130.py); it was meant for the 370 mm BRE6/BRE8.
- BRE3 round (2017442): every stat of vanilla 'MLRS 300 HE Guided' (430, the Smerch's Tornado guided HE: 33 dmg, 3050 range). Name, HUD name
  and icon stay. Its launcher already equals the Smerch Tornado launcher (677) and carries 12, as the Smerch does.
- BRE6/BRE8 round (2010439, PHL-16 only): damage 48 -> 38.
Next patch only: 0.9.9b builds (RCs and the release) skip it."""
BRE3, BRE6, SMERCH_GUIDED, BRE3_W, SMERCH_W = 2017442, 2010439, 430, 2017445, 677
KEEP = ('Id', 'Name', 'HUDName', 'HUDIcon')


def apply(t, g, ok, rec, V):
    if V.startswith('0.9.9b'): print('PHL-16 BRE 1202: next patch only, skipped in', V); return
    A, W, WA = t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson']
    ok(A[SMERCH_GUIDED]['Name'] == 'MLRS 300 HE Guided' and A[BRE3]['Damage'] == 38.0 and A[BRE6]['Damage'] == 48.0, 'PHL-16 BRE3 38 / BRE6 48')
    ok({r['WeaponId'] for r in WA.values() if r and r['AmmunitionId'] == BRE3} == {BRE3_W}, 'BRE3 round on the PHL-16 launcher only')
    ok({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == BRE6} == {1035}, 'BRE6/BRE8 round on the PHL-16 only')
    ok(all(W[BRE3_W][k] == W[SMERCH_W][k] for k in W[BRE3_W] if k not in KEEP), 'BRE3 launcher = Smerch Tornado launcher')
    before = {k: A[BRE3][k] for k in A[BRE3] if k not in KEEP and A[BRE3][k] != A[SMERCH_GUIDED][k]}
    g.put('AmmunitionsJson', BRE3, {k: v for k, v in A[SMERCH_GUIDED].items() if k not in KEEP})
    g.put('AmmunitionsJson', BRE6, {'Damage': 38.0})
    ok(all(A[BRE3][k] == A[SMERCH_GUIDED][k] for k in A[BRE3] if k not in KEEP) and A[BRE6]['Damage'] == 38.0, 'PHL-16 BRE3 = Smerch, BRE6 38')
    rec['osama_phl16_bre_1202'] = {'bre3_from_smerch': SMERCH_GUIDED, 'bre3_changed': before, 'bre6_damage': [48.0, 38.0]}
    print('PHL-16 BRE 1202', rec['osama_phl16_bre_1202'])
