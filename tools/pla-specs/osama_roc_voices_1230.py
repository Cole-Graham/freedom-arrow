"""Six Taiwanese units off the Russian sound sets (Virgil V426, 30 Dec 2026, on Osama's order for Taiwanese voices of 01:24). The sound preset of a unit is its engine and its crew's voice; these six had the preset of the
Russian vehicle they were copied from, so an American-flagged Taiwanese crew answered in Russian. Now the American preset of the same kind of vehicle. Weapon sounds are the weapons' own and stay.
Taiwanese crew lines do not exist yet; the squads have theirs (tools/china-voice/stage_roc.py)."""
PRESET = {   # unit: (before, now)
    'ROC EC225': ('RU_HELO_MI_38T', 'UH_60_Blackhawk'), 'ROC M110A2': ('RU_ARTY_MALKA', 'M109A6_A7'),
    'ROC Kung Feng VI': ('RU_MLRS_GRAD', 'M142_HIMARS'), 'ROC Kung Feng VI v2': ('RU_MLRS_GRAD', 'M142_HIMARS'),
    'ROC Hsiung Feng IIE': ('RU_MLRS_MAZ', 'M142_HIMARS'), 'ROC Hsiung Feng IIE v2': ('RU_MLRS_MAZ', 'M142_HIMARS'),
}
P = 'UNIT_SOUND_PRESET_'


def apply(t, g, ok, rec):
    U = t['Units']; known = {u.get('AudioPreset') for i, u in U.items() if u and i < 700}; by = {u['Name']: i for i, u in U.items() if u and str(u.get('Name') or '').startswith('ROC ')}
    if not by: return 'no Taiwan in this build'
    for n, (old, new) in PRESET.items():
        ok(U[by[n]]['AudioPreset'] == P + old and P + new in known, (n, 'sound preset before, and one of the base game after', U[by[n]]['AudioPreset'])); g.put('Units', by[n], {'AudioPreset': P + new})
    left = sorted(n for n, i in by.items() if '_RU_' in str(U[i].get('AudioPreset'))); ok(not left, ('a Taiwanese unit with a Russian preset', left))
    rec['osama_roc_voices_1230'] = {n: list(v) for n, v in PRESET.items()}; return len(PRESET)
