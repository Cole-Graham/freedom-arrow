"""Ground anti-air price cut (Lateralus 5 Dec 2026 21:1x, thread 1568104480459722894: "queue it up"). Sheet: Anti-Air Price Cut Proposal
(0.9.11-dev.26), 1yBX69K2NtWfas93VIZ-y3UvVexQwNuz-zsH1twubv64. Fitted to his PIVADS 80 -> 60, C-RAM 110 -> 85, PAC-3 MSE x8 230 -> 180, PAC-2 x4
225 -> 175: base -> 0.8 x base - 4 and every option -> 0.8 x option, both rounded to the nearest 5 (options at least 5, 0 stays 0).
Scope: deck role 15/16 ground cards without an anti-helicopter missile (gun-only interceptors stay in); C-RAM kept as his example; Shilka in with
its radar loadout ("With radar", +20) at +0 and its Igla-S loadout kept at 110 (option 50 -> 65 on the 45 base); JRVG-1, ZU-23, Unimog left out.
S-350 Vityaz set by hand (Lateralus 5 Dec 21:2x 'Lets go with 145 and +50'): base 230 -> 145, 9M96M option 40 -> 50 (loadouts 145 / 195),
because its 9M96 matches the IRIS-T SLM range since 25 Nov.
Swap card: Buk M2's Buk-M3 loadout swaps to unit 192, whose own price stays base + option (audit_swap_prices.py). Every value is checked first."""
UNITS = {
    6000: (125, 95), 1233: (145, 110), 911: (325, 255), 156: (175, 135), 466: (225, 175), 225: (230, 145), 227: (300, 235), 163: (145, 110),
    448: (160, 125), 5051: (160, 125), 5023: (240, 190), 5068: (240, 190), 1047: (150, 115), 1048: (165, 130), 7013: (110, 85),
    231: (150, 115), 545: (110, 85), 251: (180, 140), 1046: (150, 115), 1045: (150, 115), 1051: (90, 70), 909: (120, 90), 1426: (80, 60),
    221: (60, 45), 1297: (80, 60), 188: (80, 60), 1287: (120, 90), 1275: (160, 125), 250: (110, 85)}   # unit id: (old Cost, new Cost)
OPTIONS = {
    29003: (70, 55), 31190: (80, 65), 516: (50, 40), 2046: (50, 40), 2033: (40, 50), 530: (25, 20), 326: (80, 65), 1907: (70, 55),
    1908: (110, 90), 28261: (70, 55), 28262: (110, 90), 30075: (40, 30), 543: (20, 15), 2218: (40, 30), 613: (90, 70), 31392: (20, 15),
    519: (20, 0), 520: (50, 65), 31179: (20, 15), 400: (20, 15), 2111: (90, 70)}   # option id: (old Cost, new Cost)
SWAP = {
    192: (170, 130)}   # swap row unit id: (old Cost, new Cost) = new base + new option


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    # ROC rows (units 5000-5999, options 28000-28999) exist only when ROC is loaded (dev builds); RC/release builds skip them (0.9.11-rc.1, 6 Dec).
    live = lambda T, D, lo, hi: {k: v for k, v in D.items() if not (lo <= k <= hi and k not in T)}
    for k, (old, new) in live(U, UNITS, 5000, 5999).items():
        ok(U[k]['Cost'] == old and not U[k].get('OriginalCost'), ('AA price before', k, U[k].get('HUDName'), U[k]['Cost'], U[k].get('OriginalCost')))
        g.put('Units', k, {'Cost': new})
    for k, (old, new) in live(O, OPTIONS, 28000, 28999).items():
        ok(O[k]['Cost'] == old, ('AA option before', k, O[k].get('Name'), O[k]['Cost']))
        g.put('OptionsJson', k, {'Cost': new})
    for k, (old, new) in SWAP.items():
        ok(U[k]['Cost'] == old, ('swap row before', k, U[k].get('HUDName'), U[k]['Cost']))
        g.put('Units', k, {'Cost': new})
    ok(U[188]['Cost'] == 60 and U[250]['Cost'] == 85 and U[448]['Cost'] + O[1907]['Cost'] == 180
       and U[163]['Cost'] + O[326]['Cost'] == 175,
       'Lateralus examples: PIVADS 60, C-RAM 85, PAC-3 MSE x8 180, PAC-2 x4 175')
    ok(U[225]['Cost'] == 145 and O[2033]['Cost'] == 50, 'S-350 145, 9M96M +50')
    ok(U[221]['Cost'] + O[520]['Cost'] == 110 and O[519]['Cost'] == 0, 'Shilka Igla-S loadout 110, radar loadout +0')
    ok(U[192]['Cost'] == U[231]['Cost'] + O[543]['Cost'], 'Buk M3 swap row = Buk M2 base + Buk-M3 option')
    rec['aa_price_1205'] = {'units': len(UNITS), 'options': len(OPTIONS), 'swap': len(SWAP)}
    print('AA PRICE 1205', rec['aa_price_1205'])
