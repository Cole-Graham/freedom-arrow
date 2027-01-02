"""SEAD planes in groups by match time, for the general's bots of the PUBLIC BUILDS 615 (1.0.0c), 626 (1.0.0d, a hotfix of 615 with the same AI code, tag gameplay/1.0.0d-b626) AND 631 (1.0.0e, a hotfix of 626 with the same AI code but for the server's address, tag gameplay/1.0.0e-b631) ONLY (Osama 30 Dec 2026, 02:19: "Deepseek should bring out SEAD missiles in 2-3 groups instead of single"; "maybe after 10 minutes he brings sead in groups of
2 and then after 25 minutes its groups of 3"; Virgil V432, V472, V474; TARS #865). Every other build from 616 on does it itself (AiBuy.SeadGroup), 609 and 611 keep what they have. A NEW PUBLIC HOTFIX NEEDS ITS NUMBER IN BUILDS: 626 was forgotten on 31 Dec 2026 and the groups were off for a day (V714); 631 was added before it went public (V1031).
AND FROM 632 (1.0.1) ON, with sead_per_bot 1 (Virgil V1047): those games make groups of their own, but one for the whole team, two planes and from 25:00 on three (AiBuy.SeadGroup, MateSeads). Osama, 31 Dec 2026, 17:41: each player sends his own ("he shhould send out 6 total"). So the server leads them as it leads 626: OVER goes
out with every answer. sead_two_at 0: no group of the game's own. air_share 0: the purse for planes is not locked; with it locked the staff buys ONE SEAD plane as soon as a long-range SAM is known (AiBuy.StaffPlanes), which no brake holds, and that one plane calls our group off. Without the lock the buying is that of 626. A later
game that makes the groups of each player itself says so with the word WORD in "words" and is left alone.
Before sead_two_at: nothing here. From then on:
 - THE BRAKE. In 615 the staff buys a strike plane and one SEAD plane behind it; a single SEAD plane is only ever bought that way (Cover). strike_every, sent for every bot, stops both. Fighters and everything on the ground go on.
 - THE GROUP. One bot pays all of it when its purse covers it; else the bots pay it together. Each plane is a "flight" line, which the game starts in its next look at that bot. A line goes out only when the PURSE of its bot covers it.
   What is really left counts: "max N" of the deck text first, unit_limits once a plane was used. A bot mixes two SEAD models before a group gets smaller; a group gets smaller only when the decks have no more planes, never for lack of money.
 - THE STRIKE PLANE. In the same answer the brake is off for the bots of the group that still have STRIKE in the purse, for strike_behind seconds (45; round 3: round3_strike_behind, Virgil V845 B): the staff picks plane and bombs by the target, as always.
 - WHEN. A known long-range SAM or his own request: as soon as the purses cover the group. Else only with money for the strike plane. Not while a SEAD plane is up, not before the pause of the staff, longer when no strike plane followed the last group.
   A bot that has just lost planes sits out as long as its staff does (100 s for each plane of the last 5 min).
 - THE FLOOR (strike_gap_max, 300 s, 0: none). When the team has bought no strike plane for that long, the brake is off until one is up, also in an answer that starts a group (TARS #866). The staff then buys strike plane and ONE SEAD plane: meant so, counted as "floor" (Virgil V474: about 1.5 a match).
 - NO GROUP POSSIBLE. With fewer than two SEAD planes left in all decks the brake is off for good: the staff buys as always.
 - THE NEXT ANSWER replaces every line that is not bought yet, and one in twelve comes under 4 s after the last. So the answer behind a group waits until HOLD seconds have gone since the group left (hold()).
 - HIS OWN SEAD LINES are bought one by one in 615. They are taken out and make the group due. He keeps the last word: "alone": true buys that one plane by itself, and in that answer no group starts.
 - PER PLAYER (sead_per_bot 1; Osama 31 Dec 2026, 17:41: "if there's 3 players and his logic says he needs 2 sead, he shhould send out 6 total"; Virgil V730, V742). The step of the time is for EACH bot: the group wanted is step x bots (3v3: 3, 6, 9; the number of bots is read).
   Each bot gives its own share when it can; who has fewer planes left gives what it has. When every share is there the group goes at once. Else it waits from the moment it is due, sead_wait seconds at most, then it goes with what the purses cover together: who has more money gives one more for who
   has too little; never fewer than without this rule. His order for a group lives as long as the group waits (else 90 s), and "no_planes": true ends it. One plane for each bot before sead_two_at only from sead_one_at on (0: not at all, as before). The record says wanted, flew and short: why a bot gave less (money, decks, rest).
ready() and most() are the one check for the text he reads and for what is done here: without a deck (the bridge was restarted in the match), with the switch off, in another build, after a fault or with fewer than two planes left neither happens."""
import re, time
NAMES = {'sead_two_at': 0, 'sead_three_at': 1e9, 'strike_gap_max': 300, 'strike_behind': 45, 'sead_per_bot': 0, 'sead_wait': 120, 'sead_one_at': 0, 'sead_floor_waits': 0}; BUILDS = (615, 626, 631); FROM, WORD, OVER = 632, 'sead_per_bot', {'sead_two_at': 0, 'air_share': 0}; EVERY, OFF, STRIKE, ALONE, HOLD = 100, 3600, 330, 240, 6
def over(st, tune):
    """a game from 632 on that the server leads: it has groups of its own, for the team and not for each player"""
    b = st.get('build'); return type(b) is int and b >= FROM and b not in BUILDS and tune.get('sead_per_bot', 0) > 0 and tune.get('sead_two_at', 0) > 0 and WORD not in (st.get('words') or [])
