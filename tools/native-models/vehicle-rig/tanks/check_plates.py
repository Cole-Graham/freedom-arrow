#!/usr/bin/env python3
"""Numerical exterior-plate integrity, surface deviation & loose-piece contact check (Hub #966):
Run under Blender Python (exact BVHTree point-to-triangle distance + exterior visibility raycast):
  blender -b --python check_plates.py -- <rig_dir> <tank> [levels...]

Rules checked per level:
  1. Exterior-plate check (#958/#960): visible exterior Armory plates (d >= 0.25 m, area >= 0.08 m^2,
     >= 2.0% exterior-visible rays) must have >= 97.0% area within 2.0 cm of battle mesh, AND every
     battle body/turret_0 vertex <= 3.0 cm from Armory surface.
  2. Loose-piece contact check (#966): for every loose non-wheel, non-track piece in a level
     (mast, antenna, sight, machine gun, bracket, etc., diag >= 0.05 m), measure its minimum 3D gap
     to the nearest other piece (d_lvl) and compare against its Armory counterpart's minimum gap
     to the nearest other Armory piece (d_arm). If d_lvl - d_arm > 3.0 cm -> CONTACT FAIL.
  4. Video memory: the sheets every battle level wears plus the own track sheet, at most mem_max of the settings (9.13 MiB, 1.25 x the base game's tank).
  3. Ceiling check: compares total tris against today's _lo_ battle .fam per level.
"""
import sys, os, json, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
RIG = args[0]
TANK = args[1]
LVS = args[2:] if len(args) > 2 else ['l0', 'l1', 'l2']

sys.path.insert(0, RIG)
from fam import comps, load as load_fam

O = os.path.join(RIG, TANK)
C = json.load(open(os.path.join(RIG, 'tanks', TANK + '.json')))
IN_DIR = os.path.join(os.path.dirname(RIG), 'in')

# Compute exact today-battle ceilings per level (always use the _lo_ battle .fam in in/)
ceilings = {}
arm_stem = C['armory']
lo_stem = arm_stem.replace('_static', '_lo_static') if '_static' in arm_stem else arm_stem.replace('_cg', '_lo')
def find_today_fam(stem, suf):
    cands = [
        os.path.join(IN_DIR, lo_stem + suf + '.fam'),
        os.path.join(IN_DIR, stem + suf + '.fam'),
    ]
    for p in cands:
        if os.path.exists(p):
            return p
    return None

for lv, suf in (('l0', ''), ('l1', '_l1'), ('l2', '_l2')):
    fp = find_today_fam(C['battle'], suf)
    if fp:
        m = load_fam(fp, C.get('scale', 1))
        ceilings[lv] = (len(m['f']), os.path.basename(fp))
    else:
        ceilings[lv] = (None, None)

Z = np.load(os.path.join(O, 'parts.npz'))
anames = [str(x) for x in Z['names']]
AV, AF, AL = Z['v'], Z['f'], Z['l']
apc = comps(AV, AF)

# Apply bone_shift (same transform build.py applies) on separate contact-check vertex copy
BSH = C.get('bone_shift', {})
def apply_bshift(V_in, F_in, B_in, names_in):
    if not BSH:
        return V_in
    V2 = V_in.copy()
    for bnm, dlt in BSH.items():
        if bnm in names_in:
            bi = names_in.index(bnm)
            vi = np.unique(F_in[B_in == bi])
            if len(vi):
                V2[vi] += np.array(dlt, float)
    return V2

def is_wheel_or_track(bnm):
    if bnm.endswith('_Track'):
        return True
    if len(bnm) == 5 and bnm[:2] in ('LR', 'RR') and bnm[2:].isdigit():
        return True
    return False

AV_ct = apply_bshift(AV, AF, AL, anames)
# Armory non-track faces for contact baseline
arm_nt_mask = np.array([not anames[b].endswith('_Track') for b in AL])
arm_nt_idx = np.where(arm_nt_mask)[0]
AF_nt = AF[arm_nt_idx]
AL_nt = AL[arm_nt_idx]
apc_nt = comps(AV_ct, AF_nt)

