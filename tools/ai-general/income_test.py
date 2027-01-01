"""The income by how the match stands (income.py; Osama's rule of 30 Dec 2026, Virgil V404). bridge_test.py runs it"""
import sys
import income as I
bad = 0
def check(what, ok):
    global bad; bad += not ok
    if not ok: print('FAIL', what)
T = dict(income_dynamic=1, income_factor=1.3)
def st(t, tick=0, worth=1.0, **k): return dict(v=2, t=t, score=dict(ours=0, theirs=0, our_zone_points=20 + 4 * (tick > 0), their_zone_points=20 + 4 * (tick < 0)), enemy_total_estimate=9000, our_points=int(0.65 * 9000 * worth + 0.5) + 480, bots=[dict(bot=8, money=300, plane_fund=100, support=dict(Air=2, AA=1)), dict(bot=9, money=400, refund_coming=200, support=dict(Arty=2))]) | k
def run(*parts, tune=T, gap=15):
    """[(until, tick, worth), ...] -> [(t, factor, record)]"""
    m = I.Income(); t = -1; out = []
    for until, a, w in parts:
        while t < until: out.append((t, *m.step(st(t, a, w), tune))); t += gap
    return out
end = lambda a, w, tune=T: run((1500, a, w), tune=tune)[-1]
for a, w, f, sign in [(0, 1.0, 1.3, 'none'), (-1, 1.0, 1.6, 'tick'), (0, 0.8, 1.6, 'worth'), (0, 0.5, 1.6, 'worth'), (-1, 0.7, 1.6, 'both'), (1, 1.0, 1.1, 'tick'), (0, 1.4, 1.1, 'worth'), (0, 2.5, 1.1, 'worth'), (1, 1.6, 1.1, 'both'), (-1, 1.5, 1.3, 'cancel'), (1, 0.6, 1.3, 'cancel'), (0, 0.81, 1.3, 'none'), (0, 1.39, 1.3, 'none')]:
    r = end(a, w); check(f'tick {a}, worth {w}: {f} by {sign} {r}', r[1] == f and r[2]['sign'] == sign and r[2]['goes_to'] == f)
N = I.NAMES; W = lambda s, ratio=None, **k: I.Income.worth(s, N | k, ratio)
check('worth: his units without the planes against the share of the estimate that fights', W(st(900)) == 1.0 and W(st(900) | dict(our_points=5850)) == (5850 - 480) / 5850 and W(st(900), worth_share=0.5) == 1.3)
check('worth: money does not count, but silent while it is over a third of his units', W(st(900, 0, 0.5)) == 0.5 and W(st(900) | dict(bots=[dict(bot=8, money=2000)], our_points=5850)) is None and W(st(900) | dict(bots=[dict(bot=8, money=1900)], our_points=5850)) == 1.0 and W(st(900) | dict(bots=[dict(bot=8, money=2000)], our_points=5850), worth_money=0.5) == 1.0)
check('worth_sign 0: the estimate is silent, the count of the game is not', W(st(900), worth_sign=0) is None and W(st(900), 2.1, worth_sign=0) == 2.1)
check('the count of the game goes before the estimate, whatever that says', W(st(900, 0, 0.5) | dict(enemy_total_estimate=90000), 1.5) == 1.5)
check('only planes left: silent', W(st(900) | dict(our_points=480)) is None)
m = I.Income(); r = [m.step(st(t, 0, 0.5), T, 1.5) for t in range(0, 900, 15)][-1]; check(f'the count of the game in the record {r}', r == (1.1, {'factor': 1.1, 'sign': 'worth', 'goes_to': 1.1, 'tick': 0, 'worth': 1.5, 'by': 'game'}))
m = I.Income(); r = [m.step(st(t, -1, 0.5), T | dict(worth_sign=0)) for t in range(0, 900, 15)][-1]; check(f'worth_sign 0: only the tick {r}', r[1]['sign'] == 'tick' and 'worth' not in r[1])
check('the opening money of 1.5 does not count in the first three minutes', all(f == 1.3 for t, f, _ in run((1500, 1, 1.5)) if t < 180))
for name, r in dict(ahead=run((1500, 1, 1.5)), turns=run((800, 1, 1.5), (2400, -1, 0.7)), flips=run(*[(200 + 20 * k, 1 - 2 * (k % 2), 1.0) for k in range(90)])).items():
    fast = [(a, b) for i, a in enumerate(r) for b in r[i:] if abs(b[1] - a[1]) > 0.1 * (b[0] - a[0]) / 60 + 0.051]; check(f'{name}: at most 0.1 a minute, but for the step of 0.05 {fast[:1]}', not fast)
