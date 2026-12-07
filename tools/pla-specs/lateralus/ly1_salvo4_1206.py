"""LY-1: one 4-pulse salvo, so it can stop a 4-missile SEAD salvo (Lateralus 6 Dec 2026 19:0x PST, thread Lateralus3, option B: "queue up B
and make sure it has the cooldown reset thingy I added, where the salvo is reloaded automatically after a period of time so it doesn't sit around
with 1 shot left"). Dev testing: the 2-pulse magazine (osama_ptl02_ly1_1203, Osama 4 Dec) shot down only 2 of 4 SEAD missiles.
The SPAAG burst refill (SpaagWeapons.cs, Lateralus 15 Nov) resets a part-used BURST after burstRefillIdleSeconds (3 s) idle; it does not touch
the magazine. So the salvo is one burst, and the LY-1 weapon joins spaag-weapons.json "weapons":
- weapon 2019445 'LY-1 laser' (LY-1 only; the Lynx has its own '50 kW laser' copy): ShotsPerBurst 1 -> 4, TimeBetweenShotsInBurst 1.0 s
  (the 1 s pulse spacing), TimeBetweenBursts 1.0 -> 3.6 s (the salvo pause, option B), MagazineSize 2 -> 250 and MagazineReloadTime 2.1 -> 5-8 s
  (the pre-4 Dec values: the magazine no longer paces the salvo). Aim 0.5 s unchanged.
- pulse 2019446 unchanged: 5.4 damage, kills a 5 HP SEAD missile.
- Sustained: 4 pulses per 3 + 3.6 = 6.6 s, about 36 a minute, 196 damage a minute (Osama's 200 target). Calculated, not tested in game."""
W_ID, A_ID = 2019445, 2019446
BEFORE = {'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1, 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 1.0, 'MagazineSize': 2,
          'MagazineReloadTimeMin': 2.1, 'MagazineReloadTimeMax': 2.1}
AFTER = {'ShotsPerBurstMin': 4, 'ShotsPerBurstMax': 4, 'TimeBetweenShotsInBurst': 1.0, 'TimeBetweenBurstsMin': 3.6, 'TimeBetweenBurstsMax': 3.6,
         'MagazineSize': 250, 'MagazineReloadTimeMin': 5.0, 'MagazineReloadTimeMax': 8.0}


def apply(t, g, ok, rec):
    W, A = t['WeaponsJson'], t['AmmunitionsJson']
    w = W[W_ID]
    ok(w['HUDName'] == 'LY-1 laser' and all(w.get(k) == v for k, v in BEFORE.items()), ('LY-1 laser before', {k: w.get(k) for k in BEFORE}))
    ok(A[A_ID]['HUDName'] == 'LY-1 laser pulse' and A[A_ID]['Damage'] == 5.4, ('LY-1 pulse 5.4', A[A_ID].get('Damage')))
    g.put('WeaponsJson', W_ID, AFTER)
    rec['ly1_salvo4_1206'] = {'before': BEFORE, 'after': AFTER, 'pulses_per_min': round(4 * 60 / (3 + 3.6), 1), 'dpm': round(4 * 5.4 * 60 / (3 + 3.6), 1)}
    return rec['ly1_salvo4_1206']
