#!/usr/bin/env python3
"""Does this tree have everything of the live hotfixes? Lateralus 31 Dec 2026 17:10: "make sure that our dev builds have everything from the 1.0.0 hotfixes, that should always be done whenever a
hotfix for a live version is released". package.py runs it at every dev and RC build.
A hotfix is made at the tag of the release (1.0.0 -> 1.0.0c, 1.0.0d), so its commits are not on codex/development by themselves. For each commit of the newest release's hotfix tags:
every line it added that the newest hotfix still has must be in the same file here (a picture or DLL: the same file). Version stamps do not count. When development has the change in another form, hotfix-carried.json says so:
{"<hotfix commit, 9 characters>": "<commit here> <what is different>"}. Write a line there only after you compared the two.
  python3 tools/pla-specs/hotfix_gate.py [VERSION] [TREE]     VERSION of the build, default mod/mod.json; TREE = HEAD"""
import json, re, subprocess, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]; LIST = Path(__file__).with_name('hotfix-carried.json')
STAMPS = {'mod/mod.json', 'mod/source/UserData/FreedomArrow/channel.json', 'mod/source/UserData/FreedomArrow/pla-build.json'}


def git(*a, check=True): return subprocess.run(['git', '-C', str(ROOT), *a], capture_output=True, text=True, errors='replace', check=check).stdout


def hotfixes(version):
    """the hotfix tags of the newest release that is older than this version"""
    now = tuple(map(int, re.match(r'(\d+)\.(\d+)\.(\d+)', version).groups())); found = {}
    for t in git('tag', '-l', 'gameplay/*').split():
        m = re.fullmatch(r'gameplay/(\d+)\.(\d+)\.(\d+)([a-z]?)(-b\d+)?', t)
        if m and tuple(map(int, m.groups()[:3])) <= now: found.setdefault(tuple(map(int, m.groups()[:3])), []).append((m[4], t))
    return [t for letter, t in sorted(found[max(found)]) if letter] if found else []


def missing(commit, tree, newest):
    out = []
    for f in git('show', '--format=', '--name-only', commit).split('\n'):
        if not f or f in STAMPS: continue
        d = git('show', '--format=', '-U0', commit, '--', f); here = git('show', f'{tree}:{f}', check=False)
        if 'Binary files' in d:
            if git('rev-parse', f'{newest}:{f}', check=False) != git('rev-parse', f'{tree}:{f}', check=False): out.append((f, 'another file'))
            continue
        have = {l.strip() for l in here.splitlines()}; live = {l.strip() for l in git('show', f'{newest}:{f}', check=False).splitlines()}
        out += [(f, l) for l in (x[1:].strip() for x in d.splitlines() if x.startswith('+') and not x.startswith('+++')) if l and l in live and l not in have
                and not re.search(r'<Version>|MelonInfo\(typeof\(FreedomArrow\.Runtime\)|^V=', l)]
    return out


def check(version, tree='HEAD'):
    known = json.loads(LIST.read_text()); tags = hotfixes(version); seen = []; bad = []
    for t in tags:
        for c in git('rev-list', '--reverse', '--no-merges', t, f'^{tree}').split():
            if c in seen: continue
            seen.append(c); m = missing(c, tree, tags[-1])
            if m and c[:9] not in known: bad.append((t, c[:9], git('show', '-s', '--format=%s', c).strip(), m))
    return tags, seen, bad


if __name__ == '__main__':
    version = sys.argv[1] if len(sys.argv) > 1 else json.loads((ROOT / 'mod/mod.json').read_text())['version']
    tags, seen, bad = check(version, *sys.argv[2:3])
    for t, c, title, m in bad:
        print(f'NOT HERE: {c} of {t}: {title[:150]}')
        for f, l in m[:6]: print(f'    {f}: {l[:150]}')
        if len(m) > 6: print(f'    and {len(m) - 6} more lines')
    print(f'Hotfix gate for {version}: {len(seen)} commits of {", ".join(t.split("/")[1] for t in tags) or "no hotfix"}, {len(bad)} not here')
    sys.exit(bool(bad))
