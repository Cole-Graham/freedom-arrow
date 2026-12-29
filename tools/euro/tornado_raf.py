"""Royal Air Force sheet "British" for our Tornado model, the Tornado GR4 of the SAS spec (Osama 29 Dec 2026, 03:22 to 03:27: "we can remove the german sign from it", "and replace it with the RAF roundels").
From the seller's German sheet (blue-grey over white): flag, Iron Cross and the German joke text off, the whole airframe in one grey as on a GR4, low-visibility roundels on nose and wings, fin flash with
the red to the front. Both sides of the aircraft share the sheet (1 px = 0.47 cm). usage: tornado_raf.py SHEET.png OUT.png   (3072 px, m_tornado_static_tex6; the battle sheet is the same at 1024)"""
import sys, numpy as np, cv2; from PIL import Image, ImageDraw
src = Image.open(sys.argv[1]).convert('RGBA'); alpha = src.getchannel('A'); a = np.array(src.convert('RGB')); assert a.shape[:2] == (3072, 3072); f = a.astype(np.float32)
GREY = np.array([113, 121, 128], np.float32); RED, BLUE = (142, 74, 72), (70, 92, 122)   # dark camouflage grey; roundel colours as on the Typhoon
ss = lambda x0, x1, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - x0) / (x1 - x0), 0, 1))
# 1. markings off: German text and cross on the nose; the flag lies under the fin flash
def off(box, dark, light, grow):
    x0, y0, x1, y1 = box; c = a[y0:y1, x0:x1]; L = c.mean(2); bg = cv2.medianBlur(c, 101 if min(c.shape[:2]) > 101 else 41).mean(2); m = ((L < bg - dark) | (L > bg + light)).astype(np.uint8); full = np.zeros(a.shape[:2], np.uint8); full[y0:y1, x0:x1] = cv2.dilate(m, np.ones((grow, grow), np.uint8)) * 255; return full
AIR = [(0, 1100, 2120, 1990), (1540, 1690, 2470, 2236), (0, 1640, 1560, 2300), (0, 2180, 1690, 3040), (1640, 150, 2590, 1160), (0, 150, 1700, 1200)]   # islands of the outer skin
air = np.zeros(a.shape[:2], bool)
for x0, y0, x1, y1 in AIR: air[y0:y1, x0:x1] = True
# 2. one grey: blue-grey and white paint each scaled to it, so panel lines, rivets and dirt stay
L = f.mean(2); on = (L > 24).astype(np.float32); sm = np.dstack([cv2.GaussianBlur(cv2.medianBlur(a[..., i], 7).astype(np.float32) * on, (0, 0), 2) for i in range(3)]) / np.maximum(cv2.GaussianBlur(on, (0, 0), 2), .02)[..., None];   # the black between the islands does not count
blue = ss(1, 8, sm[..., 2] - sm[..., 0]); red = (f[..., 0] - f[..., 2]) > 40; skin = air & (L > 24) & ~red
wh = air & (sm[..., 2] - sm[..., 0] < 0) & (sm.mean(2) > 185); bl = air & (sm[..., 2] - sm[..., 0] > 10) & (sm.mean(2) > 100); W, B = np.median(f[wh], 0), np.median(f[bl], 0); print('white', W, 'blue', B)
white = f * GREY / W; bluep = GREY * (f / B) ** .85; paint = white * (1 - blue[..., None]) + bluep * blue[..., None]
dark = (1 - ss(118, 150, sm.mean(2))) * (1 - blue)                    # neutral dark parts between the white: pylons, bays, radome
k = (skin * (1 - dark))[..., None]; cool = f * np.array([.94, 1.0, 1.05], np.float32); out = np.where(skin[..., None], cool, f) * (1 - k) + paint * k
a = np.clip(out, 0, 255).astype(np.uint8)
m = off((1660, 1885, 1780, 1975), 99, 9, 7); a = cv2.inpaint(a, m, 4, cv2.INPAINT_TELEA)
cross = np.zeros(a.shape[:2], np.uint8); cross[1920:2058, 1988:2127] = 255; o = np.array(src.convert('RGB'))[1920:2058, 1988:2127].astype(np.float32).mean(2)
q = (o < 58) | (o > 226); cross[1920:2058, 1988:2127] = cv2.dilate(q.astype(np.uint8), np.ones((9, 9), np.uint8)) * 255; a = cv2.inpaint(a, cross, 6, cv2.INPAINT_TELEA)
flag = np.zeros(a.shape[:2], np.uint8); flag[470:552, 550:672] = 255; a = cv2.inpaint(a, flag, 6, cv2.INPAINT_TELEA)
g = Image.fromarray(a); K = 4
def paste(draw, x0, y0, x1, y1):   # drawn 4x; the panel lines and dirt of the sheet stay visible through it
    b = (int(x0) - 2, int(y0) - 2, int(x1) + 3, int(y1) + 3); w, h = b[2] - b[0], b[3] - b[1]; l = Image.new('RGBA', (w * K, h * K), (0, 0, 0, 0)); draw(ImageDraw.Draw(l), lambda x, y: ((x - b[0]) * K, (y - b[1]) * K)); l = l.resize((w, h), Image.LANCZOS)
    c = np.asarray(g.crop(b)).astype(np.float32); q = np.asarray(l).astype(np.float32); al = q[..., 3:] / 255 * .92; s = (c.mean(-1, keepdims=True) / np.median(c.mean(-1))).clip(.6, 1.2); g.paste(Image.fromarray((c * (1 - al) + q[..., :3] * s * al).clip(0, 255).astype(np.uint8)), b[:2])
def roundel(x, y, r):
    def d(D, t):
        for rr, c in ((r, BLUE), (r * .5, RED)): D.ellipse([*t(x - rr, y - rr), *t(x + rr, y + rr)], fill=c + (255,))
    paste(d, x - r, y - r, x + r, y + r)
def flash(x, y, w, h):   # the nose is to the right on the sheet: red there
    def d(D, t):
        for i, c in enumerate((BLUE, RED)): D.rectangle([*t(x - w / 2 + i * w / 2, y - h / 2), *t(x + i * w / 2, y + h / 2)], fill=c + (255,))
    paste(d, x - w / 2, y - h / 2, x + w / 2, y + h / 2)
roundel(2057, 1989, 62); roundel(832, 2724, 66); flash(611, 511, 130, 98)
g.putalpha(alpha); g.save(sys.argv[2])
