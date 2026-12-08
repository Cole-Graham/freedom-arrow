"""MTL-30 HUD icon (Lateralus 8 Dec 2026, thread Lateralus UI: "use these pictures to design the icon of the MTL-30 on Green Berets
Punishers, use it for the loadout option as well"). Traced from Lateralus's FN MTL-30 side-view picture (Discord attachment 1579968157345386598, white background; not in the repo). Same style as the
approved FA weapon HUD art (make_v2.py of FA_PLA_WP_QBZ191_68): fill #65706b @0.9, white 6.81 edge, #cdd8d0 @0.7 3.0 detail lines,
muzzle left, 1160 px wide with an 8 px margin. Detail lines = strong edges inside the gun (part joints, black/tan split, rail slots)."""
import sys, numpy as np, cv2
from PIL import Image
src = np.asarray(Image.open(sys.argv[1] if len(sys.argv) > 1 else 'ref/r1.png').convert('RGB')).astype(np.uint8)
g = cv2.cvtColor(src, cv2.COLOR_RGB2GRAY)
fg = (src.min(2) < 232).astype(np.uint8)
fg = cv2.morphologyEx(fg, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
# background = white connected to the border; enclosed white areas stay holes only if they are big (stock frame, trigger guard)
bg = 1 - fg
n, lab, st, _ = cv2.connectedComponentsWithStats(bg, 4)
m = np.ones_like(fg, bool)
for i in range(1, n):
    x, y, w, h, area = st[i]
    border = x == 0 or y == 0 or x + w == fg.shape[1] or y + h == fg.shape[0]
    if border or area > 900: m[lab == i] = False
# drop specks
n, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
big = 1 + int(np.argmax(st[1:, 4])); keep = [i for i in range(1, n) if st[i, 4] > 400]
m = np.isin(lab, keep)
# detail lines (source pixels)
e = cv2.Canny(cv2.GaussianBlur(g, (0, 0), 2.2), 70, 170)
n, lab, st, _ = cv2.connectedComponentsWithStats(e, 8)
MINL = 30
e = np.isin(lab, [i for i in range(1, n) if max(st[i, 2], st[i, 3]) >= MINL])
OPTIC = 'optic' in sys.argv
if OPTIC:
    # Fire-control sight from ref/r3.png (the fielded MTL-30), scaled to r1 by gun length (r3 385 px stock-muzzle = r1 1165 px, x3.03):
    # eyepiece cup over the stock junction, wedge-shaped body rising to a hood at the front, objective cap, mount on the rail.
    from PIL import ImageDraw
    pad = 160; m = np.pad(m, ((pad, 0), (0, 0))); e = np.pad(e, ((pad, 0), (0, 0)))
    T = lambda pts: [(x, y + pad) for x, y in pts]
    add = Image.new('L', (m.shape[1], m.shape[0]), 0); d = ImageDraw.Draw(add)
    d.rounded_rectangle(T([(452, 92), (512, 166)])[0] + T([(512, 166)])[0], 14, fill=255)          # eyepiece cup
    d.rectangle(T([(510, 104), (560, 156)])[0] + T([(560, 156)])[0], fill=255)                         # eyepiece ring
    d.polygon(T([(552, 88), (600, 84), (640, 66), (812, 52), (826, 58), (826, 170), (552, 170)]), fill=255)  # body + hood
    d.rounded_rectangle(T([(808, 90), (858, 160)])[0] + T([(858, 160)])[0], 12, fill=255)            # objective
    d.rectangle(T([(580, 168), (800, 192)])[0] + T([(800, 192)])[0], fill=255)                        # mount
    om = np.asarray(add) > 127
    e &= ~cv2.dilate(om.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
    ln = Image.new('L', add.size, 0); ld = ImageDraw.Draw(ln)
    for a, b in [((470, 100), (470, 158)), ((484, 98), (484, 160)), ((498, 98), (498, 160)), ((526, 106), (526, 154)), ((542, 106), (542, 154)),
                 ((572, 98), (636, 80)), ((636, 80), (806, 68)), ((566, 132), (800, 132)), ((566, 152), (800, 152)), ((820, 96), (820, 154)),
                 ((838, 98), (838, 152)), ((610, 178), (780, 178)), ((690, 70), (690, 128))]:
        ld.line(T([a, b]), fill=255, width=3)
    m |= om; e |= np.asarray(ln) > 127
ys, xs = np.where(m); x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
m = m[y0:y1 + 1, x0:x1 + 1]; g = g[y0:y1 + 1, x0:x1 + 1]; e = e[y0:y1 + 1, x0:x1 + 1]
S = 3   # supersample
H, W = m.shape
M = cv2.resize(m.astype(np.uint8), (W * S, H * S), interpolation=cv2.INTER_NEAREST).astype(bool)
M = cv2.GaussianBlur(M.astype(np.float32), (0, 0), S * 0.8) > 0.5
E = cv2.resize(e.astype(np.uint8) * 255, (W * S, H * S), interpolation=cv2.INTER_LINEAR) > 60
scale = 1144 / (W if not OPTIC else W)   # output px per source px
EDGE, DET = 6.81466 / scale * 1160 / 1520 * 1.0, 2.99845 / scale * 1160 / 1520   # same thickness relative to the 1160 px output as the QBZ icon
ker = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * max(1, int(round(r))) + 1,) * 2)
outer = cv2.dilate(M.astype(np.uint8), ker(EDGE / 2 * S)).astype(bool)
inner = cv2.erode(M.astype(np.uint8), ker(EDGE / 2 * S)).astype(bool)
lines = cv2.dilate(E.astype(np.uint8), ker(DET / 2 * S)).astype(bool) & cv2.erode(M.astype(np.uint8), ker(EDGE * S)).astype(bool)
rgba = np.zeros(M.shape + (4,), np.float32)
rgba[M] = (101, 112, 106, 230)
rgba[outer & ~inner] = (255, 255, 255, 255)
a = 0.7; base_a = rgba[lines, 3:4] / 255
rgba[lines, :3] = (np.array((205, 216, 208)) * a + rgba[lines, :3] * base_a * (1 - a)) / (a + base_a * (1 - a))
rgba[lines, 3] = (a + base_a[:, 0] * (1 - a)) * 255
img = Image.fromarray(rgba.astype(np.uint8)[:, ::-1], 'RGBA'); img = img.crop(img.getbbox())   # muzzle left
OUT_W, MG = 1160, 8
w = OUT_W - 2 * MG; h = round(img.height * w / img.width)
canvas = Image.new('RGBA', (OUT_W, h + 2 * MG), (0, 0, 0, 0))
canvas.alpha_composite(img.resize((w, h), Image.LANCZOS), (MG, MG))
name = sys.argv[2] if len(sys.argv) > 2 else 'FA_PLA_WP_MTL30'
canvas.save(f'{name}.png'); canvas.save(f'{name}_OUTLINE.png')
print(name, canvas.size)
