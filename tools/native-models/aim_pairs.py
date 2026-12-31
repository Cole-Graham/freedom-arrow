"""Two parts that aim at each other cost the frame rate. BA Codex 31 Dec 2026, measured on dev.8 with 240 Warriors: 54.9 fps with two such pairs, 91.8 with them switched off, nothing else changed (Virgil V643, V648).
The pairs came with the body of the base game's M2A2 Bradley: the two halves of the rod at the TOW launcher (ATGM01, ATGM02) and at the sight (AntiAircraftSight01, 02), each with an AimConstraint on the other. Ours do not
have these rods.
aim-pairs.json: "off" = models whose pairs native_pack.py switches off, only while no piece of ours hangs on them (order in "asked"); "leave" = models that keep theirs, with the reason. perf_gate.py stops a model build on a
pair in any other model, so that the next borrowed body does not bring it back.

  aim_pairs.py FILE..    the pairs of these bundles"""
import json, sys
from pathlib import Path
LIST = json.loads(Path(__file__).with_name('aim-pairs.json').read_text())


def read(objs):
    want = ('GameObject', 'Transform', 'AimConstraint', 'MeshRenderer', 'SkinnedMeshRenderer', 'AssetBundle')
    return {i: o.read_typetree() for i, o in objs.items() if o.type.name in want}


def find(objs, T=None):
    """[(constraint, constraint, name, name)]: both switched on, each names the other's object as a source"""
    if not any(o.type.name == 'AimConstraint' for o in objs.values()): return []
    T = T or read(objs); at = {T[i]['m_GameObject']['m_PathID']: i for i in T if objs[i].type.name == 'Transform'}; aim = {}
    for i, t in T.items():
        if objs[i].type.name == 'AimConstraint' and t['m_Enabled']: aim[at[t['m_GameObject']['m_PathID']]] = (i, {s['sourceTransform']['m_PathID'] for s in t['m_Sources']})
    name = lambda k: T[T[k]['m_GameObject']['m_PathID']]['m_Name']
    return [(aim[a][0], aim[b][0], name(a), name(b)) for a in sorted(aim) for b in sorted(aim) if a < b and b in aim[a][1] and a in aim[b][1]]


def model(objs, T=None):
    """fa_usru2_ukwarrior, from the prefab in the bundle"""
    b = next(o for o in objs.values() if o.type.name == 'AssetBundle'); return (T or {b.path_id: b.read_typetree()})[b.path_id]['m_Container'][0][0].rsplit('/', 1)[-1].lower().removesuffix('.prefab')


def switch_off(objs, edits):
    """native_pack.transform: the pairs of a model on the "off" list; returns how many constraints"""
    if model(objs) not in LIST['off']: return 0
    T = read(objs); pairs = find(objs, T); ids = {i for p in pairs for i in p[:2]}; at = {T[i]['m_GameObject']['m_PathID']: i for i in T if objs[i].type.name == 'Transform'}
    def below(t):
        yield t
        for c in T[t]['m_Children']: yield from below(c['m_PathID'])
    joints = {x for i in ids for x in below(at[T[i]['m_GameObject']['m_PathID']])}; hang = []
    for i, t in T.items():
        if not objs[i].type.name.endswith('Renderer') or not t['m_Enabled']: continue
        if at[t['m_GameObject']['m_PathID']] in joints or any(b['m_PathID'] in joints for b in t.get('m_Bones', ())): hang.append(T[t['m_GameObject']['m_PathID']]['m_Name'])
    if hang: raise ValueError(f'{model(objs)}: a piece hangs on a part of an aim pair, it would stand still: {hang[:6]}')
    for i in ids: edits[i] = dict(T[i], m_Enabled=0)
    return len(ids)


if __name__ == '__main__':
    import UnityPy
    for f in sys.argv[1:]:
        o = {x.path_id: x for x in UnityPy.load(Path(f).read_bytes()).objects}; print(model(o), [p[2:] for p in find(o)] or 'none')
