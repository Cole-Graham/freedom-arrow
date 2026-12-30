"""FA_TEST_FLAG: a plain white flag, waving cloth like FA_CHINA_FLAG and FA_PACIFIC_UNION_FLAG, 1166 x 668 (Osama 30 Dec 2026: "just add like a plain white flag"). Usage: make_test_flag.py OUT.png"""
import sys
import numpy as np
from PIL import Image
W, H = 1166, 668; Y, X = np.mgrid[0:H, 0:W].astype(np.float32); u, v = X / H, Y / H; d = u * np.cos(.5) + v * np.sin(.5); rng = np.random.default_rng(11)
warp = sum(np.sin(2 * np.pi * f * (u * np.cos(a) + v * np.sin(a)) + p) for f, a, p in zip(rng.uniform(.3, .9, 5), rng.uniform(-.2, 1.1, 5), rng.uniform(0, 6.28, 5))) * .22
h = .6 * np.sin(2 * np.pi * (1.25 * d + .22 * warp) + .6) + .3 * np.sin(2 * np.pi * (2.6 * d - .3 * v + .3 * warp) + 2) + .12 * np.sin(2 * np.pi * (4.4 * d + .5 * v + .25 * warp) + 4)
gy, gx = np.gradient(h, 1 / H); l = -(gx * .45 + gy * .55); l = (l - l.mean()) / l.std()
g = np.clip(232 + 15 * l, 178, 255); Image.fromarray(np.dstack([g * .985, g * .99, g]).round().astype(np.uint8)).save(sys.argv[1], optimize=True)
