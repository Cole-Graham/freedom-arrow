"""Weapon icon fixes (Lateralus 10 Dec 2026 16:0x, thread Lateralus, three screenshots: in battle the unit card's weapons that are ON must be a
filled white silhouette, and every weapon must point the right way).
Rule (docs/engine/weapon-hud-icons.md): the game draws a weapon's FILL image (address.png: weapon on, tab or option selected) as it is, and
MIRRORS its OUTLINE image (address_OUTLINE.png: weapon off, not selected). So the fill file points the muzzle RIGHT and the outline file LEFT.
Evidence: MTL-30 (both files muzzle right) showed backwards in the Arsenal weapon list (outline) and right in the loadout list (fill, selected);
QBZ-191 (both files muzzle left) showed backwards in the battle unit card (fill).
For each listed icon this script, once:
- fill: a solid (231,248,229) silhouette from the old fill's alpha (the old fills were grey copies of the outline, so ON looked like OFF),
  mirrored to muzzle right;
- outline: unchanged drawing, muzzle left;
- both on the vanilla 936x360 canvas (2.6:1, the slot's ratio; the game stretches to the slot), weapon fitted in 900x330 and centred, unless
  the file is already 2.6:1 (missiles at 234x90).
It refuses to run twice on a file (a fill that is already solid pale and the size it would write). The MTL-30 is drawn by make_mtl30_fn.py.
Usage: fix_weapon_icons_1210.py ICONS_DIR"""
import sys, os, numpy as np
from PIL import Image
PALE = (231, 248, 229); W, H, BW, BH = 936, 360, 900, 330
ICONS = ['FA_PLA_HJ10', 'FA_PLA_PL17', 'FA_PLA_PL21', 'FA_PLA_WP_LSDW_DAZZLER', 'FA_PLA_WP_PF98', 'FA_PLA_WP_PF98T', 'FA_PLA_WP_QBB95',
         'FA_PLA_WP_QBU10', 'FA_PLA_WP_QBU191', 'FA_PLA_WP_QBU201', 'FA_PLA_WP_QBU88', 'FA_PLA_WP_QBZ191', 'FA_PLA_WP_QBZ191_PLAIN',
         'FA_PLA_WP_QBZ192', 'FA_PLA_WP_QBZ192_MLOK', 'FA_PLA_WP_QBZ95', 'FA_PLA_WP_QBZ97', 'FA_PLA_WP_QBZ_URGI', 'FA_PLA_WP_QCQ171',
         'FA_PLA_WP_QJB201', 'FA_PLA_WP_QJY201', 'FA_PLA_WP_QJY88', 'FA_PLA_WP_QLG10A', 'FA_PLA_WP_QLU11', 'FA_PLA_WP_QLZ87', 'FA_PLA_WP_QN202',
         'FA_PLA_WP_QTS11', 'FA_PLA_WP_VQX191', 'FA_PLA_WP_SPEAR_SHORTY']

def solid(im):
    a = np.asarray(im.convert('RGBA'))[..., 3]
    out = np.zeros(a.shape + (4,), np.uint8); out[..., :3] = PALE; out[..., 3] = a
    return Image.fromarray(out, 'RGBA')

def canvas(im, box):
    if abs(im.width / im.height - W / H) < 0.02: return im
    c = im.crop(box); s = min(BW / c.width, BH / c.height)
    c = c.resize((max(1, round(c.width * s)), max(1, round(c.height * s))), Image.Resampling.LANCZOS)
    out = Image.new('RGBA', (W, H), (0, 0, 0, 0)); out.alpha_composite(c, ((W - c.width) // 2, (H - c.height) // 2))
    return out

def done(fill):
    a = np.asarray(fill.convert('RGBA')); m = a[..., 3] > 200
    return m.any() and a[m][:, :3].mean() > 220 and abs(fill.width / fill.height - W / H) < 0.02

d = sys.argv[1]
for name in ICONS:
    fp, op = f'{d}/{name}.png', f'{d}/{name}_OUTLINE.png'
    fill, outline = Image.open(fp).convert('RGBA'), Image.open(op).convert('RGBA')
    fa, oa = np.asarray(fill)[..., 3] > 128, np.asarray(outline)[..., 3] > 128
    iou = lambda x, y: (x & y).sum() / max(1, (x | y).sum())
    if done(fill) and fill.size == outline.size and iou(fa, oa[:, ::-1]) > iou(fa, oa):
        print(name, 'already done'); continue
    assert fill.size == outline.size, name
    box = Image.fromarray(np.maximum(np.asarray(fill)[..., 3], np.asarray(outline)[..., 3])).getbbox()
    o = canvas(outline, box)
    f = canvas(solid(fill), box).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    o.save(op); f.save(fp)
    print(name, fill.size, '->', f.size)
