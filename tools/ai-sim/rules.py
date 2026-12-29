#!/usr/bin/env python3
"""The behaviours of the two AI teams (mod/source/runtime-qa/AiRules.cs): the ordinary bots and the LLM's team. Prints what only one of them has, and stops (exit 1) when code asks the old switch Plus for a behaviour,
a rule is used nowhere, or a team has a rule without what it needs. package.py runs it. Lateralus, 28 Dec 2026: "we should always be checking for bringing LLM mode behaviors into the Freedom Arrow AI, and vice-versa"."""
import re, sys, pathlib
S = pathlib.Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa'
# places that may ask Plus: what cannot be without an LLM (his orders, purchases, groups, numbers) and the declarations. A new one: first try a line in AiRules.cs; raise a number only with the reason in the commit
PLUS = {'AiBuy.cs': 4, 'AiForces.cs': 1, 'AiOps.cs': 9, 'BotMarks.cs': 1, 'BotPlaneGuns.cs': 1, 'Commander.cs': 7, 'CommanderDirect.cs': 1, 'CommanderForces.cs': 2, 'CommanderGround.cs': 2, 'CommanderHouses.cs': 1, 'CommanderPlanes.cs': 1}
def code(text): return '\n'.join(re.sub(r'(^|[;{}\s])//.*', r'\1', l) for l in text.split('\n'))
def main():
    rules = {m[2]: (m[1], m[3], re.findall(r'"(\w+)"', m[4])) for m in re.finditer(r'= (Llm|Regular|Both|Off)\("(\w+)", "((?:[^"\\]|\\.)*)"((?:, "\w+")*)\)', (S / 'AiRules.cs').read_text())}
    files = {p.name: code(p.read_text()) for p in sorted(S.glob('*.cs')) if p.name != 'AiRules.cs'}; used = set(re.findall(r'AiRules\.(\w+)\.On\(', '\n'.join(files.values()))); bad = []
    for n in rules.keys() - used: bad.append(f'{n} is used nowhere')
    for n, (team, _, needs) in rules.items():
        for q in needs:
            if q not in rules: bad.append(f'{n} needs {q}, which does not exist')
            elif rules[q][0] not in (team, 'Both'): bad.append(f'{n} needs {q}, which the same team does not have')
    for f, t in files.items():
        k = len(re.findall(r'\bPlus\b|\bplusNow\b|\bPlusBot\b', re.sub(r'\.On\([^()]*\)', '.On()', t)))
        if k > PLUS.get(f, 0): bad.append(f'{f} asks Plus in {k} places, {PLUS.get(f, 0)} are known: give the behaviour a line in AiRules.cs')
    if '-q' not in sys.argv:
        for team, head in (('Regular', 'ONLY THE ORDINARY BOTS'), ('Llm', "ONLY THE LLM'S TEAM"), ('Both', 'BOTH'), ('Off', 'OFF')):
            l = [(n, r) for n, r in rules.items() if r[0] == team]; print(f'\n{head} ({len(l)})'); [print(f'  {n:20} {r[1]}') for n, r in l]
    for b in bad: print('AI RULES:', b)
    return 1 if bad else 0
if __name__ == '__main__': sys.exit(main())
