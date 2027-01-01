"""Spec icons of the Pacific Union (Osama 30 Dec 2026, Virgil V423): drafts, 128x128, pale green like FA_GERMANY.
- FA_KR_ARMORED: the taegeuk in a tank's road wheel (Korea, armour).
- FA_JP_MECH: the cherry blossom of the Ground Self-Defense Force's badge.
- FA_JP_SOG: sword, wings and cherry blossom, the signs on the badge of the Special Operations Group.
- FA_KR_MARINES: star on a leaning anchor, from the emblem of the Republic of Korea Marine Corps (eagle, star, anchor). Not the dragon of the old spec (Osama 30 Dec 2026 02:04:
  "we're not using the blue dragons anymore right? so you gotta change the spec icon").
- FA_SG_DIV: crescent and five stars of Singapore's flag, a placeholder (Osama 31 Dec 2026 22:45, Virgil V821).
Usage: make_pacific_spec_icons.py OUTDIR"""
from math import cos, pi, sin
import sys
from PIL import Image, ImageDraw
K = 8; S = 128 * K; C = S / 2


def new(): im = Image.new('L', (S, S), 0); return im, ImageDraw.Draw(im)
def disc(d, x, y, r, f): d.ellipse(((x - r) * K, (y - r) * K, (x + r) * K, (y + r) * K), fill=f)
def poly(d, pts, f): d.polygon([(x * K, y * K) for x, y in pts], fill=f)


def save(im, name):
    a = im.resize((128, 128), Image.Resampling.LANCZOS); out = Image.new('RGBA', (128, 128), (227, 243, 225, 0)); out.putalpha(a); out.save(f'{sys.argv[1]}/{name}.png')


def blossom(d, x, y, r, line=1.0):
    """five petals with a notch, thin gaps, a star of stamens"""
    for k in range(5):
        t = -pi / 2 + k * 2 * pi / 5; at = lambda rad, a: (x + rad * cos(t + a), y + rad * sin(t + a))
        edge = []
        for i in range(61):
            a = (i / 60 - .5) * 2 * .60; s = abs(a) / .60
            edge.append(at(r * ((1 - .17 * max(0, 1 - s / .30)) * (1 - .30 * s ** 3.2)), a))
        poly(d, [at(0, 0)] + edge, 255)
    for k in range(5):   # gaps between the petals
        t = -pi / 2 + (k + .5) * 2 * pi / 5; w = .028 * r * line
        poly(d, [(x + w * -sin(t), y + w * cos(t)), (x + r * cos(t) + 1.7 * w * -sin(t), y + r * sin(t) + 1.7 * w * cos(t)), (x + r * cos(t) - 1.7 * w * -sin(t), y + r * sin(t) - 1.7 * w * cos(t)), (x - w * -sin(t), y - w * cos(t))], 0)
    if r > 25:
        for k in range(5):
            for off in (-.24, 0, .24):
                t = -pi / 2 + k * 2 * pi / 5 + off; q = r * (.50 if off == 0 else .42); w = .017 * r
                poly(d, [(x + w * -sin(t), y + w * cos(t)), (x + q * cos(t) + w * -sin(t), y + q * sin(t) + w * cos(t)), (x + q * cos(t) - w * -sin(t), y + q * sin(t) - w * cos(t)), (x - w * -sin(t), y - w * cos(t))], 0); disc(d, x + q * cos(t), y + q * sin(t), .042 * r, 0)
    disc(d, x, y, .12 * r, 0)


# Korea Marines
im, d = new(); T = -.42; r = lambda x, y: (64 + 1.12 * (x * cos(T) - y * sin(T)), 62 + 1.12 * (x * sin(T) + y * cos(T)))   # the anchor leans to the left
def anchor(f, g):
    """f = grey value, g = how much bolder"""
    a = lambda *p: poly(d, [r(x, y) for x, y in p], f); c = r(0, -44); disc(d, *c, 9.5 + g, f)
    if f: disc(d, *c, 4.6, 0)
    a((-4 - g, -36), (4 + g, -36), (4 + g, 44), (-4 - g, 44)); a((-21 - g, -31 - g), (21 + g, -31 - g), (21 + g, -24 + g), (-21 - g, -24 + g))
    for sx in (-1, 1):
        out = [(sx * (37 + g) * sin(q * pi / 180), 11 + (37 + g) * cos(q * pi / 180)) for q in range(0, 77, 4)]; inn = [(sx * (28.5 - g) * sin(q * pi / 180), 9 + (28.5 - g) * cos(q * pi / 180)) for q in range(76, -1, -4)]; a(*out, *inn)
        a((sx * (22 - g), 22 + g), (sx * (47 + g), 24 + g), (sx * (38 + g), -6 - 2 * g))
    a((-6 - g, 42), (6 + g, 42), (0, 55 + g))
