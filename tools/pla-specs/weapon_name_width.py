"""The name of a main gun must fit into the weapon list of the unit card. Osama 30 Dec 2026 on "TC113 Canister": no name may be cut off; Virgil V848 E (1 Jan 2027): every main gun is measured, limit 96, a wider one stops the build.
From the game's own files, not looked at in the game: prefab "Unit Info Card Weapon List Button", 108 wide with 6 on each side, font size 12, one line, then three dots. inter12.json: width of each letter of its font (Inter SemiBold) at size 12."""
import json
from pathlib import Path
LIMIT, MAIN = 96.0, 110; LETTER = json.loads((Path(__file__).parent / 'inter12.json').read_text())
# wider before 31 Dec 2026: one gun of the base game, one of Italy and the Chinese ones. They stay until he wants them changed. Take ids out, never add one
WIDE = {652, 2009019, 2009099, 2009127, 2009473, 2009513, 2009665, 2009819, 2009851, 2009907, 2009963, 2010021, 2010065, 2010191, 2010789, 2010817, 2010845, 2011057, 2011113, 2011167, 2011297, 2011323, 2011353, 2020748, 3300009, 3300014, 3300036}


def width(name): return sum(LETTER.get(c, 9.0) for c in name.strip())


def check(t, ok):
    W = t['WeaponsJson']; main = {i: w for i, w in W.items() if w and w['Type'] == MAIN}; bad = [(i, w['HUDName'], round(width(w['HUDName']), 1)) for i, w in main.items() if i not in WIDE and width(w['HUDName']) > LIMIT]
    ok(not bad, ('main guns whose name does not fit into the weapon list (96)', bad)); return {'main guns measured': len(main), 'wider and left as they are': len(WIDE & set(main))}
