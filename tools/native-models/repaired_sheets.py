"""A fault that a repair took out of a sheet must not come back (repaired-sheets.json). Two places:
  repaired_sheets.py package PACKAGE_OR_NATIVE_FOLDER...   the sheets in the built bundles: too many pixels of the taken-out colour, or a sheet of the list that is not there = exit 1. package.py runs it in every model build
  repaired_sheets.py inputs FOLDER                          before a set is built: FOLDER/usru2/... must hold the repaired picture, crunched or not. set_go.sh runs it on the files as they lie on the PC. This is the step that was missing twice
Needs texture2ddecoder (and UnityPy for bundles)."""
import sys, json, struct, zipfile
from pathlib import Path
from PIL import Image, ImageChops
LIST = Path(__file__).with_name('repaired-sheets.json')


def count(im, want, near):
    """pixels that are nearer than near to the colour in all three channels"""
    im = im.convert('RGB'); a = [c.point(lambda v, w=w: 255 if abs(v - w) < near else 0) for c, w in zip(im.split(), want)]; return ImageChops.darker(ImageChops.darker(a[0], a[1]), a[2]).histogram()[255]


def fat(b):
    """the first level of a .fat file as a picture"""
    import texture2ddecoder as D
    assert b[:4] == b'FAT1'; w, h, fmt, *_ = struct.unpack('<6i', b[4:28]); d = b[28:]
    if fmt in (28, 29): d = D.unpack_unity_crunch(d); fmt = {28: 10, 29: 12}[fmt]
    q = D.decode_bc1(d, w, h) if fmt == 10 else D.decode_bc3(d, w, h) if fmt == 12 else D.decode_bc7(d, w, h) if fmt == 25 else None
    assert q is not None, f'.fat format {fmt}'; return Image.frombytes('RGBA', (w, h), q, 'raw', 'BGRA')


def judge(e, n, where): return None if n <= e['most'] else f"{e['sheet']} in {where}: {n:,} pixels near {tuple(e['rgb'])}, a repaired one has at most {e['most']:,}. {e['why']}"


def package(read, names, units=lambda e: True):
    """read(name) -> bytes, names of the whole package; the faults"""
    import UnityPy
    bad, seen = [], []
    for e in json.loads(LIST.read_text())['sheets']:
        fs = [n for n in names if n.endswith('.bundle') and e['bundle'] in n.rsplit('/', 1)[-1].replace('.bundle', '.')]
        for f in fs:
            T = [t for o in UnityPy.load(read(f)).objects if o.type.name == 'Texture2D' for t in [o.read()] if t.m_Name.replace('FAM_', '').removesuffix('.png') == e['sheet']]
            if not T: bad.append(f"{e['sheet']} is not in {f.rsplit('/', 1)[-1]}: the model has other sheets now, look at it and change repaired-sheets.json"); continue
            n = count(T[0].image, e['rgb'], e['near']); seen.append((e['sheet'], n)); bad += [j for j in [judge(e, n, f.rsplit('/', 1)[-1])] if j]
    return bad, seen


def inputs(folder):
    bad, seen = [], []
    for e in json.loads(LIST.read_text())['sheets']:
        f = Path(folder) / e['input']
        if not f.exists(): continue      # the set does not build this unit
        n = count(fat(f.read_bytes()), e['rgb'], e['near']); seen.append((e['sheet'], n)); bad += [j for j in [judge(e, n, str(f))] if j]
    return bad, seen


if __name__ == '__main__':
    what, *where = sys.argv[1:]; bad = []
    for w in where:
        if what == 'inputs': b, s = inputs(w)
        elif w.endswith('.bamod'):
            with zipfile.ZipFile(w) as z: b, s = package(z.read, z.namelist())
        else: P = {str(p): p for p in Path(w).rglob('*.bundle')}; b, s = package(lambda n: P[n].read_bytes(), list(P))
        print(w.rsplit('/', 1)[-1], 'repaired sheets looked at:', s); bad += b
    for b in bad: print('  REPAIR LOST', b)
    sys.exit(bool(bad))
