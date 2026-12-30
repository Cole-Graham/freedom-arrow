"""Unit limits for the general's bots in the PUBLIC 1.0.0, counted on the server (Osama 29 Dec 2026, 21:57: "he can have unlimited points for deck building but he can't bring above the unit limit"; 23:10: "it doesnt need a patch right its server
side?"; Virgil V394). Builds from 611 on count by themselves (CommanderLimits.cs): they have no table here and this file leaves them alone.
The rule is the deck editor's: of one unit at most its number in the specialization, the first of the deck's two that has the unit counts.
WHAT IS COUNTED: only what the general asked for by name and got. The game says so in "requests": "1 PLA ZTZ-100 bought for A". It does not say what the bots' own staff buys, and not what comes home, so planes have no limit here.
ONCE AND ONLY ONCE. A line stays in the state for 45 s, and two equal purchases give two equal lines. So every answer with purchases carries a stamp: one more buy line for each bot, first in its list, a flight of SEAD planes with a name no unit has ("~17~"). The game looks at
flights before anything else and answers "flight of ~17~: no SEAD plane of that name in the deck" in the same list, in the order of time; each stamp is used once. What stands behind a stamp both states show is compared line by line: the new lines are the purchases since then. He never sees the stamps.
Without a common stamp (the first minute, a gap): what must have gone and what must still be there is known from the time (45 s); if more than one reading is left, the one with the fewest purchases counts and the match's record says "unsure".
What it can not see: the second squad that rides along on free seats. The game picks it itself and the line names only the first (match 466b8ee6: 47 such squads), and nothing else in the public state tells the kind. So some infantry can still go over.
What it can miss: with two questions at most 22 s apart, nothing (the game asks after 16 s at the latest). In a longer pause (one in 789 questions of 29 Dec) a purchase can come and go unseen, or look like an old one ("gaps", "unsure" in the record), and one that is made in the seconds while his next answer is on the way. It then lets him have one too many; it never takes away one he may have.
With his_buys_always the limits step aside (ALWAYS). Nothing here may stop a question: any fault switches the limits off for that match and says why (Limits.off).
limits.py PACKAGE.bamod VANILLA_DIR [BUILD...]: writes the table of that package into unit-limits.json beside this file, also under the other build numbers"""
import json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__)); FILE = os.path.join(HERE, 'unit-limits.json'); SHOWN = 45; MARK = re.compile(r'~\d+~')
RULE = 'A bot may bring of one unit only as many as a player\'s deck allows, for the whole match; what is destroyed is used up. "max" in the deck text is that number, "unit_limits" shows how many of them YOU have bought by name (what the staff buys by itself is not counted, planes have no limit). Never ask for a unit with none left: it is taken off your list. Plan with other units of that bot\'s deck, or with another bot whose deck has it.'
ALWAYS = 'his_buys_always is on: a list that stands until it is bought would be wiped by the stamp'      # Virgil V399: 40 of 40 on the purchase code of 1.0.0, 0 of 40 with it off
def plain(n): return re.sub(r'\s+', ' ', str(n)).strip().lower()
def table(build, path=None):
    """{plain name: {"name", "specs": {spec: number}, "plane"}} of a build; no entry for the build: None; a broken file: an exception, the caller switches off"""
    if type(build) is not int: return None
    t = json.load(open(path or FILE)).get(str(build))
    if t is None: return None
    out = {}
    for n, r in t.items():
        if not isinstance(r, dict) or not isinstance(r.get('specs'), dict) or not all(type(x) is int and x > 0 for x in r['specs'].values()): raise ValueError(f'unit {n!r}: {r!r}')
        out[plain(n)] = {**r, 'name': n.strip()}
    return out
