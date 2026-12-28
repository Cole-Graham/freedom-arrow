"""HJ-16 pictures (Osama 27 Dec 2026 21:34, Virgil's channel: "can we come up with a better icon for the HJ-16"). Until now the HJ-16 showed VEH_SPIKE_LR, the
box launcher of the Spike.
Drawn to the launch photo of the vehicle HJ-16 shown at Zhuhai in November 2024 (<https://x.com/jesusfroman/status/1858415501459796301>, the same picture in
<https://news.qq.com/rain/a/20241125A062HV00>), which is nearly a side view: levelled by 37.7 degrees, lengths taken in body diameters so that the perspective
towards the tail drops out. Long round nose, a plain front half, a light band and a dark section behind it (its rear end is left out:
it crossed the fin lines), four long low tail fins that end just before the nozzle; the fin
towards the viewer is seen edge-on, as a line along the body.
Renderer and format: euro_weapons/icons.py. Not infantry, so the files carry the facing (docs/engine/weapon-hud-icons.md): FA_PLA_HJ16 = weapon list, both
files nose-left; FA_PLA_LOADOUT_HJ16 = loadout button, both files nose-right. usage: make_hj16.py OUTDIR"""
import os, sys, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'euro_weapons'))
from icons import I, render
from PIL import Image

D, CY, TIP = 172.0, 800.0, 1860.0                          # body diameter, centre line, nose tip (nose right)
R = D / 2
X = lambda s: TIP - s * D                                  # station in diameters behind the nose tip
NOSE, BAND, DARK, END = 0.85, 5.56, 6.19, 10.17
ROOT, TIP0, TIP1, SPAN = 6.60, 7.93, 9.86, 0.69 * D        # fin: root front, tip front, rear edge, height above the body


def draw():
    o = I().sharp(.5)
    nose = [(X(NOSE * (1 - np.cos(a))), R * np.sin(a) ** .82) for a in np.linspace(0, np.pi / 2, 40)]
    side = nose + [(X(END - .10), R), (X(END), R * .86)]
    o.poly([(x, CY - r) for x, r in side] + [(x, CY + r) for x, r in reversed(side)])
    for s in (-1, 1):
        y = CY + s * R
        o.poly([(X(ROOT), y - s * 20), (X(ROOT), y), (X(TIP0), y + s * SPAN), (X(TIP1), y + s * SPAN), (X(TIP1), y - s * 20)])
        o.cut([(X(ROOT) - 14, y), (X(TIP1) - 4, y)])                                    # fin against the body
        o.det(([], [[(X(TIP1 - .42), y + s * 10), (X(TIP1 - .42), y + s * (SPAN - 2))]]))   # rear strip of the fin
    for s in (BAND, DARK): o.cut([(X(s), CY - R - 4), (X(s), CY + R + 4)])
    o.det(([], [[(X(1.30), CY - R + 5), (X(1.30), CY + R - 5)]]))                       # seeker joint
    o.cut([(X(ROOT + .25), CY), (X(TIP1), CY)])                                         # the near fin, edge-on
    return o


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    print(render(draw(), '_hj16', out))            # fill nose-right, outline nose-left
    fill, line = Image.open(f'{out}/_hj16.png'), Image.open(f'{out}/_hj16_OUTLINE.png')
    flip = lambda im: im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    for name, im in (('FA_PLA_LOADOUT_HJ16', fill), ('FA_PLA_LOADOUT_HJ16_OUTLINE', flip(line)), ('FA_PLA_HJ16', flip(fill)), ('FA_PLA_HJ16_OUTLINE', line)):
        im.save(f'{out}/{name}.png', optimize=True)
    os.remove(f'{out}/_hj16.png'); os.remove(f'{out}/_hj16_OUTLINE.png')