anchor(255, 0)
star = lambda q, k: [(64 + q * (1 if i % 2 == 0 else k) * sin(i * pi / 5), 62 - q * (1 if i % 2 == 0 else k) * cos(i * pi / 5)) for i in range(10)]
poly(d, star(35, .44), 0); poly(d, star(28, .40), 255)
save(im, 'FA_KR_MARINES')
# Korea Armored
im, d = new()
disc(d, 64, 64, 57, 255); disc(d, 64, 64, 47, 0)
for k in range(12):   # teeth of a drive sprocket
    t = k * pi / 6; c, s = cos(t), sin(t); n = lambda a, b: (64 + a * c - b * s, 64 + a * s + b * c)
    poly(d, [n(54, -7), n(62.5, -4.5), n(62.5, 4.5), n(54, 7)], 255)
R, G = 42, 2.6
t0 = .55   # the taegeuk is tilted: right side up
rot = lambda px, py: (64 + px * cos(t0) - py * sin(t0), 64 + px * sin(t0) + py * cos(t0))
half = Image.new('L', (S, S), 0); h = ImageDraw.Draw(half)
poly(h, [rot(R * cos(a * pi / 90), R * sin(a * pi / 90)) for a in range(90, 181)], 255)
disc(h, *rot(-R / 2, 0), R / 2, 255); disc(h, *rot(R / 2, 0), R / 2, 0)
low = Image.new('L', (S, S), 0); l = ImageDraw.Draw(low)
disc(l, 64, 64, R, 255)
grow = Image.new('L', (S, S), 0); g = ImageDraw.Draw(grow)
poly(g, [rot((R + G) * cos(a * pi / 90), (R + G) * sin(a * pi / 90)) for a in range(90, 181)], 255); poly(g, [rot(-R - G, 0), rot(R + G, 0), rot(R + G, G), rot(-R - G, G)], 255)
disc(g, *rot(-R / 2, 0), R / 2 + G, 255); disc(g, *rot(R / 2, 0), R / 2 - G * .2, 0)
low.paste(0, mask=grow); ring = Image.new('L', (S, S), 0); q = ImageDraw.Draw(ring); disc(q, 64, 64, R, 255); disc(q, 64, 64, R - 3.2, 0)
im.paste(255, mask=half); im.paste(150, mask=low); im.paste(255, mask=ring)
save(im, 'FA_KR_ARMORED')
# Japan Mechanized
im, d = new(); blossom(d, 64, 67, 60); save(im, 'FA_JP_MECH')
# Japan Special Operations Group
im, d = new()
for sx in (-1, 1):
    for i in range(5):   # feathers from the hilt outward, each a slim leaf that bends up
        x0, y0 = 10, 47 + i * 9.4; x1, y1 = 61 - i * 7.6, 12 + i * 14.6; mx, my = (x0 + x1) / 2 + 5, (y0 + y1) / 2 + 8; up, dn = [], []
        for j in range(25):
            u = j / 24; x = (1 - u) ** 2 * x0 + 2 * u * (1 - u) * mx + u * u * x1; y = (1 - u) ** 2 * y0 + 2 * u * (1 - u) * my + u * u * y1
            tx = 2 * (1 - u) * (mx - x0) + 2 * u * (x1 - mx); ty = 2 * (1 - u) * (my - y0) + 2 * u * (y1 - my); n = (tx * tx + ty * ty) ** .5
            w = (1.9 + 1.9 * sin(pi * min(1, u * 1.05))) * (1 - max(0, u - .78) / .22) ** .7; up.append((64 + sx * (x + ty / n * w), y - tx / n * w)); dn.append((64 + sx * (x - ty / n * w), y + tx / n * w))
        poly(d, up + dn[::-1], 255)
poly(d, [(56.5, 36), (71.5, 36), (71.5, 108), (64, 127), (56.5, 108)], 0)   # room round the blade
poly(d, [(59, 40), (69, 40), (69, 107), (64, 123), (59, 107)], 255); poly(d, [(63.2, 48), (64.8, 48), (64.8, 112), (64, 116), (63.2, 112)], 0)
poly(d, [(44, 34), (84, 34), (86, 40.5), (42, 40.5)], 255)
disc(d, 64, 18, 19, 0); poly(d, [(60, 22), (68, 22), (68, 36), (60, 36)], 255); blossom(d, 64, 18, 17, 1.6)
save(im, 'FA_JP_SOG')
# Singapore
im, d = new()
disc(d, 50, 64, 46, 255); disc(d, 70, 64, 44, 0)
for i in range(5):
    t = -pi / 2 + i * 2 * pi / 5; x, y = 82 + 21 * cos(t), 64 + 21 * sin(t); poly(d, [(x + (10 if k % 2 == 0 else 4.2) * sin(k * pi / 5), y - (10 if k % 2 == 0 else 4.2) * cos(k * pi / 5)) for k in range(10)], 255)
save(im, 'FA_SG_DIV')
