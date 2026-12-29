"""Surface values that differ from a model's own .mat.json (surface_overrides.json). mkset.py applies them to every flattened material file it writes; on files that are already on the PC: surface.py FOLDER"""
import json, os, sys
OVER = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'surface_overrides.json'), encoding='utf-8'))['models']


def apply(stem, items):
    """items = the list of a .matflat.json; a sheet without an entry gets one with the builder's defaults"""
    by = {i['key']: i for i in items}
    for k, v in OVER.get(stem, {}).items():
        if k not in by: by[k] = dict(key=k, metallic=0, smoothness=0, cutoff=0.5, alpha='OPAQUE', clearGlass=False, opacity=1.0, preserveSpecular=False, emissive=[0, 0, 0], metallicRemap=[0, 1], smoothnessRemap=[0, 1]); items.append(by[k])
        by[k].update(v)
    return items


if __name__ == '__main__':
    n = 0
    for stem in OVER:
        f = os.path.join(sys.argv[1], stem)
        if not os.path.lexists(f + '.fam'): continue
        g = f + '.matflat.json'; items = json.load(open(g))['items'] if os.path.exists(g) else []; new = json.dumps(dict(items=apply(stem, items)))
        if os.path.lexists(g): os.unlink(g)
        open(g, 'w').write(new); n += 1
    print(sys.argv[1], n, 'material files')
