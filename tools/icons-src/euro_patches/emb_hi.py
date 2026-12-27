"""United Kingdom special forces badges, third drawing (Osama 24 Dec 2026 19:50 "The icons are terrible.... You need to redo them"): traced at full size from the
vector renders (raw2, 1600 px wide), flat colour by flat colour, so edges are exact; lettering and grip hatching are filled and the gaps between the parts are
widened so they survive at card size. Bar = the game's own labels (US_FORCE_RECON, US_RANGERS)."""
import os, numpy as np
from PIL import Image
from scipy import ndimage as nd
RAW2 = os.environ.get('RAW2', 'raw2')
# Netherlands / Germany marine spec (Osama 27 Dec 2026): Korps Mariniers, NLMARSOF, Seebataillon and two of its companies, Kommando Spezialkräfte der Marine,
# traced the same way from the 1920 px renders.
MARINE = ('nl_km', 'nl_marsof', 'de_seebtl', 'de_ksm', 'de_kek', 'de_bek')
HI = ('uk_sas', 'uk_sbs', 'uk_sfsg', 'uk_pf', 'uk_para', 'uk_srr') + MARINE


def _rgb(k):
    f = next(f'{RAW2}/{k}.{e}' for e in ('png', 'jpg') if os.path.exists(f'{RAW2}/{k}.{e}'))
    a = np.asarray(Image.open(f).convert('RGBA')).astype(int)
    return a[..., 0], a[..., 1], a[..., 2], a[..., 3]


