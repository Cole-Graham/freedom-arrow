"""United Kingdom special forces badges, third drawing (Osama 24 Dec 2026 19:50 "The icons are terrible.... You need to redo them"): traced at full size from the
vector renders (raw2, 1600 px wide), flat colour by flat colour, so edges are exact; lettering and grip hatching are filled and the gaps between the parts are
widened so they survive at card size. Bar = the game's own labels (US_FORCE_RECON, US_RANGERS)."""
import os, numpy as np
from PIL import Image
from scipy import ndimage as nd
RAW2 = os.environ.get('RAW2', 'raw2')
HI = ('uk_sas', 'uk_sbs', 'uk_sfsg', 'uk_pf', 'uk_para', 'uk_srr')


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


def hi(k):
    r, g, b, a = _rgb(k); L = (r + g + b) / 3.; H, W = L.shape; y, x = np.mgrid[:H, :W]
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
