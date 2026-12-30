"""Which way do the two channels of our relief maps point, and the repair (Osama's 611 round, 30 Dec 2026; Virgil V436, V450, V453).
The game wants green up (OpenGL). Its own files prove it: 49 of 50 relief maps of the rip and the M1A1 HC's from the texture store test 'plain' (the one that does not is MI24P_Repair). Sellers ship both kinds, and ours came in as they were:
a map the other way round lights every bolt and edge from below.
The test needs no label: a real surface has slopes p, q with dp/dy = dq/dx everywhere. The eight ways to flip and swap the channels leave four signs of that:
  plain dp/dy = +dq/dx (right) | flipped dp/dy = -dq/dx (green the other way, DirectX) | swapped dp/dx = +dq/dy | turned dp/dx = -dq/dy (a quarter turn).
It is taken in 16 tiles, because a sheet can hold pieces that were turned after the bake. CLEAR = at least 12 of 16 tiles (of those with enough relief) and 5 % between the best and the next. It cannot tell raised from pressed in.

  relief_order.py scan OUT.json DIR...       every *_n.fat -> [result, margin, texels, tiles]; needs numpy, pillow, texture2ddecoder
  relief_order.py fix SCAN.json OUTDIR       the CLEAR flipped sheets with green turned, tested again. No recompression: the blocks themselves are turned (BC5, BC3, all mips). Crunched sheets come out as BC3 and go through crunch.sh:
                                              OUTDIR/crunch.txt is its list. Nothing is changed in place."""
import sys, os, glob, json, struct, numpy as np
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import arsenal_budget as ab
NAMES = ('plain', 'flipped', 'swapped', 'turned')


def slopes(b):
    from PIL import Image
    w, h, fmt, *_ = ab.unpack_hdr(b); a = np.asarray(ab._decode(b, w, h, fmt).transpose(Image.FLIP_TOP_BOTTOM), np.float32) / 127.5 - 1
    return (a[..., 3], a[..., 1]) if fmt in (12, 29) else (a[..., 0], a[..., 1])


def rest(x, y):
    z = np.sqrt(np.clip(1 - x * x - y * y, .05, 1)); p, q = -x / z, y / z; d = lambda a, ax: (np.roll(a, -1, ax) - np.roll(a, 1, ax)) / 2
    px, py, qx, qy = d(p, 1), d(p, 0), d(q, 1), d(q, 0); m = np.maximum.reduce([abs(px), abs(py), abs(qx), abs(qy)])
    k = (m > .015) & (m < .6) & (abs(p) < 1) & (abs(q) < 1); k[[0, -1]] = False; k[:, [0, -1]] = False
    if k.sum() < 400: return None
    c = lambda a: float(np.abs(a[k]).sum()); return np.array([c(py - qx), c(py + qx), c(px - qy), c(px + qy)]), int(k.sum())