r = run((800, 1, 1.5), (2400, -1, 0.7)); check('the tide turns: from 1.1 to 1.6, five minutes', min(f for _, f, _ in r) == 1.1 and r[-1][1] == 1.6 and 280 <= next(t for t, f, _ in r if f == 1.6) - 800 <= 330)
m = I.Income(); s = st(400, -1, 1.0); s.pop('score'); [m.step({**s, 't': t}, T) for t in range(0, 600, 15)]; check('no score told: that sign is silent', m.step({**s, 't': 615}, T)[1]['sign'] == 'none'); m = I.Income(); check('no estimate told: only the tick', [m.step({k: v for k, v in st(t, -1, 0.5).items() if k != 'enemy_total_estimate'}, T) for t in range(0, 900, 15)][-1] == (1.6, {'factor': 1.6, 'sign': 'tick', 'goes_to': 1.6, 'tick': -1}))
for n, w in ((3, True), (5, True), (13, False)): s = st(900) | dict(enemy_total_estimate=n * 4500 - 2000, we_destroyed=2000, our_points=4000); check(f'the estimate of {n} players: {"used" if w else "not used, only the tick"}', (W(s) is not None) == w)
m = I.Income(); check('both missing: neutral, no error', [m.step(dict(v=2, t=t, bots=[]), T) for t in range(0, 900, 15)][-1] == (1.3, {'factor': 1.3, 'sign': 'none', 'goes_to': 1.3, 'tick': 0})); m = I.Income(); m.step(st(400), T)
for s in ({}, dict(t=405, bots=None, our_points=5, enemy_total_estimate=4), dict(t=406, score=7), dict(t='x'), dict(t=5), None): f, w = m.step(s, T); check(f'a broken state {s}: the plain number with the reason', f == 1.3 and w['factor'] == 1.3 and w.get('why'))
check('no income_factor in tune.json: the 1.5 of the game is neutral', end(0, 1.0, {'income_dynamic': 1})[1] == 1.5); check('all five numbers from tune.json', end(-1, 1.0, T | dict(income_max=1.8))[1] == 1.8 and end(1, 1.0, T | dict(income_min=0.95))[1] == 0.95 and end(0, 1.25, T | dict(worth_high=1.2))[1] == 1.1 and end(0, 0.9, T | dict(worth_low=0.9))[1] == 1.6)
a, b = I.Income(), I.Income(); [(a.step(st(t, 1), T), b.step(st(t, -1), T)) for t in range(0, 900, 15)]; check('two matches do not touch each other', a.step(st(900, 1), T)[0] == 1.1 and b.step(st(900, -1), T)[0] == 1.6)
m = I.Income()
r = [m.step(st(t), T, 0.0)[0] for t in (-30, 180, 210, 240, 360, 359, 200, 361)]
check(f'rounded zero, no opening credit, hold through stale states {r}', r == [1.3, 1.3, 1.35, 1.4, 1.6, 1.6, 1.6, 1.6])
check('restart has no previous factor', I.Income().step(st(900), T, 0.0)[0] == 1.3)
for extra in [dict(enemy_total_estimate=-10), dict(our_points=True), dict(bots=[dict(money=-1)]), dict(score=dict(our_zone_points=-1, their_zone_points=1))]:
    f, info = m.step(st(400) | extra, T)
    check(f'broken estimate {extra}', f == 1.3 and info.get('why') and m.at == 361)
# behind in the score: 1.6 before everything else (Osama 30 Dec 2026, 01:33; V419)
def sc(t, a, b, tick=0, worth=1.0, **k): s = st(t, tick, worth, **k); s["score"].pop("ours"); s["score"].pop("theirs"); s['score'] |= {x: y for x, y in (('ours', a), ('theirs', b)) if y is not None}; return s
def at(a, b, tick=0, worth=1.0, tune=T, ratio=None): m = I.Income(); return [m.step(sc(t, a, b, tick, worth), tune, ratio) for t in range(0, 1500, 15)][-1]
for tick, w in ((0, 1.0), (1, 1.0), (0, 2.5), (1, 2.5), (-1, 0.5), (1, 0.5), (-1, 2.5)):
    f, r = at(10, 11, tick, w); check(f'behind by one, tick {tick}, worth {w}: 1.6 by the score {r}', f == 1.6 and r['sign'] == 'score' and r['goes_to'] == 1.6 and r['score'] == [10, 11] and r['tick'] == tick)
    x, y = at(11, 11, tick, w), at(12, 11, tick, w); check(f'level or ahead: the two signs alone, tick {tick}, worth {w} {x}', x == y == end(tick, w)[1:] and 'score' not in x[1])
