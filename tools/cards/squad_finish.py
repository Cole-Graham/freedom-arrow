"""finish.py NAME SRC X Y W [redgain]: painted card -> 816x548 with the game's fade at the bottom (taken from the vanilla card), no filter except the optional lift of the red light"""
import sys, numpy as np
from PIL import Image
name, src, X, Y, W = sys.argv[1], sys.argv[2], *map(float, sys.argv[3:6]); H = W * 548 / 816; im = Image.open(src).convert('RGB'); assert X + W <= im.width + .5 and Y + H <= im.height + .5, (X + W, Y + H, im.size)
c = im.resize((816, 548), Image.LANCZOS, box=(X, Y, min(X + W, im.width), min(Y + H, im.height)))
if len(sys.argv) > 6:   # only where the picture is already red light: stronger, not lighter
    a = np.asarray(c, float); r, o = a[..., 0], a[..., 1:].max(2); w = np.clip((r - o) / 70, 0, 1)[..., None]; a = a * (1 - w) + a * np.array([float(sys.argv[6]), .92, .92]) * w; c = Image.fromarray(a.clip(0, 255).astype(np.uint8))
v = np.asarray(Image.open('van/AIRBORNE.png').convert('RGBA'))[:, :, 3].astype(float).mean(1); v[:300] = 255; v = np.minimum.accumulate(v).round().astype(np.uint8); assert v[0] == 255 and v[-1] < 30   # solid above, fade below
c.putalpha(Image.fromarray(np.repeat(v[:, None], 816, 1))); c.save(f'gen/FA_EU_INF_{name}-Portrait.png', optimize=True); print(name, 'fade at', [int(v[i]) for i in (300, 400, 450, 500, 547)])
