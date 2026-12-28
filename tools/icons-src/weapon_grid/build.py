"""Write the four files of a weapon icon: <name>.png (fill, facing right), <name>_OUTLINE.png (facing left) and the same two at half size, <name>_SMALL.png and <name>_OUTLINE_SMALL.png.
Prints the line for mod/source/runtime-qa/InfantryIcons.txt. Needs numpy, opencv, pillow.
usage: build.py OUTDIR [NAME ...]"""
import hashlib, sys
from PIL import Image
import draw, euro_icons, mtl30, photo_icons, tripods
ICONS = {'FA_PLA_WP_MTL30': mtl30.draw_icon, **{f'FA_PLA_WP_{f.__name__}': f for f in (tripods.PF98T, tripods.FHJ02, tripods.HJ8E, tripods.HJ8H)}, **photo_icons.ICONS, **euro_icons.ICONS}


def write(name, make, out):
    pins = []
    for grid, end in ((1.0, ''), (.5, '_SMALL')):
        draw.G = grid; icon = make(); fill, outline = icon.render(grid) if isinstance(icon, photo_icons.Pic) else icon.render(); draw.G = 1.0
        for a, state in ((fill, ''), (outline[:, ::-1], '_OUTLINE')):
            im = Image.fromarray(a.round().clip(0, 255).astype('uint8'), 'RGBA'); im.save(f'{out}/{name}{state}{end}.png', optimize=True)
            if grid == 1: pins.append(hashlib.sha256(im.getchannel('A').tobytes()).hexdigest()[:16])
    print(name, *pins)


if __name__ == '__main__':
    for n in sys.argv[2:] or ICONS: write(n, ICONS[n], sys.argv[1])