class Limits:
    """one match"""
    def __init__(self, path=None): self.path, self.tab, self.off, self.t, self.lines, self.used, self.told, self.stamp, self.asked, self.unsure, self.since = path, None, '', None, {}, {}, {}, 0, set(), 0, None; self.gaps = 0; self.opening = set()      # (bot, unit, group) of his answers in the deployment phase: only those lines outlive his next list
    def fail(self, why): self.off = self.off or str(why)[:200]; return None
    # ---- the count
    def fresh(self, bot, now, t):
        """the lines of this state that were not in the last one"""
        had = self.lines.get(bot, []); before = [x for x, _, _ in had]; pt = self.t
        if pt is None or t - pt > SHOWN + 1: k = len(had); self.gaps += pt is not None and not had == now == []      # the first state, or all of the old lines are gone by now: what was bought and went in between was never seen
        else:
            both = [x for x in now if MARK.search(x) and x in before]
            if both:
                i, j = before.index(both[-1]), now.index(both[-1]); behind = before[i + 1:]
                if now[j + 1:j + 1 + len(behind)] != behind: raise ValueError(f'bot {bot}: the lines behind stamp {both[-1]} changed')
                k = i - j      # so many of the oldest are gone; below 0: older ones than we knew, impossible
                if k < 0 or before[k:] != now[:len(before) - k]: raise ValueError(f'bot {bot}: the lines before stamp {both[-1]} changed')
            else:
                cut = next((n for n, x in enumerate(now) if MARK.search(x)), len(now)); head = now[:cut]      # this stamp went out after the last state: what stands behind it is new, only the lines before it are in question
                must, may = sum(1 for _, _, seen in had if seen <= t - SHOWN - 1), sum(1 for _, prev, _ in had if prev <= t - SHOWN + 1); fits = [k for k in range(must, max(must, may) + 1) if before[k:] == head[:len(before) - k]]
                if not fits:      # an earlier doubt was settled the wrong way: the times are not what we thought, the order of the lines still holds
                    fits = [k for k in range(len(before) + 1) if before[k:] == head[:len(before) - k]]; had = [(x, pt, pt) for x, _, _ in had]
                k = fits[0]
                if len({tuple(sorted(head[len(before) - f:])) for f in fits}) > 1: self.unsure += 1
        new = now[len(before) - k:]; self.lines[bot] = had[k:] + [(x, t if pt is None else pt, t) for x in new]; return new
    def bought(self, line):
        """(name in the table or as written, how many) of a purchase line. The ride stands behind " in ": the longest name of the table that fits decides"""
        m = re.fullmatch(r'(\d+) (.+) bought for [A-D]', line.strip(), re.S)
        if not m: return None
        what = plain(m[2]); names = [n for n in self.tab if what == n or what.startswith(n + ' in ')]; return (max(names, key=len) if names else re.split(r' in ', what)[0]), int(m[1])
    def limit(self, bot, n):
        r = self.tab.get(n)
        return None if not r or r.get('plane') else next((r['specs'][str(s)] for s in bot.get('specs') or [] if str(s) in r['specs']), None)
    # ---- what the general reads
    def see(self, st):
        """the state for him: without the stamps, with what is left. The state itself is not touched"""
        if self.off: return self.clean(st)
        try:
            t = st.get('t')
            if 'buy_always' in (st.get('words') or []): raise ValueError(ALWAYS)
            if self.tab is None:
                self.tab = table(st.get('build'), self.path)
                if self.tab is None: self.fail(f"no table for build {st.get('build')}"); return st
                if type(t) is int and t > SHOWN: self.fail(f'the match was already running (t={t}): what he bought before is not known'); return st
                self.since = t
            if type(t) is not int or self.t is not None and t < self.t: raise ValueError(f'time {self.t} -> {t}')
            for b in st['bots']:
                used = self.used.setdefault(b['bot'], {})
                for x in self.fresh(b['bot'], [r for r in b.get('requests') or [] if isinstance(r, str)], t):
                    if (q := self.bought(x)): used[q[0]] = used.get(q[0], 0) + q[1]
            # A later order can reuse the same bot, unit and group. Once the
            # opening line leaves the queue, that key no longer reserves stock.
            if self.opening and st.get('phase') != 'deployment':
                bots = {b['bot']: b for b in st['bots']}
                self.opening = {(bot, x, group) for bot, x, group in self.opening
                                if bot not in bots or self.pending(bots[bot], x, group)}
            self.t = t; out = json.loads(json.dumps(self.clean(st))); say = False
            for b in out['bots']:
                left = {}
                for n, k in self.used.get(b['bot'], {}).items():
                    m = self.limit(b, n)
                    if m is not None: left[self.tab[n]['name']] = f'{k} of {m} used, ' + ('NONE LEFT' if k >= m else f'{m - k} left')
                if left: b['unit_limits'] = left; say = True
                if (no := self.told.pop(b['bot'], None)): b['requests'] = (b.get('requests') or []) + no
                if isinstance(b.get('deck'), str): b['deck'] = self.deck(b); say = True
            if say: out['unit_limits_rule'] = RULE
            return out
        except Exception as e: self.fail(f'{type(e).__name__}: {e}'); return self.clean(st)
    @staticmethod
    def clean(st):
        try: out = json.loads(json.dumps(st)); rows = [b for b in out['bots'] if isinstance(b, dict)]
        except Exception: return st
        for b in rows:
            for k, p in (('requests', r'(flight of )?~\d+~: '), ('still_to_buy', r'\d+ ~\d+~ ')):
                if isinstance(b.get(k), list):
                    b[k] = [x for x in b[k] if not (isinstance(x, str) and re.match(p, x))]
                    if not b[k] and k == 'still_to_buy': del b[k]
            if isinstance(b.get('saving_for'), str) and MARK.search(b['saving_for']): del b['saving_for']
        return st if out == st else out
    def deck(self, b):
        """ "max 2" behind the price of every unit with a limit: one pass, the longest name first, so no name is found inside another one"""
        names = {n: m for n in self.tab if (m := self.limit(b, n)) is not None}
        if not names: return b['deck']
        p = re.compile(r'(?<=[=,:] )(' + '|'.join(re.escape(self.tab[n]['name']) for n in sorted(names, key=len, reverse=True)) + r')( \d+)(?= \(|, |; | \||$)'); head, mid, rest = b['deck'].partition('; rides for squads'); return p.sub(lambda m: f'{m[1]}{m[2]} max {names[plain(m[1])]}', head) + mid + rest
    # ---- his answer
    def meant(self, bot, asked):
        """the units the game would take for this name (AiBuy: the same name, else every one with that in its name), of this bot's deck"""
        n = plain(asked)
        if not n: return []
        if n in self.tab: return [n]
        return [x for x in self.tab if n in x and any(str(s) in self.tab[x]['specs'] for s in bot.get('specs') or [])]
    def cut(self, st, ans):
        """takes off his buy lines what is over the limit and puts the stamps in; gives back what went. Without limits the answer stays as it is"""
        if self.off or not isinstance(ans.get('buy'), list): return []
        keep, gone, old = [], [], ans['buy']
        try:
            if any(k.split('@')[0] == 'his_buys_always' and v > 0 for k, v in (ans.get('tune') or {}).items()): raise ValueError(ALWAYS)
            bots = {b['bot']: b for b in st['bots']}; took = {}; most = self.lines_most; early = type(st.get('t')) is int and st['t'] < 170
            for q in old:
                b = bots.get(q.get('bot')); names = self.meant(b, q.get('unit', '')) if b else []; lim = {x: self.limit(b, x) for x in names}
                if not names or any(v is None for v in lim.values()): keep.append(q); continue      # no such unit (the game says so), or one without a limit fits the name
                used = self.used.get(q['bot'], {}); left = {x: max(0, lim[x] - used.get(x, 0) - took.get((q['bot'], x), 0) - (self.waits(b, x, q) if early else 0)) for x in names}; x = max(names, key=lambda k: left[k]); free, n = left[x], max(0, int(q.get('count', 1)))
                if n > min(left.values()): q = {**q, 'unit': self.tab[x]['name']}      # his name fits several units and one of them has too few left: the one that has the most, by its full name
                took[q['bot'], x] = took.get((q['bot'], x), 0) + min(n, free)
                if n <= free: keep.append(q); continue
                name = self.tab[x]['name']; gone.append(dict(bot=q['bot'], unit=name, asked=n, left=free, limit=lim[x])); say = f'{name}: ' + (f'none left, {lim[x]} is the limit of this bot. NOT bought, choose another unit' if free <= 0 else f'only {free} left of {lim[x]}, not {n}'); l = self.told.setdefault(q['bot'], []); say in l or l.append(say)
                if free > 0: keep.append({**q, 'count': free})
            out = []; now = {q['bot'] for q in keep if q.get('bot') in bots}
            if st.get('phase') == 'deployment': self.opening |= {(q['bot'], x, str(q.get('group') or 'A')) for q in keep if q.get('bot') in bots for x in self.meant(bots[q['bot']], q.get('unit', ''))}
            else:
                for bot in [b for b in bots if b in now | self.asked]:
                    self.stamp += 1; out.append(dict(bot=bot, unit=f'~{self.stamp}~', count=1, group='A', flight=True)); mine = [q for q in keep if q.get('bot') == bot]; keep = [q for q in keep if q.get('bot') != bot] + mine[:most]
            self.asked = now; ans['buy'] = out + keep; return gone
        except Exception as e: self.fail(f'{type(e).__name__}: {e}'); ans['buy'] = old; return []
    @staticmethod
    def pending(b, x, group):
        total = 0
        for line in b.get('still_to_buy') or []:
            m = re.fullmatch(r'(\d+) (.+) for ([A-D])', line, re.S) if isinstance(line, str) else None
            if m and m[3] == group:
                what = plain(m[2])
                if what == x or what.startswith(x + ' in '):
                    total += int(m[1])
        return total
    def waits(self, b, x, q):
        return sum(self.pending(b, x, group) for bot, name, group in self.opening
                   if bot == b['bot'] and name == x and group != (q.get('group') or 'A'))
    lines_most = 3      # buys_per_answer of the game (3) stays his; the game is told one more, for the stamp
    def record(self): return {'off': self.off} if self.off else {'since': self.since, 'unsure': self.unsure, 'gaps': self.gaps, 'used': {str(b): dict(u) for b, u in self.used.items() if u}}
