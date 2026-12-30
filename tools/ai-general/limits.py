"""Unit limits for the general's bots (Osama 29 Dec 2026, 21:57: "can we make sure the AI follows unit limitations on deck building? he can have unlimited points for deck building but he can't bring above the unit limit"; Virgil V382).
The rule of the game's deck editor (DeckHelper.GetMaxAvailabilityXp0, build 27569374): of one unit a deck holds at most its number in the specialization (MaxAvailabilityXp0), one card = one unit; the first of the deck's two
specializations that has the unit counts. A squad's transport comes with the squad's card and is not counted; a vehicle bought on its own card is.
On the server, for games that do not know the rule themselves: the purchases he asked for come back in the state ("requests": "1 PLA ZTZ-100 bought for A", each for 45 s), they are counted for each bot, a buy line over the limit is
cut and he is told what is left. The server does not see what the bots' own staff buys (about a fifth to a third of the purchases) and not which planes came home, so planes are not counted here. The game itself
refuses at the purchase from build 611 on ("unit_limits" in its state): then this file only passes its numbers on.
limits.py PACKAGE.bamod VANILLA_DIR : adds the numbers of that build to unit-limits.json beside this file"""
import json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__)); FILE = os.path.join(HERE, 'unit-limits.json'); SEEN = 45
RULE = 'A bot may bring of one unit only as many as a player\'s deck allows, for the whole match; what is destroyed is used up. "unit_limits" shows what each bot has used of the units it bought, "max" in the deck text is the limit. Never ask for a unit with none left: it cannot be bought any more. Plan with other units of that bot\'s deck, or with another bot whose deck has it.'
_cache = {}
def load():
    try: t = os.path.getmtime(FILE)
    except OSError: return {}
    if _cache.get('t') != t: _cache.update(t=t, d=json.load(open(FILE)))
    return _cache['d']
def plain(n): return re.sub(r' \(\d+\)$', '', str(n).strip())
class Match:
    """what each bot of one match has bought"""
    def __init__(self): self.said, self.used, self.asked, self.told, self.last = {}, {}, {}, {}, None
    def table(self, st):
        d = load(); b = str(st.get('build') or ''); return d.get(b) or (d[max(d, key=int)] if d else {})
    def limit(self, tab, bot, unit):
        r = tab.get(plain(unit))
        if not r or r.get('plane'): return None
        return next((r['specs'][str(s)] for s in bot.get('specs') or [] if str(s) in r['specs']), None)
    def news(self, bot, lines, t):
        """the lines of the last 45 s, oldest first: which ones are new. The list now = the list before without its oldest lines + the new ones; how many of the oldest may be gone follows from when they were first seen"""
        old = self.said.get(bot, []); prev = self.last if self.last is not None else t
        must = sum(1 for _, seen, _ in old if seen <= t - SEEN); may = sum(1 for _, _, before in old if before <= t - SEEN)      # seen in the state of time "seen", not yet in the one of time "before"
        drop = next((d for d in range(must, len(old) + 1) if [x for x, _, _ in old[d:]] == lines[:len(old) - d] and (d <= may or d == len(old))), None)
        if drop is None: drop = next((d for d in range(len(old) + 1) if [x for x, _, _ in old[d:]] == lines[:len(old) - d]), len(old))
        fresh = lines[len(old) - drop:]; self.said[bot] = old[drop:] + [(x, t, prev) for x in fresh]; return fresh
    def see(self, st):
        """counts, and gives back a copy of the state with what is left; the state as it is when there is nothing to say"""
        tab = self.table(st); t = st.get('t')
        if any('unit_limits' in b for b in st.get('bots', [])): return {**st, 'unit_limits_rule': RULE}      # the game counts and refuses by itself
        if not tab or st.get('v') != 2 or not isinstance(t, int): return st
        out = json.loads(json.dumps(st)); any_ = False
        for b in out['bots']:
            lines = [r for r in b.get('requests') or [] if isinstance(r, str)]; used = self.used.setdefault(b['bot'], {})
            for r in self.news(b['bot'], lines, t):
                m = re.match(r'(\d+) (.+?)(?: in .+)? bought for [A-D]$', r)
                if m: used[plain(m[2])] = used.get(plain(m[2]), 0) + int(m[1])
            left = {}
            for u, n in used.items():
                l = self.limit(tab, b, u)
                if l is not None: left[u] = f'{n} of {l} used' + (', NONE LEFT' if n >= l else f', {l - n} left')
            no = [x for x in self.told.pop(b['bot'], [])]
            if no: b['requests'] = (b.get('requests') or []) + no
            if left: b['unit_limits'] = left; any_ = True
            if b.get('deck'):
                any_ = True
                for name in sorted(tab, key=len, reverse=True):
                    l = self.limit(tab, b, name)
                    if l is not None and name in b['deck']: b['deck'] = re.sub(re.escape(name) + r'((?: \(\d+\))? \d+)(?!\d| max)', lambda m: name + m[1] + f' max {l}', b['deck'])
        self.last = t
        if any_: out['unit_limits_rule'] = RULE
        return out
    def cut(self, st, ans):
        """buy lines over the limit go, larger numbers come down to what is left; he hears of it with the next state"""
        tab = self.table(st)
        if not tab or st.get('v') != 2 or not isinstance(ans.get('buy'), list) or any('unit_limits' in b for b in st.get('bots', [])): return []
        bots = {b['bot']: b for b in st['bots']}; keep, gone, took = [], [], {}
        for q in ans['buy']:
            b = bots.get(q.get('bot')) if isinstance(q, dict) else None; l = self.limit(tab, b, q.get('unit', '')) if b else None
            if l is None: keep.append(q); continue
            n = q.get('count', 1); n = int(n) if isinstance(n, (int, float)) and not isinstance(n, bool) else 1; k = (q['bot'], plain(q['unit'])); used = self.used.get(q['bot'], {}).get(k[1], 0); free = l - used - took.get(k, 0)
            if n <= 0 or free >= n: took[k] = took.get(k, 0) + max(n, 0); keep.append(q); continue
            gone.append({'bot': q['bot'], 'unit': k[1], 'asked': n, 'left': max(free, 0), 'limit': l}); say = f'{k[1]}: ' + (f'none left, {l} is the limit of this bot. NOT bought, choose another unit' if free <= 0 else f'only {free} left of {l}')
            t = self.told.setdefault(q['bot'], []); say in t or t.append(say)
            if free > 0: took[k] = took.get(k, 0) + free; keep.append({**q, 'count': free})
        ans['buy'] = keep; return gone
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
        if q and q.get('Name'):
            e = out.setdefault(q['Name'].strip(), {'specs': {}}); s = str(r['SpecializationId']); e['specs'][s] = max(e['specs'].get(s, 0), r['MaxAvailabilityXp0'])      # two units of one name: the larger number
            if q.get('Type') == 16: e['plane'] = 1
    return str(json.loads(z.read(u + 'pla-build.json'))['build']), out
if __name__ == '__main__':
    b, t = build(*sys.argv[1:3]); d = load() or {}; d[b] = t; open(FILE, 'w').write(json.dumps(d, ensure_ascii=False, sort_keys=True) + '\n'); print('build', b, len(t), 'units;', 'builds in the file:', sorted(d, key=int))
