"""Artillery of the general's bots, on the server (Osama 31 Dec 2026, 17:46 to 18:03: "the AI definitely doesn't use enough Artillery to break enemy positions, like MLRS and howitzers", "Artillery is howitzers and mlrs, mortars don't count. It's important he has mortars AND
artillery", "Mid game(maybe after 15 minutes) he should have at least one mlrs and one howitzer per player MINIMUM (he can buy more). 30 minutes in he should have two of each PER PLAYER MINIMUM", "He should dump artillery into known positions before attacking", "These are
minimums he can buy more on his own and is encouraged to"; Virgil V731, V737, V738).
WHY IT IS NEEDED. Over eight matches 499 of his buy lines named a rocket launcher and 28 came. The game buys from "your_fund" the first line the fund can pay, so a squad for 60 always goes before a launcher for 250 and the fund never grows (one bot had the Smerch on its list in
94 answers, its fund was never above 172). At 15 minutes one bot of 18 had a launcher and a howitzer, at 30 minutes one of 15 had two of each.
WHAT IT DOES to an answer, for each bot on its own:
 - THE FLOOR: arty_floor_mid of each kind at arty_mid, arty_floor_late at arty_late; it starts arty_lead seconds earlier, because the saving takes time. A kind the deck does not have, or has none left of, is made up with the other. mortar_floor mortars with smoke from mortar_from on.
 - THE HOLD: while a piece is due and the fund is smaller than its price, the other lines of that bot wait (not the AA against a helicopter that is about). The staff's half of the money goes on buying. He picks the piece when his list names one of the kind, else THE HEAVIEST his deck has left.
 - THE TANK BEFORE THE GUN, ONCE (Virgil V902 3, for the lesson SQUADS ALONE DO NOT TAKE IT): his list for a bot is one line, a tank, and the bot has no living tank. Then the line stays as he wrote it, no gun before it, until the tank is there, arty_hold seconds at most; the next such tank
   not before arty_hold seconds after that, so that the gun gets its turn. The mortar of mortar_always stays before both.
 - THE HEAVIEST FIRST (Osama 31 Dec 2026, 18:16: "He should favor heavier artillery pieces by the way. Bigger is better actually"; Virgil V743): arty-cards.json "weight" (of the load the cards of his decks carry, arty-1231/loads.py: Uragan 220 mm, PHL-16 300 mm) = calibre, then the damage of one shell (howitzer) or of one full salvo of the unit's strongest HE load (launcher). Equal weight: the
   cheapest that reaches. A lighter one only when the heavier has no card left, or when the fund cannot pay the heavier one before the minute of the floor: a piece that stands in time goes before weight (Virgil's line), and the next one bought is the heavy one again.
 - NEVER STANDING STILL: a saving that has run arty_hold seconds without the piece lets his whole list through once, writes a log line and starts again (Virgil V753).
 - MORE THAN THE FLOOR: a launcher or howitzer he asks for by himself gets the same hold, as long as the pieces take no more than arty_share of the bot's ground money. Under the floor that share does not count.
 - EARLY: before the floor starts one rocket launcher in the team at most.
 - ROUND 3: arty_make_up 0 (as round3_arty_make_up in tune.json): the fund is not held any more, for the floor or for his own wish, ten minutes before the end the money goes to the attack; what stands fires (Virgil V758).
 - ALWAYS ONE MORTAR (mortar_always, its own number, also while arty_floors is 0; Osama 31 Dec 2026, 21:11: "the AI should always have one mortar at least"; Virgil V785): a bot without a living mortar that has smoke shells buys the cheapest one of its deck before anything
   else, in the opening too, and its other lines wait for that one piece (35 to 120 points). 2S39 and 2S4 have no smoke and do not count, and neither does a slow piece: mortar_aim 6 seconds of aim at most (Osama 22:00: "I mean one that has a low aim time"; Virgil V805), which leaves out the PLL-09 with 12 to 15. A deck without a quick one: "no_quick_mortar" in the record, nothing is bought for it. mortar_floor counts the same way. In the first 5 minutes the game takes one mortar for a bot, a second one only after that. Seven matches before it: 96 % of the time one lived, but six of 21 bots got the first only after 219 to 945 s.
 - NOT COUNTED: kind "missile", the PHL-191 with its two big ones (Virgil V752). He may buy it; a deck that has no other launcher makes the number with howitzers.
 - SHELLS BEFORE THE ATTACK: the zone of a "take" with arty_known points or more known in it gets "fires" with "wait": true (arty_wait 0, as in round 3: shells, but nobody waits), when a launcher or howitzer of the team lives. The group then goes in 15 s after the first shells; when no gun can fire it does not wait (the game's rule).
WHAT IS ALIVE: the state says what was bought of each card ("unit_limits") and how many pieces live in all ("support": Arty), not which. The losses are shared out evenly: right for 91 of 100 looks against the track of six host logs, one off in the others.
Any fault switches it off for that match and says why; the answer then stays as it is."""
import json, os, re
NAMES = {'mortar_always': 0, 'mortar_aim': 6, 'arty_floors': 0, 'arty_mid': 900, 'arty_late': 1800, 'arty_lead': 240, 'arty_floor_mid': 1, 'arty_floor_late': 2, 'arty_share': 0.34, 'mortar_floor': 2, 'mortar_from': 180, 'arty_known': 400, 'arty_wait': 1, 'arty_hold': 300, 'arty_make_up': 1}
BIG = ('MLRS', 'howitzer'); WORD = {'MLRS': 'MLRS', 'howitzer': 'howitzer', 'mortar': 'mortar'}; GROUND = 200 * .75 / 60; FUND = 1.8      # a bot's ground money a second at income 1; what of it comes into "your_fund" (measured, 615 and 626: 1.8 to 1.9)
def cards(path=None): return json.load(open(path or os.path.join(os.path.dirname(os.path.abspath(__file__)), 'arty-cards.json')))
class Arty:
    """one match"""
    def __init__(self, table=None): self.card = table or cards(); self.deck, self.off, self.had, self.spent, self.t = {}, '', {}, {}, None; self.since = {}; self.tanks, self.tank = {}, {}; self.came, self.tubes = {}, {}; self.aim = NAMES['mortar_aim']; self.sum = {'held': 0, 'due': 0, 'own': 0, 'waits': 0}
    def quick(self, x):
        """what counts as "the mortar": smoke shells, and the gun that fires them aims in mortar_aim seconds or less"""
        c = self.card[x]; return c['kind'] == 'mortar' and bool(c['smoke']) and c.get('aim', 99) <= self.aim
    def learn(self, st):
        for b in st['bots']:
            if b['bot'] not in self.deck and isinstance(b.get('deck'), str):
                d = {}
                for n in self.card:
                    m = re.search(r'(?<=[=,:] )' + re.escape(n) + r' (\d+)(?: max (\d+))?(?= \(|, |; | \||$)', b['deck'])
                    if m: d[n] = (int(m[1]), int(m[2]) if m[2] else 99)
                self.deck[b['bot']] = d; part = re.search(r'(?:^|; )Armor: (.*?)(?:; [A-Z]\w*: |$)', b['deck']); self.tanks[b['bot']] = {re.sub(r' \d+(?: max \d+)?(?: \(.*)?$', '', x.strip()).lower() for k in (part[1].split(' | ') if part else ()) for x in re.split(r', (?![^(]*\))', k.split(' = ', 1)[-1])}
    def tank_first(self, b, mine, t, hold):
        """True: the one tank he wants for a bot without a living tank goes before the gun. self.tank: {bot: [when it began, when it ended or None]}"""
        i = b['bot']; w = self.tank.get(i); alone = not (b.get('support') or {}).get('Armor') and len(mine) == 1 and str(mine[0].get('unit') or '').strip().lower() in self.tanks.get(i, ())
        if w and w[1] is None and ((b.get('support') or {}).get('Armor') or t - w[0] >= hold): w[1] = t      # the tank is there, or its time is over
        if not alone or w and w[1] is not None and t - w[1] < hold: return False
        if not w or w[1] is not None: self.tank[i] = [t, None]
        return True
    def used(self, b): return {n.strip(): int(str(v).split()[0]) for n, v in (b.get('unit_limits') or {}).items() if n.strip() in self.card}
    def alive(self, b):
        """{kind: how many live}"""
        c = dict.fromkeys((*WORD, 'missile'), 0)
        for n, k in self.used(b).items(): c[self.card[n]['kind']] += k
        a, tot = (b.get('support') or {}).get('Arty') or 0, sum(c.values())
        if tot <= a or not tot: return c
        x = {k: v * a / tot for k, v in c.items()}; o = {k: int(v) for k, v in x.items()}
        for k in sorted(x, key=lambda k: o[k] - x[k])[:a - sum(o.values())]: o[k] += 1
        return o
    def left(self, b):
        """{name: price} of the pieces this bot can still get"""
        u = self.used(b); return {n: p for n, (p, most) in self.deck.get(b['bot'], {}).items() if u.get(n, 0) < most}
    def floor(self, t, n): return int(n['arty_floor_late']) if t >= n['arty_late'] - n['arty_lead'] else int(n['arty_floor_mid']) if t >= n['arty_mid'] - n['arty_lead'] else 0
    def lacks(self, b, t, n):
        """the kind that is due, or None"""
        have, left = self.alive(b), self.left(b); f = self.floor(t, n); can = {k: any(self.card[x]['kind'] == k for x in left) for k in WORD}; miss = {k: max(0, f - have[k]) for k in BIG}
        for k, o in (BIG, BIG[::-1]):
            if miss[k] and not can[k]: miss[o] = max(0, 2 * f - have[k] - have[o]); miss[k] = 0
        big = next((k for k in BIG if miss[k] and can[k]), None); q = self.smokes(b); q = have['mortar'] if q is None else q; mortar = t >= n['mortar_from'] and q < n['mortar_floor'] and any(self.quick(x) for x in left)
        return 'mortar' if mortar and (not big or not q) else big
    def heavy(self, left, kind):
        """the pieces of a kind, the heaviest first; of the same weight the cheapest that reaches (2,500 a launcher, 2,000 a howitzer); mortars: the cheapest quick one with smoke"""
        far = {'MLRS': 2500, 'howitzer': 2000, 'mortar': 0}[kind]; return sorted((x for x in left if self.card[x]['kind'] == kind and (kind != 'mortar' or self.quick(x))), key=lambda x: ([-v for v in self.card[x].get('weight', [0, 0])], self.card[x]['reach'] < far, left[x], x))
    def pick(self, left, kind, can=None):
        """the heaviest; can = the money the bot can have for it before the minute of the floor, None: no hurry. None of them can be paid in time: the cheapest, it comes first"""
        l = self.heavy(left, kind)
        if can is None or not l or kind == 'mortar': return l[0] if l else None
        return next((x for x in l if left[x] <= can), None) or min(l, key=lambda x: (left[x], l.index(x)))
    def money(self, b, t, n, income):
        """what the bot can have in its fund at the minute of the floor it works for, when nothing else is bought; that minute gone by: in 60 s, so a lost piece is not replaced by a light one for the sake of seconds"""
        end = n['arty_late'] if t >= n['arty_late'] - n['arty_lead'] else n['arty_mid']; return (b.get('your_fund') or 0) + FUND * income * max(60, end - t)
    def name(self, left, q):
        """the card the game takes for his line, if it is a piece this bot can get"""
        u = str(q.get('unit') or '').strip().lower(); return next((x for x in left if x.lower() == u), None) or next((x for x in sorted(left) if u and u in x.lower()), None)
    def told(self, st, tune):
        """what he reads: {bot: pieces, least, what the fund is kept for}"""
        n = {k: tune.get(k, v) for k, v in NAMES.items()}; self.aim = n['mortar_aim']
        if self.off or n['arty_floors'] <= 0 or st.get('v') != 2: return None
        try:
            self.learn(st); out = {}; f = self.floor(st['t'], n)
            for b in st['bots']:
                a = self.alive(b); k = self.lacks(b, st['t'], n) if n['arty_make_up'] else None; p = self.pick(self.left(b), k, self.money(b, st['t'], n, st.get('our_income_factor') or 1.5)) if k else None; w = '; '.join(f'{WORD[x]}: ' + ', '.join(l) for x in BIG if (l := self.heavy(self.left(b), x)))
                out[str(b['bot'])] = {'alive': ', '.join(f'{a[x]} {WORD[x]}' for x in WORD)} | ({'least_now': f'{f} MLRS, {f} howitzer, {int(n["mortar_floor"]) if st["t"] >= n["mortar_from"] else 0} mortar'} if n['arty_make_up'] else {}) | ({'heaviest_first': w} if w else {}) | ({'due': f'{p} ({self.left(b)[p]})'} if p else {})
            return out
        except Exception as e: self.off = f'{type(e).__name__}: {e}'[:200]; return None
    def smokes(self, b):
        """living quick mortars with smoke shells; None: not known. Lost ones are counted against those first, so a doubt buys one"""
        u = self.used(b); a = (b.get('support') or {}).get('Arty') or 0; tubes = {x: k for x, k in u.items() if self.card[x]['kind'] == 'mortar'}
        if a and not u: return None      # artillery stands and the state does not say which
        return max(0, self.alive(b)['mortar'] - sum(k for x, k in tubes.items() if not self.quick(x)))
    def mortar(self, st, ans, n, spare, rec):
        """mortar_always: the bots that get one now, before everything else"""
        t, done = st['t'], set(); opening = st.get('phase') == 'deployment'; buy = [q for q in ans.get('buy') or [] if isinstance(q, dict)]
        for b in st['bots']:
            i, left = b['bot'], self.left(b); can = [x for x in left if self.quick(x)]; k = sum(v for x, v in self.used(b).items() if self.quick(x))
            if self.deck.get(i) is not None and not any(self.quick(x) for x in self.deck[i]): rec.setdefault('no_quick_mortar', []).append(i)      # nothing is bought in its place (Virgil V805)
            if k > self.tubes.get(i, 0): self.came[i] = t
            self.tubes[i] = k
            if not can or (not opening and (self.smokes(b) is None or self.smokes(b) > 0)) or t - self.came.get(i, -999) < 45: continue      # one that was just bought is not in the count yet
            mine = [q for q in buy if q.get('bot') == i]; line = next((q for q in mine if self.name(left, q) in can), None)
            if opening and line: continue      # he has one on his list
            x = min(can, key=lambda x: (left[x], x)) if line is None else self.name(left, line); line = line or {'bot': i, 'unit': x, 'ride': '', 'count': 1, 'group': 'A'}; line['count'] = 1; rest = [q for q in mine if q is not line]
            if not opening and (b.get('your_fund') or 0) < left[x]: rest = [q for q in rest if any(str(q.get('unit') or '').strip().lower() == s.strip().lower() for s in spare)][:1]
            buy = [q for q in buy if q.get('bot') != i] + [line] + rest; done.add(i); rec.setdefault('mortar_always', {})[str(i)] = f'{x} {left[x]}'
        if done: ans['buy'] = buy
        return done
    def step(self, st, ans, tune, spare=()):
        """changes "buy" and "fires" of his answer; gives back what goes into the record. spare = names that are never held back (AA while a helicopter is about)"""
        n = {k: tune.get(k, v) for k, v in NAMES.items()}; self.aim = n['mortar_aim']
        if n['arty_floors'] <= 0 and n['mortar_always'] <= 0 or st.get('v') != 2 or st.get('phase') == 'deployment' and n['mortar_always'] <= 0: return None
        if self.off: return {'off': self.off}
        was = ans.get('buy'), ans.get('fires')
        try:
            t = st['t']; self.learn(st)
            if self.t is not None and t < self.t: return None      # an older question: his answer as it is
            first = {}; done = self.mortar(st, ans, n, spare, first) if n['mortar_always'] > 0 else set()
            if n['arty_floors'] <= 0 or st.get('phase') == 'deployment': return first or None
            dt = 0 if self.t is None else t - self.t; self.t = t; f = self.floor(t, n); buy = [q for q in ans.get('buy') or [] if isinstance(q, dict)]; rec = first; team = sum(self.used(b).get(x, 0) for b in st['bots'] for x in self.card if self.card[x]['kind'] == 'MLRS'); living = 0
            for b in st['bots']:
                i, left, u = b['bot'], self.left(b), self.used(b); living += sum(self.alive(b)[k] for k in BIG); old = self.had.get(i); self.had[i] = u
                if old is not None and any(k > old.get(x, 0) for x, k in u.items()): self.since.pop(i, None)      # a piece came: the next saving has its own 300 s
                purse = self.spent.setdefault(i, 0.) ; purse = max(0., purse - n['arty_share'] * GROUND * (st.get('our_income_factor') or 1.5) * dt)      # what the pieces took of their share; it is paid back with time
                if old is not None: purse += sum((k - old.get(x, 0)) * self.deck.get(i, {}).get(x, (0, 0))[0] for x, k in u.items() if k > old.get(x, 0) and self.card[x]['kind'] in BIG)
                self.spent[i] = purse; mine = [q for q in buy if q.get('bot') == i]
                if not f:      # early: one launcher in the team
                    for q in mine:
                        x = self.name(left, q)
                        if x and self.card[x]['kind'] == 'MLRS':
                            if team >= 1: buy.remove(q); mine = [y for y in mine if y is not q]; rec.setdefault('early', []).append(f'{i} {x}')
                            else: team += 1; q['count'] = 1
                if i in done: self.since.pop(i, None); continue      # the mortar first
                if self.tank_first(b, mine, t, n['arty_hold']): self.since.pop(i, None); rec.setdefault('tank_first', {})[str(i)] = mine[0]['unit']; self.sum['tanks'] = self.sum.get('tanks', 0) + 1; continue
                kind = self.lacks(b, t, n); his = [(q, x) for q in mine if (x := self.name(left, q)) and self.card[x]['kind'] in BIG]; x = None; why = ''
                if kind: x = next((y for _, y in his if self.card[y]['kind'] == kind), None) or self.pick(left, kind, self.money(b, t, n, st.get('our_income_factor') or 1.5)); why = 'floor'
                elif f and his and purse <= 0: x = his[0][1]; why = 'his'
                if not x or not n['arty_make_up']: self.since.pop(i, None); continue
                line = next((q for q, y in his if y == x), None) or {'bot': i, 'unit': x, 'ride': '', 'count': 1, 'group': 'A'}; line['count'] = 1; rest = [q for q in mine if q is not line]; self.sum['due' if why == 'floor' else 'own'] += 1
                if (b.get('your_fund') or 0) >= left[x]: self.since.pop(i, None)
                elif t - self.since.setdefault(i, t) >= n['arty_hold']:      # it must never stand still: once the whole list as he wrote it, then the saving starts again (Virgil V753)
                    print(f'ARTILLERY: bot {i} has saved {t - self.since[i]} s for {x} ({left[x]}), fund {b.get("your_fund") or 0}: the other lines go through once', flush=True); rec.setdefault('let_through', {})[str(i)] = f'{x} after {t - self.since[i]} s'; self.since[i] = t; self.sum['through'] = self.sum.get('through', 0) + 1; continue
                if (b.get('your_fund') or 0) < left[x]:
                    keep = [q for q in rest if any(str(q.get('unit') or '').strip().lower() == s.strip().lower() for s in spare)]; held = len(rest) - len(keep); self.sum['held'] += held > 0; mine = keep[:1] + [line]; rec.setdefault('saves', {})[str(i)] = f'{x} {left[x]} ({why}), fund {b.get("your_fund") or 0}, {held} held'
                else: mine = [line] + rest; rec.setdefault('first', {})[str(i)] = f'{x} {left[x]} ({why})'
                buy = [q for q in buy if q.get('bot') != i] + mine
            if buy or ans.get('buy'): ans['buy'] = buy
            if living and f:
                z = {q['zone']: q for q in st['zones']}; num = lambda v: v if type(v) in (int, float) else 0; going = {}
                for g in st['groups']:
                    if str(g.get('order') or '').startswith('take'): going[g.get('group')] = g.get('going_for')
                for j in [*(ans.get('jobs') or []), ans.get('override')]:
                    if isinstance(j, dict): going[j.get('group')] = j.get('zone') if j.get('task') == 'take' else None
                aims = sorted({x for x in going.values() if x in z and z[x]['owner'] != 'ours' and num(z[x]['known_enemy']) >= n['arty_known']}, key=lambda x: -num(z[x]['known_enemy'])); fires = [q for q in ans.get('fires') or [] if isinstance(q, dict)]
                own = {q.get('zone') for q in fires if q.get('wait') is False}; out = {q.get('zone') for q in st.get('fires') or [] if isinstance(q, dict) and str(q.get('state') or '').startswith('out of range')}; aims = [x for x in aims if x not in own | out]      # his own "wait": false stands (Osama 29 Dec 2026: if he says go they go; Virgil V752); no gun in reach: goes at once
                if aims: ans['fires'] = ([{'zone': x, 'wait': n['arty_wait'] > 0} for x in aims] + [q for q in fires if q.get('zone') not in aims])[:3]; self.sum['waits'] += 1; rec['shells_first'] = aims[:3]
            return rec or None
        except Exception as e: self.off = f'{type(e).__name__}: {e}'[:200]; ans['buy'], ans['fires'] = was; return {'off': self.off}