def leads(st, tune):
    """does the server make the SEAD groups of this game"""
    return st.get('build') in BUILDS or over(st, tune)
def size(t, tune):
    """how many SEAD planes start together at this second; two_at 0 or missing: always one, as before"""
    n = {k: tune.get(k, v) for k, v in NAMES.items()}
    if n['sead_two_at'] <= 0 or t < n['sead_two_at']: return 1
    return 3 if t >= n['sead_three_at'] else 2
def each(t, tune):
    """planes of each bot with sead_per_bot; 0: no groups at this second"""
    one = tune.get('sead_one_at', 0); return k if (k := size(t, tune)) > 1 else int(one > 0 and t >= one and tune.get('sead_two_at', 0) > 0)
def plain(n): return re.sub(r'\s+', ' ', str(n)).strip().lower()
class Groups:
    """one match"""
    def __init__(self): self.decks, self.caps, self.off, self.at, self.free, self.asked, self.had, self.lost, self.alone, self.t, self.left_at, self.seen, self.after, self.struck = {}, {}, '', -9999, {}, -9999, {}, {}, False, None, None, None, False, None; self.due = None; self.kept = None; self.waits = False; self.first = -9999; self.sum = {'groups': [], 'strikes_before': 0, 'strikes_after': 0, 'longest_without_strike': 0, 'alone': 0, 'floor': 0}
    def ready(self, st, tune):
        """before he is asked: learns the decks from the first state. True: groups are made in this match, from sead_two_at on"""
        try:
            if tune.get('sead_two_at', 0) <= 0 or st.get('v') != 2 or not leads(st, tune) or self.off: return False
            if not self.decks and any(b.get('sead_planes') for b in st['bots']):
                self.decks = {b['bot']: [p for p in b.get('sead_planes') or [] if p['price'] > 0] for b in st['bots']}
                for b in st['bots']:      # "SEAD = MiG-35 230 max 2, ..." of the deck text
                    d = re.sub(r'\s+', ' ', str(b.get('deck') or '')).lower(); self.caps[b['bot']] = {p['name']: int(m[1]) if (m := re.search(re.escape(plain(p['name'])) + r' \d+ max (\d+)', d)) else 9 for p in self.decks[b['bot']]}
            return bool(self.decks)
        except Exception as e: self.off = f'{type(e).__name__}: {e}'[:200]; return False
    def hold(self, started, now=time.monotonic, sleep=time.sleep):
        """right before the answer leaves"""
        if self.left_at is not None and (w := self.left_at + HOLD - now()) > 0: sleep(min(w, HOLD))
        self.left_at = now() if started else None
    def left(self, b, name):
        m = next((v for k, v in (b.get('unit_limits') or {}).items() if plain(k) == plain(name)), None)
        if m is None: return self.caps.get(b['bot'], {}).get(name, 9)
        m = re.search(r'(\d+) left', m); return int(m[1]) if m else 0
    def shelf(self, b):
        """the bot's SEAD planes that are left, one entry each, the one first that the game itself would take (AiBuy.BestSead: enough missiles, then the price), then its other models"""
        l = [p for p in self.decks.get(b['bot'], []) if self.left(b, p['name']) > 0]
        if not l: return []
        need = min(4, max(p['missiles'] for p in l)); l.sort(key=lambda p: (p['missiles'] < need, p['price'])); return [(p['name'], p['price']) for p in l for _ in range(min(3, self.left(b, p['name'])))]
    def most(self, st, tune):
        """how many can start together at this second: the step by time, never more than the decks have left. 0: fewer than two left, no groups any more"""
        if tune.get('sead_per_bot', 0) > 0:
            k = each(st['t'], tune); n = sum(min(k, len(self.shelf(b))) for b in st['bots']); return 1 if not k else n if n > 1 or k == 1 and sum(len(self.shelf(b)) for b in st['bots']) > 1 else 0
        n = size(st['t'], tune); return n if n < 2 else min(n, left) if (left := sum(len(self.shelf(b)) for b in st['bots'])) > 1 else 0      # at most three of a model counted: enough to know
    def told(self, st, tune):
        """the number he reads: the one step() works with; 1 (planes one by one, no rule text) when no group is possible any more, because his last questions still say 3. 0: he is told nothing, the state is older than the last one"""
        try: return 0 if self.t is not None and st['t'] < self.t else max(1, self.most(st, tune))
        except Exception as e: self.off = f'{type(e).__name__}: {e}'[:200]; return 0
    def group(self, bots, n, strike):
        """{bot: [(name, price)]}, or None. strike: one bot of it must have the money for the strike plane left. The strike plane's bot gives one plane, the others as even as it goes: the purses last longest"""
        s = {b['bot']: self.shelf(b) for b in bots}; m = {b['bot']: b.get('plane_fund') or 0 for b in bots}; cost = lambda k, i: sum(p for _, p in s[k][:i]); got = {}
        if strike:
            lead = [k for k in s if s[k] and m[k] >= cost(k, 1) + STRIKE]
            if not lead: return None
            first = max(lead, key=lambda k: m[k] - cost(k, 1)); got[first] = 1
        else: first = None
        whole = [k for k in s if len(s[k]) >= n and m[k] >= cost(k, n) + (STRIKE if strike else 0)]
        if whole: k = max(whole, key=lambda k: m[k] - cost(k, n)); return {k: s[k][:n]}
        while sum(got.values()) < n:
            free = [k for k in s if got.get(k, 0) < len(s[k]) and m[k] - cost(k, got.get(k, 0) + 1) >= (STRIKE if k == first else 0)]
            if not free: return None
            k = max(free, key=lambda k: m[k] - cost(k, got.get(k, 0))); got[k] = got.get(k, 0) + 1
        return {k: s[k][:i] for k, i in got.items()}
    def shares(self, bots, ready, k, strike):
        """sead_per_bot: ({bot: [(name, price)]}, why a bot gives less than k). Own shares first; then who has more gives one more for who has too little. strike: the 330 of the strike plane are taken off one bot before anything is counted, and it is the bot with which the team buys the
        most planes, then the one with which most bots fly their own share, then the one with the most money left (TARS #915: chosen before the 330 were off, the team bought fewer than it could)"""
        s = {b['bot']: self.shelf(b) for b in bots}; m = {b['bot']: b.get('plane_fund') or 0 for b in bots}; ok = {b['bot'] for b in ready}; cost = lambda b, i: sum(p for _, p in s[b][:i]); own = {b: min(k, len(s[b])) for b in s}
        def plan(lead):
            left = lambda b, i: m[b] - cost(b, i) - (STRIKE if b == lead else 0); pay = {b: max((i for i in range(own[b] + 1) if left(b, i) >= 0), default=0) if b in ok else 0 for b in s}; got = dict(pay)
            while sum(got.values()) < sum(own.values()) and (free := [b for b in got if b in ok and got[b] < len(s[b]) and left(b, got[b] + 1) >= 0]): b = max(free, key=lambda b: left(b, got[b] + 1)); got[b] += 1
            return (sum(got.values()), sum(pay[b] == own[b] for b in s), left(lead, got[lead]) if lead is not None else 0), got, pay
        l = [b for b in s if b in ok and s[b] and m[b] >= cost(b, 1) + STRIKE] if strike else [None]
        if not l: return None, {}
        _, got, pay = max(map(plan, l), key=lambda x: x[0]); short = {b: 'no planes left' if not s[b] else 'rest' if b not in ok else 'money' if pay[b] < own[b] else 'decks' for b in s if pay[b] < k}
        return {b: s[b][:i] for b, i in got.items() if i}, short
    def watch(self, bots, t, after=False):
        """planes that are gone and brought no refund were lost; strike planes that came are counted for the summary and for the floor"""
        if self.seen is None: self.seen = {}
        if after and not self.after: self.after = True; self.struck = t
        if after: self.sum['longest_without_strike'] = max(self.sum['longest_without_strike'], t - self.struck)
        for b in bots:
            up, back = sum((b.get('air') or {}).values()), b.get('refund_coming') or 0; was = self.had.get(b['bot'])
            if was and up < was[0] and back <= was[1]: self.lost.setdefault(b['bot'], []).extend([t] * (was[0] - up))
            st = (b.get('air') or {}).get('strike') or 0; new = max(0, st - self.seen.get(b['bot'], 0)); self.seen[b['bot']] = st
            if new: self.sum['strikes_after' if after else 'strikes_before'] += new; self.struck = t
            self.had[b['bot']] = up, back; self.lost[b['bot']] = [x for x in self.lost.get(b['bot'], []) if t - x <= 300]
    def rests(self, b, t): l = self.lost.get(b['bot'], []); return bool(l) and t - l[-1] < min(300, 100 * len(l))
    def step(self, st, ans, tune, alone=()):
        """changes the answer; gives back what goes into the record, None: nothing to do with this state"""
        if not self.ready(st, tune): return {'off': self.off} if self.off else None
        try:
            t, bots, buy = st['t'], st['bots'], ans.get('buy')
            if self.t is not None and t < self.t: raise ValueError(f'time {self.t} -> {t}')
            self.t = t; n = self.most(st, tune); self.watch(bots, t, n != 1)
            per = tune.get('sead_per_bot', 0) > 0; k = each(t, tune) if per else 0
            if n == 1 and not k: return None
            wait = tune.get('sead_wait', NAMES['sead_wait'])
            none = {'group': 0, 'why': 'fewer than two SEAD planes left in all decks'}; every = tune.get('strike_every', EVERY); behind = tune.get('strike_behind', NAMES['strike_behind'])
            if not n and not per: return none
            if per and self.at < self.struck <= self.at + behind + 30: self.alone = False      # a NEW strike plane since the group left, seen also while no group is possible; one that was up before does not count (TARS #921)
            up = {b['bot']: b.get('air') or {} for b in bots}; sead = {(k, plain(p['name'])) for k, l in self.decks.items() for p in l}
            # his own lines
            mine = [q for q in buy or [] if n and not q.get('flight') and (q.get('bot'), plain(q.get('unit', ''))) in sead]; by_word = [q for q in mine if (q.get('bot'), plain(q.get('unit', ''))) in alone]; mine = [q for q in mine if q not in by_word]; self.sum['alone'] += len(by_word)
            for q in by_word: q['count'] = 1
            if mine: self.first = t if self.asked < 0 else self.first; self.asked = t; buy = [q for q in buy if q not in mine]
            if per and ans.get('no_planes'): self.asked, self.waits = -9999, False      # his newest word: the order is over (Virgil V959 c)
            if not per and self.at > -9999 and t - self.at <= behind + 30 and any(a.get('strike') for a in up.values()): self.alone = False
            rec = {'group': n}; sam, his = bool(st.get('long_range_sams')), t - self.asked <= 90 or self.waits; self.waits = False; self.asked = self.asked if his else -9999; pause = every if sam or his or not self.alone else max(every, ALONE)
            flying = any(a.get('SEAD') for a in up.values()); short = {}; ready = [b for b in bots if not self.rests(b, t)]; got = None
            if not flying and not by_word and t - self.at >= pause and not ans.get('no_planes'):
                if not per: got = self.group(ready, n, True) or (self.group(ready, n, False) if sam or his else None)
                else:
                    (g1, s1), (g2, s2) = self.shares(bots, ready, k, True), self.shares(bots, ready, k, False) if sam or his else (None, {})
                    count = lambda g: sum(map(len, (g or {}).values())); got, short = (g1, s1) if count(g1) >= count(g2) else (g2, s2)      # more missiles go before the strike plane, when a SAM or his word asks
                    least = min(n, size(t, tune)); rec['wanted'] = n; enough = n > 0 and count(got) >= least      # with fewer than two planes left the clock and his order go the same way, only nothing can fly (TARS #918, #921)
                    if self.due is None and (sam or his or enough): self.due = t
                    if self.due is not None and not (sam or his or enough): self.due = None      # a strike group is due only while it can be paid
                    if not enough or ('money' in short.values() or 'rest' in short.values()) and t - self.due < wait:
                        if self.due is not None: rec['waits'] = t - self.due; rec['covers'] = count(got); self.waits = his and t - max(self.due, self.first) < wait      # his order lives as long as the group waits, and at the first question after that
                        if his and not self.waits:      # too few even then: his order is over, and its clock with it when nothing else asks
                            self.asked = -9999; self.due = self.due if sam or enough else None
                        got = None
            elif per: self.due = None
            if not n: return none
            if got:
                self.at, self.asked, self.alone = t, -9999, True; by = {b['bot']: b for b in bots}; lines = []; self.free = {}
                for k, l in got.items():
                    for name in dict(l): lines.append({'bot': k, 'unit': name, 'count': sum(x == name for x, _ in l), 'group': 'A', 'flight': True})
                    if by[k]['plane_fund'] - sum(p for _, p in l) >= STRIKE: self.free[k] = t + behind
                if per: rec.update(flew=sum(map(len, got.values())), waited=t - self.due, lines=len(lines), **({'short': short} if short else {})); self.due = None
                buy = lines + (buy or []); rec['start'] = {k: ', '.join(f'{sum(x == name for x, _ in l)} {name}' for name in dict(l)) for k, l in got.items()}; rec['for'] = 'SAM' if sam else 'his' if his else 'strike'; self.sum['groups'].append([t, sum(map(len, got.values())), len(got), n] if per else [t, n, len(got)])
            gap = tune.get('strike_gap_max', NAMES['strike_gap_max']); late = gap > 0 and t - self.struck >= gap
            # a group waits for the purses: the floor would buy one strike plane with ONE SEAD plane, that one is up, and the group is called off (Virgil V1042: four times in the first four matches). So it stays shut while "waits" stands in the record and is under sead_wait, and never longer than that
            # at a stretch (two waits can follow each other while the decks are empty). The answer a group starts in has no "waits" and opens it as before (TARS #866)
            # Only with sead_floor_waits 1 (Virgil V1058: Osama has not said yes to it); absent or 0: the floor opens as until 1 Jan 2027, 19:03. The seconds count from answer to answer: when an answer comes late the hold is longer, 214 s once (TARS #932)
            held = tune.get('sead_floor_waits', 0) > 0 and late and per and rec.get('waits', wait) < wait and t - (t if self.kept is None else self.kept) < wait; self.kept = (t if self.kept is None else self.kept) if held else None
            if held: late = False; rec['floor_held'] = round(t - self.struck)
            if late: rec['floor'] = round(t - self.struck); self.sum['floor'] += 1
            own = dict(ans.get('tune') or {}); own['strike_every'] = every if late else OFF; own['flight_save'] = 1200      # never fewer planes than asked for: short of money the line is gone with the next answer
            for k, until in self.free.items():
                if t < until and not late: own[f'strike_every@{k}'] = 0
            if got: own['buys_per_answer'] = own.get('buys_per_answer', 3) + (max(2, len(lines)) if per else 2)      # his own three stay his
            ans['tune'] = own
            if buy is not None: ans['buy'] = buy
            return rec
        except Exception as e: self.off = f'{type(e).__name__}: {e}'[:200]; return {'off': self.off}
