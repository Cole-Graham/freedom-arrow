"""18 Dec 2026 (Lateralus: "Just one shot all of this, AND DO IT FOR ALL THE CHINESE MODELS ... close the rest of the performance gap").
Battle-bundle packing for native Chinese models, per detail level:
- the mesh pieces of one part (same parent, identity pose) become one renderer;
- the hull (FAM_body) and doors (FAA parts with an opening angle; Lateralus: "doors are never animated") become one renderer,
  as long as they share the holder's space;
- on the last level, wheels and rollers (FAA parts) join the hull too;
- surfaces with the same material inside a merged renderer become one draw (submesh);
- passenger seat placeholders (UnitSeatAnimation 2) are removed.
- (31 Dec 2026) pairs of parts that aim at each other are switched off in the models named in aim-pairs.json (aim_pairs.py);
- (18 Dec, far level) a 4th detail level: the whole last level baked into one opaque piece (add_far).
Transparent surfaces (render queue >= 2450) and different renderer settings are never mixed. A bundle that fails any check stays as it was."""
import hashlib, json, struct, sys, os, glob, collections, re
import UnityPy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import aim_pairs

class Skip(Exception): pass
def check(ok, why):
    if not ok: raise Skip(why)
def digest(b): return hashlib.sha256(b).hexdigest()
SUFFIX = re.compile(r'_L\d$')
def f32(x): return struct.unpack('<f', struct.pack('<f', x))[0]

