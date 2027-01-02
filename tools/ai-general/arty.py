"""Artillery of the general's bots, on the server (Osama 31 Dec 2026, 17:46 to 18:03: "the AI definitely doesn't use enough Artillery to break enemy positions, like MLRS and howitzers", "Artillery is howitzers and mlrs, mortars don't count. It's important he has mortars AND
artillery", "Mid game(maybe after 15 minutes) he should have at least one mlrs and one howitzer per player MINIMUM (he can buy more). 30 minutes in he should have two of each PER PLAYER MINIMUM", "He should dump artillery into known positions before attacking", "These are
minimums he can buy more on his own and is encouraged to"; Virgil V731, V737, V738).
WHY IT IS NEEDED. Over eight matches 499 of his buy lines named a rocket launcher and 28 came. The game buys from "your_fund" the first line the fund can pay, so a squad for 60 always goes before a launcher for 250 and the fund never grows (one bot had the Smerch on its list in
94 answers, its fund was never above 172). At 15 minutes one bot of 18 had a launcher and a howitzer, at 30 minutes one of 15 had two of each.
WHAT IT DOES to an answer, for each bot on its own:
 - THE FLOOR: arty_floor_mid of each kind at arty_mid, arty_floor_late at arty_late; it starts arty_lead seconds earlier, because the saving takes time. A kind the deck does not have, or has none left of, is made up with the other. mortar_floor mortars with smoke from mortar_from on.
 - THE HOLD: while a piece is due and the fund is smaller than its price, the other lines of that bot wait (not the AA against a helicopter that is about). The staff's half of the money goes on buying. He picks the piece when his list names one of the kind, else THE HEAVIEST his deck has left.
 - THE TANK BEFORE THE GUN, ONCE (Virgil V902 3, V907 2): the lesson SQUADS ALONE DO NOT TAKE IT came for a bot in this answer and his list for it is that one tank. Then the line stays as he wrote it, no gun before it, until the tank is there, arty_hold seconds at most; the next such tank
   not before arty_hold seconds after that, so that the gun gets its turn. The mortar of mortar_always stays before both.
 - THE HEAVIEST FIRST (Osama 31 Dec 2026, 18:16: "He should favor heavier artillery pieces by the way. Bigger is better actually"; Virgil V743): arty-cards.json "weight" (of the load the cards of his decks carry, arty-1231/loads.py: Uragan 220 mm, PHL-16 300 mm) = calibre, then the damage of one shell (howitzer) or of one full salvo of the unit's strongest HE load (launcher). Equal weight: the
   cheapest that reaches. A lighter one only when the heavier has no card left, or when the fund cannot pay the heavier one before the minute of the floor: a piece that stands in time goes before weight (Virgil's line), and the next one bought is the heavy one again.
 - NEVER STANDING STILL: one clock for the bot, whatever piece it saves for: it runs from the last answer in which one of its other ground lines went through. After arty_hold seconds his whole list goes through once exactly as he wrote it, with a log line, then the saving goes on. No other ground line for
   that bot in that answer: the release stays open for the next answer that has one (Virgil V753, V909 B 1, V918).
 - MORE THAN THE FLOOR: a launcher or howitzer he asks for by himself gets the same hold, as long as the pieces take no more than arty_share of the bot's ground money. Under the floor that share does not count.
 - EARLY: before the floor starts one rocket launcher in the team at most.
 - ROUND 3: arty_make_up 0 (as round3_arty_make_up in tune.json): the fund is not held any more, for the floor or for his own wish, ten minutes before the end the money goes to the attack; what stands fires (Virgil V758).
 - ALWAYS ONE MORTAR (mortar_always, its own number, also while arty_floors is 0; Osama 31 Dec 2026, 21:11: "the AI should always have one mortar at least"; Virgil V785): a bot without a living mortar that has smoke shells buys the cheapest one of its deck before anything
   else, in the opening too, and its other lines wait for that one piece (35 to 120 points). 2S39 and 2S4 have no smoke and do not count, and neither does a slow piece: mortar_aim 6 seconds of aim at most (Osama 22:00: "I mean one that has a low aim time"; Virgil V805), which leaves out the PLL-09 with 12 to 15. A deck without a quick one: "no_quick_mortar" in the record, nothing is bought for it. mortar_floor counts the same way. In the first 5 minutes the game takes one mortar for a bot, a second one only after that. Seven matches before it: 96 % of the time one lived, but six of 21 bots got the first only after 219 to 945 s.
 - NOT COUNTED: kind "missile", the PHL-191 with its two big ones (Virgil V752). He may buy it; a deck that has no other launcher makes the number with howitzers.
 - SHELLS BEFORE THE ATTACK: the zone of a "take" with arty_known points or more known in it gets "fires" with "wait": true (arty_wait 0, as in round 3: shells, but nobody waits), when a launcher or howitzer of the team lives. The group then goes in 15 s after the first shells; when no gun can fire it does not wait (the game's rule).
WHAT IS ALIVE: the state says what was bought of each card ("unit_limits") and how many pieces live in all ("support": Arty), not which. The losses are shared out evenly: right for 91 of 100 looks against the track of six host logs, one off in the others.
Any fault switches it off for that match and says why; the answer then stays as it is."""
import copy, json, os, re
NAMES = {'mortar_always': 0, 'mortar_aim': 6, 'arty_floors': 0, 'arty_mid': 900, 'arty_late': 1800, 'arty_lead': 240, 'arty_floor_mid': 1, 'arty_floor_late': 2, 'arty_share': 0.34, 'mortar_floor': 2, 'mortar_from': 180, 'arty_known': 400, 'arty_wait': 1, 'arty_hold': 300, 'arty_make_up': 1, 'arty_aa_enough': 99}
BIG = ('MLRS', 'howitzer'); WORD = {'MLRS': 'MLRS', 'howitzer': 'howitzer', 'mortar': 'mortar'}; GROUND = 200 * .75 / 60; FUND = 1.8      # a bot's ground money a second at income 1; what of it comes into "your_fund" (measured, 615 and 626: 1.8 to 1.9)
def of_build(table, build=None):
    """the entries of a file for one build of the game: those without a mark, and over them every "@N" whose number is the build's or lower, unless the build stands in its "not" (a hotfix of an older version has a higher number and the old card). No build in the state: the plain ones (Virgil V1024 C)"""
    out = {k: v for k, v in table.items() if k[:1] != '@'}
    if type(build) is int:
        for n in sorted(int(k[1:]) for k in table if k[:1] == '@'):
            if n <= build and build not in table[f'@{n}'].get('not', ()): out.update({k: v for k, v in table[f'@{n}'].items() if k != 'not'})
    return out
