"""Unit card tags (UnitLabels.cs), drawn at 4x and reduced so the edges stay smooth, 96 x 40 px each:
- FA_TAG_NEW.png, yellow NEW (Osama 3 Dec 2026: "a tiny new in yellow icon for new units added");
- FA_TAG_DEV.png, green DEV (Osama 3 Dec 2026: "a green dev icon like the new icon ... units that are in the dev build but will not be shipped").
Output: mod/source/runtime-qa/icons/. Run: python tools/card-icons/new_unit_tag.py (needs Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
ROOT = Path(__file__).resolve().parents[2]
FONT = '/run/current-system/sw/share/fonts/truetype/DejaVuSans-Bold.ttf'
W, H, S = 96, 40, 4
for name, text, fill, edge, ink in (('NEW', 'NEW', (255, 205, 20, 255), (40, 30, 0, 255), (20, 16, 0, 255)),
                                     ('DEV', 'DEV', (60, 200, 90, 255), (0, 40, 10, 255), (0, 24, 6, 255))):
    im = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((2 * S, 2 * S, (W - 2) * S, (H - 2) * S), radius=8 * S, fill=fill, outline=edge, width=2 * S)
    f = ImageFont.truetype(FONT, 26 * S)
    x0, y0, x1, y1 = d.textbbox((0, 0), text, font=f)
    d.text(((W * S - (x1 - x0)) / 2 - x0, (H * S - (y1 - y0)) / 2 - y0), text, font=f, fill=ink)
    out = ROOT / f'mod/source/runtime-qa/icons/FA_TAG_{name}.png'
    im.resize((W, H), Image.LANCZOS).save(out); print(out)