def test(b):
    x, y = slopes(b); h, w = x.shape; tiles = {}
    for i in range(4):
        for j in range(4):
            s = np.s_[i * h // 4:(i + 1) * h // 4, j * w // 4:(j + 1) * w // 4]; r = rest(x[s], y[s])
            if r: n = NAMES[int(np.argmin(r[0]))]; tiles[n] = tiles.get(n, 0) + 1
    r = rest(x, y)
    if not r: return ['empty', 0, 0, {}]
    o = np.argsort(r[0]); return [NAMES[o[0]], round(float(1 - r[0][o[0]] / r[0][o[1]]), 3), r[1], tiles]


def clear(r): n = sum(r[3].values()); return n > 0 and r[3].get(r[0], 0) >= .75 * n and r[1] >= .05


def _alpha_block(a):
    """n x 8 bytes, one channel of BC4/BC3 alpha: value v -> 255 - v. The two end values change places, so the order that picks the mode stays, and the indices follow"""
    a = a.copy(); e0, e1 = a[:, 0].copy(), a[:, 1].copy(); eight = e0 > e1; a[:, 0], a[:, 1] = 255 - e1, 255 - e0
    bits = np.zeros(len(a), np.uint64)
    for i in range(6): bits |= a[:, 2 + i].astype(np.uint64) << np.uint64(8 * i)
    m8, m6 = np.array([1, 0, 7, 6, 5, 4, 3, 2], np.uint64), np.array([1, 0, 5, 4, 3, 2, 7, 6], np.uint64); out = np.zeros(len(a), np.uint64)
    for i in range(16): s = np.uint64(3 * i); k = ((bits >> s) & np.uint64(7)).astype(int); out |= np.where(eight, m8[k], m6[k]) << s
    for i in range(6): a[:, 2 + i] = (out >> np.uint64(8 * i)).astype(np.uint8)
    return a


def turn(b):
    """the .fat with green turned, every mip; crunched -> BC3, largest level only"""
    w, h, fmt, mips, lin, n = ab.unpack_hdr(b); d = b[28:]
    if fmt == 29: import texture2ddecoder as T; d = T.unpack_unity_crunch(d); fmt, mips = 12, 1   # level 0; Unity's cruncher makes the others again
    a = np.frombuffer(d, np.uint8).copy(); size = sum(ab.levels(w, h, mips)); assert fmt in (12, 27) and len(a) >= size, (fmt, len(a), size); a = a[:size].reshape(-1, 16)
    if fmt == 27: a[:, 8:] = _alpha_block(a[:, 8:])
    else:   # BC3 colour: four colours whatever the order of the ends, so green of both ends turns and nothing else moves
        c = a[:, 8:12].copy().view('<u2'); g = (c >> 5) & 63; a[:, 8:12] = ((c & ~np.uint16(63 << 5)) | ((63 - g) << 5)).astype('<u2').view(np.uint8)
    return b[:4] + struct.pack('<6i', w, h, fmt, mips, lin, size) + a.tobytes()


def _scan(p):
    try: return os.path.basename(p), test(open(p, 'rb').read()), p
    except Exception as e: return os.path.basename(p), ['error', 0, 0, {str(e)[:80]: 1}], p


def _fix(a):
    p, out, crunched = a; b = turn(open(p, 'rb').read()); r = test(b); open(os.path.join(out, os.path.basename(p)), 'wb').write(b); return os.path.basename(p), r, crunched


if __name__ == '__main__':
    if sys.argv[1] == 'scan':
        F = {os.path.basename(p): p for d in sys.argv[3:] for p in sorted(glob.glob(d + '/*_n.fat'))}
        with ProcessPoolExecutor(3) as ex: R = {n: [*r, p] for n, r, p in ex.map(_scan, F.values(), chunksize=4)}
        json.dump(R, open(sys.argv[2], 'w'), indent=0); print(len(R), {n: sum(r[0] == n and clear(r) for r in R.values()) for n in NAMES}, 'unclear', sum(not clear(r) for r in R.values()))
    elif sys.argv[1] == 'fix':
        sys.exit('STOPPED (Osama 30 Dec 2026): this pass put black texels into 184 models of 1.0.1-dev.3. turn() leaves the two end colours of a BC3 block in the old order; the crunch step then reads one of the four values as black. '
                 'No relief map is turned until one model was seen in the game and Osama said yes, and never on a model he did not name')
        R, out = json.load(open(sys.argv[2])), sys.argv[3]; os.makedirs(out, exist_ok=True); L = [(r[4], out, ab.hdr(r[4])[2] == 29) for r in R.values() if r[0] == 'flipped' and clear(r)]; bad = []; crunch = []
        with ProcessPoolExecutor(3) as ex:
            for n, r, c in ex.map(_fix, L, chunksize=2):
                if r[0] != 'plain' or not clear(r): bad.append((n, r))
                if c: crunch.append(f'{os.path.abspath(out)}/{n}\t29\tn\n')
        open(out + '/crunch.txt', 'w').writelines(crunch); print('turned', len(L), 'of them to crunch', len(crunch), 'not plain after it', bad)