# Precompute Armory component bounding boxes and per-face centroids for fast lookup
_arm_c_max = int(apc_nt.max()) + 1 if len(apc_nt) else 0
_arm_lo = np.full((_arm_c_max, 3), 9e9)
_arm_hi = -_arm_lo
for k in range(3):
    np.minimum.at(_arm_lo, apc_nt, AV_ct[AF_nt[:, k]])
    np.maximum.at(_arm_hi, apc_nt, AV_ct[AF_nt[:, k]])
_arm_gap_cache = {}

def comp_gap_to_others(V_arr, F_arr, pc_arr, c_lo, c_hi, q):
    """Exact minimum 3D surface distance from component q to nearest OTHER component (pc_arr != q)."""
    qf = F_arr[pc_arr == q]
    if len(qf) == 0:
        return 0.0
    lo, hi = c_lo[q], c_hi[q]
    # Query points on q: unique vertices + triangle centroids + edge midpoints
    qv = V_arr[np.unique(qf)]
    qtr = V_arr[qf]
    qc = qtr.mean(1)
    qpts = np.vstack([qv, qc]) if len(qc) <= 2000 else np.vstack([qv, qc[::max(1, len(qc)//2000)]])

    # Expand search box iteratively until at least one other component overlaps
    pad = 0.08
    n_comp = len(c_lo)
    other_c = np.array([], dtype=int)
    while pad <= 12.0:
        ov = (c_lo[:, 0] <= hi[0] + pad) & (c_hi[:, 0] >= lo[0] - pad) & \
             (c_lo[:, 1] <= hi[1] + pad) & (c_hi[:, 1] >= lo[1] - pad) & \
             (c_lo[:, 2] <= hi[2] + pad) & (c_hi[:, 2] >= lo[2] - pad)
        ov[q] = False
        other_c = np.where(ov)[0]
        if len(other_c):
            break
        pad *= 2.5
    if not len(other_c):
        return 9.0

    # Check if exact nearest might be in a slightly farther component than initial pad:
    def eval_with_pad(p_val):
        ov = (c_lo[:, 0] <= hi[0] + p_val) & (c_hi[:, 0] >= lo[0] - p_val) & \
             (c_lo[:, 1] <= hi[1] + p_val) & (c_hi[:, 1] >= lo[1] - p_val) & \
             (c_lo[:, 2] <= hi[2] + p_val) & (c_hi[:, 2] >= lo[2] - p_val)
        ov[q] = False
        oc = np.where(ov)[0]
        if not len(oc):
            return 9.0, None
        omask = np.isin(pc_arr, oc)
        of = F_arr[omask]
        # Remap local vertices for fast BVH build
        ou, oinv = np.unique(of, return_inverse=True)
        obvh = BVHTree.FromPolygons(V_arr[ou].tolist(), oinv.reshape(-1, 3).tolist())
        d1 = min((lambda r: 9.0 if r[3] is None else r[3])(obvh.find_nearest(p)) for p in qpts.tolist())
        # Reverse check: vertices of nearby other faces against q's BVH (catches vertex of big base touching q interior)
        qu, qinv = np.unique(qf, return_inverse=True)
        qbvh = BVHTree.FromPolygons(V_arr[qu].tolist(), qinv.reshape(-1, 3).tolist())
        ov_pts = V_arr[ou]
        near_o = (ov_pts[:, 0] >= lo[0] - d1 - 0.02) & (ov_pts[:, 0] <= hi[0] + d1 + 0.02) & \
                 (ov_pts[:, 1] >= lo[1] - d1 - 0.02) & (ov_pts[:, 1] <= hi[1] + d1 + 0.02) & \
                 (ov_pts[:, 2] >= lo[2] - d1 - 0.02) & (ov_pts[:, 2] <= hi[2] + d1 + 0.02)
        d2 = d1
        sub_ov = ov_pts[near_o]
        if len(sub_ov):
            if len(sub_ov) > 3000:
                sub_ov = sub_ov[::max(1, len(sub_ov)//3000)]
            d2 = min(d1, min((lambda r: 9.0 if r[3] is None else r[3])(qbvh.find_nearest(p)) for p in sub_ov.tolist()))
        return min(d1, d2), p_val

    d_best, used_p = eval_with_pad(pad)
    if d_best > used_p and d_best < 9.0:
        d_best, _ = eval_with_pad(d_best + 0.02)
    return d_best

# Build Armory vertex KDTree (non-track) for mapping a level piece back to its Armory component
_arm_u_idx = np.unique(AF_nt)
_arm_v_to_comp = {}
for fi_i, tri in enumerate(AF_nt):
    c_id = int(apc_nt[fi_i])
    for vi in tri:
        if vi not in _arm_v_to_comp:
            _arm_v_to_comp[int(vi)] = c_id
_arm_kd = KDTree(len(_arm_u_idx))
for idx_k, vi in enumerate(_arm_u_idx):
    _arm_kd.insert(Vector(AV_ct[vi].tolist()), idx_k)
_arm_kd.balance()

def check_level_contacts(DV_in, DF_in, DB_in, dnames_in):
    """Find loose non-wheel/non-track pieces whose gap to nearest other piece widened > 3.0 cm vs Armory."""
    DV_ct = apply_bshift(DV_in, DF_in, DB_in, dnames_in)
    nt_mask = np.array([not dnames_in[b].endswith('_Track') for b in DB_in])
    if not nt_mask.any():
        return 0, []
    nt_idx = np.where(nt_mask)[0]
    DF_nt = DF_in[nt_idx]
    DB_nt = DB_in[nt_idx]
    dpc = comps(DV_ct, DF_nt)
    n_comp = int(dpc.max()) + 1
    c_lo = np.full((n_comp, 3), 9e9)
    c_hi = -c_lo
    for k in range(3):
        np.minimum.at(c_lo, dpc, DV_ct[DF_nt[:, k]])
        np.maximum.at(c_hi, dpc, DV_ct[DF_nt[:, k]])

    # Fast vertex KDTree of ALL non-track vertices with component labels for zero-false-negative pre-filter
    # Each unique (vertex_idx, comp) pair: since comps welds vertices at 1e-4, each vertex belongs to 1 comp
    v_comp = np.full(len(DV_ct), -1, dtype=int)
    for k in range(3):
        v_comp[DF_nt[:, k]] = dpc
    used_v = np.where(v_comp >= 0)[0]
    kd = KDTree(len(used_v))
    for i_k, vi in enumerate(used_v):
        kd.insert(Vector(DV_ct[vi].tolist()), i_k)
    kd.balance()

    checked = 0
    fails = []
    for q in range(n_comp):
        q_idx = np.where(dpc == q)[0]
        if len(q_idx) == 0:
            continue
        # Primary bone of this loose piece
        vals, cnts = np.unique(DB_nt[q_idx], return_counts=True)
        bnm = dnames_in[int(vals[np.argmax(cnts)])]
        if is_wheel_or_track(bnm):
            continue
        lo, hi = c_lo[q], c_hi[q]
        diag = float(np.linalg.norm(hi - lo))
        if diag < 0.05:
            continue
        checked += 1

        # Stage A (exact upper bound): if any vertex of q is within 2.8 cm of a vertex from another component,
        # true surface distance d_lvl <= 2.8 cm <= d_arm + 3.0 cm -> guaranteed PASS!
        qv_idx = np.unique(DF_nt[q_idx])
        step = max(1, len(qv_idx) // 300)
        close_enough = False
        for vi in qv_idx[::step]:
            for (_, ik, dist) in kd.find_range(Vector(DV_ct[vi].tolist()), 0.028):
                if v_comp[used_v[ik]] != q:
                    close_enough = True
                    break
            if close_enough:
                break
        if close_enough:
            continue

        # Stage B: exact surface-to-surface gap in this level
        d_lvl = comp_gap_to_others(DV_ct, DF_nt, dpc, c_lo, c_hi, q)
        if d_lvl <= 0.030:
            continue

        # Stage C: map q to its Armory counterpart component(s) and compute Armory gap d_arm
        sample_v = DV_ct[qv_idx[::max(1, len(qv_idx) // 80)]]
        arm_votes = {}
        for p in sample_v.tolist():
            _, ik, _ = _arm_kd.find(Vector(p))
            ac = _arm_v_to_comp[int(_arm_u_idx[ik])]
            arm_votes[ac] = arm_votes.get(ac, 0) + 1
        # Use the smallest d_arm among matching Armory components (conservative: if q was part of a grounded piece, d_arm=0)
        top_ac = sorted(arm_votes.items(), key=lambda x: -x[1])[:3]
        d_arm = 9.0
        for ac, cnt in top_ac:
            if cnt < max(1, int(0.15 * len(sample_v))) and ac != top_ac[0][0]:
                continue
            if ac not in _arm_gap_cache:
                _arm_gap_cache[ac] = comp_gap_to_others(AV_ct, AF_nt, apc_nt, _arm_lo, _arm_hi, ac)
            d_arm = min(d_arm, _arm_gap_cache[ac])

        delta = d_lvl - d_arm
        if delta > 0.030:
            fails.append((q, bnm, len(q_idx), round(diag, 2), round(d_arm * 100.0, 2), round(d_lvl * 100.0, 2), round(delta * 100.0, 2), lo.round(2).tolist(), hi.round(2).tolist()))
    return checked, sorted(fails, key=lambda x: -x[6])

# Full Armory BVH (all bones) for exterior visibility raycast
full_arm_bvh = BVHTree.FromPolygons(AV.tolist(), AF.tolist())

# 18 deterministic exterior ray directions (horizontal ring + 35 deg up + 70 deg up + top)
RAY_DIRS = []
for elev_deg, n_az in ((5.0, 8), (35.0, 6), (70.0, 3), (89.0, 1)):
    el = math.radians(elev_deg)
    for k in range(n_az):
        az = 2.0 * math.pi * k / n_az + (0.3 if elev_deg > 10 else 0.0)
        RAY_DIRS.append(Vector((math.cos(el) * math.cos(az), math.sin(el), math.cos(el) * math.sin(az))).normalized())

def exterior_visibility(pts, fnormals, max_check=80):
    """Fraction of sampled points that have at least one unobstructed ray to the outside sky/horizon."""
    n = len(pts)
    step = max(1, n // max_check)
    sub_p = pts[::step][:max_check]
    sub_n = fnormals[::step][:max_check]
    vis = 0
    for p, nrm in zip(sub_p, sub_n):
        pv = Vector(p.tolist())
        nv = Vector(nrm.tolist())
        seen = False
        # Test both sides (+n and -n by 10 mm) in case face normal is inverted or single-sided
        for sign in (1.0, -1.0):
            orig = pv + nv * (0.010 * sign)
            for d in RAY_DIRS:
                if d.dot(nv * sign) < -0.15:
                    continue
                hit = full_arm_bvh.ray_cast(orig, d, 25.0)
                if hit[0] is None:
                    seen = True
                    break
            if seen:
                break
        if seen:
            vis += 1
    return vis / max(1, len(sub_p))

arm_bvh = {}
arm_plates = {}
arm_interior = {}
rng = np.random.default_rng(42)

for bname in ('body', 'turret_0'):
    if bname not in anames:
        continue
    bi = anames.index(bname)
    bf = AF[AL == bi]
    arm_bvh[bname] = BVHTree.FromPolygons(AV.tolist(), bf.tolist())
    plates = []
    interiors = []
    for q in np.unique(apc[AL == bi]):
        idx = np.where((apc == q) & (AL == bi))[0]
        if len(idx) == 0:
            continue
        tris = AV[AF[idx]]
        lo, hi = tris.reshape(-1, 3).min(0), tris.reshape(-1, 3).max(0)
        d = float((hi - lo).max())
        cross = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
        ar_vec = np.linalg.norm(cross, axis=1) / 2.0
        area = float(ar_vec.sum())
        if d < 0.25 or area < 0.08:
            continue
        fn = cross / np.maximum(np.linalg.norm(cross, axis=1, keepdims=True), 1e-12)
        nsamp = min(4000, max(300, int(area * 1200)))
        probs = ar_vec / max(area, 1e-12)
        ti = rng.choice(len(idx), size=nsamp, p=probs)
        u = rng.random(nsamp); v = rng.random(nsamp)
        flip = u + v > 1.0
        u[flip] = 1.0 - u[flip]; v[flip] = 1.0 - v[flip]
        pts = tris[ti, 0] + u[:, None] * (tris[ti, 1] - tris[ti, 0]) + v[:, None] * (tris[ti, 2] - tris[ti, 0])
        p_fn = fn[ti]
        vis_frac = exterior_visibility(pts, p_fn, max_check=80)
        cx = float((lo[0] + hi[0]) / 2.0)
        is_skirt = (bname == 'body' and abs(cx) > 1.25 and lo[1] < 1.55)
        rec = (int(q), len(idx), area, d, is_skirt, lo.round(2).tolist(), hi.round(2).tolist(), pts, vis_frac)
        if vis_frac < 0.02:
            interiors.append(rec)
        else:
            plates.append(rec)
    arm_plates[bname] = plates
    arm_interior[bname] = interiors

print(f"\n==================== TANK: {TANK} ====================")
for bname in ('body', 'turret_0'):
    if bname in arm_interior and arm_interior[bname]:
        print(f"  EXCLUDED INTERIOR ({bname}): {len(arm_interior[bname])} plate(s)")
        for q, ntri, area, d, is_skirt, lo, hi, _, vf in arm_interior[bname]:
            print(f"    INTERIOR pc={q} (arm_tris={ntri}, area={area:.2f}m2, vis={vf*100:.1f}%, box={lo}..{hi})")

all_pass = True
for lv in LVS:
    npz_p = os.path.join(O, f'lab_{lv}.npz')
    if not os.path.exists(npz_p):
        print(f"\n=== CHECK {TANK} {lv}: MISSING {npz_p} ===")
        continue
    D = np.load(npz_p)
    dnames = [str(x) for x in D['names']]
    DV, DF, DB = D['v'], D['f'], D['bone']
    ceil_n, ceil_fn = ceilings.get(lv, (None, None))
    ceil_str = f" | today_ceil={ceil_n} ({ceil_fn}) {'OK' if ceil_n and len(DF)<=ceil_n else ('OVER!' if ceil_n else '')}" if ceil_n else ""
    print(f"\n=== CHECK {TANK} {lv} (total tris={len(DF)}{ceil_str}) ===")
    lv_pass = True
    for bname in ('body', 'turret_0'):
        if bname not in arm_bvh or bname not in dnames:
            continue
        bi = dnames.index(bname)
        bf = DF[DB == bi]
        if len(bf) == 0:
            print(f"  {bname}: EMPTY -> FAIL")
            lv_pass = False
            continue
        new_bvh = BVHTree.FromPolygons(DV.tolist(), bf.tolist())
        min_cov = 100.0
        fails_cov = []
        skirt_min = 100.0
        for q, ntri, area, d, is_skirt, lo, hi, pts, vf in arm_plates[bname]:
            dists = np.array([(lambda r: 9.0 if r[3] is None else r[3])(new_bvh.find_nearest(p)) for p in pts.tolist()])
            cov = 100.0 * float((dists <= 0.020).mean())
            if cov < min_cov:
                min_cov = cov
            if is_skirt and cov < skirt_min:
                skirt_min = cov
            if cov < 97.0:
                fails_cov.append((q, ntri, round(area, 2), 'SKIRT' if is_skirt else 'PLATE', lo, hi, round(cov, 2), round(vf*100, 1)))

        uverts = DV[np.unique(bf)]
        cdists = np.array([(lambda r: 9.0 if r[3] is None else r[3])(arm_bvh[bname].find_nearest(p)) for p in uverts.tolist()])
        max_cd_cm = float(cdists.max()) * 100.0
        over_3cm = int((cdists > 0.030).sum())

        ok_cov = len(fails_cov) == 0
        ok_cor = max_cd_cm <= 3.0
        status = 'PASS' if (ok_cov and ok_cor) else 'FAIL'
        if status == 'FAIL':
            lv_pass = False
        print(f"  {bname:8s}: {len(arm_plates[bname]):3d} ext plates ({len(arm_interior[bname])} int excl) | min_cov={min_cov:6.2f}% (skirt_min={skirt_min:6.2f}%) | max_corner={max_cd_cm:5.2f} cm (>3cm: {over_3cm}) | {status}")
        for fc in sorted(fails_cov, key=lambda x: x[6])[:10]:
            print(f"    LOW COV: pc={fc[0]} ({fc[3]}, arm_tris={fc[1]}, area={fc[2]}m2, vis={fc[7]}%, box={fc[4]}..{fc[5]}) -> {fc[6]}%")
        if over_3cm:
            bad_i = np.argsort(-cdists)[:5]
            for j in bad_i:
                if cdists[j] > 0.030:
                    print(f"    FAR CORNER: {uverts[j].round(3).tolist()} dist={cdists[j]*100:.2f} cm")

    # Loose-piece contact check (#966): gap to nearest other piece vs Armory (> 3.0 cm wider = FAIL)
    n_ct, ct_fails = check_level_contacts(DV, DF, DB, dnames)
    ct_status = 'PASS' if len(ct_fails) == 0 else 'FAIL'
    if ct_status == 'FAIL':
        lv_pass = False
    print(f"  contact : {n_ct:3d} loose pieces checked | detached (>3cm wider): {len(ct_fails)} | {ct_status}")
    for q, bnm, ntri, diag, da, dl, dd, lo, hi in ct_fails:
        print(f"    DETACHED pc={q} (bone={bnm}, tris={ntri}, diag={diag:.2f}m, arm_gap={da:.2f}cm -> lvl_gap={dl:.2f}cm, +{dd:.2f}cm, box={lo}..{hi})")

    if not lv_pass:
        all_pass = False

# 4. Video memory of the battle sheets (BA Codex, 2 Jan 2027, Virgil V1168): what every level wears together, with the tank's own track sheet. A battle level made from the Armory model had kept the Armory's 100 MiB and no check saw it
import struct
def fat_mib(p):
    w, h, fmt, mips = struct.unpack('<4i', open(p, 'rb').read(20)[4:20]); b = {10: 8, 28: 8}.get(fmt, 16)
    return sum(((max(1, w >> k) + 3) // 4) * ((max(1, h >> k) + 3) // 4) * b for k in range(mips)) / 2**20
def png_mib(p): w, h = struct.unpack('>2i', open(p, 'rb').read(24)[16:24]); return w * h * 4 / 3 / 2**20
mem, missing, worn = 0., [], set()
for lv in ('l0', 'l1', 'l2'):
    q = os.path.join(O, f'lab_{lv}.npz')
    if os.path.exists(q): worn |= {os.path.splitext(str(x).split('_')[-1])[0] for x in np.load(q)['texn']}
stem = C.get('battle_sheets') or C['battle']
for x in sorted(worn):
    f = [os.path.join(IN_DIR, f'{stem}_{x}{e}.fat') for e in ('', '_n', '_mask')]
    if not os.path.exists(f[0]): missing.append(os.path.basename(f[0]))
    mem += sum(fat_mib(y) for y in f if os.path.exists(y))
trk = sum(png_mib(y) for y in (os.path.join(O, 'tex', f"{C['name']}_Track_{e}.png") for e in ('c', 'n', 'mask')) if os.path.exists(y)) if 'links' in C else 0.
lim = C.get('mem_max', 9.13); mem_ok = mem + trk <= lim and not missing and worn
all_pass = all_pass and mem_ok
print(f"\n=== MEMORY {TANK}: {len(worn)} sheet(s) of {stem} {mem:.2f} + own track {trk:.2f} = {mem + trk:.2f} MiB (limit {lim}){' MISSING ' + str(missing) if missing else ''} | {'PASS' if mem_ok else 'FAIL'}")
print(f"\nOVERALL {TANK} ({','.join(LVS)}): {'PASS' if all_pass else 'FAIL'}")
sys.exit(0 if all_pass else 1)
