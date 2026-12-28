"""Check the source pairs and their destinations. See docs/engine/weapon-hud-icons.md.
The original FA fills point right and the outlines left. The weapon list mirrors BOTH.
ChinaUi compensates at decode time, using the same reviewed set checked here.
"""
import hashlib
from pathlib import Path
from PIL import Image
ICONS = Path(__file__).resolve().parents[3] / 'mod/source/runtime-qa/icons'
SKIP = {'FA_PLA_OPT_MIRROR'}   # a paint-coating option picture, not a weapon
# Pictures ChinaUi does not prepare (not infantry): the files carry the facing (Osama 20 Dec 2026, J-36 PL-17 / PL-21 screenshot).
# The weapon list mirrors both states, so both files face left. The loadout button does not mirror a custom picture, so both face right.
# Values: the first 16 hexadecimal characters of the SHA-256 of each alpha channel (fill, outline). Look at both states before changing one.
LIST_LEFT = {'FA_PLA_PL17': ('27c324c6d1d1f642', '58423a3e157937b1'), 'FA_PLA_PL21': ('3accfa9e84caf3a1', 'b96b55557886c705'),
             'FA_PLA_HJ10': ('b431d84d0d51dfd8', '6da84740709c1652'),
             'FA_PLA_HJ8H': ('5295935bead3fb0d', 'd27867ab8c4626ce'),   # HJ-8H of the vehicles (Osama 27 Dec 2026; tools/icons-src/make_hj8.py)
             'FA_PLA_CH901': ('54d9d241047aa80b', 'ae933dab8deb3eb9'),   # CH-901 of the Type 100 CSV (Osama 27 Dec 2026; tools/icons-src/make_qn202.py)
             'FA_PLA_QN502': ('110e400e65fb76ce', 'cfb105589b75e59e'),   # QN-502 of the QN-506 (Osama 27 Dec 2026; tools/icons-src/make_qn202.py)
             'FA_PLA_HJ16': ('6fe9798c926864f4', '4e957e99e21bc880'),   # HJ-16 launcher (Osama 27 Dec 2026; tools/icons-src/make_cn_launchers.py)
             'FA_PLA_AIM424': ('e45e0a16a4da14e3', '81d51bc312abf05b'),   # AIM-424 Malice (Osama 26 Dec 2026; tools/icons-src/make_aim424.py)
             'FA_PLA_AARGMER': ('77f68991ddcdac28', 'b44c0fa1afa59351')}   # AGM-88G AARGM-ER (27 Dec 2026; tools/icons-src/make_aargmer.py)
LOADOUT_RIGHT = {'FA_PLA_LOADOUT_PL17': ('d882445efb07d4a6', '965fe5a19ae651da'), 'FA_PLA_LOADOUT_AIM424': ('3c5e1cc045971ab1', 'f9826cecf5a5ca08'),
                 'FA_PLA_LOADOUT_HJ16': ('c5b24d26cf5b6cf7', '8e835b07fd2c2ccc'), 'FA_PLA_LOADOUT_HJ10': ('2b2ee07a8902c368', 'cbc02b2abd2eb2a1'),
                 'FA_PLA_LOADOUT_ABRAMSX': ('e090dcc3c91a2365', '70865be5b801c241'),   # unit variant buttons of the Abrams X card (Osama 28 Dec 2026; tools/icons-src/make_abrams_variants.py)
                 'FA_PLA_LOADOUT_M1E3': ('2146c62a0faead6e', '51245535dd0199cd'),   # unit variant buttons of the Abrams X card (Osama 28 Dec 2026; tools/icons-src/make_abrams_variants.py)
                 'FA_PLA_LOADOUT_HJ8H': ('cd569ca493c98a46', 'c50a0fcdc11b7859'),
                 'FA_PLA_LOADOUT_CH901': ('2456be9b45b6192f', '144dd393193e8e58'),
                 'FA_PLA_LOADOUT_AARGMER': ('334858c5003c4f1d', '52d0c545fd1be6d1')}

