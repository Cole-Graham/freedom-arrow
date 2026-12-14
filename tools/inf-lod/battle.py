"""Generate an additive battle overlay from a complete FAModels folder.

Pass a new output folder and --meshoptimizer /path/to/libmeshoptimizer.so
(meshoptimizer 0.22). Include output/assets.txt with the Models build and
FAModels 0.3.58 or later. Original assets remain the Arsenal source.
"""
import argparse
import collections
import concurrent.futures
import hashlib
import json
import math
from pathlib import Path
import struct
import ctypes as ct
import os

import fas

# Median triangle and vertex counts, rounded down, from 170 stock soldier meshes per LOD.
LIMITS = ((31333, 24687), (6821, 7478), (2038, 2913))


def weld(sub):
    # Retain UV seams, hard edges and the exact four weights. Split normals on a
    # continuous surface otherwise cost a second skinned vertex for every corner.
    groups = collections.defaultdict(list)
    vertices, sums, indices = [], [], []
    for i in sub['idx']:
        p, n, uv, bi, bw = sub['verts'][i]
        group = groups[p, uv, bi, bw]
        for j in group:
            if sum(a*b for a, b in zip(vertices[j][1], n)) >= 0.70:
                break
        else:
            j = len(vertices)
            group.append(j)
            vertices.append((p, n, uv, bi, bw))
            sums.append([0., 0., 0.])
        for k in range(3):
            sums[j][k] += n[k]
        indices.append(j)
    for j, (p, n, uv, bi, bw) in enumerate(vertices):
        length = math.hypot(*sums[j])
        if length:
            vertices[j] = p, tuple(x/length for x in sums[j]), uv, bi, bw
    return dict(tex=sub['tex'], verts=vertices, idx=indices)


def shape(subs):
    return fas.tris(subs), sum(len(s['verts']) for s in subs), len(subs)


