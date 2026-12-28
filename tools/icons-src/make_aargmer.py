"""AGM-88G AARGM-ER pictures (27 Dec 2026, for the F-35A of the Dutch-German marine spec: a new weapon gets its own picture).
Drawn to published numbers and descriptions, not traced: 160 in long, 11.5 in body (seapowermagazine.org), long low strakes along the body in place of the AARGM's
mid-body wings, steered by its tail fins (airandspaceforces.com, "AGM-88 HARM"). The size of the fins is an estimate.
Renderer and format: euro_weapons/icons.py, as make_aim424.py. Not infantry, so the files carry the facing (docs/engine/weapon-hud-icons.md):
FA_PLA_AARGMER = weapon list, both files nose-left; FA_PLA_LOADOUT_AARGMER = loadout button, both files nose-right. usage: make_aargmer.py OUTDIR"""
import os, sys, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'euro_weapons'))
from icons import I, render
from PIL import Image

X0, LEN, CY = 100.0, 1800.0, 800.0
R = LEN * 11.5 / 160 / 2                  # body radius
NOSE = 300.0
TIP = X0 + LEN


def draw():
    rho = (R * R + NOSE * NOSE) / (2 * R)  # tangent ogive
    nose = [(TIP - d, np.sqrt(rho * rho - (NOSE - d) ** 2) + R - rho) for d in np.linspace(0, NOSE, 40)]
    top = nose + [(X0, R)]
    o = I().sharp(.5).poly([(x, CY - r) for x, r in top] + [(x, CY + r) for x, r in reversed(top)])
    a, b, h = X0 + 330, TIP - NOSE - 190, 30.0
    for s in (-1, 1):
        y = CY + s * R
        o.poly([(a, y - s * 6), (a, y + s * h), (b - 260, y + s * h), (b, y - s * 6)])                                          # strake
        o.poly([(X0 + 26, y - s * 20), (X0 + 26, y + s * 104), (X0 + 92, y + s * 104), (X0 + 226, y - s * 20)])                 # tail fin
        o.cut([(a + 6, y), (b - 20, y)])                                                                                        # strake against the body
        o.cut([(X0 + 40, y), (X0 + 200, y)])                                                                                    # fin against the body
    for x in (TIP - NOSE, TIP - NOSE - 150, X0 + 262): o.cut([(x, CY - R - 4), (x, CY + R + 4)])                                # seeker, guidance and tail section joints
    o.fines += [([(TIP - NOSE - 230, CY - R + 6), (TIP - NOSE - 230, CY + R - 6)], 1, 0, 0)]                                    # the band behind the warhead
    return o


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    render(draw(), '_aargmer', out)       # fill nose-right, outline nose-left
    fill, line = Image.open(f'{out}/_aargmer.png'), Image.open(f'{out}/_aargmer_OUTLINE.png')
    flip = lambda im: im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    for name, im in (('FA_PLA_LOADOUT_AARGMER', fill), ('FA_PLA_LOADOUT_AARGMER_OUTLINE', flip(line)), ('FA_PLA_AARGMER', flip(fill)), ('FA_PLA_AARGMER_OUTLINE', line)):
        im.save(f'{out}/{name}.png', optimize=True)
    os.remove(f'{out}/_aargmer.png'); os.remove(f'{out}/_aargmer_OUTLINE.png')
    print(sorted(os.listdir(out)))
