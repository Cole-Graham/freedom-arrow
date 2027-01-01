"""sead.py: the rule, step by step (V432, V472, V474; TARS #865). sead_test.py; exit code 1 when something fails"""
import copy, sead
N = {'sead_two_at': 600, 'sead_three_at': 1500, 'strike_every': 100, 'strike_gap_max': 300}; bad = n = 0; Q = {**N, 'strike_gap_max': 0}
def ok(what, x):
    global bad, n; n += 1
    if not x: bad += 1; print('FAIL', what)
def bot(k, fund, **a): return {'bot': k, 'plane_fund': fund, 'money': fund + 200, 'refund_coming': 0, 'air': {'SEAD': 0, 'strike': 0, 'fighter': 0, 'going_home': 0}, **a}
P = [{'name': 'MiG-29K', 'price': 240, 'missiles': 4}, {'name': 'MiG-29K cheap', 'price': 200, 'missiles': 2}]; UP = lambda **k: {'air': {'SEAD': 0, 'strike': 0, 'fighter': 0, 'going_home': 0, **k}}
def match(build=615, deck='Air: SEAD = MiG-29K 240, MiG-29K cheap 200 | strike plane = Su-34 320 max 2', planes=P, **a):
    g = sead.Groups(); g.ready({'v': 2, 'build': build, 't': 0, 'bots': [bot(k, 0, sead_planes=planes, deck=deck, **a) for k in (8, 9, 10)]}, N); return g
def go(g, t, funds, buy=(), sams=False, build=615, tune=N, alone=(), **a):
    ans = {'buy': copy.deepcopy(list(buy)), 'tune': {'strike_every': 100, 'buys_per_answer': 3}}; st = {'v': 2, 'build': build, 't': t, 'bots': [bot(k, f, **a) for k, f in zip((8, 9, 10), funds)], **({'long_range_sams': [{'x': 1, 'z': 1}]} if sams else {})}; r = g.step(st, ans, tune, alone); return ans, r, [(q['bot'], q['count']) for q in ans['buy'] if q.get('flight')]
same = {'strike_every': 100, 'buys_per_answer': 3}; full = (900, 900, 900)
g = match(); a, r, f = go(g, 599, full); ok('before 10:00 nothing changes', r is None and f == [] and a['tune'] == same)
a, r, f = go(g, 600, (400, 260, 100)); ok('too little for the strike plane: it waits, the staff buys none alone', f == [] and a['tune']['strike_every'] == sead.OFF)
a, r, f = go(g, 615, (575, 260, 100)); ok('two, paid by two bots, the richest keeps the strike money', sorted(f) == [(8, 1), (9, 1)] and a['tune']['strike_every@8'] == 0 and 'strike_every@9' not in a['tune']); ok('the plane with four missiles', all(q['unit'] == 'MiG-29K' for q in a['buy'])); ok('his own three lines stay his', a['tune']['buys_per_answer'] == 5); ok('never fewer', a['tune']['flight_save'] == 1200)
a, r, f = go(g, 630, full); ok('the pause', f == [] and a['tune'].get('strike_every@8') == 0); a, r, f = go(g, 661, full); ok('the brake is on again', f == [] and 'strike_every@8' not in a['tune'])
a, r, f = go(g, 730, full); ok('no strike plane followed: longer', f == []); a, r, f = go(g, 860, full); ok('then again', sum(k for _, k in f) == 2)
g = match(); ok('25:00: three', sum(k for _, k in go(g, 1500, (900, 300, 300))[2]) == 3); g = match(); ok('three want the money for three', go(g, 1500, (600, 200, 100))[2] == [])
g = match(); ok('a known SAM: without the strike plane', sorted(go(g, 700, (250, 250, 0), sams=True)[2]) == [(8, 1), (9, 1)]); g = match(); ok('one bot can pay both', go(g, 700, (500, 0, 0), sams=True)[2] == [(8, 2)])
g = match(); a, r, f = go(g, 700, (250, 250, 0), [{'bot': 9, 'unit': 'MiG-29K', 'count': 3, 'group': 'A'}, {'bot': 9, 'unit': 'T-90M', 'count': 1, 'group': 'A'}]); ok('his own line makes it due and is not bought one by one', sum(k for _, k in f) == 2 and [q['unit'] for q in a['buy'] if not q.get('flight')] == ['T-90M'])
g = match(); up = UP(SEAD=1); ok('one is up: none', go(g, 700, full, **up)[2] == []); a, r, f = go(g, 715, full); ok('all three lost planes without a refund: their pause', f == []); ok('and after it', sum(k for _, k in go(g, 816, full)[2]) == 2)
g = match(); ok('one purse covers all of it: one bot', go(g, 700, (900, 820, 300))[2] == [(8, 2)]); g = match(); ok('three from one purse', go(g, 1500, (1060, 820, 300))[2] == [(8, 3)])
# TARS 1: "alone", with full purses, a rich second bot and a known SAM
one = [{'bot': 9, 'unit': 'MiG-29K', 'count': 3, 'group': 'A'}]
for sams in (False, True):
    g = match(); a, r, f = go(g, 1501, full, one, sams=sams, alone={(9, 'mig-29k')}); ok(f'"alone": his single plane and nothing beside it (SAM {sams})', a['buy'] == [{'bot': 9, 'unit': 'MiG-29K', 'count': 1, 'group': 'A'}] and g.sum['alone'] == 1 and g.sum['groups'] == [])
