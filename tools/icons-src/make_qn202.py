"""QN-202 launcher of the Whistling Arrows (Osama 27 Dec 2026 23:08, Virgil's channel: "whisling arrows their launcher needs a new icon", "its a javelin right now but it should be super skinny").
Drawn over the side photo of the DART QN-202 in <https://www.defensa.com/africa-asia-pacifico/dart-qn-202-minimisil-chino-portatil-dos-palmos-longitud>: a tube 15 times as long as
thick, a pad at each end, the sight with its grip under the front. Levelled by 6.7 degrees. Renderer and format: euro_weapons/icons.py (fill muzzle right, outline muzzle left).
Three other weapons had the same picture and get their own:
- CH-901: the launcher of the loadout button (make_cn_launchers.py), FA_PLA_WP_CH901 for the Blood Wolves (infantry pair) and FA_PLA_CH901 for the Type 100 CSV (vehicle weapon list, both files left).
- QN-502 of the QN-506: FA_PLA_QN502 (both files left), one launcher box of our model (m_qn506c5_static) from the front corner, as TOW_x2: two big tubes under two rows of small ones.
usage: make_qn202.py OUTDIR"""
import os, sys, numpy as np
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.join(HERE, 'euro_weapons'), HERE]
from icons import I, render
from PIL import Image

K = 2.6
P = lambda *q: [(100 + s * K, 700 + n * K) for s, n in q]            # s: from the rear end forward, n: down from the tube's axis, photo pixels
def pad(a, b, h, r=11): return P((a + r, -h), (b - r, -h), (b, -h + r), (b, h - r), (b - r, h), (a + r, h), (a, h - r), (a, -h + r))
def ring(s, n, r): return P(*[(s + r * np.cos(t), n + r * np.sin(t)) for t in np.linspace(0, 2 * np.pi, 30)])


def QN202():
    o = I().sharp(.6)
    o.poly(P((50, -22), (640, -22), (640, 22), (50, 22)), pad(0, 64, 46), pad(630, 692, 52), P((62, -27), (70, -27), (70, 27), (62, 27)), P((622, -27), (632, -27), (632, 27), (622, 27)))   # tube, pads, their collars
    o.poly(P((488, 20), (590, 20), (590, 58), (488, 58)))                                                          # rail
    o.poly(P((462, 44), (490, 40), (490, 54), (594, 54), (598, 62), (598, 126), (590, 130), (530, 122), (470, 104), (458, 92), (458, 50)))   # sight
    o.poly(P((590, 62), (614, 64), (620, 72), (620, 120), (614, 128), (590, 128)), P((440, 42), (462, 46), (462, 66), (440, 62)))            # lens ring, eyepiece
    o.poly(P((454, 70), (512, 80), (508, 104), (482, 182), (474, 189), (436, 181), (430, 170), (448, 116)))        # grip
    for s in (66, 627): o.cut(P((s, -60), (s, 60)))
    o.cut(P((484, 26), (596, 26)), P((484, 56), (598, 56)), P((598, 56), (598, 134)), P((462, 40), (462, 70)), P((452, 72), (514, 82), (509, 106), (500, 132)))
    o.det(([], [P((s, -18), (s, 18)) for s in (112, 126, 141)] + [P((500, -4), (548, -4), (548, -11), (574, 0), (548, 11), (548, 4), (500, 4), (507, 0), (500, -4)), ring(545, 78, 8),
                P((530, 94), (572, 96), (572, 114), (530, 111), (530, 94)), ring(478, 96, 6), P((10, -34), (10, 34)), P((682, -40), (682, 40)), P((446, 140), (490, 150)), P((608, 70), (608, 122))]))
    return o


def QN502():
    o = I().sharp(.6); up = lambda x: -(x - 1262) * .17                                    # the front face runs back to the right
    o.poly([(112, 200), (1262, 200), (1262, 640), (140, 640), (112, 612)], [(1262, 200), (1560, 200 + up(1560)), (1560, 640 + up(1560)), (1262, 640)], [(112, 200), (1262, 200), (1560, 200 + up(1560)), (440, 200 + up(1560))])
    for x in (1338, 1482): o.era([(x + 56 * np.cos(t), 528 + up(x) + 80 * np.sin(t) - .17 * 56 * np.cos(t)) for t in np.linspace(0, 2 * np.pi, 40)])
    for y in (268, 352): o.det(([], [[(x + 19 * np.cos(t), y + up(x) + 28 * np.sin(t)) for t in np.linspace(0, 2 * np.pi, 24)] for x in (1300, 1355, 1410, 1465, 1520)]))
    o.poly([(330, 654), (980, 654), (1060, 724), (250, 724)])
    o.cut([(100, 200), (1262, 200)], [(1262, 200), (1572, 200 + up(1572))], [(1262, 190), (1262, 650)], [(240, 647), (1070, 647)])
    o.det(([], [[(112, 590), (1256, 590)]] + [[(x + 7 * np.cos(t), y + 7 * np.sin(t)) for t in np.linspace(0, 2 * np.pi, 16)] for x in (150, 520, 860, 1220) for y in (236, 560)]))
    return o


if __name__ == '__main__':
    from make_cn_launchers import CH901; flip = lambda im: im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); print('QN202', render(QN202(), 'FA_PLA_WP_QN202', out))
    print('CH901', render(CH901(), 'FA_PLA_WP_CH901', out))
    for f, n in ((CH901, 'FA_PLA_CH901'), (QN502, 'FA_PLA_QN502')):
        print(n, render(f(), '_x', out)); flip(Image.open(f'{out}/_x.png')).save(f'{out}/{n}.png', optimize=True); Image.open(f'{out}/_x_OUTLINE.png').save(f'{out}/{n}_OUTLINE.png', optimize=True)
    os.remove(f'{out}/_x.png'); os.remove(f'{out}/_x_OUTLINE.png')
