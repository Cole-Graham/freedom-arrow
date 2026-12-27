#!/usr/bin/env python3
"""Every match the LLM general plays on a player's PC becomes one record that can be read again, so that he can learn from it
(Osama 26 Dec 2026 16:23: "When we go live, we need detailed replay and logging so that AI can learn"; 16:24: "I want you to build it").

Two halves exist already and are only joined here:
- the player's game uploads its session to the private bucket (LogUpload.cs: logs/<day>/<steamid>/<session>.log.gz with the MelonLoader log,
  the bots' orders every 5 s (ai-track) and every shot and hit; ReplayUpload.cs: the game's own replay file of an online match);
- the bridge writes every state the general was told and his answer (bridge.py --log), with the match id the game made ("game-<guid>").
The game prints that id in its log (FA_GENERAL on for ... match game-...), and from the build after 0.9.16-dev.11 also in the head row of the
ai-track, which is what cuts a session with several battles exactly; the shots of a battle are the run that began last before that head row.

usage: live.py pull [DAY ...] [--out DIR] [--all-versions] [--tests]   fetch the sessions of these UTC days (default: today and yesterday) and write
                                                             DIR/runs/<id>/{Latest.log,ai-track.jsonl,shots.jsonl,general.jsonl,meta.json}
       live.py list [--out DIR]                              the records, newest first
Offline test matches (they upload too, and have their own runs/ folder already) are left out unless --tests is given. Read only on the bucket. A session is fetched once per upload (state in DIR/seen.json). The layout is that of the test matches
(llm-general-1222/runs), so report.py and study.py read a live match the same way: FA_MATCHES=DIR report.py <id>."""
import argparse, datetime, gzip, json, os, pathlib, re, subprocess, sys, time
RCLONE = '/nix/store/42rnb5c0v5pjzhlcx46ww02jpa917f23-rclone-1.74.4/bin/rclone'
CONF = str(pathlib.Path.home() / '.config/ba-codex/r2-rclone.conf'); BUCKET = 'r2:freedomarrow-private/'
BRIDGES = ['/home/sam/tars/work/ba-dev/replicas/codex/work/ai-server/general.jsonl', '/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/ai-general.jsonl']
OUT = str(pathlib.Path.home() / 'linuxai/scratch/ba-live')
MARK = re.compile(r'^---- (.+?) ----$', re.M)
GENERAL = re.compile(r'FA_GENERAL on for (\w+) \(([^)]*)\)[^\n]*?match (game-[\w-]+)([^\n]*)')

def rc(*a, binary=False):
    return subprocess.run([RCLONE, '--config', CONF, *a], check=True, capture_output=True, text=not binary).stdout

def sections(text):
    """the upload: a JSON head, then '---- name ----' and the file, for each file"""
    out, marks = {}, list(MARK.finditer(text))
    try: out['head'] = json.loads(text[text.index('{'):marks[0].start()]) if marks else {}
    except ValueError: out['head'] = {}
    for m, n in zip(marks, marks[1:] + [None]):
        out[m[1]] = text[m.end() + 1:n.start() if n else len(text)]
    return out

def rows(text):
    for l in (text or '').splitlines():
        if l.startswith('{'):
            try: yield json.loads(l)
            except ValueError: pass   # the last row of a file that was still being written

def battles(track):
    """the ai-track of a session, cut at the head row of each battle"""
    out = []
    for r in rows(track):
        if 'scenario' in r: out.append([r])
        elif out: out[-1].append(r)
    return out

def cut(sec, found):
    """each general's match of the session with its rows of the track and of the shots. Exact when the game wrote the id into them; otherwise
    by order, and only when the session has as many battles as generals (one battle a session is the usual case)"""
    b = battles(sec.get('bot orders (ai-track)')); shots = list(rows(sec.get('shots and hits (shots)'))); runs = sorted({s.get('run') for s in shots if s.get('run') is not None})
    byid = {r[0].get('general'): r for r in b if r[0].get('general')}; res = {}; starts = [s for s in shots if s.get('kind') == 'start' and isinstance(s.get('t'), (int, float))]
    for i, (side, mode, mid, rest) in enumerate(found):
        if mid in byid: t = byid[mid]; how = 'by id'
        elif len(b) == len(found): t = b[i]; how = 'by order'
        else:
            t, n, how = None, None, f'not cut: {len(b)} battles in the track, {len(found)} with the general'
        if t is not None:   # the shots of this battle: the run that began last before the track's head row (both carry the game's clock)
            at = t[0].get('time'); n = max((s for s in starts if at is not None and s['t'] <= at + 5), key=lambda s: s['t'], default={}).get('run') if starts else None
            if n is None and len(runs) == len(b): n = runs[b.index(t)]
        res[mid] = (t, [s for s in shots if s.get('run') == n] if n is not None else None, how)
    return res

def bridge(ids):
    """what the general was told and answered, per match id, from every bridge log"""
    out = {i: [] for i in ids}
    for p in BRIDGES:
        if not os.path.exists(p): continue
        for l in open(p, errors='replace'):
            if '"game-' not in l: continue
            m = re.search(r'"match": ?"(game-[\w-]+)"', l)
            if m and m[1] in out: out[m[1]].append(l if l.endswith('\n') else l + '\n')
    return out