ok('and the next answer has the group', sum(k for _, k in go(g, 1516, full, sams=True)[2]) == 3)
# 2: only 615
for b in (609, 611, 612, 616, 700): g = match(b); a, r, f = go(g, 1501, full, one, build=b); ok(f'{b}: untouched', r is None and a['tune'] == same and a['buy'] == one and not g.ready({'v': 2, 'build': b, 't': 5, 'bots': []}, N))
# 3 and 4: what the decks really have
g = match(deck='Air: SEAD = MiG-29K 240 max 2, MiG-29K cheap 200 max 1 | strike'); a, r, f = go(g, 1500, (1300, 0, 0)); ok('max 2: one bot mixes two models', [(q['unit'], q['count']) for q in a['buy']] == [('MiG-29K', 2), ('MiG-29K cheap', 1)])
g = match(deck='Air: SEAD = MiG-29K 240 max 1 | strike', planes=P[:1]); ok('max 1: three bots, one each', sorted(go(g, 1500, full)[2]) == [(8, 1), (9, 1), (10, 1)])
g = match(); a, r, f = go(g, 700, full, unit_limits={'MiG-29K': '2 of 2 used, NONE LEFT', 'MiG-29K cheap': '1 of 2 used, 1 left'}); ok('used up: the other one', {q['unit'] for q in a['buy']} == {'MiG-29K cheap'} and all(k == 1 for _, k in f))
none = {'MiG-29K': '2 of 2 used, NONE LEFT', 'MiG-29K cheap': '1 of 1 used, NONE LEFT'}
def last(t, left):      # `left` bots with one plane left
    g = match(); ans = {'buy': [], 'tune': dict(same)}; st = {'v': 2, 'build': 615, 't': t, 'bots': [bot(k, 900, unit_limits={**none, **({'MiG-29K cheap': '1 of 2 used, 1 left'} if i < left else {})}) for i, k in enumerate((8, 9, 10))]}; r = g.step(st, ans, N); return ans, r
