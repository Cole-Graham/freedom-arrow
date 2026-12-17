"""Run with the source Models archive and UnityPy 1.25.4. No package or install is written."""
import argparse
import collections
import zipfile
from pathlib import Path

import UnityPy
import transport_batch as batch


def render_state(env):
    group = max((o.read() for o in env.objects if o.type.name == 'LODGroup'),
                key=lambda g: sum(len(l.renderers) for l in g.m_LODs))
    counts, sections, independent = [], collections.Counter(), {}
    for index, level in enumerate(group.m_LODs):
        counts.append(len(level.renderers))
        for entry in level.renderers:
            obj = entry.renderer.deref()
            r = obj.read()
            go = r.m_GameObject.deref().read()
            t = go.m_Component[0].component.deref().read()
            parent = t.m_Father.m_PathID
            filt, = (v.component.deref() for v in go.m_Component if v.component.deref().type.name == 'MeshFilter')
            mesh = filt.read().m_Mesh.deref()
            tree = mesh.read_typetree()
            if not go.m_Name.startswith('FAM_body_'):
                independent[index, obj.path_id] = (go.m_Name, parent, mesh.path_id, batch.digest(obj.get_raw_data()),
                                                    batch.digest(mesh.get_raw_data()))
                continue
            assert tree['m_IndexFormat'] == 1
            vd = tree['m_VertexData']
            stride = len(vd['m_DataSize']) // vd['m_VertexCount']
            ib = bytes(tree['m_IndexBuffer'])
            for sub, mat in zip(tree['m_SubMeshes'], r.m_Materials, strict=True):
                start, n = sub['firstVertex'], sub['vertexCount']
                assert start == sub['baseVertex']
                v = vd['m_DataSize'][start*stride:(start+n)*stride]
                i = ib[sub['firstByte']:sub['firstByte'] + sub['indexCount']*4]
                assert len(v) == n*stride and len(i) == sub['indexCount']*4
                sections[index, parent, mat.m_PathID, batch.digest(v), batch.digest(i)] += 1
    return counts, sections, independent


def check_panel(env):
    transforms = [o.read() for o in env.objects if o.type.name == 'Transform']
    for suffix in ('', '_L1', '_L2'):
        mast, = (t for t in transforms if t.m_GameObject.read().m_Name == 'FAM_body' + suffix)
        panel, = (t for t in transforms if t.m_GameObject.read().m_Name.endswith(
            '|@!bigantenna.001~-0.0160,4.0100,2.0890' + suffix))
        assert panel.m_Father.path_id == mast.m_Father.path_id
        assert panel.m_Father.read().m_GameObject.read().m_Name == 'body'
        assert panel.m_LocalPosition == mast.m_LocalPosition
        assert panel.m_LocalRotation == mast.m_LocalRotation
        assert panel.m_LocalScale == mast.m_LocalScale


def verify(assets):
    delta = batch.package_delta(assets, {}, [])
    updates = {name: data for name, data in delta.items() if name.endswith('.bundle')}
    assert len(delta) == len(updates) + 2
    for folder in ('PLA', 'PLA2'):
        prefix = f'UserData/FreedomArrow/Native/{folder}/'
        manifest = prefix + 'bundles.sha256'
        old = dict(line.split('  ', 1)[::-1] for line in assets.read(manifest).decode().splitlines())
        new = dict(line.split('  ', 1)[::-1] for line in delta[manifest].decode().splitlines())
        expected = {Path(k).name: batch.digest(v) for k, v in updates.items() if k.startswith(prefix)}
        assert old.keys() == new.keys() and new == old | expected
    assert len(updates) == len(batch.SEATS.keys() | batch.SHELL.keys() | {'cathq11'})
    assert not batch.build_delta(assets, updates, [])
    for path, data in updates.items():
        slug = Path(path).stem.split('_')[-1]
        old, new = UnityPy.load(assets.read(path)), UnityPy.load(data)
        if slug == 'cathq11':
            check_panel(new)
        before, parts, independent = render_state(old)
        after, new_parts, new_independent = render_state(new)
        assert parts == new_parts and independent == new_independent
        plan = batch.SHELL.get(slug, [(0,)]*len(before))
        assert after == [n-len(slots)+1 for n,slots in zip(before, plan, strict=True)]
        def seats(env):
            return sum('UnitSeatAnimation' in o.read_typetree() for o in env.objects if o.type.name == 'MonoBehaviour')
        assert seats(old) == batch.SEATS.get(slug, 0) and seats(new) == 0
        print(slug, before, after, 'unchanged non-shell renderers', len(independent), flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('models', type=Path)
    with zipfile.ZipFile(parser.parse_args().models) as assets:
        verify(assets)