def join(parts, mats):
    """parts: list of mesh typetrees (one submesh each), mats: matching material refs -> merged mesh + ordered unique materials"""
    first = parts[0]
    chan = first['m_VertexData']['m_Channels']
    vertices = bytearray(); spans = []   # (material key, absolute indices, aabb)
    for mesh, mat in zip(parts, mats):
        vd = mesh['m_VertexData']; n = vd['m_VertexCount']
        check(len(mesh['m_SubMeshes']) == 1 and len(mesh['m_MeshLodInfo']['m_SubMeshes']) == 1, 'multi-submesh leaf')
        sub = mesh['m_SubMeshes'][0]; ib = bytes(mesh['m_IndexBuffer'])
        check(mesh['m_IndexFormat'] == 1 and not mesh['m_StreamData']['size'] and not mesh['m_MeshCompression']
              and not mesh['m_BindPose'] and vd['m_Channels'] == chan and len(vd['m_DataSize']) == 48*n
              and len(ib) == sub['indexCount']*4 and sub['vertexCount'] == n
              and not any(sub[k] for k in ('topology', 'firstByte', 'baseVertex', 'firstVertex')), 'unexpected geometry')
        off = len(vertices)//48
        idx = [i+off for i, in struct.iter_unpack('<I', ib)]
        check(all(off <= i < off+n for i in idx), 'index range')
        vertices.extend(vd['m_DataSize'])
        spans.append(((mat['m_FileID'], mat['m_PathID']), idx, sub['localAABB']))
    order = []; bymat = collections.OrderedDict()
    for key, idx, box in spans:
        if key not in bymat: bymat[key] = ([], []); order.append(key)
        bymat[key][0].extend(idx); bymat[key][1].append(box)
    allidx, subs, lodsubs = [], [], []
    lod0 = first['m_MeshLodInfo']['m_SubMeshes'][0]
    for key in order:
        idx, boxes = bymat[key]
        lo, hi = min(idx), max(idx)
        box = {'m_Center': {}, 'm_Extent': {}}
        for a in 'xyz':
            l = min(b['m_Center'][a]-b['m_Extent'][a] for b in boxes); h = max(b['m_Center'][a]+b['m_Extent'][a] for b in boxes)
            c = f32((l+h)/2); box['m_Center'][a] = c; box['m_Extent'][a] = f32(max(h-c, c-l)+1e-5)
        subs.append(dict(first['m_SubMeshes'][0], firstByte=len(allidx)*4, indexCount=len(idx), baseVertex=0, firstVertex=lo,
                         vertexCount=hi-lo+1, localAABB=box))
        allidx.extend(idx); lodsubs.append(dict(lod0))
    first['m_VertexData'].update(m_VertexCount=len(vertices)//48, m_DataSize=bytes(vertices))
    first['m_IndexBuffer'] = list(struct.pack('<%dI' % len(allidx), *allidx))
    first['m_SubMeshes'] = subs
    first['m_MeshLodInfo']['m_SubMeshes'] = lodsubs
    for a in 'xyz':
        l = min(s['localAABB']['m_Center'][a]-s['localAABB']['m_Extent'][a] for s in subs)
        h = max(s['localAABB']['m_Center'][a]+s['localAABB']['m_Extent'][a] for s in subs)
        c = f32((l+h)/2); first['m_LocalAABB']['m_Center'][a] = c; first['m_LocalAABB']['m_Extent'][a] = f32(max(h-c, c-l)+1e-5)
    return first, [{'m_FileID': f, 'm_PathID': k} for f, k in order]

IDENT_P = dict(x=0, y=0, z=0); IDENT_R = dict(x=0, y=0, z=0, w=1); IDENT_S = dict(x=1, y=1, z=1)
def ident(t): return t['m_LocalPosition'] == IDENT_P and t['m_LocalRotation'] == IDENT_R and t['m_LocalScale'] == IDENT_S

def main_lod(objects, groups):
    """the model's own detail levels: the group with most pieces; between equals (one piece each, the wreck of the M113A3 stand-in) the one with our FAM_ pieces"""
    def ours(o):
        r = [objects.get(e.renderer.m_PathID) for x in o.read().m_LODs for e in x.renderers]
        return any(q is not None and q.type.name == 'MeshRenderer' and objects[q.read_typetree()['m_GameObject']['m_PathID']].read().m_Name.startswith('FAM_') for q in r)
    if any(objects[o.read_typetree()['m_GameObject']['m_PathID']].read().m_Name.startswith('FAO_') for o in groups): groups = [o for o in groups if ours(o)] or groups   # an armour part can have more pieces than the body it sits on (M60A3 TTS, 30 Dec 2026)
    n = [sum(len(x.renderers) for x in o.read().m_LODs) for o in groups]; top = [o for o, k in zip(groups, n) if k == max(n)]
    return next((o for o in top if ours(o)), top[0])

def queue(objects, ref, opaque):
    """render queue of a material. A shared one (29 Dec 2026: weapon stations share the vehicle's battle sheet, so its material has a bundle of its own) is known by the
    caller: OPAQUE holds the path ids it read there and found opaque, or (path id: queue) of all shared materials (30 Dec 2026: a turret file of our own shares
    the glass and cut-out sheets of its hull too)"""
    if ref['m_FileID']: check(ref['m_PathID'] in opaque, 'external material'); return opaque[ref['m_PathID']] if isinstance(opaque, dict) else 2000
    return objects[ref['m_PathID']].read().m_CustomRenderQueue

def pack(objects, edits, removed, stats, opaque=()):
    lodgs = [o for o in objects.values() if o.type.name == 'LODGroup']
    check(lodgs, 'no LODGroup')
    lod = main_lod(objects, lodgs)
    tree = lod.read_typetree(); nlev = len(tree['m_LODs'])
    dropped = set()
    for li, level in enumerate(tree['m_LODs']):
        groups = collections.OrderedDict()
        for e in level['renderers']:
            rid = e['renderer']['m_PathID']; r = objects.get(rid)
            if r is None or r.type.name != 'MeshRenderer': continue
            data = r.read_typetree(); go = objects[data['m_GameObject']['m_PathID']]; gt = go.read_typetree()
            comps = [objects[c['component']['m_PathID']] for c in gt['m_Component']]
            if [o.type.name for o in comps] != ['Transform', 'MeshFilter', 'MeshRenderer'] or not gt['m_IsActive'] or not data['m_Enabled']: continue
            if len(data['m_Materials']) != 1: continue
            tr = comps[0].read_typetree()
            if not ident(tr) or tr['m_Children']: continue
            part = objects[tr['m_Father']['m_PathID']]; pt = part.read_typetree()
            pname = objects[pt['m_GameObject']['m_PathID']].read().m_Name
            if not pname.startswith('FAM_'): continue
            base = SUFFIX.sub('', pname[4:])
            transparent = queue(objects, data['m_Materials'][0], opaque) >= 2450
            holder = objects[pt['m_Father']['m_PathID']].read().m_GameObject.read().m_Name if pt['m_Father']['m_PathID'] else ''
            hull_space = holder.startswith('FAM_holder') and ident(pt)
            fields = base.split('|')
            hullish = base == 'body' or (fields[0] == 'FAA' and len(fields) == 4) or (li == nlev-1 and nlev >= 3 and fields[0] == 'FAA')
            state = json.dumps({k: v for k, v in data.items() if k not in ('m_GameObject', 'm_Materials')}, sort_keys=True)
            key = ('hull' if hullish and hull_space else part.path_id, transparent, state)
            mesh = objects[comps[1].read_typetree()['m_Mesh']['m_PathID']]
            groups.setdefault(key, []).append(dict(r=r, data=data, go=go, gt=gt, comps=comps, mesh=mesh, mat=data['m_Materials'][0], base=base))
        for key, leaves in groups.items():
            if len(leaves) < 2: continue
            if key[0] == 'hull':   # anchor on the body part so the merged mesh rides the body bone
                leaves.sort(key=lambda L: L['base'] != 'body')
            anchor = leaves[0]
            meshes = [L['mesh'].read_typetree() for L in leaves]
            merged, mats = join(meshes, [L['mat'] for L in leaves])
            edits[anchor['mesh'].path_id] = merged
            target = anchor['data']; target['m_Materials'] = mats; edits[anchor['r'].path_id] = target
            for L in leaves[1:]:
                child = L['gt']; child['m_Component'] = child['m_Component'][:1]; edits[L['go'].path_id] = child
                removed.update((L['r'].path_id, L['comps'][1].path_id, L['mesh'].path_id)); dropped.add(L['r'].path_id)
            stats['merged'] += len(leaves)-1
        level['renderers'] = [e for e in level['renderers'] if e['renderer']['m_PathID'] not in dropped]
    if not dropped: return
    edits[lod.path_id] = tree
    pats = {struct.pack('<q', i) for i in dropped}
    for o in objects.values():
        if o.path_id in edits or o.path_id in removed or o.type.name != 'MonoBehaviour': continue
        raw = o.get_raw_data()
        if not any(p in raw for p in pats): continue
        d = o.read_typetree()
        def strip(x):
            if isinstance(x, list): return [strip(v) for v in x if not (isinstance(v, dict) and v.get('m_PathID') in dropped and v.get('m_FileID') == 0)]
            if isinstance(x, dict): return {k: strip(v) for k, v in x.items()}
            return x
        edits[o.path_id] = strip(d)

def remove_seats(objects, edits, removed, stats):
    for o in list(objects.values()):
        if o.type.name != 'GameObject' or o.read().m_Name != 'Seats' or o.path_id in removed: continue
        g = o.read(); comp, = g.m_Component; root = comp.component.deref(); tr = root.read()
        ids = {root.path_id, o.path_id}
        for child in tr.m_Children:
            seat = child.deref().read(); go = seat.m_GameObject.deref().read()
            parts = [c.component.deref() for c in go.m_Component]
            check(not seat.m_Children and len(parts) == 2 and parts[1].type.name == 'MonoBehaviour'
                  and parts[1].read_typetree().get('UnitSeatAnimation') == 2, 'unreviewed seat layout')
            ids.update((child.m_PathID, seat.m_GameObject.m_PathID, parts[1].path_id))
        parent = tr.m_Father.deref(); pt = edits.get(parent.path_id) or parent.read_typetree()
        pt['m_Children'].remove({'m_FileID': 0, 'm_PathID': root.path_id}); edits[parent.path_id] = pt
        removed.update(ids); stats['seats'] += len(tr.m_Children)


# ---------- far level (Lateralus 18 Dec, "go for 1 and 2") ----------
# Census 18 Dec (work/fps-1214/phase3/census): on the game's far level a vanilla vehicle draws 1 piece, ours 5-26 (PLZ-07B 26, PLZ-05 22,
# ZBD-05 5), because our models have 3 levels and FAModels 0.3.61 holds the last one at levels 3-4. This adds a 4th level: every opaque
# piece of the last level baked into one mesh in the space of the model's 'root' bone (turret and gun fixed, as on vanilla far levels),
# one renderer, one submesh per material. With 4 levels the game uses it at level 3 and draws nothing beyond, like vanilla.
def qmat(q):
    x, y, z, w = q['x'], q['y'], q['z'], q['w']
    return [[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]]
def trs(t):
    r = qmat(t['m_LocalRotation']); s = t['m_LocalScale']; p = t['m_LocalPosition']
    return [[r[i][0]*s['x'], r[i][1]*s['y'], r[i][2]*s['z'], p['xyz'[i]]] for i in range(3)]
def mul(a, b):   # 3x4 affine
    return [[sum(a[i][k]*b[k][j] for k in range(3)) + (a[i][3] if j == 3 else 0) for j in range(4)] for i in range(3)]
def inv3(m):
    a, b, c = m[0][:3]; d, e, f = m[1][:3]; g, h, i = m[2][:3]
    det = a*(e*i-f*h) - b*(d*i-f*g) + c*(d*h-e*g); check(abs(det) > 1e-12, 'singular transform')
    return [[(e*i-f*h)/det, (c*h-b*i)/det, (b*f-c*e)/det], [(f*g-d*i)/det, (a*i-c*g)/det, (c*d-a*f)/det], [(d*h-e*g)/det, (b*g-a*h)/det, (a*e-b*d)/det]], det
LAYOUT = [(0, 0, 0, 3), (0, 12, 0, 3), (0, 24, 0, 4), (0, 0, 0, 0), (0, 40, 0, 2)] + [(0, 0, 0, 0)]*9

def add_far(objects, edits, removed, new, stats, assets_file, opaque=()):
    lod = main_lod(objects, [o for o in objects.values() if o.type.name == 'LODGroup'])
    tree = edits.get(lod.path_id) or lod.read_typetree()
    check(len(tree['m_LODs']) == 3, 'not 3 levels')
    def cur(o): return edits.get(o.path_id) or o.read_typetree()
    def name(t): return objects[t['m_GameObject']['m_PathID']].read().m_Name
    pieces = []; root_tr = None; template = None
    for e in tree['m_LODs'][-1]['renderers']:
        r = objects.get(e['renderer']['m_PathID'])
        if r is None or r.type.name != 'MeshRenderer' or r.path_id in removed: continue
        data = cur(r); go = objects[data['m_GameObject']['m_PathID']]; gt = cur(go)
        if not gt['m_IsActive'] or not data['m_Enabled']: continue
        comps = {objects[c['component']['m_PathID']].type.name: objects[c['component']['m_PathID']] for c in gt['m_Component']}
        mp = cur(comps['MeshFilter'])['m_Mesh']; check(not mp['m_FileID'] and mp['m_PathID'] in objects, 'external mesh')
        mesh = cur(objects[mp['m_PathID']])
        mats = data['m_Materials']; check(len(mats) == len(mesh['m_SubMeshes']), 'material count')
        # leaf -> 'root' bone
        t = comps['Transform']; m = trs(cur(t))
        while True:
            father = cur(t)['m_Father']['m_PathID']; check(father, 'no root bone')
            t = objects[father]
            if name(cur(t)) == 'root' or not cur(t)['m_Father']['m_PathID']: break   # M113A3 stand-in: no 'root' bone, the model hangs on the prefab itself
            m = mul(trs(cur(t)), m)
        check(root_tr in (None, t.path_id), 'two root bones'); root_tr = t.path_id
        for si, (sub, mat) in enumerate(zip(mesh['m_SubMeshes'], mats)):
            q = queue(objects, mat, opaque)
            if q >= 2450: stats['far_transparent'] += 1; continue
            pieces.append((m, mesh, sub, (mat['m_FileID'], mat['m_PathID'])))
        if template is None or name(cur(comps['Transform'])).startswith('FAM_body'): template = (go, comps, r, mesh)
    check(pieces and template, 'nothing opaque on the last level')
    vertices = bytearray(); bymat = collections.OrderedDict(); vcache = {}
    for m, mesh, sub, matid in pieces:
        vd = mesh['m_VertexData']
        check([(c['stream'], c['offset'], c['format'], c['dimension']) for c in vd['m_Channels']] == LAYOUT and not mesh['m_StreamData']['size']
              and not mesh['m_MeshCompression'] and not mesh['m_BindPose'] and sub['topology'] == 0, 'unexpected mesh layout')
        n = vd['m_VertexCount']; raw = bytes(vd['m_DataSize']); check(len(raw) == 48*n, 'vertex size')
        key = id(mesh)
        if key not in vcache:
            r3, det = inv3(m); nm = [[r3[j][i] for j in range(3)] for i in range(3)]   # inverse transpose for normals
            off = len(vertices)//48; out = bytearray(raw)
            for v in range(n):
                px, py, pz, nx, ny, nz, tx, ty, tz, tw, u, w2 = struct.unpack_from('<12f', raw, 48*v)
                P = [m[i][0]*px + m[i][1]*py + m[i][2]*pz + m[i][3] for i in range(3)]
                N = [nm[i][0]*nx + nm[i][1]*ny + nm[i][2]*nz for i in range(3)]; L = sum(c*c for c in N) ** 0.5 or 1; N = [c/L for c in N]
                T = [m[i][0]*tx + m[i][1]*ty + m[i][2]*tz for i in range(3)]; L = sum(c*c for c in T) ** 0.5 or 1; T = [c/L for c in T]
                struct.pack_into('<12f', out, 48*v, *P, *N, *T, tw if det > 0 else -tw, u, w2)
            vertices.extend(out); vcache[key] = off
        off = vcache[key]
        ib = bytes(mesh['m_IndexBuffer']); size = 4 if mesh['m_IndexFormat'] == 1 else 2
        cnt = sub['indexCount']; start = sub['firstByte']
        idx = struct.unpack_from('<%d%s' % (cnt, 'I' if size == 4 else 'H'), ib, start)
        bymat.setdefault(matid, []).extend(i + sub['baseVertex'] + off for i in idx)
    total = len(vertices)//48; check(total and all(0 <= i < total for v in bymat.values() for i in v), 'index range')
    go0, comps0, r0, mesh0 = template
    import copy
    merged = copy.deepcopy(mesh0); merged['m_Name'] = 'FAM_far_L3'
    allidx, subs = [], []
    for matid, idx in bymat.items():
        lo, hi = min(idx), max(idx)
        pts = [struct.unpack_from('<3f', vertices, 48*i) for i in range(lo, hi+1)]
        box = {'m_Center': {}, 'm_Extent': {}}
        for k, a in enumerate('xyz'):
            l = min(p[k] for p in pts); h = max(p[k] for p in pts); c = f32((l+h)/2)
            box['m_Center'][a] = c; box['m_Extent'][a] = f32(max(h-c, c-l)+1e-5)
        subs.append(dict(mesh0['m_SubMeshes'][0], firstByte=len(allidx)*4, indexCount=len(idx), topology=0, baseVertex=0, firstVertex=lo,
                         vertexCount=hi-lo+1, localAABB=box))
        allidx.extend(idx)
    merged['m_VertexData'].update(m_VertexCount=total, m_DataSize=bytes(vertices))
    merged['m_IndexFormat'] = 1; merged['m_IndexBuffer'] = list(struct.pack('<%dI' % len(allidx), *allidx))
    merged['m_SubMeshes'] = subs; merged['m_MeshLodInfo']['m_SubMeshes'] = [dict(mesh0['m_MeshLodInfo']['m_SubMeshes'][0]) for _ in subs]
    for a in 'xyz':
        l = min(s['localAABB']['m_Center'][a]-s['localAABB']['m_Extent'][a] for s in subs)
        h = max(s['localAABB']['m_Center'][a]+s['localAABB']['m_Extent'][a] for s in subs)
        c = f32((l+h)/2); merged['m_LocalAABB']['m_Center'][a] = c; merged['m_LocalAABB']['m_Extent'][a] = f32(max(h-c, c-l)+1e-5)
    # new objects: GameObject, Transform, MeshFilter, MeshRenderer, Mesh (copies of the hull's, re-pointed)
    base = max(max(objects), max(new) if new else 0) + 1
    ids = dict(go=base, tr=base+1, mf=base+2, mr=base+3, mesh=base+4)
    P = lambda i: {'m_FileID': 0, 'm_PathID': i}
    gt = copy.deepcopy(cur(go0)); gt['m_Name'] = 'FAM_far_L3'; gt['m_IsActive'] = True
    gt['m_Component'] = [{'component': P(ids['tr'])}, {'component': P(ids['mf'])}, {'component': P(ids['mr'])}]
    tt = copy.deepcopy(cur(comps0['Transform'])); tt.update(m_GameObject=P(ids['go']), m_Father=P(root_tr), m_Children=[],
        m_LocalPosition=dict(IDENT_P), m_LocalRotation=dict(IDENT_R), m_LocalScale=dict(IDENT_S))
    ft = copy.deepcopy(cur(comps0['MeshFilter'])); ft.update(m_GameObject=P(ids['go']), m_Mesh=P(ids['mesh']))
    rt = copy.deepcopy(cur(r0)); rt.update(m_GameObject=P(ids['go']), m_Materials=[{'m_FileID': f, 'm_PathID': k} for f, k in bymat])
    if 'm_StaticBatchInfo' in rt: rt['m_StaticBatchInfo'] = {'firstSubMesh': 0, 'subMeshCount': 0}
    for key, src, t in (('go', go0, gt), ('tr', comps0['Transform'], tt), ('mf', comps0['MeshFilter'], ft), ('mr', r0, rt), ('mesh', objects[cur(comps0['MeshFilter'])['m_Mesh']['m_PathID']], merged)):
        o = copy.copy(src); o.path_id = ids[key]; o.data = None; assets_file.objects[ids[key]] = o; new[ids[key]] = (o, t)
    rtree = cur(objects[root_tr]); rtree['m_Children'].append(P(ids['tr'])); edits[root_tr] = rtree
    last = tree['m_LODs'][-1]; lvl = copy.deepcopy(last)
    lvl['screenRelativeHeight'] = f32(last['screenRelativeHeight'] * 0.4); lvl['renderers'] = [{'renderer': P(ids['mr'])}]
    tree['m_LODs'].append(lvl); edits[lod.path_id] = tree
    # the unit's renderer list (fog of war, paint, effects use it like every other piece)
    pat = struct.pack('<q', r0.path_id); listed = 0
    for o in objects.values():
        if o.type.name != 'MonoBehaviour' or o.path_id in removed: continue
        if o.path_id not in edits and pat not in o.get_raw_data(): continue
        d = cur(o)
        if isinstance(d.get('Renderers'), list) and P(r0.path_id) in d['Renderers']:
            d['Renderers'].append(P(ids['mr'])); edits[o.path_id] = d; listed += 1
    stats['far_pieces'] += len(pieces); stats['far_materials'] += len(bymat); stats['far_listed'] += listed; stats['far'] += 1
    return ids

def transform(blob, far=True, opaque=()):
    env = UnityPy.load(blob); objects = {o.path_id: o for o in env.objects}
    from mesh_check import torn
    if bad := torn(env): raise ValueError('TORN MESHES, build this set again: ' + '; '.join(bad)[:900])      # not Skip: nothing of it may ship
    original = {i: digest(o.get_raw_data()) for i, o in objects.items()}
    removed, edits, new = set(), {}, {}; stats = collections.Counter()
    remove_seats(objects, edits, removed, stats)
    pack(objects, edits, removed, stats, opaque)
    bundle, = (o for o in objects.values() if o.type.name == 'AssetBundle')
    if far:
        trial = dict(edits)
        try: add_far(objects, trial, removed, new, stats, bundle.assets_file, opaque); edits = trial
        except Skip as e:
            for i in new: bundle.assets_file.objects.pop(i, None)
            new.clear(); stats['far_skipped'] += 1; stats['far_why:' + str(e)] += 1
    stats['aim_off'] += aim_pairs.switch_off(objects, edits)
    if not edits: return None, stats
    table = bundle.read_typetree(); (key, record), = table['m_Container']; refs = table['m_PreloadTable']
    check(record['preloadIndex'] == 0 and record['preloadSize'] == len(refs), 'unexpected asset index')
    table['m_PreloadTable'] = [p for p in refs if p['m_FileID'] or p['m_PathID'] not in removed] + [{'m_FileID': 0, 'm_PathID': i} for i in sorted(new)]
    record['preloadSize'] = len(table['m_PreloadTable']); edits[bundle.path_id] = table
    for i, tree in edits.items(): objects[i].save_typetree(tree)
    for i, (o, tree) in new.items(): o.save_typetree(tree)
    for i in removed: del bundle.assets_file.objects[i]
    out = env.file.save(packer='original')
    verify = UnityPy.load(out); after = {o.path_id: o for o in verify.objects}
    check(set(after) == (set(original)-removed) | set(new), 'unexpected inventory')
    pats = [struct.pack('<q', i) for i in removed]
    for i, o in after.items():
        raw = o.get_raw_data()
        if i in new:
            check(o.type.name == new[i][0].type.name and o.read_typetree() == new[i][1], f'new object mismatch {i}')
        elif i in edits:
            check(o.read_typetree() == edits[i], f'edit mismatch {o.type.name} {i}')
        else:
            check(digest(raw) == original[i], f'unrelated change {i}')
        # removed ids must not be referenced anywhere (8-byte PathID pattern; meshes/vertex blobs excluded)
        if o.type.name not in ('Mesh', 'Texture2D', 'Shader') and any(p in raw for p in pats):
            raise Skip(f'dangling reference in {o.type.name} {i}')
    return out, stats

if __name__ == '__main__':
    src, dst = sys.argv[1], sys.argv[2]; os.makedirs(dst, exist_ok=True)
    report = {}
    for path in sorted(glob.glob(src+'/UserData/FreedomArrow/Native/PLA*/*.bundle')):
        name = os.path.relpath(path, src); blob = open(path, 'rb').read()
        try:
            out, stats = transform(blob)
        except Skip as e:
            report[name] = {'skipped': str(e)}; print('SKIP', name, e, flush=True); continue
        except Exception as e:
            report[name] = {'error': repr(e)[:300]}; print('ERROR', name, repr(e)[:200], flush=True); continue
        if out is None: report[name] = {'unchanged': True}; continue
        h = digest(out); open(os.path.join(dst, h+'.bundle'), 'wb').write(out)
        report[name] = dict(source=digest(blob), target=h, **stats); print('OK', name, dict(stats), flush=True)
    json.dump(report, open(os.path.join(dst, 'report.json'), 'w'), indent=1)


# ---------- packaging (package.py, model builds) ----------
def package_delta(assets, override, drops, cache, release=False):
    """Swap every pinned native bundle for its packed copy (pack_inputs.json: name -> [source sha256, target sha256, earlier packed sha256...]) and keep the
    sets' bundles.sha256 lists in step. A bundle whose current file is neither source nor target fails the build: re-run the packer."""
    from pathlib import Path
    pins = json.loads(Path(__file__).with_name('pack_inputs.json').read_text())
    if release:
        # 0.9.15-rc.1, the first release build with packing: a release set has no ROC and no dev-only units, and Unity wrote the animation controller of
        # two of its units (MaxxPro, Type 89 FV) in another order than in the dev set, so those have their own packed copies
        have = set(override) | set(assets.namelist())
        pins = {n: p for n, p in pins.items() if n in have and n not in drops}
        pins.update(json.loads(Path(__file__).with_name('pack_inputs_release.json').read_text()))
    changes = {}
    for name, (source, target, *earlier) in pins.items():
        if name in drops: raise ValueError('native pack: cannot drop ' + name)
        blob = override[name] if name in override else assets.read(name)
        if isinstance(blob, Path): blob = blob.read_bytes()
        actual = digest(blob)
        if actual == target: continue
        # earlier: packed copies of the same source shipped by earlier builds (dev.13 had no far level), replaced like the source
        if actual != source and actual not in earlier: raise ValueError('native pack: model changed, re-run tools/native-models/native_pack.py for ' + name)
        source = actual
        packed = (Path(cache) / (target + '.bundle')).read_bytes()
        if digest(packed) != target: raise ValueError('native pack: bad cache file for ' + name)
        changes[name] = packed
        folder, filename = name.rsplit('/', 1)
        manifest = folder + '/bundles.sha256'
        if manifest not in changes:
            data = override[manifest] if manifest in override else assets.read(manifest)
            changes[manifest] = data.read_bytes() if isinstance(data, Path) else data
        old, new = f'{source}  {filename}'.encode(), f'{target}  {filename}'.encode()
        lines = changes[manifest].splitlines()
        if lines.count(old) != 1 or new in lines: raise ValueError('native pack: unexpected checksum entry for ' + name)
        changes[manifest] = changes[manifest].replace(old, new, 1)
    return changes
