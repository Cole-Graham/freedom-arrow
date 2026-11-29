# J-50 card label: run from work/j50-icon-1129 with args "15 25 7" -> FA_CN_J50-Label_y15_p25.png (shipped as mod/source/runtime-qa/icons/FA_CN_J50-Label.png).
# J-50 unit icon (card label, ThumbnailFileName) - Osama 29 Nov 2026 00:0x: "you made the J-50 picture the unit CARD not the unit ICON".
# Canopy cut out (Osama 29 Nov 00:0x 'cut out the canoppe'): the glass is a hole with a thin frame, like FA_SU75-Label.
# White silhouette like the other FA aircraft labels (FA_SU75-Label 2172x724: nose LEFT in the file, CardIcons mirrors it to face right):
# orthographic projection of the J-50 battle model (m_j50_lo2.fam), seen from the side and a little above so the wings show.
import sys, numpy as np
sys.path.insert(0, '/home/sam/tars/work/ba-dev/replicas/codex/work/pla-0.8/purchased-20261113')
from famread import read_fam
from PIL import Image, ImageDraw
YAW, PITCH = float(sys.argv[1]) if len(sys.argv) > 1 else 20, float(sys.argv[2]) if len(sys.argv) > 2 else 18
V, F, G = [], [], []   # G: True for the canopy glass triangles (part 15 of m_j50_lo2; 0 = seat, 14 = cockpit tub)
for _, subs in read_fam('/home/sam/tars/work/ba-dev/replicas/codex/work/pla-cockpits-20261110/base/m_j50_lo2.fam'):
    for n, s in enumerate(subs):
        p = np.array(s['pos']).reshape(-1, 3); f = np.array(s['idx']).reshape(-1, 3); F.append(f + sum(len(v) for v in V)); V.append(p)
        G.append(np.full(len(f), n == 15))
V, F, G = np.vstack(V), np.vstack(F), np.concatenate(G)
# nose = the narrow end along z
z = V[:, 2]; w_hi = np.ptp(V[z > z.max() - 2, 0]); w_lo = np.ptp(V[z < z.min() + 2, 0])
if w_hi > w_lo: V[:, 2] *= -1; V[:, 0] *= -1          # put the nose at +z
y, p = np.radians(YAW), np.radians(PITCH)
Ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
Rz = np.array([[np.cos(p), -np.sin(p), 0], [np.sin(p), np.cos(p), 0], [0, 0, 1]])   # roll the far wing up = camera above
Q = V @ Ry.T @ Rz.T
X, Y = -Q[:, 2], -Q[:, 1]                               # screen x: nose (+z) to the LEFT; screen y down
S = 4; W, H = 2172, 724; pad = 30
sx = (W - 2 * pad) / np.ptp(X); sy = (H - 2 * pad) / np.ptp(Y); k = min(sx, sy)
px = (X - X.min()) * k + pad + ((W - 2 * pad) - np.ptp(X) * k) / 2; py = (Y - Y.min()) * k + pad + ((H - 2 * pad) - np.ptp(Y) * k) / 2
def mask(sel):
    img = Image.new('L', (W * S, H * S), 0); d = ImageDraw.Draw(img)
    for a, b, c in F[sel]: d.polygon([(px[a] * S, py[a] * S), (px[b] * S, py[b] * S), (px[c] * S, py[c] * S)], fill=255)
    return img
from PIL import ImageFilter, ImageChops
body, glass = mask(np.ones(len(F), bool)), mask(G)
# Canopy cut out like the Su-75 icon: the glass becomes a hole with a thin white frame left around it.
FRAME = int(sys.argv[3]) if len(sys.argv) > 3 else 9
hole = glass.resize((W, H), Image.LANCZOS).filter(ImageFilter.MinFilter(2 * FRAME + 1))   # erode at final size (fast)
alpha = ImageChops.subtract(body.resize((W, H), Image.LANCZOS), hole)
out = Image.merge('RGBA', (Image.new('L', (W, H), 255),) * 3 + (alpha,))
out.save(f'FA_CN_J50-Label_y{int(YAW)}_p{int(PITCH)}.png'); print('ok', out.getbbox())
