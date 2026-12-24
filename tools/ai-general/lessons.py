#!/usr/bin/env python3
"""After a match: what should the general have done better? Drafts for skills/, never used until a person fills in the trigger (bridge.py, facts) and moves them there (Osama 23 Dec 2026: "maybe it should be learning things as skills as we teach it
to play and as it learns?"). lessons.py MATCH-ID [--general openai:deepseek-v4.1-flash-fast@high]; prints the drafts and keeps them in drafts/."""
import argparse, json, os, re, types, bridge
ASK = """You review a battle that you, the general, have just fought in Broken Arrow. You get your rules and skills, then the course of the battle: about every 30 seconds the zones, the groups, what both sides have lost, and
your answer. Find what cost the most points or zones, or won them, and could be done again or avoided next time. Write at most 3 lessons that hold for other maps and enemies too: no lesson your rules or
skills already have, none about a single unit or place, none that the log does not show. No lesson is better than a weak one.
Answer with one JSON object: {"lessons": [{"title": "at most 5 words", "text": "when X, do Y, because Z; at most 60 words", "evidence": "times in seconds and numbers from the log"}]}"""
p = argparse.ArgumentParser(); p.add_argument('match'); p.add_argument('--general', default='openai:deepseek-v4.1-flash-fast@high'); p.add_argument('--log', default='/tmp/ai-general.jsonl')
a = p.parse_args(); a.url, a.key_file, a.gpt_key = 'https://opencode.ai/inference/go/openai/v1', '~/.config/ba-codex/opencode.key', '~/.config/ba-codex/openai.key'
rows, last = [], -99
for x in map(json.loads, open(a.log)):
    s = x.get('state')
    if x.get('match') != a.match or not s or s.get('v') != 2 or 0 <= s['t'] < last + 30: continue
    last = s['t']; rows.append({'t': s['t'], 'we_lost': s.get('we_lost'), 'we_destroyed': s.get('we_destroyed'), 'events': s['events'], 'zones': [{k: z.get(k) for k in ('zone', 'points', 'owner', 'known_enemy', 'looked_seconds_ago')} for z in s['zones']],
        'groups': [{k: g.get(k) for k in ('group', 'units', 'points', 'in_wave', 'enemy_near', 'friends_near', 'going_for', 'state')} for g in s['groups']], 'money': [b['money'] for b in s['bots']], 'answer': x.get('answer')})
if not rows: raise SystemExit('no such match in ' + a.log)
m = bridge.make(a.general, 'general2', a); rules = m.system; m.system = ASK; m.messages = types.MethodType(lambda self, text: (None, [{'role': 'system', 'content': self.system}, {'role': 'user', 'content': text}]), m)
raw, use = m.ask('YOUR RULES AND SKILLS:\n' + rules + '\n\nTHE BATTLE:\n' + '\n'.join(json.dumps(r, ensure_ascii=False) for r in rows)); d = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'drafts'); os.makedirs(d, exist_ok=True)
for l in json.loads(re.search(r'\{.*\}', raw, re.S).group(0)).get('lessons', [])[:3]:
    f = os.path.join(d, re.sub(r'[^a-z0-9]+', '-', l['title'].lower()).strip('-') + '.md'); open(f, 'w').write(f"---\neach: \nwhen: \nsay: \n---\n{l['title'].upper()}. {l['text']}\n"); print(f"{f}\n  {l['title']}: {l['text']}\n  evidence: {l['evidence']}")
print(use)
