"""Check the source pairs and their destinations. See docs/engine/weapon-hud-icons.md.
The original FA fills point right and the outlines left. The weapon list mirrors BOTH.
ChinaUi compensates at decode time, using the same reviewed set checked here.
"""
import hashlib, json
from pathlib import Path
from PIL import Image
ICONS = Path(__file__).resolve().parents[3] / 'mod/source/runtime-qa/icons'
SKIP = {'FA_PLA_OPT_MIRROR'}   # a paint-coating option picture, not a weapon
# Pictures ChinaUi does not prepare (not infantry): the files carry the facing (Osama 20 Dec 2026, J-36 PL-17 / PL-21 screenshot).
# The weapon list mirrors both states, so both files face left. The loadout button does not mirror a custom picture, so both face right.
# Values: the first 16 hexadecimal characters of the SHA-256 of each alpha channel (fill, outline). Look at both states before changing one.
LIST_LEFT = {
             'FA_PLA_HJ73': ('0d3d41ec9bb7705a', '6f5894905122f733'), 'FA_PLA_HJ73D': ('54c197c122cf31c3', '287ba790ac84cdda'),   # HJ-73 and HJ-73D on a turret rail (Osama 30 Dec 2026; gear_icons.py)
             'FA_PLA_ASMPA': ('4d00220853239a48', '546b671687e0ef01'),   # ASMP-A of the Rafale B, with the nuclear sign (Osama 30 Dec 2026; gear_icons.py)
             'FA_PLA_TW_WANCHIEN': ('dc2db7067f64ac1e', 'fc663c4ddf41f6a0'),   # Wan Chien of the F-CK-1 (Osama 30 Dec 2026; taiwan_icons.py)
             'FA_PLA_TW_TK3': ('7ecac8297f108646', '2e3ff90711808a99'),   # Tien Kung III launcher (Osama 30 Dec 2026; taiwan_icons.py)
             'FA_PLA_TW_HF2E': ('8d45a748f1c4737b', 'dfbf1c35e9a5dbbd'),   # Hsiung Feng IIE launcher (Osama 30 Dec 2026; taiwan_icons.py)
             'FA_PLA_MARTLET': ('d9c8fb93500ffcda', 'b9c7d637805321b1'),   # five-round Martlet launcher of the Wildcat (Osama 28 Dec 2026)
             'FA_PLA_BRIMSTONE': ('6e1afc82ee92b5bd', '8cc2182154103f3e'),   # Brimstone 3 (Lateralus 28 Dec 2026)
             'FA_PLA_PL17': ('b262c2e246e8f4e3', '2c9828e038667ffe'), 'FA_PLA_PL21': ('f825ef33bd719347', '47e41afa2ab39ab4'),
             'FA_PLA_HJ10': ('be2e06d1610b7f74', 'd383900fba0cad0f'),
             'FA_PLA_HJ8H': ('05116559a1613e85', 'a8fa881781232cb4'),   # HJ-8H of the vehicles (Osama 27 Dec 2026; tools/icons-src/make_hj8.py)
             'FA_PLA_CH901': ('124881a226917a38', '8b6e877a8ce3eac2'),   # CH-901 of the Type 100 CSV (Osama 27 Dec 2026; tools/icons-src/make_qn202.py)
             'FA_PLA_QN502': ('c4e3d7679512afad', 'f800d51414b155cf'),   # QN-502 of the QN-506 (Osama 27 Dec 2026; tools/icons-src/make_qn202.py)
             'FA_PLA_HJ16': ('894889da8068d9b7', '9afae3097cf9d4c0'),   # HJ-16 launcher (Osama 27 Dec 2026; tools/icons-src/make_cn_launchers.py)
             'FA_PLA_AIM424': ('ca9470ee4d410b29', 'c024eac3a3533f58'),   # AIM-424 Malice (Osama 26 Dec 2026; tools/icons-src/make_aim424.py)
             'FA_PLA_AARGMER': ('c57c2582d353c7e3', 'f1d58f23d7a4de21')}   # AGM-88G AARGM-ER (27 Dec 2026; tools/icons-src/make_aargmer.py)
