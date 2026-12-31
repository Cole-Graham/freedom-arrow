"""Meshes of a native bundle whose triangles do not belong to their points (30 Dec 2026, set 0.2.196: the turret kits of the Scimitar and the Warrior had the points of the set before and the new triangles, Osama: "back of the scorpion
tank got messed up"). native_pack.transform asks for every bundle it gets; by hand: mesh_check.py DIR.. (needs UnityPy and numpy). Two signs: a triangle that names a point the mesh does not have, and, for skinned meshes (every kit
on a joint), triangles that do not face as the normals of their points do: 0.31 to 0.49 of them did in the torn kits, 0.9 and more do in whole ones."""
import sys, glob, os
def torn(env):
    import numpy as np
    from UnityPy.helpers.MeshHelper import MeshHandler
    out = []; objs = {o.path_id: o for o in env.objects}
    for o in env.objects:      # a piece of ours without a mesh: the hull armour of the Warrior was not there in sets 0.2.198 to 0.2.201 (30 Dec 2026)
        if o.type.name != 'MeshFilter': continue
        t = o.read_typetree(); g = objs.get(t['m_GameObject']['m_PathID'])
        if g is not None and not t['m_Mesh']['m_PathID'] and (n := g.read().m_Name).startswith(('FAM_', 'FAO_')): out.append(f'{n}: no mesh')
    for o in env.objects:
        if o.type.name != 'Mesh': continue
        m = o.read(); h = MeshHandler(m); h.process()
        if not h.m_Vertices: continue
        v = np.array(h.m_Vertices)[:, :3]; t = np.array([[i + (s.baseVertex or 0) for i in x] for s, l in zip(m.m_SubMeshes, h.get_triangles()) for x in l]).reshape(-1, 3)      # a part counts its points from its own first one: without this the EU soldier (two sheets) looked torn
        bad = int((t >= len(v)).any(1).sum()); t = t[(t < len(v)).all(1)]
        if h.m_BoneWeights and h.m_Normals and len(t):
            n = np.array(h.m_Normals)[:, :3]; g = np.cross(v[t[:, 1]]-v[t[:, 0]], v[t[:, 2]]-v[t[:, 0]]); l = np.linalg.norm(g, axis=1); k = l > 1e-9
            face = float((np.abs((g[k]/l[k][:, None]*n[t[k, 0]]).sum(1)) > .6).mean()) if k.any() else 1.
        else: face = 1.
        if bad or face < .7: out.append(f'{m.m_Name}: {bad} of {len(t)+bad} triangles name a point that is not there, {face:.0%} face as their normals do')
    return out
if __name__ == '__main__':
    import UnityPy
    n = 0
    for f in sorted(f for d in sys.argv[1:] for f in ([d] if os.path.isfile(d) else glob.glob(d+'/**/*.bundle', recursive=True))):
        n += 1
        for x in torn(UnityPy.load(f)): print('TORN', os.path.basename(f), x)
    print(n, 'bundles')
