"""Dev battle transport and HQ-11 visual fixes. Rebuild only from reviewed Models inputs, never from authoring files."""
import hashlib
import json
import struct
from pathlib import Path

# Exact leaf indices on the rigid shell per LOD. Bound to source hashes in transport_inputs.json.
# The ZBD-251's slot 0 contains running gear. The roof, glass and ring stay separate.
# Never infer eligibility from 'body' alone. Even anonymous material splits can contain tracks.
SHELL = {
    'catzbd251': ((1, 2, 3, 6), (1, 2, 3, 6), (1, 2, 5)),
    'mengshirecon': ((0, 1),) * 3,
    'csk1814x4': ((0, 1),) * 3,
}
# Closed passenger placeholders only. Exclude open riders and the shared ZSD-89A address.
SEATS = {
    'zbd05': 3, 'zsd05': 3, 'zbl191': 2, 'csk181transport': 5,
    'csk1814x4': 5, 'mengshirecon': 5,
    'zbd100transport': 2, 'zbd100transportaps': 2,
    'zbd100ch901transport': 2, 'zbd100ch901transportaps': 2,
}


def check(ok, reason):
    if not ok:
        raise ValueError('Transport batch: ' + reason)


def digest(blob):
    return hashlib.sha256(blob).hexdigest()


def remove_seats(objects, edits, removed, count):
    group, = (o.read() for o in objects.values() if o.type.name == 'GameObject'
              and o.read().m_Name == 'Seats')
    component, = group.m_Component
    root = component.component.deref()
    tr = root.read()
    check(len(tr.m_Children) == count, 'unexpected seat count')
    removed.update((root.path_id, tr.m_GameObject.m_PathID))
    for child in tr.m_Children:
        seat = child.deref().read()
        go = seat.m_GameObject.deref().read()
        transform, script = (item.component.deref() for item in go.m_Component)
        check(not seat.m_Children and seat.m_Father.m_PathID == root.path_id
              and transform.path_id == child.m_PathID and go.m_Name.startswith('Seat')
              and script.type.name == 'MonoBehaviour' and script.read_typetree()['UnitSeatAnimation'] == 2,
              'unreviewed seat layout')
        removed.update((child.m_PathID, seat.m_GameObject.m_PathID, script.path_id))
    parent = tr.m_Father.deref()
    tree = parent.read_typetree()
    tree['m_Children'].remove({'m_FileID': 0, 'm_PathID': root.path_id})
    edits[parent.path_id] = tree


