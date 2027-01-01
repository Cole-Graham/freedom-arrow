"""The destruction payout in the sign TICK (income.py tick_destruction; Lateralus 31 Dec 2026, Virgil V762)."""
import sys, income as I
bad = 0
def check(w, ok):
    global bad; bad += not ok; print('ok  ' if ok else 'FAIL', w)
T = dict(income_factor=1.5, income_max=2.0, income_dynamic=1, tick_even=2, income_per_minute=9, worth_sign=0)
def match(dest, a=20, b=20, n=6, on=1, start=600, lead0=50, zones=None, **k):
    """n payouts of 30 s from `start` seconds left on, one answer every 15 s; dest: destruction a payout, + his. The last answer's (factor, record)"""
    m = I.Income(); t = 2700 - start - 30 - 200; m.step(dict(v=2, t=t, bots=[], score=dict(ours=100 + lead0, theirs=100, our_zone_points=a, their_zone_points=b, seconds_left=start + 230, next_payout_in=20)), T | dict(tick_destruction=on)); ours = 100.0 + lead0; r = None
    for i in range(2 * n):
        left = start + 20 - 15 * i - 1; wait = left % 30; t = 2700 - left; x, y = (zones(i) if zones else (a, b))
        if i and wait > prev: ours += px - py + (dest(i) if callable(dest) else dest)
        prev, px, py = wait, x, y
        s = dict(v=2, t=t, bots=[], score=dict(ours=max(0, round(ours)), theirs=100, our_zone_points=x, their_zone_points=y, seconds_left=left, next_payout_in=wait)); r = m.step(s | k, T | dict(tick_destruction=on))
    return r
d = lambda r: r[1].get('destruction', 0)
check('his 4 a payout are read: he ticks, 1.1', d(match(4)) == 4 and match(4)[0] == 1.1 and match(4, on=0)[0] == 1.5)
check('the players get 4: 2.0', d(match(-4)) == -4 and match(-4)[0] == 2.0 and match(-4, on=0)[0] == 1.5)
check('he holds 4 more, destruction takes 4: even, 1.5', match(-4, a=24)[0] == 1.5 and match(-4, a=24, on=0)[0] == 1.1)
check('the players 1 ahead: 2.0', d(match(-1)) == -1 and match(-1)[0] == 2.0)
check('under 1: 0.4 a payout is mostly read as 0: 1.5', match(-0.4, n=6)[0] == 1.5 or d(match(-0.4)) == -1)
check('his lead of 2 by destruction is even, 3 is not', match(2)[0] == 1.5 and match(3)[0] == 1.1)
check('one wrong reading among three does not count', d(match(lambda i: -12 if i in (9, 10) else -2, lead0=150)) == -2)
check('a payout with other zone points before and after is not read', d(match(3, zones=lambda i: (20 + 2 * (i % 2), 20))) == 0)
check('before round 3: nothing', d(match(4, start=1100)) == 0 and d(match(4, start=1100, n=12)) == 0)
check('behind in the score goes first', match(4, lead0=-90)[0] == 2.0 and match(4, lead0=-90)[1]['sign'] == 'score')
check('no score, no numbers: no error', match(4, score=None)[1].get('why') is None and match(4, score=dict(ours=5))[1].get('why') is None)
check('switch off: the record has no new field', 'destruction' not in match(4, on=0)[1])
print('ALL OK' if not bad else f'{bad} FAILED'); sys.exit(bad > 0)
