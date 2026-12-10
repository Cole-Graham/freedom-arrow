"""Lists docs/engine pages that docs/engine/README.md does not link, and README links to pages that do not exist.
Lateralus 10 Dec 2026 (thread Lateralus UI): "make it standard to check for missing pages in the index every time we release a new version
of the mod, not because its necessary for releases but its just a convenient point in time". bin/ba-patch-notes release runs it against the
remote codex/development; anyone can run it on a checkout:  python tools/docs/check_engine_index.py [GIT_REF]
Exit 0 = index complete, 1 = gaps (printed)."""
import re, subprocess, sys
from pathlib import Path
ref = sys.argv[1] if len(sys.argv) > 1 else None
root = Path(subprocess.run(['git', 'rev-parse', '--show-toplevel'], capture_output=True, text=True).stdout.strip() or Path(__file__).resolve().parents[2])   # the checkout you run it in
def git(*a): return subprocess.run(['git', '-C', str(root), *a], capture_output=True, text=True, check=True).stdout
if ref:
    pages = {Path(p).name for p in git('ls-tree', '--name-only', ref, 'docs/engine/').split() if p.endswith('.md')}
    readme = git('show', f'{ref}:docs/engine/README.md')
else:
    pages = {p.name for p in (root / 'docs/engine').glob('*.md')}
    readme = (root / 'docs/engine/README.md').read_text()
pages.discard('README.md')
linked = set(re.findall(r'\]\(([^)#/]+\.md)', readme))
missing, dead = sorted(pages - linked), sorted(linked - pages)
for p in missing: print(f'not in docs/engine/README.md: {p}')
for p in dead: print(f'README links a missing page: {p}')
if not missing and not dead: print(f'docs/engine index complete: {len(pages)} pages')
sys.exit(1 if missing or dead else 0)