def join_sections(meshes):
    # One submesh per material. Indices stay local to each original vertex block.
    parts = [o.read_typetree() for o in meshes]
    first = parts[0]
    vertices, indices, subs, levels = bytearray(), [], [], []
    for mesh in parts:
        vd = mesh['m_VertexData']
        n = vd['m_VertexCount']
        sub, = mesh['m_SubMeshes']
        lod, = mesh['m_MeshLodInfo']['m_SubMeshes']
        ib = mesh['m_IndexBuffer']
        check(mesh['m_IndexFormat'] == 1 and not mesh['m_StreamData']['size']
              and not mesh['m_MeshCompression'] and not mesh['m_BindPose']
              and vd['m_Channels'] == first['m_VertexData']['m_Channels']
              and len(vd['m_DataSize']) == 48*n and len(ib) == sub['indexCount']*4
              and sub['vertexCount'] == n and not any(sub[k] for k in
                  ('topology', 'firstByte', 'baseVertex', 'firstVertex'))
              and all(i < n for i, in struct.iter_unpack('<I', bytes(ib))), 'unexpected geometry')
        offset = len(vertices) // 48
        subs.append(dict(sub, firstByte=len(indices), baseVertex=offset, firstVertex=offset))
        indices.extend(ib)
        vertices.extend(vd['m_DataSize'])
        levels.append(lod)
    first['m_VertexData'].update(m_VertexCount=len(vertices)//48, m_DataSize=bytes(vertices))
    first['m_IndexBuffer'] = indices
    first['m_SubMeshes'] = subs
    first['m_MeshLodInfo']['m_SubMeshes'] = levels
    # Round to serialized float32 before the independent readback.
    def f32(x):
        return struct.unpack('<f', struct.pack('<f', x))[0]
    for axis in 'xyz':
        boxes = [p['localAABB'] for p in subs]
        low = min(b['m_Center'][axis] - b['m_Extent'][axis] for b in boxes)
        high = max(b['m_Center'][axis] + b['m_Extent'][axis] for b in boxes)
        center = f32((low+high)/2)
        first['m_LocalAABB']['m_Center'][axis] = center
        first['m_LocalAABB']['m_Extent'][axis] = f32(max(high-center, center-low)+1e-5)
    return first


def pack_shell(objects, edits, removed, plan):
    lod = max((o for o in objects.values() if o.type.name == 'LODGroup'),
              key=lambda o: sum(len(x.renderers) for x in o.read().m_LODs))
    tree = lod.read_typetree()
    dropped = set()
    for index, (level, slots) in enumerate(zip(tree['m_LODs'], plan, strict=True)):
        suffix = f'_L{index}' if index else ''
        expected = [f'FAM_body_{s}{suffix}' for s in slots]
        chosen = {}
        for entry in level['renderers']:
            r = objects[entry['renderer']['m_PathID']]
            go = r.read().m_GameObject.deref()
            if go.read().m_Name in expected:
                chosen[go.read().m_Name] = (r, go)
        check(list(chosen) == expected, 'unexpected shell layout')
        meshes, materials = [], []
        for name, (renderer, go) in chosen.items():
            child = go.read_typetree()
            components = [objects[c['component']['m_PathID']] for c in child['m_Component']]
            check([o.type.name for o in components] == ['Transform', 'MeshFilter', 'MeshRenderer']
                  and components[-1] == renderer and child['m_IsActive'], 'animated or inactive leaf')
            tr, filt, _ = components
            t = tr.read_typetree()
            parent = objects[t['m_Father']['m_PathID']]
            check(parent.read().m_GameObject.deref().read().m_Name == 'FAM_body'+suffix
                  and not t['m_Children'] and t['m_LocalRotation'] == dict(x=0, y=0, z=0, w=1)
                  and t['m_LocalPosition'] == dict(x=0, y=0, z=0)
                  and t['m_LocalScale'] == dict(x=1, y=1, z=1), 'non-rigid shell')
            data = renderer.read_typetree()
            material, = data['m_Materials']
            mat = objects[material['m_PathID']].read()
            check(mat.m_CustomRenderQueue == 2225 and data['m_Enabled'], 'special surface')
            state = {k:v for k,v in data.items() if k not in ('m_GameObject', 'm_Materials')}
            mesh = filt.read().m_Mesh.deref()
            if not meshes:
                anchor, target, settings, pivot = renderer, data, state, parent.path_id
            else:
                check(settings == state and parent.path_id == pivot, 'independent state or pivot')
                # Retain even the original material nodes and their transforms.
                child['m_Component'] = child['m_Component'][:1]
                edits[go.path_id] = child
                removed.update((renderer.path_id, filt.path_id, mesh.path_id))
                dropped.add(renderer.path_id)
            meshes.append(mesh)
            materials.append(material)
        target['m_Materials'] = materials
        edits[anchor.path_id] = target
        edits[meshes[0].path_id] = join_sections(meshes)
        level['renderers'] = [e for e in level['renderers'] if e['renderer']['m_PathID'] not in dropped]
    edits[lod.path_id] = tree
    owner, = (o for o in objects.values() if o.type.name == 'MonoBehaviour'
              and any(ref['m_PathID'] in dropped for ref in o.read_typetree().get('Renderers', [])))
    data = owner.read_typetree()
    refs = data['Renderers']
    data['Renderers'] = [ref for ref in refs if ref['m_PathID'] not in dropped]
    check(len(refs)-len(data['Renderers']) == len(dropped), 'incomplete renderer list')
    edits[owner.path_id] = data


def seat_hq11_panel(objects, edits):
    # HQ-11's @! marker specifies a hull-mounted panel. The three independent
    # graphics groups use the same model-space coordinates as the mast mesh.
    transforms = {i: o.read() for i, o in objects.items() if o.type.name == 'Transform'}
    names = {i: t.m_GameObject.read().m_Name for i, t in transforms.items()}
    body, = (i for i, name in names.items() if name == 'body')
    pitch, = (i for i, name in names.items() if name == 'weapon_0')
    edits[body] = objects[body].read_typetree()
    edits[pitch] = objects[pitch].read_typetree()
    for suffix in ('', '_L1', '_L2'):
        mast, = (i for i, name in names.items() if name == 'FAM_body' + suffix)
        panel, = (i for i, name in names.items() if name.startswith('FAM_FAG|')
                  and name.endswith('|@!bigantenna.001~-0.0160,4.0100,2.0890' + suffix))
        check(transforms[mast].m_Father.path_id == body and transforms[panel].m_Father.path_id == pitch,
              'unexpected HQ-11 mast or panel parent')
        ref = {'m_FileID': 0, 'm_PathID': panel}
        edits[pitch]['m_Children'].remove(ref)
        edits[body]['m_Children'].append(ref)
        pose = objects[mast].read_typetree()
        tree = objects[panel].read_typetree()
        for key in ('m_Father', 'm_LocalPosition', 'm_LocalRotation', 'm_LocalScale'):
            tree[key] = pose[key]
        edits[panel] = tree


def transform(blob, slug):
    import UnityPy
    check(UnityPy.__version__ == '1.25.4', 'use UnityPy 1.25.4')
    env = UnityPy.load(blob)
    objects = {o.path_id:o for o in env.objects}
    original = {i:digest(o.get_raw_data()) for i,o in objects.items()}
    removed, edits = set(), {}
    if slug == 'cathq11':
        seat_hq11_panel(objects, edits)
    if slug in SEATS:
        remove_seats(objects, edits, removed, SEATS[slug])
    if slug in SHELL:
        pack_shell(objects, edits, removed, SHELL[slug])
    bundle, = (o for o in objects.values() if o.type.name == 'AssetBundle')
    table = bundle.read_typetree()
    (key, record), = table['m_Container']
    refs = table['m_PreloadTable']
    check(key.endswith('_'+slug+'.prefab') and record['preloadIndex'] == 0
          and record['preloadSize'] == len(refs) and table['m_MainAsset']['preloadSize'] == 0,
          'unexpected asset index')
    table['m_PreloadTable'] = [p for p in refs if p['m_FileID'] or p['m_PathID'] not in removed]
    record['preloadSize'] = len(table['m_PreloadTable'])
    check(len(refs)-record['preloadSize'] == len(removed), 'unexpected preload links')
    edits[bundle.path_id] = table
    for i, tree in edits.items():
        objects[i].save_typetree(tree)
    for i in removed:
        del bundle.assets_file.objects[i]
    out = env.file.save(packer='original')
    verify = UnityPy.load(out)
    after = {o.path_id:o for o in verify.objects}
    check(set(after) == set(original)-removed, 'unexpected inventory')
    check(list(env.file.files) == list(verify.file.files), 'CAB changed')
    for path, entry in env.file.files.items():
        if path.endswith('.resS'):
            check(entry.bytes == verify.file.files[path].bytes, 'stream changed')
    patterns = [struct.pack('<q', i) for i in removed]
    for i, o in after.items():
        raw = o.get_raw_data()
        check(not any(p in raw for p in patterns), f'dangling reference in {i}')
        if i in edits:
            check(o.read_typetree() == edits[i], f'edit mismatch for {o.type.name} {i}')
        else:
            check(digest(raw) == original[i], f'unrelated change in {i}')
    return out


def build_delta(assets, override, drops, cache=None):
    """Use staged inputs on full model builds and the previous Models archive otherwise."""
    pins = json.loads(Path(__file__).with_name('transport_inputs.json').read_text())
    check(set(pins) == SHELL.keys() | SEATS.keys() | {'cathq11'}, 'incomplete transport list')
    result = {}
    for slug, (source, target) in pins.items():
        family = 'PLA' if slug == 'csk181transport' else 'PLA2'
        filename = f'fa_{family}_assets_fa_{family}_{slug}.bundle'.lower()
        name = f'UserData/FreedomArrow/Native/{family}/{filename}'
        check(name not in drops, 'cannot drop '+name)
        blob = override[name] if name in override else assets.read(name)
        if isinstance(blob, Path):
            blob = blob.read_bytes()
        actual = digest(blob)
        if actual == target:
            continue
        check(actual == source, 'model changed, review animation boundaries before packing '+name)
        # The deck can package with plain Python. A clean checkout can regenerate with UnityPy.
        cached = cache / (target + '.bundle') if cache else None
        candidate = cached.read_bytes() if cached and cached.is_file() else transform(blob, slug)
        check(digest(candidate) == target, 'unexpected output for '+name)
        result[name] = candidate
    return result


def package_delta(assets, override, drops, cache=None):
    """Keep the native sets' embedded SHA-256 lists in sync with battle-only edits."""
    changes = build_delta(assets, override, drops, cache)
    pins = json.loads(Path(__file__).with_name('transport_inputs.json').read_text())
    for path, blob in list(changes.items()):
        folder, filename = path.rsplit('/', 1)
        manifest = folder + '/bundles.sha256'
        check(manifest not in drops, 'missing ' + manifest)
        if manifest not in changes:
            data = override[manifest] if manifest in override else assets.read(manifest)
            changes[manifest] = data.read_bytes() if isinstance(data, Path) else data
        source, target = pins[Path(filename).stem.split('_')[-1]]
        old = f'{source}  {filename}'.encode()
        new = f'{target}  {filename}'.encode()
        lines = changes[manifest].splitlines()
        check(lines.count(old) == 1 and new not in lines and digest(blob) == target,
              'unexpected checksum entry for ' + path)
        changes[manifest] = changes[manifest].replace(old, new, 1)
    return changes
