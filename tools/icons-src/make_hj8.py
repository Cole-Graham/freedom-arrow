"""HJ-8E and HJ-8H pictures (Osama 27 Dec 2026 23:02, Virgil's channel: "we need to make HJ-8E and HJ-8H proper icons for the units and weapons"). Until now the HJ-8E showed the
Konkurs and the HJ-8H the Kornet, as squad icon and as weapon icon; the HJ-8H of the vehicles the vehicle Konkurs.
- HJ8E: the first launcher, ribbed sight box and curved guard beside the tube, big tripod. Drawn over the side photo of <http://www.globalsecurity.org/military/world/china/hj-8-pics.htm>
  (the same as <https://www.imfdb.org/wiki/HJ-8>). The legs are drawn lower than they are, as on the game's own launcher pictures.
- HJ8H: the light launcher (Red Arrow 8L), with which the maker shows the HJ-8H missile (<https://www.globalsecurity.org/military/world/china/hj-8-pics.htm>, the Red Arrow 8H in front of it).
  Drawn over <https://www.sa-transport.co.za/military/artillery_4.html> (AAD 2008). The post is drawn shorter.
- HJ8H on vehicles: the two armoured tubes on their rail of our ZSD-251 model (m_para_static, orthographic side view).
Files: FA_PLA_WP_HJ8E, FA_PLA_WP_HJ8H = infantry weapon icons (euro_weapons/icons.py: fill muzzle right, outline muzzle left; facing in InfantryIcons.txt). FA_PLA_HJ8H = vehicle weapon list, both files
left; FA_PLA_LOADOUT_HJ8H = loadout button, both right. FA_PLA_INF_WPN_HJ8E, _HJ8H = squad icons (ThumbnailFileName) as RU_KONKURS-Label and RU_SPG9-Label: white, muzzle right,
only the big part lines (and the ribs of the sight box), the outline file with an empty inside.
The infantry weapon icons FA_PLA_WP_HJ8E and _HJ8H are now drawn by weapon_grid/tripods.py and the unit icons FA_PLA_INF_WPN_* by weapon_grid/unit_icons.py (28 Dec 2026): do not copy those files from here.
usage: make_hj8.py OUTDIR"""
import os, sys, numpy as np, cv2
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'euro_weapons'))
from icons import I, render, ci
from PIL import Image


def photo(x0, k): return lambda *ps: [((x0 - x) * k, y * k) for x, y in ps]      # photo pixel, muzzle left -> drawing, muzzle right
def ell(cx, cy, a, b, n=40): return [(cx + a * np.cos(t), cy + b * np.sin(t)) for t in np.linspace(0, 2 * np.pi, n)]
def box(a, b, c, d): return [(a, b), (c, b), (c, d), (a, d)]


def HJ8E():
    o = I().sharp(.6); p = photo(547, 4)
    P = lambda *q: o.poly(p(*q)); C = lambda *q: o.cut(p(*q)); F = lambda *q: o.det(([], [p(*q)]))
    P(*box(60, 80, 486, 127))                                                             # tube
    P((46, 66), (54, 66), (61, 76), (72, 80), (72, 127), (61, 131), (54, 141), (46, 141)); P((501, 66), (493, 66), (486, 76), (475, 80), (475, 127), (486, 131), (493, 141), (501, 141))
    P((184, 60), (190, 54), (304, 50), (311, 55), (311, 136), (305, 141), (190, 141), (184, 135))      # sight box
    P((311, 63), (345, 65), (372, 76), (392, 96), (404, 122), (408, 138), (408, 143), (311, 143))      # curved guard
    P((164, 148), (302, 148), (302, 198), (176, 200), (164, 192)); P(*box(300, 141, 344, 178)); P((300, 176), (344, 176), (338, 190), (328, 196), (300, 198))   # control box, traverse head
    P(*box(256, 197, 340, 216)); P(*box(272, 214, 324, 240))                              # turning ring, socket
    P((276, 222), (292, 236), (150, 288), (128, 288), (128, 279)); P((320, 222), (304, 236), (446, 288), (468, 288), (468, 279)); P((290, 236), (306, 236), (302, 274), (294, 274))
    for x in (76, 471): C((x, 70), (x, 137))
    C((184, 48), (184, 144)); C((311.5, 46), (311.5, 146)); C((408, 60), (404, 116), (412, 146)); C((180, 144.5), (412, 144.5))
    C((302, 146), (302, 200)); C((250, 199), (346, 199)); C((266, 217.5), (330, 217.5)); C((178, 146), (178, 202))
    for y in (71, 87, 103, 119): o.det(([], [p((196, y - 3), (298, y - 4), (302, y), (298, y + 4), (196, y + 4), (192, y), (196, y - 3))]))
    F((330, 77), (352, 82), (374, 99), (388, 124)); o.det(([], [p(*ell(326, 100, 7, 7)), p(*box(206, 160, 232, 180), (206, 160)), p(*ell(262, 170, 8, 8)), p(*ell(322, 160, 8, 8))]))
    F((58, 82), (58, 125)); F((489, 82), (489, 125)); F((440, 84), (440, 123)); F((196, 262), (206, 274)); F((400, 262), (390, 274))
    return o


