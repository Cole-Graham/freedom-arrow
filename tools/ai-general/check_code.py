"""Finds code that a comment on the same line has swallowed: `x = 1; // why if (y) return;`. It compiles, and the rule is gone without a sound.
Happened on 24 Dec 2026: a crash in the choice of a SEAD plane, no pause between afterburner orders, no SEAD plane bought for the team. Run before every build: exit 1 when something is found."""
import glob, os, re, sys
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa')
code = re.compile(r"(;\s*$|\bif \(\w.*\) *(continue|return|break|\w+\()|\b(continue|break|return);|\bforeach \(var |\bvar \w+ = |\w\] = |\w\+\+;)")
bad = 0
for path in sorted(glob.glob(root + '/*.cs')):
    for n, line in enumerate(open(path, encoding='utf-8-sig'), 1):
        m = re.search(r'(?<![:"/])//(?!/)', line)
        if m and line[:m.start()].strip() and code.search(line[m.end():].rstrip()): bad += 1; print(f'{os.path.basename(path)}:{n}: {line[m.end():].strip()[:200]}')
print('swallowed code:', bad)
# 30 Dec 2026, crash of 1.0.0 in String.Trim: a tooltip text written with `tip.Data = d` is unknown to the game's garbage collector. TipText.Put is the only way.
tips = 0
for path in sorted(glob.glob(root + '/*.cs') + glob.glob(root + '/../conquest/*.cs')):
    if os.path.basename(path) in ('TipText.cs', 'TipTest.cs'): continue
    s = open(path, encoding='utf-8-sig').read()
    if 'UiTooltip' not in s: continue
    for m in re.finditer(r'\b\w*(?:[tT]ip|[tT]ooltip|\bt)\.Data\s*=(?!=)[^;\n]*', s): tips += 1; print(f"{os.path.basename(path)}:{s.count(chr(10), 0, m.start()) + 1}: {m[0]}: use TipText.Put")
print('tooltips written past the collector:', tips); sys.exit(bad + tips > 0)
