"""Launcher pictures of the HJ-16, the HJ-10 and the CH-901 (Osama 27 Dec 2026 22:07, Virgil's channel: "I mean surely there's a better launcher picture?"). All three
showed VEH_SPIKE_LR, the Spike's box. Drawn over side views, one colour, part lines as the vanilla launchers (KORNET_T, TOW_x2):
- HJ16: the missile tube on its bracket on the turret of our VN-17 model (m_vn17sb_static, orthographic side view), the same as on the real VN-17
  (<https://www.globalsecurity.org/military/world/china/vn-17.htm>). The mounting plate is drawn a little lower than on the model.
- HJ10: one side of the launcher of our HJ-10 model (m_aft10s_static): two stacked boxes with pointed covers on their tray. Without the sight mast.
- CH901: the drone leaving its launch tube, after the show stand photo in <https://www.popsci.com/china-sells-new-laser-gun/>, set to a lower angle.
Renderer and format: euro_weapons/icons.py. Not infantry, so the files carry the facing (docs/engine/weapon-hud-icons.md): FA_PLA_HJ16 = weapon list, both files
left; FA_PLA_LOADOUT_HJ16 / _HJ10 / _CH901 = loadout buttons, both files right. usage: make_cn_launchers.py OUTDIR"""
import os, sys, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'euro_weapons'))
from icons import I, render, bx, ci
from PIL import Image


def turn(deg, ox, oy):
    c, s = np.cos(np.radians(deg)), np.sin(np.radians(deg))
    return lambda *ps: [(ox + x * c + y * s, oy - x * s + y * c) for x, y in ps]       # x forward, y down, deg up


def HJ16():
    o = I().sharp(.6); t = turn(15, 330, 657); R = 77                                     # tube axis: rear end at the origin, 15 degrees up
    o.poly(t((0, -R), (1130, -R), (1130, R), (0, R)))
    n = [(1235 + 22 * np.cos(a), 88 * np.sin(a)) for a in np.linspace(-np.pi / 2, np.pi / 2, 24)]
    o.poly(t((1128, -88), *n, (1128, 88)))                                                # front cap, a little rounded
    o.poly(t((478, -88), (520, -88), (520, 88), (478, 88)))                               # clamp
    o.poly(t((575, 30), (590, 24), (705, 24), (722, 40), (722, 112), (705, 124), (590, 124), (575, 112)))   # box under the tube
    o.poly([(828, 590), (872, 580), (884, 640), (1160, 640), (1228, 552), (1228, 500), (1368, 463), (1376, 540), (1246, 700), (828, 700)])   # bracket
    o.poly([(812, 705), (1250, 705), (1250, 832), (1230, 850), (832, 850), (812, 832)])   # mounting plate
    o.cut(t((1130, -100), (1130, 100)), t((478, -96), (478, 96)), t((520, -96), (520, 96)), t((575, 124), (575, 30), (590, 24), (705, 24), (722, 40), (722, 112)))
    o.cut(t((522, R + 2), (574, R + 2)), t((722, R + 2), (1128, R + 2)), t((478, 91), (520, 91)), [(806, 703), (1256, 703)])
    o.det(([], [t((14, -R + 4), (14, R - 4)), t((1176, -84), (1176, 84)), t((545, -30), (735, -30), (735, -10), (545, -10), (545, -30)), [(884, 664), (1160, 664)],
                ci(850, 735, 9), ci(1212, 735, 9), ci(850, 815, 9), ci(1212, 815, 9)]))
    return o


def HJ10():
    o = I().sharp(.6)
    for y in (221, 533):
        o.poly([(112, y), (1642, y), (1696, y + 98), (1696, y + 168), (1642, y + 266), (112, y + 266), (103, y + 256), (103, y + 10)])
        for a, b in ((387, 418), (686, 716), (985, 1015), (1283, 1314)): o.rect((a, y - 13, b, y + 279))
        o.rect((1580, y - 6, 1626, y + 272))
        for x in (402, 701, 1000, 1298): o.cut([(x, y - 16), (x, y + 282)])
        o.cut([(1576, y - 16), (1576, y + 282)])
        o.cut([(1636, y - 10), (1636, y + 276)])
        o.det(([], [[(x, y + 118), (x, y + 150), (x + 14, y + 164), (x + 58, y + 164), (x + 72, y + 150), (x + 72, y + 118)] for x in (208, 820, 1412)]))
    for x in (330, 1222): o.rect((x, 470, x + 32, 560), (x, 790, x + 32, 850))                # straps down to the tray
    o.rect((150, 836, 1510, 882)).poly([(480, 878), (960, 878), (1040, 962), (400, 962)])                                    # tray and turntable
    o.cut([(140, 829), (1520, 829)], [(440, 888), (1000, 888)])
    return o


def CH901():
    o = I().sharp(.6); t = turn(19, 300, 760); R = 82; B = 62
    o.poly(t((0, -R), (760, -R), (760, R), (0, R)), t((-26, -R - 12), (14, -R - 12), (14, R + 12), (-26, R + 12)))   # tube and its foot
    nose = [(1490 + B * 1.15 * np.sin(a), -B * np.cos(a)) for a in np.linspace(0, np.pi, 30)]
    o.poly(t((740, -26), (860, -36), (930, -B), *nose, (930, B), (860, 36), (740, 26)))   # drone
    o.poly(t((800, -26), (900, -26), (850, -128), (796, -128)), t((800, 26), (900, 26), (850, 128), (796, 128)))   # tail fins
    o.rect(); m = t((430, R + 2), (560, R + 2), (560, R + 40), (430, R + 40)); o.poly(m)
    a, b = t((470, R + 34))[0], t((524, R + 34))[0]
    o.line([a, (a[0] - 60, 1010)], 20).line([b, (b[0] + 170, 1010)], 20)                  # legs
    o.cut(t((760, -96), (760, 96)), t((14, -98), (14, 98)), t((426, R + 1), (564, R + 1)), t((1488, -70), (1488, 70)))
    o.det(([], [t((380, -R + 4), (380, R - 4)), t((410, -R + 4), (410, R - 4)), t((720, -R + 4), (720, R - 4)), t((910, 14), (1250, 14), (1266, 24), (1250, 34), (910, 34)), t((1440, -B + 4), (1440, B - 4))]))
    return o


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); flip = lambda im: im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    for f in (HJ16, HJ10, CH901):
        n = f.__name__; print(n, render(f(), '_x', out))                                  # fill faces right, outline left
        fill, line = Image.open(f'{out}/_x.png'), Image.open(f'{out}/_x_OUTLINE.png')
        fill.save(f'{out}/FA_PLA_LOADOUT_{n}.png', optimize=True); flip(line).save(f'{out}/FA_PLA_LOADOUT_{n}_OUTLINE.png', optimize=True)
        if n == 'HJ16': flip(fill).save(f'{out}/FA_PLA_{n}.png', optimize=True); line.save(f'{out}/FA_PLA_{n}_OUTLINE.png', optimize=True)
    os.remove(f'{out}/_x.png'); os.remove(f'{out}/_x_OUTLINE.png')
