"""The income of the general's side in one match, by how it stands. The rule is Osama's (30 Dec 2026, 00:04 and 00:06; Virgil V404): "1.3 is the neutral, if he's getting ticked on, he gets 1.6 income AND he gets this if the worth of his units are 0.8 of the enemy team, if he's
ticking on the enemy conquest points, he gets 1.1 income. or if his units are worth 1.4 of the enemy"; "when I say ticked on I mean conquest points". "supplies don't count for unit worth", "and planes dont" (00:1x, V406).
The game takes income_factor from every answer, the public 1.0.0 too, so the server gives each match its own number. Only the general's side; the opening money (start_factor) and what the lobby asks for (GET /numbers) stay as they are.
Two signs. TICK: only the lead in zone points scores, so who holds more ticks on the other. WORTH: the ground units and helicopters of his side by those of the players. One sign says 1.6 and the other 1.1: they cancel. A sign that is missing says nothing.
Where WORTH comes from. Builds from 611 on count both sides in the game and send worth_ratio (CommanderWorth.cs); the bridge takes it out of the state, he never sees it. The public 1.0.0 (worth_sign 1; 0: only the tick counts there):
 - his side: our_points less his planes. The game leaves supply trucks and transports out of our_points; planes are in it, their number is told, their worth is not, so each counts as PLANE points.
 - the players' side: enemy_total_estimate is what they got less what they lost, so it holds their planes, supplies and unspent money too. What they have fighting is worth_share of it: measured over 1,172 answers of 22 matches in which the game's log has what was really there
   (middle 0.65, eight of ten between 0.5 and 0.77). With 0.65 this says the same as the true numbers in 86 of 100 answers, also in matches the share was not taken from; it wrongly says 1.6 in 1 and wrongly 1.1 in 10. Taking only the planes and supplies he has SEEN out of the
   estimate says 1.6 in 28 where the truth says it in 10: most of what is too much there is money, which nobody sees.
 - it is silent while the money of his bots is more than worth_money of his units' worth (V407: the opening money is not spent yet), and when the estimate means more than HEADS players: builds before 1.0.0 took everybody in the lobby in some matches (13 heads, V405).
Since 31 Dec 2026, 17:55, neutral is 1.5 and not 1.3 (Osama; Virgil V733): tune.json income_factor 1.5, income_max 2.0.
TICK_EVEN (Osama 31 Dec 2026, 17:13: "if the AI is ticking +2, that should be considered even, +2 is too easy for the AI to achieve and it makes him too easy"; V720): a lead of his of so many zone points or less says nothing. A lead of the players always counts.
TICK_DESTRUCTION 1 (Lateralus 31 Dec 2026, 18:42: the income rules for AI matches must account for team size and destruction scoring; 0: zone points only, as before): in the last ten minutes each payout brings destruction points besides the zone lead, on the same
clock (every 30 s, one step). TICK is then zone lead + destruction of one payout. The destruction is read from the score itself, the middle of his last three payouts, so the game's own numbers, team sizes and paid income are all in it. Not worked out from we_lost and we_destroyed: the game does not count
all of that for the score (34 matches: on the wrong side in twice as many payouts). A lead of the players counts from 1.0 on when destruction is in it (Virgil V762), his own up to TICK_EVEN is even.
SCORE goes before both (Osama 30 Dec 2026, 01:33: "if the AI is losing he gets the income it overrides all other conditions (losing as in score), this doesn't count as an extra condition in the +/- points income"; V419): behind in the score he is to get income_max, whatever the two
signs say. Level or ahead: the two signs. score_first 0 switches it off.
The first three minutes: income_factor; then at most income_per_minute, in steps of 0.05, so that the game does not write a log line for every answer.
income_up 1 (round 3, Osama 31 Dec 2026, 17:46: "dynamic difficulty is dialed up one level from whatever it's supposed to be"): what the rules above say, one step higher: income_min -> income_factor -> income_max -> income_top (0: income_max is the top and nothing goes over it). With the numbers of 31 Dec: 1.1 -> 1.5, 1.5 -> 2.0, 2.0 stays. income_rise: how fast it climbs a minute then (the round has ten minutes); it falls as in the other rounds, so that the step never gives less than today.
All numbers are in tune.json and none of these names goes to the game (NAMES). What is missing or broken in a state: income_factor for that answer, never an error."""
NAMES = {'income_up': 0, 'income_rise': 0, 'income_top': 0, 'income_dynamic': 0, 'score_first': 1, 'income_max': 1.6, 'income_min': 1.1, 'worth_sign': 1, 'worth_share': 0.65, 'worth_money': 0.33, 'worth_low': 0.8, 'worth_high': 1.4, 'income_from': 180, 'income_per_minute': 0.1, 'tick_even': 0, 'tick_destruction': 0}; HEADS = 6.5; PLANE = 240; PLAIN = 1.5      # PLAIN: the game's own income_factor, when tune.json has none
class Income:
    """one match"""
    def __init__(self): self.now, self.at, self.last, self.seen, self.paid = None, None, None, None, []
    def destruction(self, st):
        """what a payout of round 3 brings by destruction, + his, - the players': the middle of the last three, read from the score: it moved by zone lead and destruction. Only payouts with the same zone points before and after, one payout between two answers. 0 before the first"""
        c = st.get('score') or {}; now = [c.get(k) for k in ('ours', 'theirs', 'our_zone_points', 'their_zone_points', 'seconds_left', 'next_payout_in')]
        if not all(type(v) in (int, float) and 0 <= v < float('inf') for v in now): return 0
        a, b, x, y, left, wait = now; before, self.seen = self.seen, (st['t'], a - b, x, y, wait, left)
        if before and before[2:4] == (x, y) and before[5] - before[4] <= 600 and before[4] + 1 < st['t'] - before[0] < before[4] + 29: self.paid.append(a - b - before[1] - (x - y))
        return sorted(self.paid[-3:])[len(self.paid[-3:]) // 2] if self.paid and left - wait <= 600 else 0
    @staticmethod
    def tick(st, even=0, more=0):
        """1: he ticks on the players by more than even, -1: they on him, 0: neither or not told. more: the destruction payout"""
        if type(even) not in (int, float) or not 0 <= even < float('inf'): raise ValueError('tick_even')
        c = st.get('score') or {}; a, b = c.get('our_zone_points'), c.get('their_zone_points')
        if any(v is not None and (type(v) not in (int, float) or v < 0) for v in (a, b)): raise ValueError('zone points')
        return 0 if a is None or b is None else (a - b + more > even) - ((round(b - a - more, 1) >= 1) if more else a < b)
    @staticmethod
    def behind(st):
        """Use the override only with two reported scores. CommanderScore sends explicit zeroes."""
        c = st.get('score') or {}
        a, b = c.get('ours'), c.get('theirs')
        if not all(type(v) in (int, float) and 0 <= v < float('inf') for v in (a, b)): return None
        return [a, b] if a < b else None
    @staticmethod
    def worth(st, n, ratio=None):
        """his fighting units by the players'; None: not told. ratio: the game's own count (build 611 on)"""
        if ratio is not None: return ratio
        e = st.get('enemy_total_estimate')
        if n['worth_sign'] <= 0 or e is None or st.get('our_points') is None: return None
        def valid(v): return type(v) in (int, float) and v >= 0
        if not all(valid(v) for v in (e, st['our_points'], st.get('we_destroyed'), st.get('enemy_income_factor')) if v is not None): raise ValueError('army estimate')
        if not e: return None
        for bot in st['bots']:
            if not valid(bot.get('money')) or not valid((bot.get('support') or {}).get('Air', 0)) or bot.get('refund_coming') is not None and not valid(bot['refund_coming']): raise ValueError('bot estimate')
        if (e + (st.get('we_destroyed') or 0)) / (1500 + 200 * (st.get('enemy_income_factor') or 1) * max(0, st['t']) / 60) > HEADS: return None      # start and income of one player up to now; a side has five at most, and what a side gets extra for a bad K/D is under a sixth
        ours = st['our_points'] - PLANE * sum((b.get('support') or {}).get('Air', 0) for b in st['bots'])
        if ours <= 0 or sum((b.get('money') or 0) + (b.get('refund_coming') or 0) for b in st['bots']) > n['worth_money'] * ours: return None
        return ours / (n['worth_share'] * e)
    def step(self, st, tune, ratio=None):
        """(the factor for this answer, what goes into the record)"""
        plain = tune.get('income_factor', PLAIN)
        try:
            n = {k: tune.get(k, v) for k, v in NAMES.items()}; t = st['t']
            if type(t) is not int: raise ValueError('time')
            if self.at is not None and t < self.at:
                return self.last, {'factor': self.last, 'why': f'stale time {self.at} -> {t}'}
            # The fixed opening earns no movement. Ignore stale packets without moving the clock.
            dt = 0 if self.at is None else max(0, t - max(self.at, n['income_from']))
            more = self.destruction(st) if n['tick_destruction'] > 0 else 0; tick, w = self.tick(st, n['tick_even'], more), self.worth(st, n, ratio)
            by = 0 if w is None else (w >= n['worth_high']) - (w <= n['worth_low']); up, down = tick < 0 or by < 0, tick > 0 or by > 0
            want = plain if up == down else n['income_max'] if up else n['income_min']; sign = 'cancel' if up and down else 'none' if not up and not down else 'both' if tick and by else 'tick' if tick else 'worth'
            lost = self.behind(st) if n['score_first'] > 0 else None
            if lost: want, sign = n['income_max'], 'score'
            if n['income_up'] > 0: want, sign = plain if want == n['income_min'] else n['income_max'] if want == plain else max(n['income_top'], n['income_max']), sign + ', one step up'      # round 3
            if t < n['income_from'] or self.now is None: self.now = plain
            else: most = max(0.0, n['income_rise'] if n['income_rise'] > 0 and want > self.now else n['income_per_minute']) * dt / 60; self.now += max(-most, min(most, want - self.now))
            f = plain if t < n['income_from'] else want if abs(want - self.now) < 1e-9 else round(round(self.now * 20) / 20, 2)
            self.at, self.last = t, f
            return f, {'factor': f, 'sign': sign, 'goes_to': want, 'tick': tick} | ({'destruction': more} if more else {}) | ({'score': lost} if lost else {}) | ({} if w is None else {'worth': round(w, 2), 'by': 'game' if ratio is not None else 'estimate'})
        except Exception as e: return plain, {'factor': plain, 'why': f'{type(e).__name__}: {e}'[:120]}
