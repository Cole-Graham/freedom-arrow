"""Cards as the Armory shows them, beside the game's own: name, points, icon column, stat row over the picture. ui.py OUT.jpg COLS NAME=PATH ..."""
import sys, glob
from PIL import Image, ImageDraw, ImageFont
B = glob.glob('/nix/store/*dejavu*/share/fonts/truetype/DejaVuSans-Bold.ttf')[0]; F = lambda s: ImageFont.truetype(B, s); L = [a.split('=', 1) for a in sys.argv[3:]]; n = int(sys.argv[2]); W, H = 816, 548
o = Image.new('RGB', (n * (W + 14) + 14, -(-len(L) // n) * (H + 14) + 14), (52, 54, 56))
for i, (t, p) in enumerate(L):
    c = Image.new('RGBA', (W, H), (14, 16, 17, 255)); im = Image.open(p).convert('RGBA').resize((W, H), 1); c.alpha_composite(im)
    g = Image.new('L', (1, H)); [g.putpixel((0, y), int(max(0, min(1, (y - 330) / 150)) * 165)) for y in range(H)]; c.paste((14, 16, 17, 255), (0, 0), g.resize((W, H))); d = ImageDraw.Draw(c)
    d.text((32, 26), t, font=F(32), fill=(232, 250, 232)); d.text((W - 110, 26), '100', font=F(32), fill=(245, 210, 50)); d.line((24, 420, W - 24, 420), fill=(150, 156, 150), width=1); d.line((W - 108, 90, W - 108, 410), fill=(90, 94, 90), width=1)
    for k in range(3): d.ellipse((W - 82, 160 + k * 84, W - 32, 210 + k * 84), outline=(232, 250, 232), width=5)
    for k, v in enumerate(('10', '50', '8', 'Medium+', '2', '18', '1000', '9:07')): x = 60 + k * 99; d.rounded_rectangle((x - 20, 440, x + 20, 482), 8, fill=(232, 250, 232)); d.text((x, 506), v, font=F(17), fill=(245, 150, 20) if k == 3 else (232, 250, 232), anchor='mm')
    d.rectangle((0, 0, W - 1, H - 1), outline=(225, 235, 225), width=2); o.paste(c.convert('RGB'), (14 + i % n * (W + 14), 14 + i // n * (H + 14)))
o.save(sys.argv[1], quality=91)