a, r = last(1500, 2); ok('two planes left at 25:00: a pair', sum(q['count'] for q in a['buy']) == 2)
ok('one plane left: no brake, at any minute', all(last(t, 1)[0] == {'buy': [], 'tune': same} for t in range(600, 3000, 15))); ok('and none: no brake', last(900, 0)[0]['tune'] == same)
# 5 and V472-1a: the floor
g = match(); go(g, 600, (0, 0, 0)); a, r, f = go(g, 899, (0, 0, 0)); ok('299 s without a strike plane: the brake is on', a['tune']['strike_every'] == sead.OFF); a, r, f = go(g, 900, (0, 0, 0)); ok('300 s: it is off, and counted', a['tune']['strike_every'] == 100 and r['floor'] == 300 and g.sum['floor'] == 1)
a, r, f = go(g, 915, (0, 0, 0), **UP(strike=1)); ok('one is up: on again', a['tune']['strike_every'] == sead.OFF); g = match(); go(g, 600, (0, 0, 0), tune=Q); ok('0: no floor', go(g, 2000, (0, 0, 0), tune=Q)[0]['tune']['strike_every'] == sead.OFF)
g = match(); go(g, 600, (0, 0, 0)); a, r, f = go(g, 1000, full); ok('a group starts while the floor is on: both, the brake stays off', sum(k for _, k in f) == 2 and r['floor'] == 400 and a['tune']['strike_every'] == 100); a, r, f = go(g, 1015, (0, 0, 0), **UP(SEAD=1)); ok('and still off in the next answer', a['tune']['strike_every'] == 100)
# 6: one check for text and groups
def told(t, left, before=None):      # what he reads with `left` planes in all decks (at most one for each bot)
    g = match(); g.t = before; return g.told({'v': 2, 'build': 615, 't': t, 'bots': [bot(k, 900, unit_limits={**none, **({'MiG-29K cheap': '1 of 2 used, 1 left'} if i < left else {})}) for i, k in enumerate((8, 9, 10))]}, N)
ok('he reads what the decks can give: 1, 1, 2, 3 at 25:00', [told(1500, k) for k in range(4)] == [1, 1, 2, 3]); ok('and 1, 1, 2, 2 at 10:00, 1 before', [told(600, k) for k in range(4)] == [1, 1, 2, 2] and told(599, 3) == 1); ok('an older state than the last: nothing', told(1500, 3, 1501) == 0 and told(1500, 3, 1500) == 3)
S = lambda t=700, b=615: {'v': 2, 'build': b, 't': t, 'bots': [bot(8, 900)]}
g = sead.Groups(); ok('no deck known (bridge restarted): not ready, nothing done', not g.ready(S(), N) and go(g, 900, full)[1] is None and go(g, 900, full)[0]['tune'] == same); ok('switched off: not ready', not match().ready(S(), {'sead_two_at': 0}) and not match().ready(S(), {})); ok('ready', match().ready(S(), N))
g = match(); go(g, 900, (0, 0, 0)); r = go(g, 100, (0, 0, 0))[1]; a = go(g, 1000, full); ok('a fault switches it off, says why, and it is not ready any more', 'off' in r and a[2] == [] and a[0]['tune'] == same and not g.ready(S(), N))
g = match(); go(g, 300, (0, 0, 0), **UP(strike=1)); go(g, 700, (900, 0, 0), refund_coming=100); go(g, 740, (0, 0, 0), **UP(strike=1)); go(g, 900, (0, 0, 0)); ok('the summary', g.sum['groups'] == [[700, 2, 1]] and g.sum['strikes_before'] == 3 and g.sum['strikes_after'] == 3 and g.sum['longest_without_strike'] == 160)
c = [100.]; g = sead.Groups(); w = []; g.hold(True, lambda: c[0], w.append); c[0] = 102.; g.hold(False, lambda: c[0], w.append); c[0] = 103.; g.hold(False, lambda: c[0], w.append); ok('the answer behind a group waits', w == [4.])
# per player (V730, V742 E): step x number of bots, each its own share, wait, then together
R = {**N, 'sead_per_bot': 1, 'sead_wait': 120}; su = lambda f: sorted(f)
def team(n, t, funds, g=None, tune=R, sams=True, deck='Air: SEAD = MiG-29K 240, MiG-29K cheap 200 | x', limits=None, **a):
    ks = (8, 9, 10, 11)[:n]
    if g is None: g = sead.Groups(); g.ready({'v': 2, 'build': 626, 't': 0, 'bots': [bot(k, 0, sead_planes=P, deck=deck) for k in ks]}, tune)
    ans = {'buy': [], 'tune': dict(same)}; st = {'v': 2, 'build': 626, 't': t, 'bots': [bot(k, f, **{**a, **({'unit_limits': limits[i]} if limits else {})}) for i, (k, f) in enumerate(zip(ks, funds))], **({'long_range_sams': [{'x': 1, 'z': 1}]} if sams else {})}; r = g.step(st, ans, tune); return g, ans, r, su((q['bot'], q['count']) for q in ans['buy'] if q.get('flight'))