check('zero is a reported score', at(0, 4, 1, 2.5)[1]['score'] == [0, 4])
check('missing score leaves both signs active', 'ours' not in sc(400, None, 4)['score'] and at(None, 4, 1, 2.5)[0] == 1.1 and 'score' not in at(None, 4, 1, 2.5)[1] and at(3, None, 1, 2.5)[0] == 1.1 and at(None, None, 1, 2.5)[0] == 1.1)
check('the count of the game does not go before the score', at(10, 90, 1, 1.0, ratio=3.0)[0] == 1.6)
check('score_first 0: the two signs alone', at(10, 90, 1, 2.5, T | dict(score_first=0))[0] == 1.1)
check('income_max from tune.json', at(10, 90, 1, 2.5, T | dict(income_max=1.8))[0] == 1.8)
m = I.Income(); r = [(t, *m.step(sc(t, 0, 5, 1, 2.5), T)) for t in range(0, 900, 15)]; check('behind from the start: 1.3 for three minutes, then at most 0.1 a minute', all(f == 1.3 for t, f, _ in r if t < 180) and 1.3 < next(f for t, f, _ in r if t >= 240) <= 1.41 and next(t for t, f, _ in r if f == 1.6) >= 345)
m = I.Income(); r = [(t, *m.step(sc(t, 20, 10 if t < 600 else 30, 1, 2.5), T)) for t in range(0, 1200, 15)]; check('he falls behind at 10:00: from 1.1 to 1.6 in five minutes, no jump', next(f for t, f, _ in r if t == 585) == 1.1 and r[-1][1] == 1.6 and all(abs(b[1] - a[1]) <= 0.076 for a, b in zip(r, r[1:])))
for a, b in [('9', 4), (-1, 4), (True, 4), (3, [4]), (None, 4), (0, None), (0, float('inf')), (float('nan'), 4)]:
    s = sc(361, 0, 4, 1, 2.5)
    s['score'].update(ours=a, theirs=b)
    m = I.Income()
    for t in (0, 180, 360): m.step(sc(t, 0, 4, 1, 2.5), T)
    f, rec = m.step(s, T)
    check(f'invalid score {a}, {b} should leave the rate limit and both signs in force', f == 1.6 and rec.get('goes_to') == 1.1 and 'score' not in rec)
# a small lead of his is even (Osama 31 Dec 2026, 17:13; V720)
def lead(d, tune=T, worth=1.0): s = lambda t: st(t, 0, worth) | dict(score=dict(ours=0, theirs=0, our_zone_points=20 + d, their_zone_points=20)); m = I.Income(); return [m.step(s(t), tune) for t in range(0, 1500, 15)][-1]
E2 = T | dict(tick_even=2)
for d, k, f in ((2, 0, 1.3), (4, 1, 1.1), (3, 1, 1.1), (1, 0, 1.3), (0, 0, 1.3), (-1, -1, 1.6), (-2, -1, 1.6), (-4, -1, 1.6)): r = lead(d, E2); check(f'tick_even 2, lead {d}: tick {k}, {f} {r}', r[0] == f and r[1]['tick'] == k)
for d in range(-6, 7): check(f'tick_even missing or 0, lead {d}: as before', lead(d) == lead(d, T | dict(tick_even=0)) and lead(d)[1]['tick'] == (d > 0) - (d < 0))
check('tick_even 2: a lead of 2 with the bigger army is 1.1 by worth, behind in worth 1.6', lead(2, E2, 1.5)[0] == 1.1 and lead(2, E2, 1.5)[1]['sign'] == 'worth' and lead(2, E2, 0.7)[0] == 1.6)
check('tick_even 2: behind in the score stays income_max', at(10, 90, 1, 1.0, E2)[1]['sign'] == 'score' and at(10, 90, 1, 1.0, E2)[0] == 1.6)
for x in ('2', None, True, [2], -1, float('nan'), float('inf')): r = lead(4, T | dict(tick_even=x)); check(f'tick_even {x!r}: the plain number, no error {r}', r[0] == 1.3 and 'why' in r[1])
if __name__ == '__main__': print(f"income-test: {'FAILED ' + str(bad) if bad else 'passed'}"); sys.exit(bool(bad))
