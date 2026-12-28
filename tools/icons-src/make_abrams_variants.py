"""Loadout buttons of the Abrams X card's unit variant slot (Osama 28 Dec 2026 00:10: "you either get the Abrams X or M1E3"): FA_PLA_LOADOUT_ABRAMSX and FA_PLA_LOADOUT_M1E3, 936x360, fill and
outline both facing right (the button does not mirror). Abrams X = its card label; M1E3 = SIL, the side view of its own battle model (tools of the China unit icons: sil.py, then style.py for
the card label FA_PLA_VEH_M1E3). usage: python make_abrams_variants.py SIL.png"""
import sys, os, numpy as np
from PIL import Image, ImageFilter, ImageChops
I = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons'); W, H, S = 936, 360, 3
def body(im, open_=0):
    a = im.getchannel('A').point(lambda v: 255 if v > 127 else 0)
    if open_: a = a.filter(ImageFilter.MaxFilter(21)).filter(ImageFilter.MinFilter(21)).filter(ImageFilter.MinFilter(open_)).filter(ImageFilter.MaxFilter(open_))   # pinholes and slits shut, whip aerials off
    return a.crop(a.getbbox())
def make(a, name):
    k = min(860 * S / a.width, 316 * S / a.height); a = a.resize((round(a.width * k), round(a.height * k)), Image.LANCZOS).point(lambda v: 255 if v > 127 else 0)
    c = Image.new('L', (W * S, H * S), 0); c.paste(a, ((W * S - a.width) // 2, (H * S - a.height) // 2 ))
    ring = ImageChops.subtract(c, c.filter(ImageFilter.MinFilter(19)))
    for m, suffix, rgb in ((c, '', (231, 248, 229)), (ring, '_OUTLINE', (231, 248, 229))):
        al = m.resize((W, H), Image.LANCZOS); im = Image.new('RGBA', (W, H), rgb + (0,)); im.putalpha(al); im.save(f'{I}/{name}{suffix}.png', optimize=True)
make(body(Image.open(f'{I}/FA_ABRAMSX-Label.png').convert('RGBA')), 'FA_PLA_LOADOUT_ABRAMSX')
make(body(Image.open(sys.argv[1]).convert('RGBA'), 9), 'FA_PLA_LOADOUT_M1E3')
