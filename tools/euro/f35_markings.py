"""F-35 of the United Kingdom and the Netherlands on the base game's bodies (Osama 28 Dec 2026, 22:15: "all the F-35's need their roundels replaced by the nation they belong to also remove the tail art").
From the game's plain grey sheets (F35A BaseColor 1, F35B_paint_3_Body_1_BaseMap): every US marking off (stars, MARINES, squadron names, numbers, badges, the Celtic band), the nation's low-visibility roundel in the place of each star.
Technical stencils (NO STEP, RESCUE, DANGER) stay. References on Wikimedia Commons: Dutch F-35A F-042 (three grey sectors, dark centre), British F-35B ZM166 (pale ring). usage: paint.py SHEETDIR OUTDIR"""
import sys, numpy as np, cv2; from PIL import Image, ImageDraw
T, O = sys.argv[1:3]
SHEET = {'A': 'F35A BaseColor 1.png', 'B': 'F35B_paint_3_Body_1_BaseMap.png'}
# star: centre, radius, direction of the bars in degrees (0 = along x)
STAR = {'A': [((190, 1648), 23, 0), ((1366.7, 1417.3), 23, -4), ((1288, 496), 23, 86), ((1518.7, 1888), 23, 86)], 'B': [((1062, 848), 23, 0), ((1010, 1617), 23, -45), ((1334, 1649.5), 22.5, -82), ((1206, 1746), 22.5, 82)]}
# markings that leave. A: outlines around the lettering and the shield on the two fins (light and dark paint); B: boxes, only the white paint in them leaves, so the panel lines stay
CLEAN = {'A': [[(192, 586), (237, 586), (237, 628), (192, 628)], [(239, 546), (292, 546), (292, 612), (239, 612)], [(293, 513), (329, 513), (324, 593), (293, 593)], [(340, 499), (367, 499), (359, 583), (329, 583)],
               [(81, 1816), (123, 1816), (123, 1857), (81, 1857)], [(131, 1829), (181, 1829), (181, 1898), (131, 1898)], [(182, 1851), (216, 1851), (216, 1931), (182, 1931)], [(221, 1857), (246, 1857), (254, 1943), (226, 1945)]],
 'B': [(104, 402, 150, 524), (120, 828, 262, 872), (1126, 503, 1213, 594), (1120, 614, 1180, 720), (74, 1558, 190, 1678), (264, 1772, 352, 1864), (296, 1884, 358, 1986), (486, 1808, 514, 1854), (734, 1784, 766, 1832),
       (1088, 1082, 1138, 1238), (1350, 994, 1400, 1146), (1532, 1546, 1574, 1668), (1893, 1493, 1949, 2036)]}
def off(img, box, pad=4, th=9):
    x0, y0, x1, y1 = [max(0, int(v)) for v in box]; c = img[y0:y1, x0:x1]; L = cv2.cvtColor(c, cv2.COLOR_RGB2GRAY).astype(np.float32); bg = cv2.medianBlur(L.astype(np.uint8), 61 if min(c.shape[:2]) > 62 else (min(c.shape[:2]) // 2) * 2 - 1).astype(np.float32); m = (np.abs(L - bg) > th).astype(np.uint8); return x0, y0, x1, y1, m
def erase(img, box, th=9, grow=5):
    x0, y0, x1, y1, m = off(img, box, th=th); m = cv2.dilate(m, np.ones((grow, grow), np.uint8)); full = np.zeros(img.shape[:2], np.uint8); full[y0:y1, x0:x1] = m * 255; return cv2.inpaint(img, full, 5, cv2.INPAINT_TELEA)
def lum(img): return cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32)
def letters(img, poly):
    p = np.array(poly, np.int32); m = np.zeros(img.shape[:2], np.uint8); cv2.fillPoly(m, [p], 1); L = lum(img); bg = np.median(L[m > 0]); k = ((np.abs(L - bg) > 4) & (m > 0)).astype(np.uint8); return cv2.inpaint(img, cv2.dilate(k, np.ones((5, 5), np.uint8)) * m * 255, 4, cv2.INPAINT_TELEA)
def white(img, box):
    x0, y0, x1, y1 = box; L = lum(img)[y0:y1, x0:x1]; bg = np.percentile(L[L > 40], 30); k = cv2.morphologyEx((L > bg + 22).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)); k = cv2.dilate(k, np.ones((7, 7), np.uint8)); full = np.zeros(img.shape[:2], np.uint8); full[y0:y1, x0:x1] = k
    if y1 - y0 < 400: return cv2.inpaint(img, full * 255, 4, cv2.INPAINT_TELEA)
    A = lum(img); w = ((full == 0) & (np.abs(A - bg) < 10)).astype(np.float32); f = lambda q: cv2.GaussianBlur(q, (0, 0), 14); c = f(img.astype(np.float32) * w[..., None]) / np.maximum(f(w), 1e-4)[..., None]   # the band: mean of the plain paint around it
    e = cv2.GaussianBlur(full.astype(np.float32), (0, 0), 1)[..., None]; hole = (A < 40)[..., None]; return np.where(hole, img, np.clip(img * (1 - e) + c * e, 0, 255)).astype(np.uint8)
