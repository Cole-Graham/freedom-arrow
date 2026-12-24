#!/usr/bin/env python3
"""Feature check of a tracked match of the LLM's team (Osama 24 Dec 2026: "why are we regressing and just forgetting certain features?").
Reads Latest.log and ai-track.jsonl of a run and prints one line per behaviour he asked for: OK, LOST or "not seen", with the number and the limit.
usage: check_match.py RUN_DIR [UNITS_TABLE]     exit code 1 when something is LOST"""
import collections, json, math, re, statistics, sys

run = sys.argv[1].rstrip('/')
units = {u['Id']: u for u in json.load(open(sys.argv[2] if len(sys.argv) > 2 else '/home/sam/tars/work/ba-dev/replicas/codex/work/ai-sim-1222/tables/Units.json'))}
log = open(run + '/Latest.log', errors='replace').read()
m = re.search(r'FA_GENERAL on for (\w+)', log)
if not m: sys.exit('no LLM team in this match')
side = m[1]
rows = []
for line in open(run + '/ai-track.jsonl'):
    try: r = json.loads(line)
    except ValueError: continue
    if isinstance(r.get('units'), list): rows.append(r)
bots = {r['bot'] for r in rows if r['side'] == side}
end = max(r['t'] for r in rows)
stats = collections.Counter()   # the last report of each bot
for b in bots:
    last = [x for x in re.findall(r'FA_AI_MATCH_REPORT (\{.*)', log) if '"bot":%d,"side"' % b in x]
    if last:
        for k, v in re.findall(r'"(\w+)":(\d+)', last[-1]): stats[k] += int(v)
foot = lambda x: units.get(x[2], {}).get('Type') == 2
lost = 0

def say(name, value, ok, limit, unit=''):
    global lost
    word = 'not seen' if value is None else 'OK  ' if ok(value) else 'LOST'
    lost += word == 'LOST'
    print(f'{word:8} {name}: {"-" if value is None else f"{value:.0f}{unit}"} (wanted {limit})')

def at(minute, team, pick):
    """units of a team in the last 6 s before this minute, once each"""
    seen = {}
    for r in rows:
        if (r['side'] == side) == team and minute * 60 - 6 <= r['t'] < minute * 60:
            for x in r['units']:
                if pick(x): seen[x[0]] = x
    return list(seen.values())

squad = lambda x: foot(x) and x[3] in ('Inf', 'AT')
for minute, least in ((2, 18), (5, 24)):
    if end >= minute * 60: say(f'squads at {minute} min, all bots', len(at(minute, True, squad)), lambda v, least=least: v >= least, f'{least} or more, the other side has {len(at(minute, False, squad))}')
if end >= 120:
    tanks = len(at(2, True, lambda x: x[3] == 'Armor')); say('squads for 10 tanks at 2 min', 10 * len(at(2, True, squad)) / max(1, tanks), lambda v: v >= 15, '15 or more')

inside = near = still = open_ = 0
last = {}
for r in rows:
    if r['side'] != side: continue
    for x in r['units']:
        if not squad(x) or x[8] == -1: last.pop(x[0], None); continue
        was = last.get(x[0]); last[x[0]] = x[4:6]
        if was and math.dist(was, x[4:6]) < 8: still += 1; open_ += x[8] not in (9, 2, 3)
say('standing squads out of cover', 100 * open_ / still if still else None, lambda v: v <= 10, '10 % or less', ' %')

# rides behind the building of a team that was given one
pairs = {(int(s), int(c)) for s, c in re.findall(r'squad (\d+) takes a \d+ m building .*?supply vehicle (\d+)', log)} | {(int(s), int(c)) for c, s in re.findall(r'ride (\d+) goes behind the building of squad (\d+)', log)}
for r in rows:
    if r['side'] != side: continue
    d = {x[0]: x for x in r['units']}
    for s, c in pairs:
        if s in d and c in d and d[s][8] == 9 and d[c][6] != 'repair': inside += 1; near += math.dist(d[s][4:6], d[c][4:6]) < 80
say('rides behind their squad\'s building', 100 * near / inside if inside else None, lambda v: v >= 60, '60 % of the time or more', ' %')
say('anti-tank teams posted in buildings', stats['watch_at'] if end > 240 else None, lambda v: v >= 2, '2 or more')

buys = [(int(t), int(b), role, kind) for t, b, role, kind in re.findall(r'FA_COMMANDER buy t=(\d+) bot=(\d+) role=(\w+) kind=(\S+)', log) if int(b) in bots]
say('fighters in the opener', sum(k == 'FIGHTER' and t < 60 for t, _, _, k in buys), lambda v: v == len(bots), f'{len(bots)}, one per player')
say('fighters after the opener per 10 min', 600 * sum(k == 'FIGHTER' and t >= 60 for t, _, _, k in buys) / end if end > 240 else None, lambda v: v <= 3, '3 or less')
say('supply trucks in the opener', sum(role == 'Supply' and t < 60 for t, _, role, _ in buys), lambda v: v == 0, '0')
say('long-range SAMs', sum(k == 'LRSAM' for *_, k in buys), lambda v: v >= len(bots), f'{len(bots)} or more')
air = stats['plane_low_seconds'] + stats['plane_high_seconds']
say('planes flying low', 100 * stats['plane_low_seconds'] / air if air > 60 else None, lambda v: v >= 50, '50 % of the time or more', ' %')
flown = stats['fighter_seconds'] + stats['sead_seconds']
say('fighters and SEAD planes past the front', 100 * (stats['fighter_past_front_seconds'] + stats['sead_past_front_seconds']) / flown if flown > 30 else None, lambda v: v <= 10, '10 % of the time or less', ' %')
print(f'{lost} lost' if lost else 'all there')
sys.exit(1 if lost else 0)
