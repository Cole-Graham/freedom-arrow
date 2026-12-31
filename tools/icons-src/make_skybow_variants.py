"""Loadout buttons of the Tien Kung III card's unit variant slot (Osama 30 Dec 2026 18:0x): FA_PLA_LOADOUT_TK3V2 (today's truck) and FA_PLA_LOADOUT_TK3 (the old one), 234x90 and half of it for the lists, from the card labels of the two models.
usage: python make_skybow_variants.py"""
import os
from PIL import Image, ImageFilter, ImageChops
I = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons'); W, H, S = 936, 360, 3
for src, name in (('FA_PLA_VEH_ROC_TK3V2', 'FA_PLA_LOADOUT_TK3V2'), ('FA_PLA_VEH_ROC_TK3', 'FA_PLA_LOADOUT_TK3')):
    a = Image.open(f'{I}/{src}.png').convert('RGBA'); w = Image.composite(a.getchannel('A'), Image.new('L', a.size, 0), a.convert('L').point(lambda v: 255 if v > 127 else 0)); a = w.crop(w.point(lambda v: 255 if v > 100 else 0).getbbox())   # white body only, without the label's dark shadow
    k = min(860 * S / a.width, 316 * S / a.height); a = a.resize((round(a.width * k), round(a.height * k)), Image.BICUBIC).filter(ImageFilter.GaussianBlur(4)).point(lambda v: 255 if v > 127 else 0)
    c = Image.new('L', (W * S, H * S), 0); c.paste(a, ((W * S - a.width) // 2, (H * S - a.height) // 2)); ring = ImageChops.subtract(c, c.filter(ImageFilter.MinFilter(25))); ring = ImageChops.lighter(ring, c.point(lambda v: 25 if v else 0))   # the inside of an outline is faintly filled, as on the other buttons
    for m, suffix in ((c, ''), (ring, '_OUTLINE')):
        im = Image.new('RGBA', (W, H), (231, 248, 229, 0)); im.putalpha(m.resize((W, H), Image.LANCZOS)); 
        for z, end in (((234, 90), ''), ((117, 45), '_SMALL')): im.resize(z, Image.LANCZOS).save(f'{I}/{name}{suffix}{end}.png', optimize=True)
