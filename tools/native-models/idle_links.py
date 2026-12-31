"""Links that move nothing cost the frame rate. A link here is a Unity constraint: it makes one part follow, aim at or turn with another, worked out every frame. Bodies of the base game bring them along for rods and pistons
that our models do not have. BA Codex 31 Dec 2026, dev.8, 240 of one vehicle (Virgil V643 to V651):
  Warrior 54.9 fps; the same with its four links on fixed points instead of on each other 60.5; the four switched off 91.8. So it is the link as such that costs, a pair that aims at each other a little more.
idle(): switched on, and nothing hangs on the part or below it: nothing drawn, no skin, no piece that FANative or FAModels mounts there at run time, no script that names it; and no link that is needed follows it.
idle-links.json: "off" = models whose PAIRS native_pack.py switches off (orders: V648, V651). "leave" = models that keep idle links, with their number and the reason. perf_gate.py stops a model build when a model has more
than its number, 0 for a model that is not named.
It can not see: a link that is switched on only at run time, or a part that the game looks up by name at run time.

  idle_links.py FILE..    the idle links of these bundles"""
import collections, json, re, struct, sys
from pathlib import Path
LIST = json.loads(Path(__file__).with_name('idle-links.json').read_text())
DUMB = {'AssetBundle', 'Mesh', 'Texture2D', 'Shader', 'Material', 'MeshFilter', 'AnimationClip', 'GameObject', 'Transform'}      # name parts without needing them in place


class Links:
    def __init__(self, objs):
        self.o = objs; self.t = {}; self.links = {}; self.idle = []
        if not any(o.type.name.endswith('Constraint') for o in objs.values()): return
        R = self.R; self.at = {R(i)['m_GameObject']['m_PathID']: i for i, o in objs.items() if o.type.name == 'Transform'}
        for i, o in objs.items():
            if o.type.name.endswith('Constraint'):
                d = R(i); t = self.at[d['m_GameObject']['m_PathID']]
                if d['m_Enabled'] and d.get('m_Active', d.get('m_IsContraintActive', True)) and self.on(t):
                    self.links[i] = (t, {s['sourceTransform']['m_PathID'] for s in d.get('m_Sources', [])} | {d.get('m_WorldUpObject', {}).get('m_PathID', 0)}, self.below(t))
        if not self.links: return
        used = self.used(); live = {i for i, l in self.links.items() if l[2] & used}
        while more := {i for i, l in self.links.items() if i not in live and any(l[2] & self.links[j][1] for j in live)}: live |= more
        self.idle = sorted(set(self.links) - live)

    def R(self, i):
        if i not in self.t: self.t[i] = self.o[i].read_typetree()
        return self.t[i]
    def name(self, t): return self.R(self.R(t)['m_GameObject']['m_PathID'])['m_Name']
    def on(self, t):
        while t:
            if not self.R(self.R(t)['m_GameObject']['m_PathID'])['m_IsActive']: return False
            t = self.R(t)['m_Father']['m_PathID']
        return True
    def below(self, t):
        s, todo = set(), [t]
        while todo: s.add(t := todo.pop()); todo += [c['m_PathID'] for c in self.R(t)['m_Children']]
        return s

    def used(self):
        """parts something needs in their place"""
        R = self.R; use = set(); byname = collections.defaultdict(set); mark = []
        for t in self.at.values(): byname[self.name(t)].add(t)
        for i, o in self.o.items():
            if o.type.name.endswith('Renderer'):
                d = R(i)
                if d.get('m_Enabled', 1): use.add(self.at[d['m_GameObject']['m_PathID']]); use |= {b['m_PathID'] for b in d.get('m_Bones', ())}
            elif o.type.name == 'GameObject' and R(i)['m_Name'].startswith('FAM_'):       # FAM_<joint>, FAM_FAG|path/joint|..|joint: hung on that joint at run time
                for x in re.split(r'[|;/]', re.sub(r'_L\d+$', '', R(i)['m_Name'][4:])): use |= {t for t in byname.get(x, ()) if t != self.at[i]}
        joints = set().union(*(l[2] for l in self.links.values())); ids = {struct.pack('<q', x): t for t in joints for x in (t, R(t)['m_GameObject']['m_PathID'])}
        for o in self.o.values():
            if o.type.name in DUMB or o.type.name.endswith(('Constraint', 'Renderer')): continue
            raw = o.get_raw_data(); use |= {t for k, t in ids.items() if k in raw}
        return use

    def pairs(self):
        """links of two parts that each name the other"""
        L = self.links; return sorted({i for i in L for j in L if i != j and L[j][0] in L[i][1] and L[i][0] in L[j][1]})
    def say(self, ids): return ', '.join(f"{self.name(self.links[i][0])} ({self.o[i].type.name.removesuffix('Constraint')})" for i in ids)


def model(objs):
    """fa_usru2_ukwarrior, from the prefab in the bundle"""
    b = next(o for o in objs.values() if o.type.name == 'AssetBundle').read_typetree(); return b['m_Container'][0][0].rsplit('/', 1)[-1].lower().removesuffix('.prefab')


def switch_off(objs, edits):
    """for native_pack: the pairs of a model on the "off" list; returns how many links"""
    if model(objs) not in LIST['off']: return 0
    L = Links(objs); ids = L.pairs()
    if need := sorted(set(ids) - set(L.idle)): raise ValueError(f'{model(objs)}: something hangs on a part of a pair, it would stand still: {L.say(need)}')
    for i in ids: edits[i] = dict(edits.get(i) or L.R(i), m_Enabled=0)
    return len(ids)


def problem(objs):
    """for perf_gate: what is wrong, or ''"""
    L = Links(objs); n = LIST['leave'].get(model(objs), {}).get('n', 0)
    return '' if len(L.idle) <= n else f'{len(L.idle)} links that move nothing (allowed {n}): {L.say(L.idle)}'


if __name__ == '__main__':
    import UnityPy
    for f in sys.argv[1:]:
        o = {x.path_id: x for x in UnityPy.load(Path(f).read_bytes()).objects}; L = Links(o); print(model(o), '| links', len(L.links), '| idle', len(L.idle), L.say(L.idle) or '-', '| in pairs', len(L.pairs()))