def cards(path=None, build=None): return of_build(json.load(open(path or os.path.join(os.path.dirname(os.path.abspath(__file__)), 'arty-cards.json'))), build)
class Arty:
    """one match"""
    def __init__(self, table=None): self.card = table or cards(); self.table = table; self.build = None; self.deck, self.off, self.had, self.spent, self.t = {}, '', {}, {}, None; self.since = {}; self.names, self.rides, self.gone, self.tank = {}, {}, {}, {}; self.seen = -9999; self.first = 300; self.came, self.tubes = {}, {}; self.aim = NAMES['mortar_aim']; self.sum = {'held': 0, 'due': 0, 'own': 0, 'waits': 0}
    def quick(self, x):
        """what counts as "the mortar": smoke shells, and the gun that fires them aims in mortar_aim seconds or less"""
        c = self.card[x]; return c['kind'] == 'mortar' and bool(c['smoke']) and c.get('aim', 99) <= self.aim
    def learn(self, st):
        """every unit of the deck text: {name: (price, most, role, class)}, what is used up, and when an attack helicopter was last seen: also after the last one is down, then the state has no age any more (AiPicture.cs; Virgil V932 2)"""
        if self.table is None and st.get('build') != self.build: self.build = st.get('build'); self.card = cards(build=self.build)
        for b in st['bots']:
            i = b['bot']; self.gone[i] = {re.sub(r' \(\d+\)$', '', n.strip()) for n, v in (b.get('unit_limits') or {}).items() if (m := re.match(r'(\d+) of (\d+)', str(v))) and int(m[1]) >= int(m[2])}
            if i not in self.names and isinstance(b.get('deck'), str):
                m = re.search(r'; rides for squads[^:]*: (.*?)(?=; bought first|; max = |$)', b['deck'], re.S); self.rides[i] = re.findall(r'(?:^|, )(.+?) \d+/\d+', m[1].lower()) if m else []
                d = self.names[i] = {}      # a squad stands in two roles when it can also come by helicopter: the first role, the lower price
                for role, text in re.findall(r'(?:^|; )([A-Z]\w*): (.*?)(?=; [A-Z]\w*: |; rides for squads|; bought first|; max = |$)', b['deck'], re.S):
                    for kind, l in (p.split(' = ', 1) if ' = ' in p else ('', p) for p in text.split(' | ')):
                        for m in re.finditer(r'(?:^|, )((?:(?!, ).)+?) (\d+)(?: max (\d+))?(?= \(|, |$)', re.sub(r' \((?:\d+ men|guns only|fire support|SEAD plane|also with)[^()]*\)', '', l)):
                            n, p, most = m[1].strip(), int(m[2]), int(m[3]) if m[3] else 99; d[n] = (min(p, d[n][0]), *d[n][1:]) if n in d else (p, most, role, kind)
                self.deck[i] = {n: v[:2] for n, v in self.names[i].items() if n in self.card}
        h = ((st.get('enemy_army') or {}).get('attack helicopter') or [0, 0, -1])[2]
        if h >= 0: self.seen = max(self.seen, st['t'] - h)
    def reads(self, q):
        """THE ONE PLACE THAT READS A LINE: the unit of the deck the game takes for it, or None (AiBuy.cs Found, Match, Asked: the exact name, else every unit the text is a part of; what is used up falls out; of several the cheapest, the game draws among those at most 25 dearer). Checked against the game's own code over every recorded line: work/reads-0101 (Virgil V932 1).
        The game also looks into the names of the loadouts, which the deck text does not have, and takes a squad for the name of its ride: here None; taken() tells the ride from a name the game refuses"""
        d, u = self.names.get(q.get('bot'), {}), str(q.get('unit') or '').strip().lower(); l = [x for x in d if x.lower() == u] or [x for x in d if u and u in x.lower()]; l = [x for x in l if x not in self.gone.get(q.get('bot'), ())]; return min(l, key=lambda x: d[x][0]) if l else None
    def taken(self, q):
        """does the game buy something for his line: a unit of the deck that is not used up, or a squad for the name of its ride (AiBuy.Asked). What is used up, a supply vehicle and a name found nowhere it refuses: such a line neither went through nor is there anything in it to release (Virgil V934)"""
        d, u = self.names.get(q.get('bot'), {}), str(q.get('unit') or '').strip().lower(); return self.reads(q) is not None or bool(u) and not any(u in x.lower() for x in d) and any(u in x for x in self.rides.get(q.get('bot'), ()))
    def exempt(self, q, spare):
        """a line that is never held back: a plane, or one of spare, names in small letters (AA while a helicopter is about). All of them stay (V909 B 2)"""
        x = self.reads(q); return x is not None and (self.names[q['bot']][x][2] == 'Air' or x.lower() in spare)
    def heli(self, st):
        """an attack helicopter is believed alive, or one was seen in the last 5 minutes, shot down or not: he buys the next one (Virgil V932 2)"""
        return ((st.get('enemy_army') or {}).get('attack helicopter') or [0])[0] > 0 or 0 <= st['t'] - self.seen <= 300
    def early(self, b, t):
        """the game refuses a piece now: before first_guns (300 s) a bot gets one mortar and no other artillery (AiBuy.Allowed, EarlyMortars)"""
        return t < self.first and sum(self.used(b).values()) > 0
    def tank_first(self, b, mine, t, hold, alone=None, groups=()):
        """True: the one tank for a bot whose group SQUADS ALONE named in this answer goes before the gun. alone: {bot: group}; self.tank: {bot: [when it began, when it ended or None, the group]}. "support" of the state does not help here: it counts only what stands in no group (Virgil V907 2)"""
        i = b['bot']; w = self.tank.get(i); one = len(mine) == 1 and (x := self.reads(mine[0])) is not None and self.names[i][x][2] == 'Armor'
        if w and w[1] is None and (t - w[0] >= hold or any(g.get('group') == w[2] and (g.get('units') or {}).get('Armor') for g in groups)): w[1] = t      # the tank is there, or its time is over
        if not one: return False
        if w and w[1] is None: return True
        if i not in (alone or {}) or w and t - w[1] < hold: return False
        self.tank[i] = [t, None, alone[i]]; return True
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
        big = next((k for k in BIG if miss[k] and can[k] and t >= self.first), None); q = self.smokes(b); q = have['mortar'] if q is None else q; mortar = t >= n['mortar_from'] and q < n['mortar_floor'] and any(self.quick(x) for x in left)
        return None if self.early(b, t) else 'mortar' if mortar and (not big or not q) else big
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
        x = self.reads(q); return x if x in left else None
    def told(self, st, tune):
        """what he reads: {bot: pieces, least, what the fund is kept for}"""
        n = {k: tune.get(k, v) for k, v in NAMES.items()}; self.aim = n['mortar_aim']; self.first = tune.get('first_guns', 300)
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
    def mortar(self, b, t, n, opening, his):
        """mortar_always: (card, his line for it or None) when this bot gets one now, before everything else"""
        i, left = b['bot'], self.left(b); can = [x for x in left if self.quick(x)]; k = sum(v for x, v in self.used(b).items() if self.quick(x))
        if k > self.tubes.get(i, 0): self.came[i] = t
        self.tubes[i] = k
        if not can or self.early(b, t) or (not opening and (self.smokes(b) is None or self.smokes(b) > 0)) or t - self.came.get(i, -999) < 45: return None      # one that was just bought is not in the count yet
        line = next((q for q in his if self.name(left, q) in can), None)
        if opening and line: return None      # he has one on his list
        return (min(can, key=lambda x: (left[x], x)) if line is None else self.name(left, line)), line
    def shooters(self, b, groups, aa):
        """living AA of this bot that answers a helicopter (Virgil V930). "support": AA counts all of it, also the long-range SAMs and the gun that guards each. A group's "aa" counts what goes with the group: no long-range SAM, no guard. Of that the short-range SAMs that do not reach a helicopter (aa-reach.json 0: SLAMRAAM and the like; guns guard, they
        are not in it) come off in full, as if none of them was lost: a doubt leaves his AA line free. AA that has no group yet is not counted either"""
        front = sum(g.get('aa') or 0 for g in groups if re.match(r'\d+', str(g.get('group')))[0] == str(b['bot'])); return max(0, front - sum(int(str(v).split()[0]) for x, v in (b.get('unit_limits') or {}).items() if aa.get(x.strip()) == 0 and self.names.get(b['bot'], {}).get(x.strip(), ('',) * 4)[3] != 'AA gun'))
    def other(self, i, q, spare):
        """one of his ordinary ground lines: the game takes it, it is no piece, and nothing that is never held back"""
        return q.get('bot') == i and self.taken(q) and not self.exempt(q, spare) and self.reads(q) not in self.card
    def over(self, i, t, hold, his, spare):
        """the one limit for every holding, mortar or gun: True when nothing else of this bot went through for hold seconds and the game would take something else from his list (his = the lines it takes). It then goes through exactly as he wrote it (Virgil V753, V909 B 1, V918, V929 2)"""
        return t - self.since.setdefault(i, t) >= hold and any(self.other(i, q, spare) for q in his)
    def clock(self, t, took, spare):
        """the time of the last answer in which an ordinary ground line of a bot went through; took = {bot: the lines the game takes}, spare = {bot: names}"""
        for i, l in took.items():
            if any(self.other(i, q, spare[i]) for q in l): self.since[i] = t
    def step(self, st, ans, tune, spare=(), alone=None, aa=None, asked=()):
        """changes "buy" and "fires" of his answer; gives back what goes into the record. spare = names that are never held back (planes). aa = {AA unit: its reach against helicopters}: while one is about (heli) never held back either, as long as the bot has fewer than arty_aa_enough that answer one, and always for the bots in asked, whom TANKS NEED AA AND APS named in this very answer (Osama 31 Dec 2026: more short-range AA at the front; V930).
        Everything is worked out on a draft; the answer is written in one place, the last line of the try: a fault anywhere leaves it as he wrote it (V909 B 3, V929 3).
        The game takes buys_per_answer lines for a bot (3; 16 before the start, AiGeneral.cs) and drops the rest: a bot with a piece gets his exempt lines first, then the piece, then the rest (V929 1)"""
        n = {k: tune.get(k, v) for k, v in NAMES.items()}; self.aim = n['mortar_aim']; self.first = tune.get('first_guns', 300); opening = st.get('phase') == 'deployment'; floors = n['arty_floors'] > 0 and not opening
        if not floors and n['mortar_always'] <= 0 or st.get('v') != 2: return None
        if self.off: return {'off': self.off}
        try:
            t = st['t']; self.learn(st)
            if self.t is not None and t < self.t: return None      # an older question: his answer as it is
            buy = [q for q in ans.get('buy') or [] if isinstance(q, dict)]; fires = ans.get('fires'); rec = {}; new, ours, free, why = {}, {}, {}, {}      # new: {bot: his list after us}; ours: {bot: his list without the line we added}; free: {bot: what is let through}
            wrote = {b['bot']: [q for q in buy if q.get('bot') == b['bot']] for b in st['bots']}; takes = {i: 16 if opening else max(1, int(tune.get(f'buys_per_answer@{i}', tune.get('buys_per_answer', 3)))) for i in wrote}
            aa = aa if aa and self.heli(st) else None; small = lambda l: {x.strip().lower() for x in l}; always, aa_ = small(spare), small(aa or ()); spare = {b['bot']: always | (aa_ if aa and (n['arty_aa_enough'] >= 99 or b['bot'] in asked or self.shooters(b, st['groups'], aa) < n['arty_aa_enough']) else set()) for b in st['bots']}
            dt = f = team = living = 0
            if floors: dt = 0 if self.t is None else t - self.t; self.t = t; f = self.floor(t, n); team = sum(self.used(b).get(x, 0) for b in st['bots'] for x in self.card if self.card[x]['kind'] == 'MLRS')
            for b in st['bots']:
                i, left, u = b['bot'], self.left(b), self.used(b); mine = [dict(q) for q in wrote[i]]; x = line = None; key = ''; cut = []; fund = b.get('your_fund') or 0
                if n['mortar_always'] > 0:
                    if self.deck.get(i) is not None and not any(self.quick(x) for x in self.deck[i]): rec.setdefault('no_quick_mortar', []).append(i)      # nothing is bought in its place (Virgil V805)
                    if m := self.mortar(b, t, n, opening, mine): (x, line), key = m, 'mortar_always'
                if floors:
                    living += sum(self.alive(b)[k] for k in BIG); old = self.had.get(i); self.had[i] = u
                    purse = self.spent.setdefault(i, 0.) ; purse = max(0., purse - n['arty_share'] * GROUND * (st.get('our_income_factor') or 1.5) * dt)      # what the pieces took of their share; it is paid back with time
                    if old is not None: purse += sum((k - old.get(x_, 0)) * self.deck.get(i, {}).get(x_, (0, 0))[0] for x_, k in u.items() if k > old.get(x_, 0) and self.card[x_]['kind'] in BIG)
                    self.spent[i] = purse
                    if not f:      # early: one launcher in the team
                        for q in list(mine):
                            y = self.name(left, q)
                            if y and self.card[y]['kind'] == 'MLRS' and q is not line:
                                if team >= 1: mine = [z for z in mine if z is not q]; cut.append(f'{i} {y}')
                                else: team += 1; cut += [''] if q.get('count') != 1 else []; q['count'] = 1
                    if not x:      # the mortar first
                        if self.tank_first(b, mine, t, n['arty_hold'], alone, st['groups']): rec.setdefault('tank_first', {})[str(i)] = mine[0]['unit']; self.sum['tanks'] = self.sum.get('tanks', 0) + 1; continue
                        kind = self.lacks(b, t, n); his = [(q, y) for q in mine if (y := self.name(left, q)) and self.card[y]['kind'] in BIG]
                        if kind: x = next((y for _, y in his if self.card[y]['kind'] == kind), None) or self.pick(left, kind, self.money(b, t, n, st.get('our_income_factor') or 1.5)); key = 'floor'
                        elif f and his and purse <= 0: x = his[0][1]; key = 'his'
                        if not n['arty_make_up']: x = None
                        if x: line = next((q for q, y in his if y == x), None); self.sum['due' if key == 'floor' else 'own'] += 1
                if x:
                    short = not opening and fund < left[x]; added = line is None; line = line or {'bot': i, 'unit': x, 'ride': '', 'count': 1, 'group': 'A'}; line['count'] = 1
                    first = [q for q in mine if q is not line and self.exempt(q, spare[i])]; rest = [q for q in mine if q is not line and not self.exempt(q, spare[i])]; slot = len(first) < takes[i]; draft = first + [line] * slot + rest * (not short)
                    if not opening and not any(self.other(i, q, spare[i]) for q in draft[:takes[i]]) and self.over(i, t, n['arty_hold'], wrote[i][:takes[i]], spare[i]): free[i] = x, left[x], fund, t - self.since[i]; team += floors and not f and any((y := self.name(left, q)) and self.card[y]['kind'] == 'MLRS' for q in wrote[i]); continue      # his list as it is, also his count of a launcher
                    new[i] = draft; lost = [q for q in wrote[i][:takes[i]] if self.other(i, q, spare[i])]
                    if added and slot: ours[i] = first if short else mine
                    if not slot: rec.setdefault('no_slot', []).append(i); self.sum['no_slot'] = self.sum.get('no_slot', 0) + 1      # three lines that always stay: no piece in this answer, the clock runs on
                    elif not short and len([q for q in draft[:takes[i]] if self.other(i, q, spare[i])]) < len(lost): rec.setdefault('pushed_out', []).append(i); self.sum['pushed_out'] = self.sum.get('pushed_out', 0) + 1      # an ordinary line of his is no longer among those the game takes
                    self.sum['held'] += short and bool(rest)
                    w = [str(q.get('unit')) for q in wrote[i][:takes[i]] if aa and short and not self.exempt(q, spare[i]) and self.exempt(q, aa_)]; rec.setdefault('aa_waits', {}).update({str(i): w}) if w else None; self.sum['aa_waits'] = self.sum.get('aa_waits', 0) + len(w)      # AA against a helicopter that waits for the piece: the bot has enough
                    if slot: why[i] = (key, f'{x} {left[x]}') if key == 'mortar_always' else ('saves', f'{x} {left[x]} ({key}), fund {fund}, {len(rest)} held') if short else ('first', f'{x} {left[x]} ({key})')
                elif cut: new[i] = mine
                if cut := [c for c in cut if c]: rec.setdefault('early', []).extend(cut)
            for i in list(ours)[::-1]:      # more lines than the bridge takes from him (Gate.clean2: 15, 60 before the start): what we added goes, the last bot first, never a line of his (V929 2)
                if sum(len(new.get(k, l)) for k, l in wrote.items()) <= (60 if opening else 15): break
                new[i] = ours[i]; why.pop(i, None); rec.setdefault('no_room', []).append(i)
            if floors and living and f:
                z = {q['zone']: q for q in st['zones']}; num = lambda v: v if type(v) in (int, float) else 0; going = {}
                for g in st['groups']:
                    if str(g.get('order') or '').startswith('take'): going[g.get('group')] = g.get('going_for')
                for j in [*(ans.get('jobs') or []), ans.get('override')]:
                    if isinstance(j, dict): going[j.get('group')] = j.get('zone') if j.get('task') == 'take' else None
                aims = sorted({x for x in going.values() if x in z and z[x]['owner'] != 'ours' and num(z[x]['known_enemy']) >= n['arty_known']}, key=lambda x: -num(z[x]['known_enemy'])); his = [q for q in fires or [] if isinstance(q, dict)]
                own = {q.get('zone') for q in his if q.get('wait') is False}; out = {q.get('zone') for q in st.get('fires') or [] if isinstance(q, dict) and str(q.get('state') or '').startswith('out of range')}; aims = [x for x in aims if x not in own | out]      # his own "wait": false stands (Osama 29 Dec 2026: if he says go they go; Virgil V752); no gun in reach: goes at once
                if aims: fires = ([{'zone': x, 'wait': n['arty_wait'] > 0} for x in aims] + [q for q in his if q.get('zone') not in aims])[:3]; self.sum['waits'] += 1; rec['shells_first'] = aims[:3]
            self.clock(t, {i: new.get(i, l)[:takes[i]] for i, l in wrote.items()}, spare)
            for i, (k, text) in why.items(): rec.setdefault(k, {})[str(i)] = text
            for i, (x, price, fund, age) in free.items(): rec.setdefault('let_through', {})[str(i)] = f'{x} after {age} s'; self.sum['through'] = self.sum.get('through', 0) + 1; print(f'ARTILLERY: bot {i} saves for {x} ({price}), fund {fund}, no other line for {age} s: they go through once', flush=True)
            ans.update(({'buy': [q for q in buy if q.get('bot') not in new] + [q for l in new.values() for q in l]} if new else {}) | ({'fires': fires} if 'shells_first' in rec else {})); return rec or None
        except Exception as e: self.off = f'{type(e).__name__}: {e}'[:200]; return {'off': self.off}
