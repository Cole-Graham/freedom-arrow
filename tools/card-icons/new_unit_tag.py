"""Yellow NEW tag for the unit cards of the Armory and the deck builder (Osama 3 Dec 2026: "a tiny new in yellow icon for new units added";
UnitLabels.cs). Drawn at 4x and reduced, so the edges stay smooth. Output: mod/source/runtime-qa/icons/FA_TAG_NEW.png (96 x 40 px).
Run: python tools/card-icons/new_unit_tag.py (needs Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
ROOT = Path(__file__).resolve().parents[2]
FONT = '/run/current-system/sw/share/fonts/truetype/DejaVuSans-Bold.ttf'
W, H, S = 96, 40, 4
im = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
d.rounded_rectangle((2 * S, 2 * S, (W - 2) * S, (H - 2) * S), radius=8 * S, fill=(255, 205, 20, 255), outline=(40, 30, 0, 255), width=2 * S)
f = ImageFont.truetype(FONT, 26 * S)
x0, y0, x1, y1 = d.textbbox((0, 0), 'NEW', font=f)
d.text(((W * S - (x1 - x0)) / 2 - x0, (H * S - (y1 - y0)) / 2 - y0), 'NEW', font=f, fill=(20, 16, 0, 255))
out = ROOT / 'mod/source/runtime-qa/icons/FA_TAG_NEW.png'
im.resize((W, H), Image.LANCZOS).save(out); print(out)
