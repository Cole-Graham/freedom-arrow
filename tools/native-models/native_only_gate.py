"""Native-only gate: no new non-native models, integration or animations.

Lateralus, 19 Dec 2026 22:0x PST (thread Lateralus2): "we have a rule that no new units or models are allowed to be added via FAModels
but also don't let people add back animations non-natively and don't let anyone (even Osama) start adding back FAModels-style
integration within FANative, including non-native animations. The only allowed type of non-native animations are the ones that I
explicitly said are allowed (turrets rotating, fire fx and fx offsets, and helicopter rotor blades). Going forward our goal is proper
native implementation for all modeling and fx and animations, and for animations that means NATIVE UNITY animations."
Same thread, minutes later: "these are only allowed temporarily just to have the most basic animations... this should not be considered
a permanent solution to their implementation." So the three allowed kinds are a stopgap; each is to be replaced by a native Unity animation.

package.py runs check() at the start of every build. It stops the build when:
1. Script-animation files changed or were added. Every file under tools/unit-animations (the pivots DLL and its source, the rig recipe
   and kits, the companion DLL) must match its sha256 in native-only-frozen.json. A deleted file is fine: removing is always allowed.
2. The companion DLL FA099bAnimationFix (wheel roll, muzzle flashes, tracers) is no longer held (anim_hook.FIX_DLL_HELD).
3. FANative or FAModels grew FAModels-style code. For mod/native-loader and mod/experimental-model-loader the gate counts, with
   comments removed: code that moves or turns model parts, code that makes objects or meshes at runtime, FAModels file names, per-frame
   callbacks and Harmony patches. No count may go above its recorded cap. A count that went down prints a note: lower the cap.

Native Unity animations are not checked here: they are part of the prefabs in the native sets (tools/native-models, Unity project).

A change that the rule allows (one of the three allowed kinds, a removal, a far-level skip, a fix) is recorded with
    python tools/native-models/native_only_gate.py --repin --approved-by <link to Lateralus's message>
which rewrites the hashes and caps and adds the link to "approvals". Only Lateralus approves; the unit list for FAModels itself is
tools/native-models/famodels-frozen.json (native_hook.model_step).
"""
import hashlib, json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FROZEN = Path(__file__).with_name('native-only-frozen.json')
ANIM = 'tools/unit-animations'
ANIM_SKIP_DIRS = {'QA', '__pycache__', 'bin', 'obj'}
ANIM_SKIP_FILES = {f'{ANIM}/anim_hook.py'}   # the build step itself: its reject lists change often; its FIX_DLL_HELD switch is check 2
CODE = ('mod/native-loader', 'mod/experimental-model-loader')
PATTERNS = {
    'moves_model_parts': r'\.(localPosition|localRotation|localEulerAngles|localScale|position|rotation|eulerAngles)\s*=(?!=)'
                         r'|\.(Rotate|Translate|RotateAround|SetPositionAndRotation|SetLocalPositionAndRotation|LookAt)\(',
    'makes_objects_or_meshes': r'new\s+(?:[\w.]+\.)?(?:Mesh|GameObject)\(|AddComponent<|Instantiate\(',
    'famodels_files': r'\.fam\b|\.fat\b|models\.json|mat\.json|UserData/FAModels',
    'per_frame_callbacks': r'override\s+void\s+On(Update|LateUpdate|FixedUpdate)\b',
    'harmony_patches': r'\.Patch\(|\[HarmonyPatch',
}
ALLOWED = 'turret rotation, firing FX and FX offsets, helicopter rotor blades (with far-level skips), and those only as a temporary stopgap'


def anim_files(root=ROOT):
    out = {}
    for p in sorted((root / ANIM).rglob('*')):
        rel = p.relative_to(root).as_posix()
        if not p.is_file() or rel in ANIM_SKIP_FILES or ANIM_SKIP_DIRS & set(p.relative_to(root / ANIM).parts[:-1]): continue
        out[rel] = hashlib.sha256(p.read_bytes()).hexdigest()
    return out


def counts(root=ROOT):
    out = {}
    for d in CODE:
        text = '\n'.join(re.sub(r'(?<!:)//.*$', '', p.read_text(encoding='utf-8', errors='replace'), flags=re.M)
                         for p in sorted((root / d).glob('*.cs')))
        out[d] = {k: len(re.findall(v, text)) for k, v in PATTERNS.items()}
    return out


def held(root=ROOT):
    return bool(re.search(r'^FIX_DLL_HELD\s*=\s*True\b', (root / ANIM / 'anim_hook.py').read_text(), flags=re.M))


def check(root=ROOT):
    """Returns a report dict; raises SystemExit with every problem when the tree breaks the rule."""
    frozen = json.loads(FROZEN.read_text()); problems, notes = [], []
    now = anim_files(root); pinned = frozen['script_animation_files']
    for f, h in now.items():
        if f not in pinned: problems.append(f'new script-animation file: {f}')
        elif pinned[f] != h: problems.append(f'script-animation file changed: {f}')
    gone = sorted(set(pinned) - set(now))
    if gone: notes.append(f'{len(gone)} script-animation file(s) removed (allowed): {gone}')
    if not held(root): problems.append(f'{ANIM}/anim_hook.py: FIX_DLL_HELD is not True (FA099bAnimationFix: wheel roll, muzzle flashes, tracers)')
    for d, c in counts(root).items():
        for k, n in c.items():
            cap = frozen['caps'][d][k]
            if n > cap: problems.append(f'{d}: {k} {cap} -> {n} (FAModels-style code added)')
            elif n < cap: notes.append(f'{d}: {k} went down {cap} -> {n}: lower the cap (--repin)')
    if problems:
        raise SystemExit('STOP: native-only rule (Lateralus 19 Dec 2026): no new non-native models, FAModels-style integration or script '
                         f'animations. Script animation is allowed only for {ALLOWED}; everything else is a native Unity animation '
                         'in the native sets.\n  ' + '\n  '.join(problems) +
                         '\nOnly Lateralus approves a change here. After his OK: python tools/native-models/native_only_gate.py --repin '
                         '--approved-by <link to his message>.')
    return {'script_animation_files': len(now), 'notes': notes}


def repin(link):
    frozen = json.loads(FROZEN.read_text()) if FROZEN.exists() else {'approvals': []}
    frozen['script_animation_files'] = anim_files(); frozen['caps'] = counts()
    frozen['approvals'].append(link)
    FROZEN.write_text(json.dumps(frozen, indent=1, ensure_ascii=False) + '\n')
    print(f're-pinned {len(frozen["script_animation_files"])} files and the caps; approval recorded: {link}')


if __name__ == '__main__':
    if '--repin' in sys.argv:
        if '--approved-by' not in sys.argv or sys.argv.index('--approved-by') + 1 >= len(sys.argv):
            sys.exit('--repin needs --approved-by <link to Lateralus\'s approving message>')
        if not held(): sys.exit('FIX_DLL_HELD is not True: the companion DLL stays held; nothing re-pinned')
        repin(sys.argv[sys.argv.index('--approved-by') + 1])
    else:
        print('Native-only gate:', json.dumps(check(), ensure_ascii=False))
