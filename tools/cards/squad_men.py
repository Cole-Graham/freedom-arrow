"""Cut out men in front of a vehicle: one crop per man (card pixels), person model, joined. men.py CARD.png OUT.mask.png x0,y0,x1,y1 ..."""
import sys, numpy as np, onnxruntime as ort
from PIL import Image
from rembg import remove, new_session
so = ort.SessionOptions(); so.intra_op_num_threads = 4; so.inter_op_num_threads = 1; so.enable_cpu_mem_arena = False
s = new_session('u2net_human_seg', sess_opts=so); im = Image.open(sys.argv[1]).convert('RGB').resize((816, 548)); M = np.zeros((548, 816), np.uint8)
for b in sys.argv[3:]:
    x0, y0, x1, y1 = map(int, b.split(',')); c = im.crop((x0, y0, x1, y1)); k = 3; m = np.asarray(remove(c.resize((c.width*k, c.height*k), 1), session=s, only_mask=True, post_process_mask=False).resize(c.size, 1)); M[y0:y1, x0:x1] = np.maximum(M[y0:y1, x0:x1], m); print(b, int((m > 127).sum()))
Image.fromarray(M).save(sys.argv[2], optimize=True); o = Image.new('RGB', (816, 548), (20, 60, 90)); o.paste(im, (0, 0), Image.fromarray(M)); o.save(sys.argv[2].replace('.mask.png', '.jpg'))
