"""Cut-out masks for every FA card picture (Lateralus 10 Dec 2026 17:0x 'go ahead and run all of them'). One rembg session (birefnet-general-lite; isnet-general-use kept a hangar arch on 8 China vehicle cards).
Writes OUT/<address>.mask.png: 8-bit grey, 816x548, 255 = unit, specks under 0.4% of the frame removed. The game builds _BASIC/_HOVER from it."""
import sys, os, glob, time, numpy as np
from PIL import Image
from rembg import remove, new_session
from scipy import ndimage
W, H = 816, 548
src, out = sys.argv[1], sys.argv[2]; os.makedirs(out, exist_ok=True)
files = sorted(f for f in glob.glob(src + '/*-Portrait.*') if f.endswith(('-Portrait.png', '-Portrait.jpg')) and 'BLACK_EAGLE' not in f)
import onnxruntime as ort
so = ort.SessionOptions(); so.intra_op_num_threads = 4; so.inter_op_num_threads = 1; so.enable_cpu_mem_arena = False   # ~6.9 GB peak (12.5 GB with defaults)
sess = new_session(os.environ.get('MODEL', 'birefnet-general-lite'), sess_opts=so); t0 = time.time()
for i, f in enumerate(files, 1):
    name = os.path.basename(f).rsplit('.', 1)[0]; dst = f'{out}/{name}.mask.png'
    if os.path.exists(dst): continue
    im = Image.open(f).convert('RGB')
    if im.size != (W, H): im = im.resize((W, H), Image.Resampling.LANCZOS)
    m = np.asarray(remove(im, session=sess, only_mask=True, post_process_mask=True)).copy()
    lab, n = ndimage.label(m > 127)
    if n:
        sizes = ndimage.sum(np.ones_like(m), lab, range(1, n + 1))
        for j, sz in enumerate(sizes, 1):
            if sz < W * H * 0.004: m[lab == j] = 0
    Image.fromarray(m, 'L').save(dst, optimize=True)
    print(i, len(files), name, round(time.time() - t0), flush=True)
print('DONE', len(files), round(time.time() - t0), flush=True)
