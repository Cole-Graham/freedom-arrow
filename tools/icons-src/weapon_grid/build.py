"""Write the four files of a weapon icon: <name>.png (fill, facing right), <name>_OUTLINE.png (facing left) and the same two at half size, <name>_SMALL.png and <name>_OUTLINE_SMALL.png.
Icons of vehicles and aircraft (gear_icons.py) have fill and outline facing the same way: LIST both left (weapon list), LOADOUT both right (loadout button).
Prints the two hashes: for mod/source/runtime-qa/InfantryIcons.txt, or for LIST_LEFT / LOADOUT_RIGHT in tools/pla-specs/lateralus/weapon_icons_1210.py. Needs numpy, opencv, pillow.
usage: build.py OUTDIR [NAME ...]"""
import hashlib, sys
from PIL import Image
import euro_icons, gear_icons, pacific_icons, photo_icons, singapore_icons, taiwan_icons, toys_icons
ICONS = {**photo_icons.ICONS, **euro_icons.ICONS, **gear_icons.ICONS, **taiwan_icons.ICONS, **taiwan_icons.LIST, **taiwan_icons.LOADOUT, **pacific_icons.ICONS, **singapore_icons.ICONS, **toys_icons.ICONS}


def write(name, make, out):
    pins = []
    for grid, end in ((1.0, ''), (.5, '_SMALL')):
        fill, outline = make().render(grid)
        for a, state, left in ((fill, '', name in gear_icons.LIST or name in taiwan_icons.LIST), (outline, '_OUTLINE', name not in gear_icons.LOADOUT and name not in taiwan_icons.LOADOUT)):
            if left: a = a[:, ::-1]
            im = Image.fromarray(a.round().clip(0, 255).astype('uint8'), 'RGBA'); im.save(f'{out}/{name}{state}{end}.png', optimize=True)
            if grid == 1: pins.append(hashlib.sha256(im.getchannel('A').tobytes()).hexdigest()[:16])
    print(name, *pins)


if __name__ == '__main__':
    for n in sys.argv[2:] or ICONS: write(n, ICONS[n], sys.argv[1])