def up_of(img, c, r, bars):   # the side of the bars to which the star points
    L = cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(float); best = None
    for s in (90, -90):
        a = np.radians(bars + s); v = np.mean([L[int(c[1] + np.sin(a) * r * k), int(c[0] + np.cos(a) * r * k)] for k in (.55, .65, .75)]); best = min(best, (v, bars + s)) if best else (v, bars + s)
    return best[1]
def roundel(img, c, r, up, nation):
    S = 8; n = int(r * 1.3) * 2 * S; Y, X = np.mgrid[:n, :n]; X = (X + .5 - n / 2) / S; Y = (Y + .5 - n / 2) / S; R = np.hypot(X, Y); a = np.zeros((n, n), np.float32); col = np.zeros((n, n, 3), np.float32); ang = (np.degrees(np.arctan2(Y, X)) - up) % 360
    if nation == 'UK': a[(R < r) & (R > .45 * r)] = 1; col[:] = (150, 163, 168)
    else:
        col[:] = (146, 153, 158); col[(ang > 120) & (ang < 240)] = (160, 167, 171); a[(R < r) & (R > .20 * r)] = 1
        for g in (0, 120, 240): d = np.abs(R * np.sin(np.radians(ang - g))); a[(d < .045 * r) & (np.cos(np.radians(ang - g)) > 0)] = 0
    m = n // S; a = cv2.resize(a, (m, m), interpolation=cv2.INTER_AREA); col = cv2.resize(col, (m, m), interpolation=cv2.INTER_AREA); x, y = c[0] - m / 2, c[1] - m / 2; M = np.float32([[1, 0, x], [0, 1, y]]); h, w = img.shape[:2]
    A = cv2.warpAffine(a, M, (w, h)); C = cv2.warpAffine(col, M, (w, h), borderMode=cv2.BORDER_REPLICATE); A = (A * .92)[..., None]; return np.clip(img * (1 - A) + C * A, 0, 255).astype(np.uint8)
for t, nation, name in (('A', 'NL', 'FA_EU_NL_F35A'), ('A', 'UK', 'FA_EU_UK_F35A'), ('B', 'UK', 'FA_EU_UK_F35B')):
    src = Image.open(f'{T}/{SHEET[t]}'); alpha = src.getchannel('A'); raw = np.array(src.convert('RGB')); img = raw.copy()
    ups = [up_of(raw, c, r, b) for c, r, b in STAR[t]]
    for c, r, b in STAR[t]: k = 2.05 * r; q = abs(np.cos(np.radians(b))), abs(np.sin(np.radians(b))); hx, hy = max(k * q[0], r) + 5, max(k * q[1], r) + 5; hx, hy = (max(hx, 1.8 * r), max(hy, 1.8 * r)) if abs(b) == 45 else (hx, hy); img = erase(img, (c[0] - hx, c[1] - hy, c[0] + hx, c[1] + hy), th=7)
    for b in CLEAN[t]: img = (letters if t == 'A' else white)(img, b)
    for (c, r, b), u in zip(STAR[t], ups): img = roundel(img, c, r * 1.12, u, nation)
    im = Image.fromarray(img).convert('RGBA'); im.putalpha(alpha); im.save(f'{O}/{name}_ALBEDO.png', optimize=True); print(name, img.shape, 'up', ups)