LOADOUT_RIGHT = {'FA_PLA_LOADOUT_HICAR': ('52a73dd5ba1a5802', '498e608befeba085'), 'FA_PLA_LOADOUT_ASSAULTERK': ('53b3c32fd188c823', 'eee5c80a6f722515'),   # squad loadout buttons of the Navy SEALs (Osama 1 Jan 2027; gear_icons.py)
                 'FA_PLA_LOADOUT_HJ73': ('5e124b1c6c1e0d54', '991f2e8d8f6e4bcf'), 'FA_PLA_LOADOUT_HJ73D': ('8e8ca71347b04598', '9577eb8714506d2e'),   # HJ-73 and HJ-73D (Osama 30 Dec 2026; gear_icons.py)
                 'FA_PLA_LOADOUT_ASMPA': ('9938a8993bf88f88', '862addc4d836655b'),   # nuclear strike package of the Rafale B (Osama 30 Dec 2026; gear_icons.py)
                 'FA_PLA_LOADOUT_WANCHIEN': ('5ed787b45792702a', '0446fd26315aec9e'),   # Wan Chien of the F-CK-1 (Osama 30 Dec 2026; taiwan_icons.py)
                 'FA_PLA_LOADOUT_HF2E': ('22e7529c2390db85', 'c36456d0d1a6e963'),   # Hsiung Feng IIE launcher (Osama 30 Dec 2026; taiwan_icons.py)
                 'FA_PLA_LOADOUT_MARTLET': ('0300360cd885992f', 'c18946d63c1d05b6'),
                 'FA_PLA_LOADOUT_BRIMSTONE': ('ef223ccbd32f04f1', 'ba13de801143a30e'),
                 'FA_PLA_LOADOUT_PL17': ('cf8ec3e568f5f47b', '56611d84af20c0b3'), 'FA_PLA_LOADOUT_AIM424': ('9d63dccb11fe7990', '86da0350af3bafd2'),
                 'FA_PLA_LOADOUT_HJ16': ('a29d3d575e50f076', 'e2868ac32e8771e7'), 'FA_PLA_LOADOUT_HJ10': ('cacc901918d05b9a', '0b63a9d016e16045'),
                 'FA_PLA_LOADOUT_TK3V2': ('94309ec34671f97f', '6e82c0d614b2761d'),   # unit variant buttons of the Tien Kung III card (Osama 30 Dec 2026; tools/icons-src/make_skybow_variants.py)
                 'FA_PLA_LOADOUT_TK3': ('bf2f0f4c99160a05', '1cf367b5811e6ace'),   # unit variant buttons of the Tien Kung III card (Osama 30 Dec 2026; tools/icons-src/make_skybow_variants.py)
                 'FA_PLA_LOADOUT_ABRAMSX': ('a98ebc55b92e21ae', '329f3971637ae7ef'),   # unit variant buttons of the Abrams X card (Osama 28 Dec 2026; tools/icons-src/make_abrams_variants.py)
                 'FA_PLA_LOADOUT_M1E3': ('aeba21e394338cfb', 'd8a1a8f31ebf126d'),   # unit variant buttons of the Abrams X card (Osama 28 Dec 2026; tools/icons-src/make_abrams_variants.py)
                 'FA_PLA_LOADOUT_HJ8H': ('6e0e04a401b47013', 'ecc17e157aa6a16e'),
                 'FA_PLA_LOADOUT_CH901': ('a9288b68545ccaaf', 'eef917e518d7a46c'),
                 'FA_PLA_LOADOUT_AARGMER': ('a8c617bf17c0b457', '25fdedfed9791fe5')}

NUCLEAR = {'FA_PLA_ASMPA', 'FA_PLA_LOADOUT_ASMPA'}   # orange trefoil beside the weapon, as the base game's B61_NUKE, AGM86_NUKE, KH_102 and KINZHAL_NUKE

# New standard (Lateralus 28 Dec 2026): cut out of a reference photo, 234 x 90, the size of 854 of the game's 895 weapon pictures, and a second picture at half size
# (<name>_SMALL.png). The pictures below are from before it: most are 936 px without mip levels, of which the game skips most pixels, so their lines look broken.
# Take a name off this list when it is redrawn. Never add one.
OLD = set("""
FA_PLA_WP_LSDW_DAZZLER
""".split())