# New standard (Lateralus 28 Dec 2026, MTL-30): 234 x 90, the size of 854 of the game's 895 weapon pictures, with 1 px lines and a second drawing at half size
# (<name>_SMALL.png). The pictures below are from before it: most are 936 px without mip levels, of which the game skips most pixels, so their lines look broken.
# Take a name off this list when it is redrawn. Never add one.
OLD = set("""
FA_PLA_HJ10 FA_PLA_PL17 FA_PLA_PL21 FA_PLA_LOADOUT_PL17
FA_PLA_AARGMER FA_PLA_AIM424 FA_PLA_CH901 FA_PLA_HJ16 FA_PLA_HJ8H FA_PLA_LOADOUT_AARGMER FA_PLA_LOADOUT_ABRAMSX FA_PLA_LOADOUT_AIM424
FA_PLA_LOADOUT_CH901 FA_PLA_LOADOUT_HJ10 FA_PLA_LOADOUT_HJ16 FA_PLA_LOADOUT_HJ8H FA_PLA_LOADOUT_M1E3 FA_PLA_QN502 FA_PLA_WP_CH901 FA_PLA_WP_EU_AKERON
FA_PLA_WP_EU_APAV40 FA_PLA_WP_EU_ARX FA_PLA_WP_EU_ASM FA_PLA_WP_EU_ENFORCER FA_PLA_WP_EU_EVOLYS FA_PLA_WP_EU_EVOLYS762 FA_PLA_WP_EU_FOLGORE
FA_PLA_WP_EU_G22 FA_PLA_WP_EU_G95 FA_PLA_WP_EU_G95K FA_PLA_WP_EU_GLX FA_PLA_WP_EU_GMW FA_PLA_WP_EU_HERO30 FA_PLA_WP_EU_HK269F FA_PLA_WP_EU_HK416F
FA_PLA_WP_EU_HK416FC FA_PLA_WP_EU_HVM FA_PLA_WP_EU_KS1 FA_PLA_WP_EU_L115 FA_PLA_WP_EU_L123 FA_PLA_WP_EU_L129 FA_PLA_WP_EU_L85 FA_PLA_WP_EU_LGI
FA_PLA_WP_EU_M3T FA_PLA_WP_EU_MG3L FA_PLA_WP_EU_MG5 FA_PLA_WP_EU_MISTRAL FA_PLA_WP_EU_NLAW FA_PLA_WP_EU_PZF3 FA_PLA_WP_EU_RGW90 FA_PLA_WP_EU_RM338
FA_PLA_WP_EU_T148 FA_PLA_WP_EU_TRG42 FA_PLA_WP_FHJ84 FA_PLA_WP_LSDW_DAZZLER FA_PLA_WP_PF98
FA_PLA_WP_QBB95 FA_PLA_WP_QBU10 FA_PLA_WP_QBU191 FA_PLA_WP_QBU201 FA_PLA_WP_QBU88 FA_PLA_WP_QBZ191 FA_PLA_WP_QBZ191_PLAIN
FA_PLA_WP_QBZ192 FA_PLA_WP_QBZ192_MLOK FA_PLA_WP_QBZ95 FA_PLA_WP_QBZ97 FA_PLA_WP_QBZ_URGI FA_PLA_WP_QCQ171 FA_PLA_WP_QJB201 FA_PLA_WP_QJY201
FA_PLA_WP_QJY88 FA_PLA_WP_QLG10A FA_PLA_WP_QLU11 FA_PLA_WP_QLZ87 FA_PLA_WP_QN202 FA_PLA_WP_QTS11 FA_PLA_WP_SPEAR_SHORTY FA_PLA_WP_VQX191
""".split())

OLD_UNIT = {'FA_PLA_INF_WPN_QLU11', 'FA_PLA_INF_WPN_QTS11'}   # cropped pictures from before the rule
# Tripod weapons may be higher (Lateralus 28 Dec 2026); TallIcons.cs gives them the room in the weapon list.
TALL = {'FA_PLA_WP_PF98T', 'FA_PLA_WP_FHJ02', 'FA_PLA_WP_HJ8E', 'FA_PLA_WP_HJ8H'}

def _mask(im, solid=200):
    # solid part only: a launcher on a rifle shows the rifle at alpha 155 in the fill and 25 in the outline, as INF_M4A1_M203
    a = im.getchannel('A').point(lambda v: 255 if v > solid else 0)
    return a, a.transpose(Image.Transpose.FLIP_LEFT_RIGHT)

def _iou(x, y):
    from PIL import ImageChops
    inter = ImageChops.multiply(x, y).histogram()[255]; union = ImageChops.lighter(x, y).histogram()[255]
    return inter / max(1, union)

