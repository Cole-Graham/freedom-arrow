"""UK spec icons (Osama 28 Dec 2026 14:41: "the UK union jack needs to be much more cleaner, also the SAS I'm sure has their own patch?").
FA_UK: Union Jack 3:2 from its construction (cross 1/5 of the height, white edge 1/15, saltires counterchanged), drawn 16 times larger: red parts full, blue fields a darker tone, the white edges are gaps.
FA_UK_SAS: winged dagger, wings, dagger and ribbon as shapes from "UK SAS (badge).svg" (Wikimedia Commons, public domain, w:User:Dragases); lettering left out, gaps 5 px wider at source size.
Then tools/icon-sources/spec-vanilla-tint/tint.py. usage: make.py OUT_DIR"""
import os, sys, numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
out = sys.argv[1]; SAS = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'sas.png'); K = 16; W, H = 120, 78   # icon pixels of the flag
w, h = W * K, H * K; yy, xx = np.mgrid[0:h, 0:w] + .5; u = h / 30; cx, cy = w / 2, h / 2; X, Y = (xx - cx), (yy - cy)
L = np.hypot(w, h); d1 = (X * h - Y * w) / L; d2 = (X * h + Y * w) / L   # signed distance to the two diagonals
cross_w = (abs(X) < 5.2 * u) | (abs(Y) < 5.2 * u); cross_r = (abs(X) < 3 * u) | (abs(Y) < 3 * u)
salt_w = (abs(d1) < 3.4 * u) | (abs(d2) < 3.4 * u)
def half(d, s): return (d * s > .35 * u) & (d * s < 2.25 * u)   # St Patrick's saltire: one side of the diagonal, changing at the centre
left = X < 0; red_s = (left & (half(d1, -1) | half(d2, 1))) | (~left & (half(d1, 1) | half(d2, -1)))   # at the pole the broad white stripe is above: the right way up
tone = np.zeros((h, w)); tone[~(salt_w | cross_w)] = 118; tone[red_s & ~cross_w] = 255; tone[cross_r] = 255
a = (tone > 0) * 255; im = Image.merge('RGBA', [Image.fromarray(np.where(tone > 0, tone, 0).astype(np.uint8))] * 3 + [Image.fromarray(a.astype(np.uint8))])
def down(im, s):   # premultiplied, so that the gaps do not darken the edges
    A = np.asarray(im).astype(float); al = A[..., 3:] / 255; P = Image.fromarray((A[..., 0] * al[..., 0]).astype(np.float32)).resize(s, Image.LANCZOS); M = Image.fromarray((al[..., 0] * 255).astype(np.float32)).resize(s, Image.LANCZOS); p, m = np.asarray(P).clip(0, 255), np.asarray(M).clip(0, 255); g = np.where(m > 1, p / np.maximum(m, 1) * 255, 0).clip(0, 255); return Image.fromarray(np.dstack([g, g, g, m]).round().astype(np.uint8), 'RGBA')
o = Image.new('RGBA', (128, 128), (0, 0, 0, 0)); o.paste(down(im, (W, H)), (3, 24)); o.save(out + '/FA_UK.png')
s = np.asarray(Image.open(SAS).convert('RGB')).astype(int); r, g, b = s[..., 0], s[..., 1], s[..., 2]; light = (g > 140) & (s.sum(2) > 380); light[:, :] &= True
sh = np.asarray(Image.open(SAS).convert('RGBA'))[..., 3] > 0; dark = ~light
ribbon = (b > 150) & (r < 120); rb = nd.binary_closing(ribbon, iterations=14); lab, n = nd.label(dark & rb); sz = nd.sum(np.ones_like(lab), lab, range(1, n + 1)); bb = nd.find_objects(lab); yb = [q[0].start for q in bb]
for k in range(n):
    q = bb[k]; hh, ww = q[0].stop - q[0].start, q[1].stop - q[1].start
    if 20 < hh < 90 and ww < 90 and sz[k] > 250 and q[0].start > 1110 and q[0].stop < 1330: light[lab == k + 1] = True   # letters
white = s.min(2) > 250; corner = nd.label(white)[0]; edge = set(corner[-1]) | set(corner[-300, [0, -1]]); light[np.isin(corner, [e for e in edge if e])] = False
light = nd.binary_erosion(light, iterations=2); ys, xs = np.where(light); c = light[ys.min():ys.max() + 1, xs.min():xs.max() + 1]; hh = 118; ww = round(c.shape[1] * hh / c.shape[0]); m = np.asarray(Image.fromarray((c * 255).astype(np.float32)).resize((ww, hh), Image.LANCZOS)).clip(0, 255)
o = np.zeros((128, 128, 4), np.uint8); o[4:4 + hh, 64 - ww // 2:64 - ww // 2 + ww, 3] = m.round(); o[..., :3] = 255; Image.fromarray(o, 'RGBA').save(out + '/FA_UK_SAS.png'); print('sas', ww, hh)
