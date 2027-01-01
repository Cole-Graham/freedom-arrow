#!/usr/bin/env python3
"""Feature check of a tracked match of the LLM's team (Osama 24 Dec 2026: "why are we regressing and just forgetting certain features?").
Reads Latest.log and ai-track.jsonl of a run and prints one line per behaviour he asked for: OK, LOST or "not seen", with the number and the limit.
usage: check_match.py RUN_DIR [UNITS_TABLE]     exit code 1 when something is LOST"""
import collections, json, math, os, re, statistics, sys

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

rows_at = collections.defaultdict(list)
for r in rows:
    if r['side'] != side: rows_at[r['t'] // 6].append(r)
squad = lambda x: foot(x) and x[3] in ('Inf', 'AT')
for minute, least in ((2, 18), (5, 24)):
    if end >= minute * 60: say(f'squads at {minute} min, all bots', len(at(minute, True, squad)), lambda v, least=least: v >= least, f'{least} or more, the other side has {len(at(minute, False, squad))}')
if end >= 120:
    tanks = len(at(2, True, lambda x: x[3] == 'Armor')); say('squads for 10 tanks at 2 min', 10 * len(at(2, True, squad)) / max(1, tanks), lambda v: v >= 15, '15 or more')

inside = near = still = open_ = 0
in_ = collections.Counter()
last = {}
for r in rows:
    if r['side'] != side: continue
    for x in r['units']:
        if not squad(x) or x[8] == -1: last.pop(x[0], None); continue
        in_[x[8]] += 1
        was = last.get(x[0]); last[x[0]] = x[4:6]
        if was and math.dist(was, x[4:6]) < 8: still += 1; open_ += x[8] not in (9, 2, 3)
say('cover in buildings, not trees', 100 * in_[9] / (in_[9] + in_[2]) if in_[9] + in_[2] >= 40 else None, lambda v: v >= 75, '75 % or more', ' %')
say('standing squads out of cover', 100 * open_ / still if still else None, lambda v: v <= 10, '10 % or less', ' %')

# squads that fired at least once, from the shot log (it is a sample, so only the two sides against each other count)
if os.path.exists(run + '/shots.jsonl'):
    fired = collections.defaultdict(set)
    for line in open(run + '/shots.jsonl', errors='replace'):
        try: r = json.loads(line)
        except ValueError: continue
        s = r.get('kind') == 'shot' and r['data'].get('shooter') or {}
        if s.get('infantry') and s.get('unitType') == 2: fired[s['team'] == side].add(s['identity'])
    if len(fired[False]) >= 5: say('squads that fired, against the other side', 100 * len(fired[True]) / len(fired[False]), lambda v: v >= 90, f'90 % or more; {len(fired[True])} and {len(fired[False])} squads', ' %')

hit = stats['under_fire']
say('squads under fire that were in a building within 15 s', 100 * stats['under_fire_inside_15s'] / hit if hit >= 5 else None, lambda v: v >= 75, f'75 % or more of {hit}; no building near {stats["under_fire_no_building"]}', ' %')

kinds = {}
for r in rows:
    if r['side'] == side:
        for x in r['units']:
            if squad(x) or foot(x) and x[3] == 'Recon': kinds[x[0]] = x[2]
if len(kinds) >= 12: say('share of the most common squad', 100 * collections.Counter(kinds.values()).most_common(1)[0][1] / len(kinds), lambda v: v <= 25, f'25 % or less, {len(set(kinds.values()))} kinds', ' %')
if stats: say('order pings on the map', stats['order_ping'], lambda v: v >= 4, '4 or more')

# "planes should still try to drop bombs on targets even if it lost vision just shortly before": strike planes that went in and used their weapons before they went home
went = set(re.findall(r'bot (?:%s) t=\d+: strike plane (\d+) goes in' % '|'.join(map(str, bots)), log)); fired = set()
try:
    for l in open(run + '/shots.jsonl'):
        s = '"kind":"shot"' in l and json.loads(l)['data']
        if s and s['shooter']['unitType'] == 16 and s['shooter']['team'] == side and not re.search('A2A|ARM|Bullet|Round', s['ammo']): fired.add(s['shooter']['e'])
    if went: say('strike planes that went in and fired or dropped', min(100, 100 * len(fired) / len(went)), lambda v: v >= 60, f'60 % or more of {len(went)}', ' %')
except (OSError, ValueError): pass

# "stop using cheap planes", "do not have the AI use the A-10 for anything"
bought = [(int(c), n.strip()) for b, c, n in re.findall(r'buy t=\d+ bot=(\d+) role=Air kind=BOMBER cost=(\d+) [^|\n]*\| ([^\[|\n]*)', log) if int(b) in bots]
if bought: say('cheapest attack plane bought', min(c for c, _ in bought), lambda v: v >= 240, f'240 or more, under 300 only F-117 and X-47B: {", ".join(f"{n} {c}" for c, n in bought[:8])}'); say('A-10s bought', sum('A-10' in n for _, n in bought), lambda v: v == 0, '0')

# "LGB's should be split so 1 is fired at each target"
lgb = [(int(n), int(k)) for n, k in re.findall(r'with (\d+) guided bomb\(s\) on (\d+) target', log)]
if lgb: say('precision strikes the game took', 100 * stats['precision_strike'] / max(1, stats['precision_strike'] + stats['precision_not_taken']), lambda v: v >= 90, f"90 % or more; bombs and targets: {', '.join(f'{n} on {k}' for n, k in lgb[:8])}", ' %')

# "the AI needs to maintain its force composition"
def direct(minute, team):
    l = at(minute, team, lambda x: x[3] in ('Armor', 'Ifv', 'Inf', 'AT', 'AA', 'Arty', 'Heli')); return 100 * sum(x[3] in ('Armor', 'Ifv', 'Inf', 'AT') for x in l) / len(l) if l else 0
for minute in (6, int(end // 60)):
    if end >= 360 and (minute == 6 or minute > 8): say(f'tanks, IFVs and squads of all ground units and helicopters at {minute} min', direct(minute, True), lambda v: v >= 75, f'75 % or more, the other side has {direct(minute, False):.0f} %', ' %')

# "there are not enough tanks in this force composition": money for tanks after the opener, of all that was not for planes
late = [(role, int(c)) for t, b, role, c in re.findall(r'FA_COMMANDER buy t=(\d+) bot=(\d+) role=(\w+) kind=\S+ cost=(\d+)', log) if int(b) in bots and int(t) >= 60 and role != 'Air']
if end >= 360 and late: say('money for tanks after the opener, planes not counted', 100 * sum(c for r, c in late if r == 'Armor') / sum(c for _, c in late), lambda v: v >= 18, f"18 % or more, {sum(r == 'Armor' for r, _ in late)} tanks", ' %')

# "ATGM teams ... should NOT be the infantry that is advancing, it is important that they are the anchors"
at_time, at_push, homes = 0, 0, {}
for r in rows:
    if r['side'] != side or r['t'] < 120: continue
    for x in r['units']:
        if x[3] != 'AT': continue
        at_time += 1; at_push += x[7] == 'PushUp'
        if x[8] == 9 and (x[0] not in homes or math.dist(homes[x[0]][-1], x[4:6]) > 40): homes.setdefault(x[0], []).append(x[4:6])
if at_time: say('anti-tank teams that advance', 100 * at_push / at_time, lambda v: v <= 10, '10 % of the time or less', ' %')
if homes: say('buildings an anti-tank team has used, most', max(map(len, homes.values())), lambda v: v <= 4, f'4 or less; {", ".join(str(len(v)) for v in homes.values())}')

# "watching an infantry squad dance around a building": out of a building and back into the same one within 20 s
inn, back = {}, 0
for r in rows:
    if r['side'] != side: continue
    for x in r['units']:
        if not foot(x): continue
        if x[8] == 9:
            if x[0] in inn and inn[x[0]][2] and r['t'] - inn[x[0]][0] <= 20 and math.dist(inn[x[0]][1], x[4:6]) < 40: back += 1
            inn[x[0]] = (r['t'], x[4:6], False)
        elif x[0] in inn: inn[x[0]] = (*inn[x[0]][:2], True)
say('squads out of a building and back into it, per 10 min', 600 * back / end, lambda v: v <= 10, '10 or less')

# squads on foot that stood for a minute with no enemy within 300, the range of a rifle squad (missile teams on their post do not count)
idle = foot_time = 0
where = {}
for r in rows:
    if r['side'] != side: continue
    foes = [x[4:6] for q in rows_at.get(r['t'] // 6, []) for x in q['units'] if x[3] not in ('Air', 'Heli')]
    for x in r['units']:
        if not squad(x) or x[8] == -1: where.pop(x[0], None); continue
        if x[0] not in where or math.dist(where[x[0]][0], x[4:6]) > 40: where[x[0]] = (x[4:6], r['t'])
        foot_time += 1; idle += r['t'] - where[x[0]][1] >= 60 and x[7] != 'Watch' and all(math.dist(f, x[4:6]) > 300 for f in foes)
say('squads idle in the back', 100 * idle / foot_time if foot_time else None, lambda v: v <= 15, '15 % of the time or less', ' %')

# "I never want to see so many infantry in the back line again": squads on foot that have stood for 30 s with the nearest enemy 700 (1,400 m on the card) or more away, share of all time on foot after 3 min; and the longest stand
since, back, alltime, stand = {}, 0, 0, {}
for r in rows:
    if r['side'] != side or r['t'] < 180: continue
    foes = [x[4:6] for q in (-1, 0, 1) for f in rows_at.get(r['t'] // 6 + q, []) for x in f['units'] if x[3] not in ('Air', 'Heli')]
    for x in r['units']:
        if not foot(x) or x[3] not in ('Inf', 'AT') or x[8] == -1: since.pop(x[0], None); continue
        if x[0] not in since or math.dist(since[x[0]][0], x[4:6]) > 40: since[x[0]] = (x[4:6], r['t'])
        alltime += 1; near_ = min((math.dist(f, x[4:6]) for f in foes), default=9999); t_ = r['t'] - since[x[0]][1]
        if near_ > 700 and t_ >= 30: back += 1
        if near_ > 450 and x[6] != 'repair': stand[x[0]] = max(stand.get(x[0], 0), t_)
say('squads standing 1,400 m or more from the enemy', 100 * back / alltime if alltime else None, lambda v: v <= 5, '5 % of the time or less', ' %')
if stand: say('squads that stood over a minute out of contact', 100 * sum(v > 60 for v in stand.values()) / len(stand), lambda v: v <= 15, f'15 % or less, the longest {max(stand.values())} s', ' %')

# "I saw them running out front": left a building with an enemy within 300, the range of a rifle squad, and came at least 40 nearer to him in the next minute
prev, runs, out = {}, 0, {}
for r in rows:
    if r['side'] != side: continue
    foes = [x[4:6] for q in (-1, 0, 1) for f in rows_at.get(r['t'] // 6 + q, []) for x in f['units'] if x[3] not in ('Air', 'Heli')]
    for x in r['units']:
        if not foot(x) or x[8] == -1: prev.pop(x[0], None); out.pop(x[0], None); continue
        d = min((math.dist(f, x[4:6]) for f in foes), default=9999)
        if x[8] != 9 and prev.get(x[0], (0, 9999))[0] == 9 and prev[x[0]][1] < 300: out[x[0]] = (r['t'], prev[x[0]][1])
        if x[0] in out:
            t0, d0 = out[x[0]]
            if d < d0 - 40: runs += 1; out.pop(x[0])
            elif x[8] == 9 or r['t'] - t0 > 60: out.pop(x[0])
        prev[x[0]] = (x[8], d)
say('squads that ran out at an enemy in rifle range, per 10 min', 600 * runs / end if end > 240 else None, lambda v: v <= 2, '2 or less')

# rides behind the building of a team that was given one
pairs = {(int(s), int(c)) for s, c in re.findall(r'squad (\d+) takes a \d+ m building .*?supply vehicle (\d+)', log)} | {(int(s), int(c)) for c, s in re.findall(r'ride (\d+) goes behind the building of squad (\d+)', log)}
for r in rows:
    if r['side'] != side: continue
    d = {x[0]: x for x in r['units']}
    for s, c in pairs:
        if s in d and c in d and d[s][8] == 9 and d[c][6] != 'repair' and d[c][7] == 'WatchSupply': inside += 1; near += math.dist(d[s][4:6], d[c][4:6]) < 80
say('rides behind their squad\'s building', 100 * near / inside if inside else None, lambda v: v >= 60, '60 % of the time or more', ' %')
# since 28 Dec 2026 a ride with supply goes to whichever squad needs it (CommanderSupply.cs): a squad within the 50 its supply reaches
if 'goes to squad' in log:
    got = total = 0
    for r in rows:
        if r['side'] != side: continue
        foot = [x[4:6] for x in r['units'] if x[3] in ('AT', 'Inf') and x[6] != 'aboard' and x[4]]
        for x in r['units']:
            if x[7] == 'WatchSupply' and x[6] != 'repair': total += 1; got += any(math.dist(x[4:6], q) <= 50 for q in foot)
    say('supply vehicles with a squad in reach', 100 * got / total if total else None, lambda v: v >= 60, '60 % of the time or more', ' %')
say('anti-tank teams posted in buildings', stats['watch_at'] if end > 240 else None, lambda v: v >= 2, '2 or more')

buys = [(int(t), int(b), role, kind) for t, b, role, kind in re.findall(r'FA_COMMANDER buy t=(\d+) bot=(\d+) role=(\w+) kind=(\S+)', log) if int(b) in bots]
say('fighters in the opener', sum(k == 'FIGHTER' and t < 60 for t, _, _, k in buys), lambda v: v == len(bots), f'{len(bots)}, one per player')
first = {u: (int(t0), int(b)) for b, t0, u in re.findall(r'bot (\d+) t=(\d+): fighter (\d+) holds', log) if int(b) in bots and int(t0) < 60}
gone = [max((r['t'] for r in rows for x in r['units'] if x[0] == int(u)), default=0) - t0 for u, (t0, b) in first.items()]
say('opening fighters in the air, shortest', min(gone) if gone and end > 240 else None, lambda v: v >= 90, '90 s or more', ' s')
say('fighters after the opener per 10 min', 600 * sum(k == 'FIGHTER' and t >= 60 for t, _, _, k in buys) / end if end > 240 else None, lambda v: v <= 3, '3 or less')
say('supply trucks in the opener', sum(role == 'Supply' and t < 60 for t, _, role, _ in buys), lambda v: v == 0, '0')
say('long-range SAMs', sum(k == 'LRSAM' for *_, k in buys), lambda v: v >= len(bots), f'{len(bots)} or more')
if end > 420:
    say('mortars and guns bought', sum(role == 'Arty' for *_, role, _ in buys), lambda v: v >= len(bots), f'{len(bots)} or more')
    say('bombers and attack planes bought', sum(k in ('BOMBER', 'SEAD+BOMBS') for *_, k in buys), lambda v: v >= 1, '1 or more')
    say('mortar fire on infantry', stats['mortar_on_infantry'], lambda v: v >= 5, '5 or more')
    say('fire missions', stats['fire_mission'], lambda v: v >= 3, '3 or more')
# where the launchers and howitzers stand (AiGuns.cs, Virgil V956, V966): only in a match whose server sent gun_apart above 0. 1 = 2 m
if any(float(x) > 0 for x in re.findall(r'gun_apart=([\d.]+)', log)):
    big = lambda x: x[3] == 'Arty' and units.get(x[2], {}).get('Role') in (130, 132, 133) and not str(units[x[2]].get('HUDName')).startswith('TOS'); way = collections.defaultdict(list); looks = close = 0
    for k, l in sorted((k, [r for r in rows if r['side'] == side and r['t'] // 6 == k]) for k in {r['t'] // 6 for r in rows}):
        g = {x[0]: x for r in l for x in r['units'] if big(x) and (x[4] or x[5])}
        for u, x in g.items():
            was = way[u][-1] if way[u] else None; way[u].append((6 * k, x[4], x[5], x[6], x[2]))
            if x[6] == 'repair' or was is None or math.dist(was[1:3], x[4:6]) > 12: continue      # on a trip, on the road
            looks += 1; close += any(v != u and y[6] != 'repair' and math.dist(y[4:6], x[4:6]) < 200 for v, y in g.items())
    say('guns in their place with another one within 400 m', 100 * close / looks if looks else None, lambda v: v < 5, f'under 5 % of {looks} looks', ' %')
    clock = lambda x: int(x[0]) * 3600 + int(x[1]) * 60 + float(x[2]); st = re.search(r'\[(\d+):(\d+):([\d.]+)\][^\r\n]*FA_COMMANDER[^\r\n]* t=(\d+)', log); zero = clock(st.groups()[:3]) - int(st[4]) if st else None
    dry = {}
    for h, m_, s_, u, pct in re.findall(r'\[(\d+):(\d+):([\d.]+)\][^\r\n]*: gun (\d+) fired: \d+ -> (\d+) % ammo', log):
        t = (clock((h, m_, s_)) - zero) % 86400 if zero is not None else 0; l = [w for w in way.get(int(u), ()) if t <= w[0] <= t + 45]
        if int(pct) <= 15 and l and l[-1][0] >= t + 36: dry[u, int(t)] = not any(w[3] == 'repair' for w in l)
    say('guns that stood with 15 % ammunition or less', sum(dry.values()) if way else None, lambda v: v == 0, f'0 of {len(dry)}; waited for a free dump {stats["gun_waits_for_dump"]} looks')
    shown = re.search(r'GUNS %s t=(\d+): the enemy has shown artillery: ([^\r\n]*)' % side, log); print('the enemy has shown artillery: ' + (f'{shown[1]} s, {shown[2]}' if shown else 'never, so no gun had to leave after firing'))
    if shown and float((re.findall(r'gun_salvos=([\d.]+)', log) or [0])[-1]) == 1:
        stay = []
        for t, u in re.findall(r' t=(\d+): gun (\d+) \([^)]*\) fires at', log):
            t, l = int(t), way.get(int(u), [])
            if t < int(shown[1]) or not l or units.get(l[0][4], {}).get('Role') not in (130, 132): continue
            a = min(l, key=lambda w: abs(w[0] - t)); z = [w for w in l if t < w[0] <= t + 90]
            if z and z[-1][0] >= t + 78: stay.append(not any(w[3] == 'repair' or math.dist(w[1:3], a[1:3]) > 100 for w in z))
        say('launchers that fired and stayed', sum(stay) if stay else None, lambda v: v == 0, f'0 of {len(stay)} missions, 90 s after each')
    print('guns: moved because ' + (', '.join(f"{k[11:].replace('_', ' ')} {v}" for k, v in sorted(stats.items()) if k.startswith('guns_moved_')) or 'never by the new rule') + ' | seconds ' + (', '.join(f'{k[6:].replace("_", " ")} {v}' for k, v in sorted(stats.items()) if k.startswith('gun_s_')) or 'none') + ' | lost ' + (', '.join(f"{k[10:].replace('_', ' ') or 'all'} {v}" for k, v in sorted(stats.items()) if k.startswith('guns_lost')) or 'none'))
    for l in re.findall(r'GUN LOST [^\r\n]*', log)[:12]: print('  ' + l)
# trips to the supply (Virgil V970, V976): a reverse left out, a watch that waited, a minute at a dump that brought nothing
trip = {k: stats[k] for k in ('gun_reverse_left_out', 'watch_waited') if k in stats} | {k: v for k, v in stats.items() if k.startswith('nothing_loaded_')}; empty = re.findall(r'NOTHING LOADED [^\r\n]*', log)
if trip or empty or re.search(r'gun_back=-?[\d.]+|watch_stands=1', log):
    print('trips to the supply: ' + (', '.join(f"{k.replace('_', ' ')} {v}" for k, v in sorted(trip.items())) or 'none of the counters moved'))
    for l in empty: print('  ' + l)
air = stats['plane_low_seconds'] + stats['plane_high_seconds']
say('planes flying low', 100 * stats['plane_low_seconds'] / air if air > 60 else None, lambda v: v >= 50, '50 % of the time or more', ' %')
flown = stats['fighter_seconds'] + stats['sead_seconds']
say('fighters and SEAD planes past the front', 100 * (stats['fighter_past_front_seconds'] + stats['sead_past_front_seconds']) / flown if flown > 30 else None, lambda v: v <= 10, '10 % of the time or less', ' %')
# the buying rules, from the real purchases (Osama 24 Dec 2026: "We are never using a simulator, you have the pc to test yourself")
def first(role, kinds=None): return [min((t for t, b, r, k in buys if b == q and r == role and (kinds is None or k in kinds)), default=9999) for q in sorted(bots)]
trucks = first('Supply'); sams = first('AA', ('LRSAM',)); guards = first('AA', ('SPAAG', '-'))
if end > 300:
    say('latest first supply truck', max(trucks), lambda v: v <= 180, f'180 s or earlier; {", ".join(map(str, trucks))}', ' s')
    say('latest first AA beside the long-range SAM', max(guards), lambda v: v <= 180, f'180 s or earlier; {", ".join(map(str, guards))}', ' s')
say('latest first long-range SAM', max(sams), lambda v: v <= 15, f'15 s or earlier, after the first two fast squads; {", ".join(map(str, sams))}', ' s')
early = [(t, b, k) for t, b, r, k in buys if r == 'Arty' and t < 300]
say('artillery before 5 min other than one mortar a bot', sum(k != 'MORTAR' for *_, k in early) + sum(max(0, sum(b == q and k == 'MORTAR' for _, b, k in early) - 1) for q in bots), lambda v: v == 0, '0')
say('attack planes bought before 3 min', sum(k in ('BOMBER', 'SEAD+BOMBS') and t < 180 for t, _, _, k in buys), lambda v: v == 0, '0')
bombed = [int(x) for b, x in re.findall(r'FA_COMMANDER buy t=\d+ bot=(\d+) role=Air kind=BOMBER[^\r\n]*?(?:worth |against )(\d+)', log) if int(b) in bots]
say('smallest target a bomber was bought for', min(bombed) if bombed else None, lambda v: v >= 150, '150 points or more; ' + ', '.join(map(str, bombed)))
shot = {}
for b, u, x in re.findall(r'bot (\d+) t=\d+: plane (\d+) attacks (\d+) points', log):
    if int(b) in bots: shot[u] = int(x)   # the last target it was sent at, the one it fires at
say('smallest target an attack plane with missiles went for', min(shot.values()) if shot else None, lambda v: v >= 150, '150 points or more; ' + ', '.join(map(str, shot.values())))
say('orders to squads that went round their one decision', stats['rule_bypass'], lambda v: v == 0, '0')
sec = stats['rule_seconds']
if sec:
    say('squads in the open with an enemy in range', 100 * stats['rule_exposed_seconds'] / sec, lambda v: v <= 5, f'5 % of the time or less; 30 s and longer {stats["rule_broken"]} times', ' %')
    say('squads that wait since the way is too open', 100 * stats['waits_too_open'] / sec, lambda v: v <= 3, '3 % of the time or less', ' %')

if stats['post_legs_house'] + stats['post_legs_trees'] + stats['press_looks_none'] + stats['press_looks_goal']:
    print(f"anti-tank teams on to their post with an enemy in range: {stats['post_legs_house']} legs out of another house, {stats['post_legs_trees']} out of the trees")
    print('squads near an enemy position their group attacks that fired in the last minute: ' + ', '.join(f"{100 * stats['press_fired_' + k] / max(1, stats['press_looks_' + k]):.0f} % of {stats['press_looks_' + k]} looks {n}" for k, n in (('goal', 'with a goal'), ('none', 'without'))))
# the officers (CommanderOfficer.cs)
if stats['officer_calls']:
    legs = sum(v for k, v in stats.items() if k.startswith('leg_')); pick = lambda p: ', '.join(f'{k[len(p):]} {v}' for k, v in sorted(stats.items(), key=lambda x: -x[1]) if k.startswith(p)) or 'none'
    tasks = ', '.join('%s %d' % (k, stats['goal_' + k]) for k in ('push', 'hold', 'anchor', 'fall_back'))
    print(f"officers: {stats['officer_calls']} calls for {stats['officer_squads_asked']} squads, {stats['officer_answers']} answers, {stats['officer_ms'] / max(1, stats['officer_answers']) / 1000:.1f} s each, {stats['officer_failed']} failed, {stats['officer_silent']} goals given up after 45 s without an answer, {stats['officer_skipped']} he was asked about and left out")
    print(f"goals: {stats['officer_goals']} new, {stats['officer_same']} the same again ({tasks}); refused {stats['officer_refused']} ({pick('officer_no_')}), for squads he was not asked about {stats['officer_not_asked']}, not understood {stats['officer_bad']}, answers that came too late {stats['officer_late']} ({pick('officer_late_')})")
    print(f"legs of squads that come from an officer's goal: {100 * stats['leg_Officer'] / max(1, legs):.0f} % of {legs}; planner wishes held off {stats['planner_held_off']} ({pick('held_off_')})")
    print(f"asked because: {pick('goal_open_')} | goals ended by: {pick('goal_ended_')} | overridden for a while by rank: {pick('goal_overridden_')}")
# which code ran, and the general's orders and money (AiGeneral.Count)
b = re.search(r'FA_BUILD (commit=\S+ dirty=\d)', log); print('code: ' + (b[1] if b else 'no FA_BUILD line (built before 24 Dec 05:10)'))
n = re.findall(r'FA_GENERAL numbers t=(\d+) free=(\d): ([^\r\n]*)', log)
if n:
    t, free, rest = n[-1]; v = {k: float(x) for k, x in re.findall(r'([a-z_0-9]+)=([\d.]+)', rest)}; per = 600 / int(t) / max(1.0, v['groups'])
    print(f"general at {t} s, switch {'on' if free == '1' else 'off'}: orders given {v['given']:.0f}, done {v['done']:.0f}, refused {v['refused']:.0f}, insisted {v['insisted']:.0f} | in a wave {v['in_wave']:.0f} % | his share of the money after 60 s {100 * v['general'] / max(1, v['all']):.0f} % ({v['general']:.0f} of {v['all']:.0f}, {v['from_his_fund']:.0f} from his fund)")
    say('changes of zone per group in 10 min', v['zone_changes'] * per, lambda x: x <= 3, '3 or less')
    say('changes of task on the same zone per group in 10 min', v['stance_changes'] * per, lambda x: x <= 1, '1 or less')
    if 'back_within_2min' in v:
        say('back to an order dropped less than 2 min before', v['back_within_2min'], lambda x: x == 0, '0')
        if free == '1':
            print(f"decisions asked {v['asked']:.0f}, not answered in 45 s {v['released']:.0f}, orders for groups at work {v['not_asked']:.0f}"); say('overrides', v['overrides'], lambda x: x <= 5, '5 or less')
print(f'{lost} lost' if lost else 'all there')
sys.exit(1 if lost else 0)