def check(t, ok):
    from mtl30_1208 import ICON, LOADOUT
    hud = {r.get('HUDIcon') for r in t['WeaponsJson'].values() if isinstance(r, dict)}
    options = {r.get('OptionPicture') for r in t['OptionsJson'].values() if isinstance(r, dict)}
    reviewed = {}
    for line in (ICONS.parent / 'InfantryIcons.txt').read_text().splitlines():
        name, fill, outline = line.split()
        reviewed[name] = (fill, outline)
    # Follow actual squad assignments, including replacements. Keep unassigned
    # FA_PLA_WP_ reserves covered as well. The dazzler is vehicle-only.
    units = {k for k, u in t['Units'].items() if u and u.get('Type') == 2}
    weapons = set()
    for table, fields in [('SquadMembersJson', ('PrimaryWeaponId', 'SpecialWeaponId')),
                          ('SquadWeaponsJson', ('WeaponId',))]:
        for row in t[table].values():
            if row:
                units.add(row['UnitId'])
                weapons.update(row[f] for f in fields if row.get(f))
    weapons.update(r['WeaponId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in units)
    wp = {k for k in hud if k and k.startswith('FA_PLA_WP_') and k != 'FA_PLA_WP_LSDW_DAZZLER'}
    for wid in weapons:
        picture = t['WeaponsJson'][wid].get('HUDIcon') or ''
        if picture.startswith('FA_'):
            wp.add(picture)
    ok(wp == set(reviewed), ('review infantry icon facing', sorted(wp ^ reviewed.keys())))
    ok(ICON in hud and LOADOUT in options and LOADOUT not in hud and not wp.intersection(options),
       'separate infantry loadout art from mirrored weapon-list addresses')
    for option in t['OptionsJson'].values():
        if not option or not (option.get('OptionPicture') or '').startswith('FA_'):
            continue
        mod = t['ModificationsJson'].get(option['ModificationId']) or {}
        if mod.get('UnitId') in units or option.get('ReplaceUnitId') in units:
            ok(option['OptionPicture'] == LOADOUT, ('unreviewed infantry loadout', option['Id']))
    ok(not options.intersection(LIST_LEFT) and not hud.intersection(LOADOUT_RIGHT), 'weapon-list pictures on weapons only, loadout pictures on options only')
    used = sorted(a for a in hud | options if isinstance(a, str) and a.startswith('FA_') and a not in (SKIP | {LOADOUT}))
    for a in used:
        f, o = ICONS / f'{a}.png', ICONS / f'{a}_OUTLINE.png'
        ok(a.startswith('FA_PLA_') and f.is_file() and o.is_file(), f'weapon icon {a}: FA_PLA_ name with fill and outline files')
        if not (f.is_file() and o.is_file()): continue
        fi, oi = Image.open(f).convert('RGBA'), Image.open(o).convert('RGBA')
        ok(fi.size == oi.size and (a in TALL or abs(fi.width / fi.height - 2.6) < 0.03), f'weapon icon {a}: fill and outline same size, 2.6:1 canvas')
        if a not in OLD:
            size = (234, 108) if a in TALL else (234, 90)
            ok(fi.size == size, f'weapon icon {a}: {size} (the game does not smooth a larger picture)')
            for f2 in (ICONS / f'{a}_SMALL.png', ICONS / f'{a}_OUTLINE_SMALL.png'):
                ok(f2.is_file() and Image.open(f2).size == (117, size[1] // 2), f'{f2.name}: drawing for the weapon list, half size')
        if a in reviewed:
            shapes = tuple(hashlib.sha256(im.getchannel('A').tobytes()).hexdigest()[:16] for im in (fi, oi))
            ok(shapes == reviewed[a], f'{a}: shape changed. Check both states facing right before updating InfantryIcons.txt')
        px = [p for p in fi.getdata() if p[3] > 200]
        ok(px and sum(p[0] + p[1] + p[2] for p in px) / (3 * len(px)) > 220, f'weapon icon {a}: fill is a solid pale silhouette')
        same = {**LIST_LEFT, **LOADOUT_RIGHT}.get(a)
        if same:
            shapes = tuple(hashlib.sha256(im.getchannel('A').tobytes()).hexdigest()[:16] for im in (fi, oi))
            ok(shapes == same, f'{a}: shape changed. Check both states (weapon list: both left; loadout: both right) before updating the value')
        if fi.size == oi.size:
            whole = () if a in OLD else (15,)   # 1 px lines: compare the whole shape, the pale inside of the outline has alpha 25
            fm, _ = _mask(fi, *whole); om, omf = _mask(oi, *whole)
            if whole: ok(max(_iou(fm, om), _iou(fm, omf)) > .8, f'weapon icon {a}: fill and outline have the same shape')
            if same: ok(_iou(fm, om) > _iou(fm, omf), f'weapon icon {a}: fill and outline face the same way')
            else: ok(_iou(fm, omf) > _iou(fm, om), f'weapon icon {a}: fill and outline face opposite ways (fill muzzle right, outline left)')
    # Unit icons of the weapon teams (Lateralus 28 Dec 2026): the game's own canvas, because the card enlarges a cropped picture until it lies under the price.
    for n in sorted({u.get('ThumbnailFileName') or '' for u in t['Units'].values() if u}):
        if not n.startswith('FA_PLA_INF_WPN_') or n in OLD_UNIT: continue
        f = Image.open(ICONS / f'{n}.png').convert('RGBA'); ok(f.size == (416, 216), f'unit icon {n}: 416 x 216 canvas, not cropped')
        ok(f.getchannel('A').crop((328, 0, 416, 70)).point(lambda v: 255 if v > 200 else 0).getbbox() is None, f'unit icon {n}: nothing under the price')
        ok(Image.open(ICONS / f'{n}_SMALL.png').size == (208, 108), f'unit icon {n}: half-size picture')
    return used
