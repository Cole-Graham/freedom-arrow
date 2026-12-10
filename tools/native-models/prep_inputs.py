"""Copy the FAModels files a native set needs into one input folder (FA_IN), with flattened .matflat.json for BuildRocNative.cs.
usage: prep_inputs.py FAMODELS_DIR OUT_DIR UNITS_CONFIG
Takes every .fam named in the config, the textures its sub-meshes name (<stem>.fat, <stem>_n.fat, <stem>_mask.fat) and its .mat.json."""
import json, os, shutil, struct, sys

src, out, cfg = sys.argv[1], sys.argv[2], json.load(open(sys.argv[3]))
os.makedirs(out, exist_ok=True)


def textures(path):
    b = open(path, 'rb')
    assert b.read(4) == b'FAM1', path
    s = lambda: b.read(struct.unpack('<i', b.read(4))[0]).decode()
    names = set()
    for _ in range(struct.unpack('<i', b.read(4))[0]):
        s()
        for _ in range(struct.unpack('<i', b.read(4))[0]):
            names.add(s()); b.read(16)
            nv = struct.unpack('<i', b.read(4))[0]; b.seek(nv * 32, 1)
            ni = struct.unpack('<i', b.read(4))[0]; b.seek(ni * 4, 1)
    return {n for n in names if n}


def flatten(mat):
    items = []
    for key, v in mat.items():
        items.append(dict(key=key, metallic=v.get('metallic', 0.0), smoothness=v.get('smoothness', 0.0), cutoff=v.get('cutoff', 0.5),
                          alpha=v.get('alpha', 'OPAQUE'), clearGlass=v.get('clearGlass', False), opacity=v.get('opacity', 1.0),
                          preserveSpecular=v.get('preserveSpecular', False), emissive=v.get('emissive', [0, 0, 0]),
                          metallicRemap=v.get('metallicRemap', [0, 1]), smoothnessRemap=v.get('smoothnessRemap', [0, 1])))
    return dict(items=items)


n = 0
for u in cfg['units']:
    for fam in u['fams']:
        shutil.copy2(os.path.join(src, fam), out); n += 1
        mj = os.path.join(src, fam[:-4] + '.mat.json')
        if os.path.exists(mj):
            shutil.copy2(mj, out)
            json.dump(flatten(json.load(open(mj))), open(os.path.join(out, fam[:-4] + '.matflat.json'), 'w'))
        for t in textures(os.path.join(src, fam)):
            stem = t[:-4] if t.endswith('.png') else t
            for suf in ('', '_n', '_mask'):
                f = os.path.join(src, stem + suf + '.fat')
                if os.path.exists(f): shutil.copy2(f, out); n += 1
print('copied', n, 'files to', out)
