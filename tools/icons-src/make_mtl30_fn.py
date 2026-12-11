"""MTL-30 HUD icon, v3 (Lateralus 10 Dec 2026 16:0x, thread Lateralus: weapon list showed it backwards and the outline was still fuzzy):
supersample 8x (was 4), smoother traced edge (blur 2.5, straight segments within 2.2 px; was 2.0 / 1.4), a light inner dark band (alpha 60,
no second fade band; was 136 + 63), and the OUTLINE file is mirrored (muzzle left) while the plain file stays muzzle right: the game mirrors
outline images and draws fill images as they are (docs/engine/weapon-hud-icons.md). Earlier: v2 (Lateralus 8 Dec 2026 15:5x, thread Lateralus UI: aspect ratio squished in the loadout option, white outline jagged /
too detailed compared with vanilla, and vanilla icons turn into a white silhouette when selected).
Vanilla format (measured from the unitweaponicons bundle, e.g. INF_SMAW / INF_AK74M): 936x360 canvas (2.6:1, the slot's own ratio, so the
game's stretch-to-slot does not distort it), muzzle RIGHT as the game shows vanilla icons in the Arsenal (Lateralus's 8 Dec screenshot: MRGG-A, Mk.48, SCAR Mk.20, sniper rifle all point right; the extracted vanilla textures face left, so the game flips its own sprites and not ours), weapon ~96% of the width with even margins.
- plain sprite  (name.png, shown when the option is selected): solid (231,248,229) silhouette, a few thin see-through part lines.
- outline sprite (name_OUTLINE.png = 'outline\\name', shown otherwise), as INF_SMAW: 4 px (231,248,229) stroke; just inside it a dark
  (24,20,16) band at alpha 136 fading over ~8 px; the interior tinted pale at alpha 25; a dark drop shadow (alpha 136) under the shape;
  the same part lines drawn pale and thin.
Edges: the photo mask is drawn at 4x, blurred, thresholded and simplified to straight segments, then area-downsampled, so the stroke is
anti-aliased instead of following photo pixel noise. Part lines = only the tan/black part boundaries (stock, grip, magazine well, latch),
not every photo edge."""
import sys, numpy as np, cv2
from PIL import Image
SRC = sys.argv[1]   # Lateralus's FN MTL-30 side view (Discord attachment 1579968157345386598, white background; not in the repo)
NAME = sys.argv[2] if len(sys.argv) > 2 else 'FA_PLA_WP_MTL30'
W, H, MARGIN, K = 936, 360, 18, 8           # canvas, side margin, supersample
PALE = (231, 248, 229); DARK = (24, 20, 16)
STROKE, LINE = 4.0, 2.6                     # output px

src = np.asarray(Image.open(SRC).convert('RGB')).astype(np.int16)
fg = (src.min(2) < 232).astype(np.uint8)
fg = cv2.morphologyEx(fg, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
n, lab, st, _ = cv2.connectedComponentsWithStats(1 - fg, 4)
m = np.ones_like(fg, bool)
for i in range(1, n):
    x, y, w, h, area = st[i]
    if x == 0 or y == 0 or x + w == fg.shape[1] or y + h == fg.shape[0] or area > 900: m[lab == i] = False
n, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
m = np.isin(lab, [i for i in range(1, n) if st[i, 4] > 400])
r, g, b = src[..., 0], src[..., 1], src[..., 2]
tan = m & (r - b > 35) & (r > 110)            # FDE parts
ys, xs = np.where(m); x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
m, tan = m[y0:y1 + 1, x0:x1 + 1], tan[y0:y1 + 1, x0:x1 + 1]

sc = (W - 2 * MARGIN) / m.shape[1]
gw, gh = W - 2 * MARGIN, round(m.shape[0] * sc)
ox, oy = MARGIN, (H - gh) // 2
def big(a, sigma, eps):
    """source mask -> smooth canvas mask at K x"""
    up = cv2.resize(a.astype(np.float32), (gw * K, gh * K), interpolation=cv2.INTER_LINEAR)
    up = cv2.GaussianBlur(up, (0, 0), sigma * K) > 0.5
    c = np.zeros((H * K, W * K), np.uint8); c[oy * K:oy * K + gh * K, ox * K:ox * K + gw * K] = up
    cs, hier = cv2.findContours(c, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
    out = np.zeros_like(c)
    for j, ct in enumerate(cs):
        if cv2.contourArea(ct) < (3 * K) ** 2: continue
        ap = cv2.approxPolyDP(ct, eps * K, True)
        cv2.drawContours(out, [ap], -1, 0 if hier[0][j][3] >= 0 else 255, -1, lineType=cv2.LINE_8)
    return out > 0
M = big(m, 2.5, 2.2)
T = big(tan & m, 3.0, 2.0)
ker = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * max(1, int(round(r))) + 1,) * 2)
# part lines: boundary of the tan parts, kept well inside the silhouette, small bits dropped
edge = (cv2.dilate(T.astype(np.uint8), ker(LINE * K / 2)) > 0) & ~(cv2.erode(T.astype(np.uint8), ker(LINE * K / 2)) > 0)
edge &= cv2.erode(M.astype(np.uint8), ker(STROKE * K * 1.6)) > 0
n, lab, st, _ = cv2.connectedComponentsWithStats(edge.astype(np.uint8), 8)
edge = np.isin(lab, [i for i in range(1, n) if max(st[i, 2], st[i, 3]) >= 30 * K])
inner = cv2.erode(M.astype(np.uint8), ker(STROKE * K)) > 0
down = lambda a: cv2.resize(a.astype(np.float32), (W, H), interpolation=cv2.INTER_AREA)
aM, aE, aIn = down(M), down(edge), down(inner)

plain = np.zeros((H, W, 4), np.float32); plain[..., :3] = PALE
plain[..., 3] = np.clip(aM - aE, 0, 1) * 255
def over(dst, rgb, a):   # straight-alpha 'over'
    da = dst[..., 3] / 255; na = a + da * (1 - a)
    for c in range(3): dst[..., c] = np.where(na > 0, (rgb[c] * a + dst[..., c] * da * (1 - a)) / np.maximum(na, 1e-6), 0)
    dst[..., 3] = na * 255
out = np.zeros((H, W, 4), np.float32)
shadow = np.clip(np.roll(aM, 3, axis=0) - aM, 0, 1) * 136 / 255
over(out, (0, 0, 0), shadow)
over(out, PALE, aIn * 25 / 255)
band = np.clip(aIn - down(cv2.erode(M.astype(np.uint8), ker((STROKE + 3) * K)) > 0), 0, 1)
band2 = np.clip(aIn - down(cv2.erode(M.astype(np.uint8), ker((STROKE + 8) * K)) > 0), 0, 1)
over(out, DARK, band * 60 / 255)
over(out, PALE, np.clip(np.minimum(aE, aIn), 0, 1))
over(out, PALE, np.clip(aM - aIn, 0, 1))
Image.fromarray(plain.round().astype(np.uint8), 'RGBA').save(NAME + '.png')
Image.fromarray(out.round().astype(np.uint8), 'RGBA').transpose(Image.Transpose.FLIP_LEFT_RIGHT).save(NAME + '_OUTLINE.png')
print(NAME, (W, H), 'gun', (gw, gh), 'part-line px', int(aE.sum()))