def tube8h(o, P, C, F, p):
    P(*box(40, 44, 612, 108)); P((26, 22), (38, 22), (46, 36), (56, 44), (56, 108), (46, 118), (38, 132), (26, 132)); P((652, 22), (640, 22), (628, 36), (606, 44), (606, 108), (628, 118), (640, 132), (652, 132))
    C((62, 38), (62, 114)); C((600, 38), (600, 114))
    F((42, 44), (42, 108)); F((636, 40), (636, 114)); F((560, 47), (560, 80)); F((206, 47), (206, 105))


def HJ8H():
    o = I().sharp(.6); p = photo(690, 2.9)
    P = lambda *q: o.poly(p(*q)); C = lambda *q: o.cut(p(*q)); F = lambda *q: o.det(([], [p(*q)]))
    tube8h(o, P, C, F, p)
    P((314, 78), (328, 76), (374, 90), (374, 126), (328, 140), (314, 138)); P(*box(372, 86, 470, 132)); P(*ell(494, 107, 32, 21)); P(*box(466, 94, 490, 120))      # day sight: lens cone, body, eyepiece
    P(*box(228, 116, 314, 136)); P((250, 134), (264, 134), (276, 146), (336, 146), (336, 160), (268, 160))                                                           # front lamp and its arm
    P((334, 142), (510, 142), (510, 190), (376, 194), (368, 206), (334, 206))                                                                                       # control box
    P(*box(380, 192, 466, 214)); P((394, 212), (456, 212), (450, 236), (466, 262), (396, 262), (402, 236)); P(*box(466, 188, 488, 262)); P(*ell(492, 254, 15, 15)); P((396, 256), (488, 256), (488, 282), (396, 282))
    P((398, 262), (424, 280), (340, 334), (306, 334), (306, 324)); P((486, 262), (462, 280), (562, 326), (598, 326), (598, 315))                                        # low tripod
    C((308, 72), (328, 70), (376, 86), (474, 82), (474, 90), (494, 82), (516, 90), (530, 107), (516, 126), (494, 133)); C((308, 72), (308, 142)); C((222, 111), (308, 111)); C((374, 84), (374, 134)); C((468, 84), (468, 134))
    C((328, 142), (374, 131), (470, 136), (516, 137)); C((334, 141), (516, 139)); C((374, 192), (470, 192)); C((464, 190), (464, 264)); C((374, 216), (470, 216)); C((390, 284), (494, 284)); C((332, 146), (332, 210))
    F((330, 80), (330, 136)); o.det(([], [p(*ell(430, 109, 11, 11)), p(*ell(352, 190, 8, 8)), p(*ell(490, 160, 8, 8)), p(*ell(492, 254, 6, 6)), p((376, 156), (470, 156), (470, 178), (376, 180), (376, 156)), p((250, 118), (250, 134))]))
    F((356, 306), (366, 318)); F((534, 296), (524, 308))
    return o