OLD_UNIT = {'FA_PLA_INF_WPN_QTS11'}   # cropped picture from before the rule; no unit uses it
# Tripod weapons may be higher (Lateralus 28 Dec 2026); TallIcons.cs gives them the room in the weapon list.
TALL = {'FA_PLA_WP_PU_BIGUNG', 'FA_PLA_WP_PU_M40A1', 'FA_PLA_WP_PU_STK40B', 'FA_PLA_WP_PU_SLAP', 'FA_PLA_WP_PU_CHUMAT', 'FA_PLA_WP_PU_STK40', 'FA_PLA_WP_PU_CIS50', 'FA_PLA_WP_PF98T', 'FA_PLA_WP_FHJ02', 'FA_PLA_WP_HJ8E', 'FA_PLA_WP_HJ8H', 'FA_PLA_WP_HJ73D',
        'FA_PLA_WP_EU_GMW', 'FA_PLA_WP_EU_MG3L', 'FA_PLA_WP_EU_AKERON', 'FA_PLA_WP_EU_MISTRAL', 'FA_PLA_WP_EU_LGI'}

def _mask(im, solid=200):
    # solid part only: a launcher on a rifle shows the rifle at 60 % in the fill and the outline, as INF_M4_MOD2_M320
    a = im.getchannel('A').point(lambda v: 255 if v > solid else 0)
    return a, a.transpose(Image.Transpose.FLIP_LEFT_RIGHT)

def _iou(x, y):
    from PIL import ImageChops
    inter = ImageChops.multiply(x, y).histogram()[255]; union = ImageChops.lighter(x, y).histogram()[255]
    return inter / max(1, union)

def check(t, ok, vanilla=None):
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
    dev = ('FA_PLA_WP_TW_', 'FA_PLA_WP_PU_', 'FA_PLA_WP_PIKE', 'FA_PLA_WP_M250A1', 'FA_PLA_WP_HICAR')   # weapons of dev-only units: no unit has them in a release
    ok(wp | {n for n in reviewed if n.startswith(dev)} == set(reviewed), ('review infantry icon facing', sorted(wp ^ reviewed.keys())))
    ok(ICON in hud and LOADOUT in options and LOADOUT not in hud and not wp.intersection(options),
       'separate infantry loadout art from mirrored weapon-list addresses')
    for option in t['OptionsJson'].values():
        if not option or not (option.get('OptionPicture') or '').startswith('FA_'):
            continue
        mod = t['ModificationsJson'].get(option['ModificationId']) or {}
        if mod.get('UnitId') in units or option.get('ReplaceUnitId') in units:
            ok(option['OptionPicture'] == LOADOUT or option['OptionPicture'] in LOADOUT_RIGHT, ('unreviewed infantry loadout', option['Id']))
    ok(not options.intersection(LIST_LEFT) and not hud.intersection(LOADOUT_RIGHT), 'weapon-list pictures on weapons only, loadout pictures on options only')
    if vanilla:
        # A picture name that nobody has gives a white box in the Arsenal (MALYUTKA, ZBL-08, Osama 30 Dec 2026). Known names: those that the game's own rows use, and our files.
        rows = [(tab, f, r.get(f)) for tab, f in (('WeaponsJson', 'HUDIcon'), ('OptionsJson', 'OptionPicture')) for r in json.loads((Path(vanilla) / f'{tab}.json').read_text())]
        known = {n for *_, n in rows} | {p.stem for p in ICONS.glob('FA_*.png')} | {LOADOUT}   # LOADOUT: ChinaUi makes it out of the weapon's files
        lost = sorted((tab, r['Id'], r.get(f)) for tab, f in (('WeaponsJson', 'HUDIcon'), ('OptionsJson', 'OptionPicture')) for r in t[tab].values() if r and r.get(f) not in known)
        ok(not lost, ('weapons and options with a picture that does not exist', lost))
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
        px = [p for p in fi.getdata() if p[3] > 200 and not (a in NUCLEAR and p[0] - p[2] > 60)]   # the orange sign beside the weapon does not count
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
