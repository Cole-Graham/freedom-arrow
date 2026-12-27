"""AIM-424 Malice pictures (Osama 26 Dec 2026 21:43, Virgil's channel: "make a proper icon of it based on online imagery").
Drawn to the US Navy's published numbers and photos, not traced: length 13.5 ft, body 13.5 in (12:1), span 26.2 in; a long pointed nose, two
section joints with the two bands behind them, a long low fairing along the body from behind the bands to the tail, a rounded boat tail and small
swept tail fins (F/A-18E test photo of 22 Aug 2026 and the F-35C bay photo, DVIDS 9879419 / 9879420). Sources: docs/engine/weapon-hud-icons.md.
Renderer and format: euro_weapons/icons.py (936x360, solid pale fill with part lines; outline with stroke, band and shadow).
Not infantry, so the files carry the facing (docs/engine/weapon-hud-icons.md): FA_PLA_AIM424 = weapon list, both files nose-left;
FA_PLA_LOADOUT_AIM424 = loadout button, both files nose-right. usage: make_aim424.py OUTDIR"""
import os, sys, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'euro_weapons'))
from icons import I, render
from PIL import Image

X0, LEN, CY, R = 100.0, 1800.0, 800.0, 75.0        # tail end, length, centre line, body radius (13.5 in of 162 in)
NOSE, TAIL, TAIL_R = 350.0, 150.0, 46.0            # length of the nose cone and of the boat tail, radius at the tail end
TIP = X0 + LEN
FAIR = (372.0, 1370.0, 34.0)                       # fairing: rear end, front end, height above the body
FIN = 62.0                                         # tail fin above the body: span 26.2 in = 1.94 bodies


def body():
    rho = (R * R + NOSE * NOSE) / (2 * R)          # tangent ogive
    nose = [(TIP - d, np.sqrt(rho * rho - (NOSE - d) ** 2) + R - rho) for d in np.linspace(0, NOSE, 40)]
    tail = [(X0 + TAIL * (1 - u), R - (R - TAIL_R) * u * u) for u in np.linspace(0, 1, 12)]
    top = nose + tail
    return [(x, CY - r) for x, r in top] + [(x, CY + r) for x, r in reversed(top)]


def draw():
    o = I().sharp(.5).poly(body())
    a, b, h = FAIR
    for s in (-1, 1):
        y = CY + s * R
        o.poly([(a, y + s * 2), (a + 40, y + s * h), (b - 150, y + s * h), (b, y + s * 2), (b, y - s * 6), (a, y - s * 6)])   # long low fairing
        o.poly([(X0 + 78, y - s * 30), (X0 + 78, y + s * FIN), (X0 + 112, y + s * FIN), (X0 + 236, y - s * 4), (X0 + 236, y - s * 30)])   # small swept tail fin, the boat tail behind it
        o.cut([(a + 6, y), (b - 6, y)])                                                 # fairing against the body
    o.cut([(TIP - NOSE, CY - R - 4), (TIP - NOSE, CY + R + 4)])                         # nose cone joint
    o.cut([(TIP - NOSE - 150, CY - R - 4), (TIP - NOSE - 150, CY + R + 4)])             # guidance section joint
    o.cut([(X0 + 250, CY - R - 4), (X0 + 250, CY + R + 4)])                               # tail section
    o.fines += [([(x, CY - R + 6), (x, CY + R - 6)], 1, 0, 0) for x in (TIP - NOSE - 205, TIP - NOSE - 330)]   # the two bands
    return o


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    render(draw(), '_aim424', out)                 # fill nose-right, outline nose-left
    fill, line = Image.open(f'{out}/_aim424.png'), Image.open(f'{out}/_aim424_OUTLINE.png')
    flip = lambda im: im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    for name, im in (('FA_PLA_LOADOUT_AIM424', fill), ('FA_PLA_LOADOUT_AIM424_OUTLINE', flip(line)), ('FA_PLA_AIM424', flip(fill)), ('FA_PLA_AIM424_OUTLINE', line)):
        im.save(f'{out}/{name}.png', optimize=True)
    os.remove(f'{out}/_aim424.png'); os.remove(f'{out}/_aim424_OUTLINE.png')
    print(sorted(os.listdir(out)))