def build(package, vanilla):
    import zipfile
    z = zipfile.ZipFile(package); u = 'UserData/FreedomArrow/'
    def tab(t, f):
        d = {r['Id']: r for r in json.load(open(os.path.join(vanilla, t + '.json')))}
        for k, v in json.loads(z.read(u + 'constants/' + f)).items():
            if v is None: d.pop(int(k), None)
            else: d.setdefault(int(k), {'Id': int(k)}).update(v)
        return d
    U = tab('Units', 'units.json'); out = {}
    for r in tab('SpecializationAvailabilitiesJson', 'specialization_availabilities.json').values():
        q = U.get(r['UnitId'])
        if q and q.get('Name') and r['MaxAvailabilityXp0'] > 0:
            e = out.setdefault(re.sub(r'\s+', ' ', q['Name']).strip(), {'specs': {}}); s = str(r['SpecializationId']); e['specs'][s] = max(e['specs'].get(s, 0), r['MaxAvailabilityXp0'])      # two units of one name: the larger number
            if q.get('Type') == 16: e['plane'] = 1
    return str(json.loads(z.read(u + 'pla-build.json'))['build']), out
if __name__ == '__main__':
    b, t = build(*sys.argv[1:3]); d = json.load(open(FILE)) if os.path.exists(FILE) else {}; d.update({x: t for x in [b, *sys.argv[3:]]}); open(FILE, 'w').write(json.dumps(d, ensure_ascii=False, sort_keys=True) + '\n'); print('builds', sorted(d), len(t), 'units')