def reduce_submesh(sub, ratio, simplify):
    # meshoptimizer 0.22 returns indices into the original stream. No interpolated
    # position can overshoot a wrist or introduce a new set of skin weights.
    vertices = sub['verts']
    n, count = len(vertices), len(sub['idx'])
    indices = (ct.c_uint*count)(*sub['idx'])
    result = (ct.c_uint*count)()
    positions = (ct.c_float*(n*3))(*(a for v in vertices for a in v[0]))
    features = (ct.c_float*(n*5))(*(a for v in vertices for a in v[1]+v[2]))
    weights = (ct.c_float*5)(0.015, 0.015, 0.015, 0.08, 0.08)
    target = max(3, int(ratio*count//3)*3)
    length = simplify(result, indices, count, positions, n, 12, features, 20,
                      weights, 5, None, target, 0.25, 0, None)
    assert 3 <= length <= count and length % 3 == 0
    used = sorted(set(result[:length]))
    lookup = {v:i for i,v in enumerate(used)}
    return dict(tex=sub['tex'], verts=[vertices[j] for j in used],
                idx=[lookup[i] for i in result[:length]])


def optimizer(lib):
    simplify = ct.CDLL(lib).meshopt_simplifyWithAttributes
    fp, ip = ct.POINTER(ct.c_float), ct.POINTER(ct.c_uint)
    sz = ct.c_size_t
    simplify.restype = sz
    simplify.argtypes = [ip, ip, sz, fp, sz, sz, fp, sz, fp, sz, ct.c_void_p,
                         sz, ct.c_float, ct.c_uint, fp]
    return simplify


def simplify(source, subs, level, reduce):
    tris, verts = LIMITS[level]
    original = list(map(weld, subs))
    compact = original
    ratio = 1.
    for _ in range(10):
        t, v, _ = shape(compact)
        if t <= tris and v <= verts:
            return compact
        ratio *= min(tris/t, verts/v)*0.985
        compact = [reduce_submesh(sub, ratio, reduce) for sub in original]
    raise ValueError(f'{source} cannot meet budgets')


def texture_path(folder, tex):
    stem = Path(tex).stem
    if (folder/(stem+'_b.fat')).is_file():
        stem += '_b'
    return stem


def blocks(file):
    data = file.read_bytes()
    magic, w, h, fmt, mips, linear, size = struct.unpack_from('<4s6i', data)
    assert magic == b'FAT1' and len(data) == size+28 and w == h and w & (w-1) == 0
    levels = {}
    offset = 28
    for i in range(mips):
        dim = max(w >> i, 1)
        count = ((dim+3)//4)**2*16
        levels[dim] = data[offset:offset+count]
        offset += count
    assert offset == len(data)
    return levels, fmt, linear


def atlas(paths, target, size, fmt):
    # Put existing BC7 or BC5 blocks directly into quadrants in Unity UV order.
    # Repeat smaller maps inside their quadrant. Stop before two tiles share a block.
    tiles = []
    for path in paths:
        levels, kind, linear = blocks(path)
        assert kind == fmt and linear == int(fmt == 27)
        tiles.append(levels)
    tiles += [tiles[0]]*(4-len(tiles))
    payload = bytearray()
    cell, mips = size//2, 0
    while cell >= 4:
        for a, b in ((0, 1), (2, 3)):
            for y in range(cell//4):
                for k in (a, b):
                    side = max(4, min(max(tiles[k]), size//2) >> mips)
                    row = side*4
                    start = y % (side//4)*row
                    payload.extend(tiles[k][side][start:start+row]*(cell//side))
        cell //= 2
        mips += 1
    with target.open('xb') as f:
        f.write(struct.pack('<4s6i', b'FAT1', size, size, fmt, mips, linear, len(payload)))
        f.write(payload)
    blocks(target)


def combine(folder, out, subs, name, level):
    if len(subs) == 1:
        return subs
    assert 2 <= len(subs) <= 4
    stems = [texture_path(folder, sub['tex']) for sub in subs]
    size = (1024, 1024, 512)[level]
    for suffix, fmt in (('.fat', 25), ('_n.fat', 27)):
        atlas([folder/(t+suffix) for t in stems], out/(name+suffix), size, fmt)
    vertices, indices = [], []
    for slot, (sub, stem) in enumerate(zip(subs, stems)):
        assert not (folder/(stem+'_mask.fat')).exists()
        dim = max(blocks(folder/(stem+'.fat'))[0])
        assert dim == max(blocks(folder/(stem+'_n.fat'))[0])
        scale = min(dim/size, 0.5)
        start = len(vertices)
        for p, n, (u, v), bi, bw in sub['verts']:
            assert 0 <= u <= 1 and 0 <= v <= 1
            vertices.append((p, n, (slot%2*.5+u*scale, slot//2*.5+v*scale), bi, bw))
        indices.extend(i+start for i in sub['idx'])
    return [dict(tex=name+'.png', verts=vertices, idx=indices)]


def build(folder, out, file, level, reduce):
    source = folder/file
    bones, subs = fas.read(str(source))
    fas.check(bones, subs)
    name = 'battle_'+source.stem
    small = simplify(source, subs, level, reduce)
    merged = combine(folder, out, small, name, level)
    dest = out/(name+'.fas')
    assert not dest.exists()
    fas.write(str(dest), bones, merged)
    b, mesh = fas.read(str(dest))
    fas.check(b, mesh)
    assert b == bones and fas.weighted_bones(mesh) <= fas.weighted_bones(subs)
    assert len(mesh) == 1 and all(v <= cap for v, cap in zip(shape(mesh), LIMITS[level]))
    assert all(math.isfinite(x) for p,n,uv,_,_ in mesh[0]['verts'] for x in p+n+uv)
    print(file, shape(subs), shape(mesh), flush=True)
    return dict(source=hashlib.sha256(source.read_bytes()).hexdigest(),
                before=shape(subs), after=shape(mesh))


def main():
    if not __debug__:
        raise RuntimeError("Mesh validation requires Python assertions")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--meshoptimizer', default=os.environ.get('MESHOPTIMIZER', 'libmeshoptimizer.so'),
                        help='path to meshoptimizer 0.22 shared library')
    parser.add_argument('--jobs', type=int, default=2)
    args = parser.parse_args()
    reduce = optimizer(args.meshoptimizer)
    files = {}
    for cfg in ('infantry-bodies.json', 'infantry-bodies-plb.json'):
        for rule in json.loads((args.folder/cfg).read_text()):
            for file_set in ('lods', 'alt'):
                for level, file in enumerate(rule.get(file_set, [])):
                    if file.startswith(('pla2_', 'PLA_lod_')):
                        assert Path(file).name == file and file.endswith('.fas')
                        previous = files.setdefault(file, level)
                        assert previous == level
    assert files
    if args.output.exists() or args.folder.resolve() in args.output.resolve().parents:
        raise ValueError("Choose a new directory outside the input folder")
    out = args.output/'UserData'/'FAModels'
    out.mkdir(parents=True)
    with concurrent.futures.ThreadPoolExecutor(args.jobs) as pool:
        jobs = {f:pool.submit(build, args.folder, out, f, lev, reduce)
                for f,lev in sorted(files.items())}
        report = {f:job.result() for f,job in jobs.items()}
    (args.output/'bodies.json').write_text(json.dumps(report, indent=2))
    (args.output/'assets.txt').write_text(''.join(
        f'--asset UserData/FAModels/{p.name}={p.resolve()}\n' for p in sorted(out.iterdir())))


if __name__ == '__main__':
    main()
