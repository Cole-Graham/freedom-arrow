"""Weapon icon design rules, checked on every build (Lateralus 10 Dec 2026 16:0x, thread Lateralus: "make a note to always face icons in the
right orientation", "make a note that this is a design requirement for all weapon icons"). docs/engine/weapon-hud-icons.md has the why.
For every FA_ address the final tables use as a weapon HUDIcon or an option OptionPicture:
- the files exist in mod/source/runtime-qa/icons and the name starts FA_PLA_ (ChinaUi only loads FA_PLA_*; FA_US_WP_* never showed);
- there is a separate _OUTLINE file of the same size;
- the fill file is a solid pale silhouette (opaque pixels average above 220 in RGB), so a weapon that is ON shows filled white;
- the fill and outline face opposite ways (the fill's shape matches the mirrored outline better than the outline itself): the game mirrors
  outline images and draws fills as they are, so fill = muzzle right, outline = muzzle left;
- the canvas is 2.6:1 (936x360 or 234x90), the slot's own ratio.
Which way is "right" overall cannot be read from pixels; check a new icon in the Arsenal weapon list, the loadout list and the battle card."""
from pathlib import Path
from PIL import Image
ICONS = Path(__file__).resolve().parents[3] / 'mod/source/runtime-qa/icons'
SKIP = {'FA_PLA_OPT_MIRROR'}   # a paint-coating option picture, not a weapon

def _mask(im):
    a = im.getchannel('A').point(lambda v: 255 if v > 128 else 0)
    return a, a.transpose(Image.Transpose.FLIP_LEFT_RIGHT)

def _iou(x, y):
    from PIL import ImageChops
    inter = ImageChops.multiply(x, y).histogram()[255]; union = ImageChops.lighter(x, y).histogram()[255]
    return inter / max(1, union)

def check(t, ok):
    used = {r.get('HUDIcon') for r in t['WeaponsJson'].values() if isinstance(r, dict)} | \
           {r.get('OptionPicture') for r in t['OptionsJson'].values() if isinstance(r, dict)}
    used = sorted(a for a in used if isinstance(a, str) and a.startswith('FA_') and a not in SKIP)
    for a in used:
        f, o = ICONS / f'{a}.png', ICONS / f'{a}_OUTLINE.png'
        ok(a.startswith('FA_PLA_') and f.is_file() and o.is_file(), f'weapon icon {a}: FA_PLA_ name with fill and outline files')
        if not (f.is_file() and o.is_file()): continue
        fi, oi = Image.open(f).convert('RGBA'), Image.open(o).convert('RGBA')
        ok(fi.size == oi.size and abs(fi.width / fi.height - 2.6) < 0.03, f'weapon icon {a}: fill and outline same size, 2.6:1 canvas')
        px = [p for p in fi.getdata() if p[3] > 200]
        ok(px and sum(p[0] + p[1] + p[2] for p in px) / (3 * len(px)) > 220, f'weapon icon {a}: fill is a solid pale silhouette')
        if fi.size == oi.size:
            fm, _ = _mask(fi); om, omf = _mask(oi)
            ok(_iou(fm, omf) > _iou(fm, om), f'weapon icon {a}: fill and outline face opposite ways (fill muzzle right, outline left)')
    return used