def HJ8H_VEH():
    o = I().sharp(.6)
    rr = lambda a, b, c, d, r=12: [(a + r, b), (c - r, b), (c, b + r), (c, d - r), (c - r, d), (a + r, d), (a, d - r), (a, b + r)]
    for y in (434, 578):
        o.poly(rr(442, y, 1320, y + 134), box(428, y + 16, 446, y + 122), box(1316, y + 12, 1346, y + 122), [(1344, y + 16), (1356, y + 30), (1356, y + 104), (1344, y + 118)])
        o.cut([(442, y + 6), (442, y + 128)], [(1321, y + 6), (1321, y + 128)])
        for x in (663, 1107): o.hole((x, y + 44, x + 54, y + 134)); o.rect((x + 17, y + 44, x + 37, y + 134), (x + 8, y + 74, x + 46, y + 90))
        o.det(([], [[(470, y + 24), (1290, y + 24)]] + [ci(x, y + 116, 6) for x in (490, 560, 780, 900, 1030, 1220, 1290)]))
    o.poly(rr(478, 722, 1290, 804), [(730, 800), (1094, 800), (1040, 862), (784, 862)])
    for a, b in ((510, 552), (590, 632), (767, 820), (862, 915), (960, 1055), (1206, 1248)): o.hole((a, 746, b, 780))
    o.cut([(720, 809), (1104, 809)])
    return o


def label(f, ribs, name, out, h=164, m=5):
    """squad icon from the drawing: white with the big part lines, muzzle right, soft dark edge below; the outline file: a 3 px line and an empty inside"""
    K = 4
    def solid(keep):
        o = f(); o.fines = o.fines[:keep]; render(o, '_l', out); a = Image.open(f'{out}/_l.png').getchannel('A'); a = a.crop(a.getbbox()); w = round(a.width * h / a.height)
        big = np.zeros(((h + 2 * m) * K, (w + 2 * m) * K), np.uint8); big[m * K:(m + h) * K, m * K:(m + w) * K] = np.asarray(a.resize((w * K, h * K), Image.LANCZOS)); return ((big > 127) * 255).astype(np.uint8)
    s, n = solid(ribs), solid(0); e = cv2.erode(n, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * 12 + 1,) * 2)); H, W = s.shape[0] // K, s.shape[1] // K
    for x in ('_l', '_l_OUTLINE'): os.remove(f'{out}/{x}.png')
    for suffix, k in (('', s), ('_OUTLINE', np.where(e > 0, 0, n).astype(np.uint8))):
        c = cv2.resize(k, (W, H), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
        d = np.roll(cv2.GaussianBlur(c, (0, 0), 1.4), (2, 1), (0, 1)) * .55; al = c + d * (1 - c)                     # white over its own shadow
        rgb = np.where(al > 0, c / np.maximum(al, 1e-6), 0) * 255; im = np.dstack([rgb, rgb, rgb, al * 255]).round().astype(np.uint8)
        Image.fromarray(im, 'RGBA').save(f'{out}/{name}{suffix}.png', optimize=True)
    return W, H


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); flip = lambda im: im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    for f, ribs in ((HJ8E, 4), (HJ8H, 0)):                                                  # ribs: the first fine lines of the HJ-8E
        n = f.__name__; print(n, render(f(), 'FA_PLA_WP_' + n, out), 'squad icon', label(f, ribs, 'FA_PLA_INF_WPN_' + n, out))
    print('vehicle', render(HJ8H_VEH(), '_x', out)); fill, line = Image.open(f'{out}/_x.png'), Image.open(f'{out}/_x_OUTLINE.png')
    for n, im in (('FA_PLA_LOADOUT_HJ8H', fill), ('FA_PLA_LOADOUT_HJ8H_OUTLINE', flip(line)), ('FA_PLA_HJ8H', flip(fill)), ('FA_PLA_HJ8H_OUTLINE', line)): im.save(f'{out}/{n}.png', optimize=True)
    os.remove(f'{out}/_x.png'); os.remove(f'{out}/_x_OUTLINE.png')