def pull(days, out, all_versions, tests=False):
    os.makedirs(out + '/runs', exist_ok=True); sp = out + '/seen.json'; seen = json.load(open(sp)) if os.path.exists(sp) else {}; made = []
    for day in days:
        try: objs = [o for o in json.loads(rc('lsjson', '-R', '--metadata', BUCKET + f'logs/{day}/') or '[]') if not o.get('IsDir')]
        except subprocess.CalledProcessError as e: print(f'{day}: cannot list ({e.stderr.strip()[-120:]})'); continue
        for o in objs:
            md = o.get('Metadata') or {}; key = f'{day}/{o["Path"]}'
            if seen.get(key) == o['ModTime']: continue
            if not all_versions and '-dev' not in md.get('version', ''): seen[key] = o['ModTime']; continue   # the general is in dev builds only, so far
            text = gzip.decompress(rc('cat', BUCKET + f'logs/{key}', binary=True)).decode('utf-8', 'replace'); sec = sections(text); log = sec.get('MelonLoader/Latest.log', '')
            found = [f for f in dict.fromkeys(GENERAL.findall(log))]; real = [f for f in found if tests or f[1] != 'offline test']
            if found:
                parts = cut(sec, found); told = bridge([f[2] for f in found]); build = re.search(r'FA_BUILD ([^\n\r]*)', log)
                for side, mode, mid, rest in real:
                    d = f'{out}/runs/{mid}'; os.makedirs(d, exist_ok=True); track, shots, how = parts[mid]
                    open(d + '/Latest.log', 'w').write(log)
                    if track: open(d + '/ai-track.jsonl', 'w').write(''.join(json.dumps(r) + '\n' for r in track))
                    if shots: open(d + '/shots.jsonl', 'w').write(''.join(json.dumps(r) + '\n' for r in shots))
                    if sec.get('match snapshots (MatchLog)'): open(d + '/match.log', 'w').write(sec['match snapshots (MatchLog)'])
                    open(d + '/general.jsonl', 'w').writelines(told[mid])
                    st = [json.loads(l) for l in told[mid]]; head = (track or [{}])[0]
                    meta = dict(match=mid, day=day, session=md.get('session'), player=md.get('player'), steamid=md.get('steamid'), country=md.get('country'), version=md.get('version'), upload=md.get('kind'), uploaded=o['ModTime'],
                                build=build[1].strip() if build else None, side=side, mode=mode, flags=rest.strip(' ,\r'), map=head.get('map') or md.get('map'), scenario=head.get('scenario'), humans=head.get('humans'), fight=md.get('match') or None,
                                cut=how, track_rows=len(track or []), track_seconds=max((r.get('t', 0) for r in track or [] if isinstance(r.get('t'), (int, float))), default=0), shots=len(shots) if shots is not None else None,
                                asked=len(st), answered=sum('answer' in x for x in st), refused=sum('refused' in x for x in st), errors=sum('error' in x for x in st), rulebooks=sorted({x['rulebook'] for x in st if x.get('rulebook')}),
                                replay=None, source=f'logs/{key}')
                    json.dump(meta, open(d + '/meta.json', 'w'), indent=1); made.append(meta)
            seen[key] = o['ModTime']
        json.dump(seen, open(sp + '.tmp', 'w')); os.replace(sp + '.tmp', sp)
    # one file with every answer, as the test matches have it, for report.py, study.py and lessons.py
    with open(out + '/ai-general.jsonl.tmp', 'w') as f:
        for d in sorted(os.listdir(out + '/runs')):
            if os.path.exists(f'{out}/runs/{d}/general.jsonl'): f.write(open(f'{out}/runs/{d}/general.jsonl').read())
    os.replace(out + '/ai-general.jsonl.tmp', out + '/ai-general.jsonl')
    return made

def line(m):
    return f"{m['match']}  {m['day']}  {m.get('player') or '?':16.16}  {m.get('version') or '?':16}  {m.get('map') or '?':10.10}  {m['mode'][:14]:14}  {int(m.get('track_seconds') or 0) // 60:3} min  asked {m['asked']:3} answered {m['answered']:3} refused {m['refused']} errors {m['errors']}  {m['cut']}"

def main():
    p = argparse.ArgumentParser(); p.add_argument('what', choices=['pull', 'list']); p.add_argument('days', nargs='*'); p.add_argument('--out', default=OUT); p.add_argument('--all-versions', action='store_true'); p.add_argument('--tests', action='store_true'); a = p.parse_args()
    if a.what == 'pull':
        now = datetime.datetime.now(datetime.timezone.utc); days = a.days or [(now - datetime.timedelta(days=1)).strftime('%F'), now.strftime('%F')]
        made = pull(days, a.out, a.all_versions, a.tests); print(f'{len(made)} records written or renewed from {", ".join(days)}')
        for m in made: print(line(m))
    else:
        ms = [json.load(open(f'{a.out}/runs/{d}/meta.json')) for d in os.listdir(a.out + '/runs') if os.path.exists(f'{a.out}/runs/{d}/meta.json')]
        for m in sorted(ms, key=lambda m: m['uploaded'], reverse=True): print(line(m))
if __name__ == '__main__': main()
