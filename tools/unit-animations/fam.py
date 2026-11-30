"""FAM1 reader/writer. Geometry and material attributes stay bit-identical."""
import struct
from collections import defaultdict

I = struct.Struct('<I')


def read_fam(data):
    if data[:4] != b'FAM1':
        raise ValueError('Expected FAM1')
    pos = 4

    def integer():
        nonlocal pos
        value = I.unpack_from(data, pos)[0]
        pos += 4
        return value

    def string():
        nonlocal pos
        size = integer()
        value = data[pos:pos+size].decode('utf-8')
        pos += size
        return value
    parts = []
    for _ in range(integer()):
        bone = string()
        subs = []
        for _ in range(integer()):
            start = pos
            string()
            pos += 16
            nv = integer()
            points = pos
            pos += nv * 32
            ni = integer()
            indices = pos
            pos += ni * 4
            if pos > len(data) or ni % 3:
                raise ValueError('Truncated FAM geometry')
            subs.append((start, pos, nv, points, ni, indices))
        parts.append((bone, subs))
    if pos != len(data):
        raise ValueError('Unexpected trailing FAM bytes')
    return parts


def split_fam(data, recipe):
    """Runs give triangle counts and bone indices, in source primitive order."""
    from array import array
    import sys
    if sys.byteorder != 'little':
        raise ValueError('A little-endian build host is required')
    groups = defaultdict(list)
    bones = recipe['bones']
    parts = read_fam(data)
    sub_index = 0
    for bone, subs in parts:
        for start, end, nv, points, ni, indices in subs:
            runs = recipe['runs'][sub_index]
            sub_index += 1
            if not runs:
                groups[bone].append(data[start:end])
                continue
            if len(runs) == 2 and runs[0] * 3 == ni:
                groups[bones[runs[1]]].append(data[start:end])
                continue
            old = memoryview(data)[indices:end].cast('I')
            by_bone = defaultdict(lambda: array('I'))
            cursor = 0
            for count, dest in zip(runs[::2], runs[1::2]):
                stop = cursor + count * 3
                by_bone[dest].frombytes(old[cursor:stop].cast('B'))
                cursor = stop
            if cursor != ni:
                raise ValueError('Triangle count differs')
            for dest, triangles in by_bone.items():
                used = dict.fromkeys(triangles)
                remap = dict(zip(used, range(len(used))))
                buf = bytearray(data[start:points-4])
                buf.extend(I.pack(len(used)))
                offset = points
                for stride in (12, 12, 8):
                    for v in used:
                        p = offset + v * stride
                        buf.extend(data[p:p+stride])
                    offset += nv*stride
                buf.extend(I.pack(len(triangles)))
                buf.extend(array('I', (remap[v] for v in triangles)).tobytes())
                groups[bones[dest]].append(buf)
    if sub_index != len(recipe['runs']):
        raise ValueError('Primitive count differs')
    # The lightweight LOD establishes poses for levels streamed later.
    for bone in recipe['levels']:
        groups.setdefault(bone, [])
    out = bytearray(b'FAM1' + I.pack(len(groups)))
    order = list(dict.fromkeys(bone for bone, _ in parts if bone != 'root' and bone in groups))
    order.extend(bone for bone in groups if bone not in order)
    for bone in order:
        subs = groups[bone]
        name = bone.encode('utf-8')
        out.extend(I.pack(len(name)) + name + I.pack(len(subs)))
        for sub in subs:
            out.extend(sub)
    return out
