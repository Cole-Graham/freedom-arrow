"""Finish a squad card: crop, grade, 816x548, soft fade at the bottom as on the other squad cards. card.py NAME SRC X Y W [red]"""
import sys, numpy as np
from PIL import Image, ImageFilter, ImageEnhance
name, src, X, Y, W = sys.argv[1], sys.argv[2], *map(float, sys.argv[3:6]); red = 'red' in sys.argv; H = W * 548 / 816
im = Image.open(src).convert('RGB'); assert X >= 0 and Y >= 0 and X + W <= im.width and Y + H <= im.height, (im.size, X + W, Y + H)
c = im.resize((816, 548), Image.LANCZOS, box=(X, Y, X + W, Y + H)); a = np.asarray(c, float) / 255
if red:   # as FA_CN_INF_SF_CQC: the middle tones lean red, the shadows stay blue-black
    l = a.mean(2, keepdims=True); w = np.clip((l - .06) / .3, 0, 1) * .42; a = a * (1 - w) + np.clip(a * np.array([1.38, .74, .66]), 0, 1) * w; a = np.clip(a * 1.08, 0, 1)
if 'day' in sys.argv:   # daylight squads: calmer colours, a little darker towards the corners
    c = ImageEnhance.Contrast(ImageEnhance.Color(c).enhance(.82)).enhance(1.05); a = np.asarray(c, float) / 255; yy, xx = np.mgrid[0:548, 0:816]; a = a * (1 - .32 * np.clip(((xx / 408 - 1) ** 2 + (yy / 274 - 1) ** 2) / 2, 0, 1) ** 1.2)[..., None] * float(next((x[1:] for x in sys.argv if x[0] == '*'), .93))
a = np.clip(a, 0, 1); c = Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.UnsharpMask(1, 50, 2))
fade = np.asarray(Image.open('ref/SF_CQC.png').convert('RGBA').resize((816, 548)))[:, :, 3].mean(1).round().astype(np.uint8); fade[-8:] = np.minimum.accumulate(fade)[-8:]
c.putalpha(Image.fromarray(np.repeat(fade[:, None], 816, 1))); c.save(f'gen/FA_EU_INF_{name}-Portrait.png', optimize=True); bg = Image.new('RGB', (816, 548), (70, 70, 70)); bg.paste(c, (0, 0), c); bg.save(f'gen/{name}.jpg', quality=93); print(name, c.size)