for w in (1, 2, 3, 4):
    g, a, r, f = team(w, 700, (500,) * w); ok(f'{w} bots at 10:00: two each, at once', f == [(k, 2) for k in (8, 9, 10, 11)[:w]] and r['wanted'] == r['flew'] == 2 * w and r['waited'] == 0 and 'short' not in r)
    g, a, r, f = team(w, 1500, (760,) * w); ok(f'{w} bots at 25:00: three each', f == [(k, 3) for k in (8, 9, 10, 11)[:w]] and r['flew'] == 3 * w)
g, a, r, f = team(3, 700, (900, 500, 100)); ok('one cannot pay: it waits and says so', f == [] and r['waits'] == 0 and r['covers'] == 5 and r['wanted'] == 6 and 'flew' not in r); g, a, r, f = team(3, 805, (900, 500, 100), g); ok('105 s: still', f == [] and r['waits'] == 105)
g, a, r, f = team(3, 820, (900, 500, 100), g); ok('120 s: together, the richest gives one more', f == [(8, 3), (9, 2)] and r['flew'] == 5 and r['short'] == {10: 'money'} and r['waited'] == 120); ok('room for all lines', a['tune']['buys_per_answer'] == 5); ok('the next one waits anew', team(3, 1100, (900, 500, 100), g)[3] == [])
g, a, r, f = team(3, 700, (260, 200, 100)); g, a, r, f = team(3, 830, (260, 200, 100), g); ok('fewer than today: not even after the wait', f == [] and r['covers'] == 1); g, a, r, f = team(3, 845, (260, 250, 100), g); ok('two are there: they go, as today', f == [(8, 1), (9, 1)] and r['flew'] == 2)
L = lambda n: {'MiG-29K': f'1 of 9 used, {n} left' if n else '9 of 9 used, NONE LEFT', 'MiG-29K cheap': '1 of 1 used, NONE LEFT'}
g, a, r, f = team(3, 1500, (900, 900, 900), limits=[L(3), L(2), L(0)]); ok('the decks: who has two gives two, who has none gives none, no waiting for them', f == [(8, 3), (9, 2)] and r['wanted'] == 5 and r['short'] == {9: 'decks', 10: 'no planes left'})
g, a, r, f = team(3, 700, (820, 500, 500), sams=False); ok('no SAM: with the money for the strike plane', f == [(8, 2), (9, 2), (10, 2)] and a['tune']['strike_every@8'] == 0); g, a, r, f = team(3, 700, (700, 500, 500), sams=False); ok('no money for both: it waits', f == [] and r['covers'] == 5); g, a, r, f = team(3, 820, (700, 500, 500), g, sams=False); ok('then five and the strike plane', r['flew'] == 5 and any(k.startswith('strike_every@') for k in a['tune']))
g, a, r, f = team(3, 500, (900,) * 3); ok('before 10:00 as before', r is None and f == [] and a['tune'] == same); g, a, r, f = team(3, 500, (900,) * 3, tune={**R, 'sead_one_at': 300}); ok('with sead_one_at: one each', f == [(8, 1), (9, 1), (10, 1)])
def told2(n, t): g = team(n, 0, (0,) * n)[0]; g.t = None; return g.told({'v': 2, 'build': 626, 't': t, 'bots': [bot(k, 900) for k in (8, 9, 10, 11)[:n]]}, R)
ok('he reads the number for the team', [told2(n, 700) for n in (1, 2, 3, 4)] == [2, 4, 6, 8] and told2(3, 1500) == 9 and told2(3, 500) == 1)
print(f'sead_test: {n - bad} of {n} passed'); raise SystemExit(bad > 0)