def _fin(m, hole, speck, gap, h=1100):
    """Fill small holes (lettering, hatching), drop specks, widen the gaps, scale to h px high with clean edges."""
    m = np.pad(m, 12); inv = ~m
    lab, n = nd.label(inv); z = nd.sum(inv, lab, range(1, n + 1)); m = m | np.isin(lab, [i + 1 for i, v in enumerate(z) if v < hole])
    lab, n = nd.label(m); z = nd.sum(m, lab, range(1, n + 1)); m = np.isin(lab, [i + 1 for i, v in enumerate(z) if v >= speck])
    if gap: m = nd.binary_erosion(m, iterations=gap)
    ys, xs = np.where(m); m = m[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    im = Image.fromarray((m * 255).astype('uint8')); im = im.resize((max(1, round(im.width * h / im.height)), h), Image.Resampling.LANCZOS)
    return nd.gaussian_filter(np.asarray(im) / 255., 1.0) > .5


big = lambda m, n: (lambda l: np.isin(l[0], [i + 1 for i, z in enumerate(nd.sum(m, l[0], range(1, l[1] + 1))) if z >= n]))(nd.label(m))   # the parts of n px and more


def _shield(a, w):
    """A shield as a line: the outline, w px wide, just inside the silhouette; and the distance of every pixel from the edge."""
    s = nd.binary_fill_holes(a > 127); d = nd.distance_transform_edt(np.pad(s, 2))[2:-2, 2:-2]
    return (d > 0) & (d <= w), d


def hi(k):
    r, g, b, a = _rgb(k); L = (r + g + b) / 3.; H, W = L.shape; y, x = np.mgrid[:H, :W]
    if k in MARINE: return _marine(k, r, g, b, a, L, H, W, y, x)
    if k == 'uk_sas':    # light blue wings and scroll, white dagger; the red and black outlines are the gaps
        red = (r > 110) & (g < 70) & (b < 70)
        return _fin((a > 127) & (L > 120) & ~red, 9000, 2500, 5)
    if k == 'uk_sbs':    # dagger, waves and scroll inside the shield; the gold banner under it is left out
        gold = (r > 170) & (g > 110) & (b < 90); shield = nd.binary_fill_holes((a > 127) & (L < 60) & ~gold)
        m = (a > 127) & (L > 95) & ~gold & nd.binary_erosion(shield, iterations=6); m[int(H * .75):] = False
        return _fin(m, 14000, 2500, 5)
    if k == 'uk_sfsg':   # dagger, with the lightning flash laid over it
        green = (g > r + 25) & (g > b + 25); red = (r > 150) & (g < 80) & (b < 80)
        flash = nd.binary_opening(nd.binary_fill_holes(nd.binary_closing(red, iterations=4)), iterations=6)   # what the red outline encloses
        dag = nd.binary_fill_holes(nd.binary_closing((a > 127) & ~green & ~red & (L > 70), iterations=4))
        return _fin((dag & ~nd.binary_dilation(flash, iterations=22)) | flash, 9000, 4000, 0)
    if k == 'uk_pf':     # crowned lion, wings and parachute in white, the black triangle as a frame
        white = (a > 127) & (L > 128); tri = nd.binary_fill_holes(nd.binary_closing((a > 127) & (L < 70), iterations=6) & (y < H * .52))
        m = white | (tri & ~nd.binary_erosion(tri, iterations=34) & ~nd.binary_dilation(white, iterations=18))
        return _fin(m, 300, 1500, 2)
    if k == 'uk_para':   # silver badge: its outline, with the engraved lines kept as gaps
        f = 3; up = lambda v: np.asarray(Image.fromarray(np.clip(v, 0, 255).astype('uint8')).resize((W * f, H * f), Image.Resampling.BICUBIC)).astype(float)
        Lu, au = up(L), up(a); line = (Lu < nd.gaussian_filter(Lu, 30) - 28) & (Lu < 150)
        return _fin((au > 127) & ~nd.binary_dilation(nd.binary_opening(line, iterations=1), iterations=1), 500, 2500, 0)
    if k == 'uk_srr':    # Corinthian helmet over the sword, the scroll plain
        back = nd.binary_fill_holes(a > 127); rim = ~nd.binary_erosion(back, iterations=46)
        return _fin((a > 127) & (L > 100) & ~rim, 16000, 4000, 6)
    raise KeyError(k)

def _marine(k, r, g, b, a, L, H, W, y, x):
    op = a > 127
    if k == 'nl_km':
        gold = op & (r > 120) & (g > 80) & (b < 110) & (r - b > 70) & (g < 215)
        red = op & (r > 180) & (g < 80) & (b < 80)
        blue = op & (b > 170) & (r < 90)
        green = op & (g > r + 40) & (g > b + 30)
        white = op & (L > 235)
        black = op & (L < 40)
        cy = H * .245                                                                # the crown ends here
        lab, n = nd.label(blue); cm = nd.center_of_mass(blue, lab, range(1, n + 1)); sz = nd.sum(blue, lab, range(1, n + 1))
        field = np.isin(lab, [i + 1 for i in range(n) if .3 * H < cm[i][0] < .6 * H and sz[i] > 400])   # the blue field behind the lion
        inner = nd.binary_fill_holes(nd.binary_closing(field, iterations=10))
        ring = nd.binary_closing(big(red, 20000), iterations=14) & ~inner            # the belt with its motto filled
        disc = nd.binary_fill_holes(ring | inner)
        lion = nd.binary_closing(gold & nd.binary_erosion(inner, iterations=6), iterations=3)
        ring &= ~nd.binary_dilation(inner, iterations=8)
        anchor = big(nd.binary_opening(black & ~disc & (y > cy), iterations=14), 6000)   # the big black parts of the two anchors
        anchor = nd.binary_dilation(anchor, iterations=12)
        wreath = nd.binary_closing(green, iterations=8)
        scroll = nd.binary_dilation(nd.binary_fill_holes(nd.binary_closing(blue & ~field, iterations=12)), iterations=10) | (white & (y > H * .6))
        body = op & ~blue & ~white & ~scroll & (y > cy)                              # rays, wreath, anchors and belt as one shape
        body = nd.binary_fill_holes(nd.binary_closing(body, iterations=6)) & ~scroll
        star = body & ~disc & ~nd.binary_dilation(wreath, iterations=6) & ~(nd.binary_dilation(anchor, iterations=20) & ~anchor) & ~nd.binary_dilation(ring, iterations=16)
        crown = op & (y <= cy) & ~nd.binary_dilation(big(white & (y <= cy), 5000), iterations=3)
        crown = nd.binary_closing(crown, iterations=4)
        star &= ~nd.binary_dilation(crown, iterations=18)
        m = ring | lion | star | crown
        return _fin(m, 5000, 6000, 0)
    if k == 'nl_marsof':
        yel = op & (r > 190) & (g > 170) & (b < 150)
        grey = op & (abs(r - g) < 14) & (abs(g - b) < 14) & (L > 150)
        black = op & (L < 50)
        top = y < H * .83                                                            # without the motto scroll
        gold = nd.binary_closing(yel & top, iterations=5)                            # crown, rope and lion; strand and feather lines closed
        cx, cyy = W / 2., H * .5                                                     # the rope ring as a circle: fitted to the rope between crown and knot
        for _ in range(4):
            d = np.hypot(x - cx, y - cyy); rope = yel & (y > H * .27) & (y < H * .74) & (d > W * .31) & (d < W * .46)
            ys, xs = np.where(rope); A = np.c_[2 * xs, 2 * ys, np.ones(len(xs))]; sol = np.linalg.lstsq(A, xs ** 2 + ys ** 2, rcond=None)[0]
            cx, cyy = sol[0], sol[1]; R = np.sqrt(sol[2] + cx ** 2 + cyy ** 2)
        d = np.hypot(x - cx, y - cyy)
        gold |= nd.binary_closing(yel & top & (d > R - W * .05) & (y > H * .24), iterations=11)   # the rope and its knot: the strands joined
        anch = big(nd.binary_opening(black & top & (d > R + W * .03), iterations=12), 8000)
        anch = nd.binary_dilation(anch, iterations=8) & ~nd.binary_dilation(gold, iterations=22)
        gold &= ~((d > R + W * .028) & (y > H * .26))                                   # not the brass bands of the oars
        m = gold | (grey & (d < R) & top) | anch
        return _fin(m, 3000, 5000, 0)
    if k == 'de_seebtl':
        yel = op & (r > 200) & (g > 180) & (b < 120); white = op & (L > 235)
        m = yel | (white & ~nd.binary_dilation(yel, iterations=24))
        return _fin(m, 200, 4000, 0)
    if k == 'de_ksm':
        # Bold, so that it holds at card size (27 Dec: outline and trident were hairlines there): the frame twice as wide as drawn (95 px of 1920), the trident's strokes about three times
        yel = op & (r > 200) & (g > 180) & (b < 120)
        o, d = _shield(a, 95)
        tri = big(yel & (d > 120), 5000); ys, xs = np.where(tri); cy, cx, z = (ys.min() + ys.max()) / 2. - 330, (xs.min() + xs.max()) / 2., 1.3   # drawn 1.3 times as large, so the tines stay apart
        tri = nd.affine_transform(tri.astype(float), [1 / z, 1 / z], offset=[cy - cy / z, cx - cx / z], order=1) > .5
        tri = nd.distance_transform_edt(~tri) <= 32
        return _fin(o | (tri & (d > 95 + 45)), 200, 2000, 0)
    if k == 'de_kek':
        gold = big(nd.binary_opening(nd.binary_closing(op & (r > 90) & (g > 60) & (b < 70) & (r - b > 60), iterations=3), iterations=7), 20000)   # the anchor with its darker edge lines; the map's thin coast lines fall away
        o, d = _shield(a, 26)
        leaf = big(op & (g < 35) & (y > H * .70) & (d > 45), 3000)                    # the two oak leaves; the map behind the anchor is left out
        m = o | gold | leaf
        return _fin(m, 300, 1500, 0)
    if k == 'de_bek':
        yel = op & (r > 200) & (g > 180) & (b < 120); blue = op & (b > 120) & (r < 90)
        dark = big(op & (L < 110) & (x > W * .25) & (x < W * .75) & (y > H * .12) & (y < H * .82), 20000)   # the figure on the anchor, as drawn
        m = yel | nd.binary_dilation(dark, iterations=2) | (blue & ~nd.binary_dilation(yel, iterations=22))
        return _fin(m, 400, 4000, 0)
    raise KeyError(k)
