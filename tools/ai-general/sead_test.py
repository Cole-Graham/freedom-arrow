"""sead.py: the rule, step by step (V432, V472, V474; TARS #865). sead_test.py; exit code 1 when something fails"""
import os, copy, sead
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
FLOOR = int(os.environ.get('SEAD_FLOOR', 0)); R = {**N, 'sead_per_bot': 1, 'sead_wait': 120, 'sead_floor_waits': FLOOR}      # Virgil V1058: the whole file runs with both, SEAD_FLOOR=1 is the other one
su = lambda f: sorted(f)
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
# TARS #915, Virgil V959: his order lives as long as the group waits; who keeps the 330; "no_planes" ends the order
def line(funds, until=900, step=15, order=(600,), skip=(), no=(), tune=R, sams=(), lone=(), up=()):
    g = sead.Groups(); g.ready({'v': 2, 'build': 626, 't': 0, 'bots': [bot(k, 0, sead_planes=P, deck='SEAD = MiG-29K 240 max 3, MiG-29K cheap 200 max 3') for k in (8, 9, 10)]}, tune); out = []
    for t in range(585, until + 1, step):
        if t in skip: continue
        ans = {'buy': [{'bot': 8, 'unit': 'MiG-29K', 'count': 1, 'group': 'A'}] if t in order or t in lone else [], 'tune': dict(same), 'no_planes': t in no}; st = {'v': 2, 'build': 626, 't': t, 'bots': [bot(k, f, **(UP(SEAD=1) if t in up else {})) for k, f in zip((8, 9, 10), funds(t) if callable(funds) else funds)], **({'long_range_sams': [{}]} if t in sams else {})}
        g.step(st, ans, tune, {(8, 'mig-29k')} if t in lone else ()); f = sum(q['count'] for q in ans['buy'] if q.get('flight')); out += [(t, f)] if f else []
    return out
two = (480, 480, 0); ok('one order, the third bot has nothing: at the end of the wait', line(two) == [(720, 4)]); ok('   the question at the end is skipped: the next one', line(two, skip=(720,)) == [(735, 4)]); ok('   three are skipped', line(two, skip=(720, 735, 750)) == [(765, 4)]); ok('   sead_wait 60: after 60 s', line(two, tune={**R, 'sead_wait': 60}) == [(660, 4)])
ok('   the third one can pay at 690: all, at once', line(lambda t: (480, 480, 480 if t >= 690 else 0)) == [(690, 6)]); ok('   the order comes again: the wait does not begin again', line(two, order=(600, 645)) == [(720, 4)]); ok('   too little for two: it ends, nothing flies later', line(lambda t: (240, 0, 0) if t < 750 else (480, 480, 480)) == [])
ok('no order, no SAM, no money for a strike plane: nothing', line(two, order=()) == []); ok('no planes: the order is over, also when he says it once', line(two, no=(645,)) == [] and line(two, no=range(645, 901)) == []); ok('   at the last question', line(two, no=(720,)) == []); ok('   a new order after it starts a new wait', line(two, order=(600, 660), no=(645,)) == [(780, 4)])
ok('   a known SAM still asks for a group', line(two, no=(645,), sams=range(600, 901)) == [(780, 4)]); ok('a SEAD plane is up for a moment: the wait begins anew', line(two, up=(660, 675)) == [(810, 4)]); ok('   it is up for long: the order is over', line(two, up=range(615, 800)) == [])
def pays(funds, sams=False, k=700): g, a, r, f = team(3, k, funds, sams=sams); return f, sorted(x for x in a['tune'] if '@' in x)
ok('the 330 come off first: the bot that has one plane too many for its purse pays', pays((1050, 810, 480)) == ([(8, 2), (9, 2), (10, 2)], ['strike_every@8', 'strike_every@9']) ); ok('   the richest would lose its own share: another one pays', pays((800, 820, 480))[0] == [(8, 2), (9, 2), (10, 2)])
# TARS #918, Virgil V972: an order that is over does not come back, a new one has its own clock; fewer than two planes left does not make him deaf
def course(rows, tune=R):      # rows: (t, purses, {left, his, no, sam, up}); back: [(t, planes)]
    g = sead.Groups(); g.ready({'v': 2, 'build': 626, 't': 0, 'bots': [bot(k, 0, sead_planes=P[:1], deck='SEAD = MiG-29K 240 max 3') for k in (8, 9, 10)]}, tune); out = []
    for t, funds, *w in rows:
        w = w[0] if w else {}; left = w['left'] if isinstance(w.get('left'), tuple) else (w.get('left', 3),) * 3; lim = lambda i: {'unit_limits': {'MiG-29K': f"{3 - left[i]} of 3 used, {left[i]} left"}} if 'left' in w else {}
        st = {'v': 2, 'build': 626, 't': t, 'bots': [bot(k, f, **lim(i), **({'refund_coming': 900} if w.get('back') else {}), **(UP(**{**({'SEAD': 1} if w.get('up') else {}), **({'strike': 1} if w.get('strike') and not i else {})}) if w.get('up') or w.get('strike') else {})) for i, (k, f) in enumerate(zip((8, 9, 10), funds))], **({'long_range_sams': [{}]} if w.get('sam') else {})}
        ans = {'buy': [{'bot': 8, 'unit': 'MiG-29K', 'count': 1, 'group': 'A'}] if w.get('his') else [], 'tune': dict(same), 'no_planes': bool(w.get('no'))}; g.told(st, tune); g.step(st, ans, tune); f = sum(q['count'] for q in ans['buy'] if q.get('flight')); out += [(t, f)] if f else []
    return out
one, full2 = (240, 0, 0), (480, 480, 0); H = {'his': 1}
ok('said again at 675, too little at 720: over, the money at 735 brings nothing', course([(600, one, H), (645, one), (675, one, H), (720, one), (735, full2), (750, full2), (900, full2)]) == [])
ok('   a new order at 735 waits its own 120 s', course([(600, one, H), (675, one, H), (720, one), (735, full2, H), (750, full2), (800, full2), (854, full2), (855, full2)]) == [(855, 4)])
for what, at in (('at the end of the wait', 720), ('in the middle', 660)): ok(f'no planes while none are left, {what}: the group does not fly when they come back', course([(600, full2, H), (645, full2), (at, full2, {'left': 0, 'no': 1}), (at + 15, full2), (at + 60, full2), (at + 130, full2)]) == [])
ok('   none left, he says nothing: the clock runs on', course([(600, full2, H), (645, full2), (690, full2, {'left': 0}), (720, full2)]) == [(720, 4)]); ok('   none left at the end of the 120 s: over', course([(600, full2, H), (645, full2), (720, full2, {'left': 0}), (735, full2), (900, full2)]) == [])
ok('an order while a SAM group is past its wait lives on without the SAM, and the clock has run since 600', course([(600, one, {'sam': 1}), (700, one, {'sam': 1}), (730, one, {'sam': 1, 'his': 1}), (745, one), (760, full2), (850, full2)]) == [(760, 4)])
# TARS #921, Virgil V986: with fewer than two planes left the clock and the order go the same way, and a strike plane counts as "followed" only when it is a new one
ok('his later order keeps its own end when the group is over while none are left: with the money only after it, nothing', course([(600, one, {'sam': 1}), (675, one, {'sam': 1, 'his': 1}), (720, one, {'left': 0}), (735, one), (795, one), (810, full2), (855, full2)]) == [])
ok('   the money in time: it flies at once, the clock has run since 600', course([(600, one, {'sam': 1}), (610, one, {'sam': 1, 'his': 1}), (705, one), (720, one, {'left': 0}), (725, full2)]) == [(725, 4)]); ok('   a SAM alone does not lose its clock either', course([(600, one, {'sam': 1}), (705, one, {'sam': 1}), (720, one, {'sam': 1, 'left': 0}), (735, full2, {'sam': 1})]) == [(735, 4)])
rich = (1200,) * 3; stock = lambda a, m: course([(600, rich, {'left': 2, **a}), (615, (300,) * 3, {'up': 1, **m}), (645, rich, {'back': 1}), (699, rich), (700, rich), (839, rich), (840, rich)])
ok('a new strike plane while none are left: 100 s', stock({}, {'left': 0, 'strike': 1}) == [(600, 6), (700, 6)]); ok('   none: 240 s', stock({}, {'left': 0}) == [(600, 6), (840, 6)]); ok('   one that was up before the group is not a new one', stock({'strike': 1}, {'strike': 1}) == [(600, 6), (840, 6)])
wrong = cases = 0      # his grid: a SAM at 600, his order while it stands, 0, 1 or 2 planes left about 720, the money 15 and 120 s after the order's own end
for at in (601, 610, 620, 645, 675, 705, 719):
    for left in (0, 1, 2):
        for low in (719, 720, 721):
            for edge in (-1, 0, 1):
                for no in (0, 1):
                    for sam in (0, 1):
                        end = at + 120 + edge; M = {'sam': sam}
                        if end <= low: continue
                        want = ([(end + 120, 4)] if sam else []) if no else [(end + 15, 4)] if sam or edge < 0 else []; cases += 1
                        wrong += course([(600, one, {'sam': 1}), (at, one, {'sam': 1, 'his': 1}), (low, one, {**M, 'left': (left, 0, 0), 'no': no}), (end, one, M), (end + 15, full2, M), (end + 120, full2, M)]) != want
ok(f'the order has its own end, whatever was left about 720 ({wrong} of {cases} wrong)', wrong == 0 and cases > 600)
import itertools, random
rnd = random.Random(915); worse = 0
for _ in range(20000):
    g = sead.Groups(); bs = []; k = rnd.choice((2, 3))
    for b in (8, 9, 10)[:rnd.choice((1, 2, 3))]: l = sorted(rnd.choice((180, 230, 285, 350)) for _ in range(rnd.randint(0, 4))); g.decks[b] = [{'name': f'P{b}{j}', 'price': p, 'missiles': 4} for j, p in enumerate(l)]; g.caps[b] = {f'P{b}{j}': 1 for j in range(len(l))}; bs.append(bot(b, rnd.choice((0, 200, 330, 515, 615, 870, 1300))))
    sh = {b['bot']: [p for _, p in g.shelf(b)] for b in bs}; m = {b['bot']: b['plane_fund'] for b in bs}; can = lambda b, off: max(j for j in range(len(sh[b]) + 1) if j == 0 or sum(sh[b][:j]) + off <= m[b]); want = sum(min(k, len(l)) for l in sh.values())
    best = max((min(want, sum(can(b, 330 if b == i else 0) for b in sh)) for i in sh if sh[i] and sh[i][0] + 330 <= m[i]), default=None); got = g.shares(bs, bs, k, True)[0]; worse += (None if got is None else sum(map(len, got.values()))) != best
ok(f'20,000 teams: never fewer than the team can buy behind the strike plane ({worse})', worse == 0)
# Virgil V1042: the floor stays shut while a group waits, 120 s at most; the four times of 1 January 2027 by their seconds, purses in the prices of this test (one SEAD plane 240, three of it; two a bot at 10:00)
R1 = {**R, 'sead_floor_waits': 1}; R0 = {k: v for k, v in R.items() if k != 'sead_floor_waits'}
def floor(rows, tune=R1):      # rows: (t, purses, {sam, up, strike}); back: [(t, is the brake off for all, planes started, seconds held)]
    g = sead.Groups(); g.ready({'v': 2, 'build': 626, 't': 0, 'bots': [bot(k, 0, sead_planes=P[:1], deck='SEAD = MiG-29K 240 max 9') for k in (8, 9, 10)]}, tune); out = []
    for t, funds, *w in rows:
        w = w[0] if w else {}; st = {'v': 2, 'build': 626, 't': t, 'bots': [bot(k, f, **(UP(**{q: 1 for q in ('SEAD', 'strike') if w.get(q)}) if not i else {})) for i, (k, f) in enumerate(zip((8, 9, 10), funds))], **({'long_range_sams': [{}]} if w.get('sam') else {})}
        ans = {'buy': [], 'tune': dict(same)}; r = g.step(st, ans, tune) or {}; out.append((t, ans['tune']['strike_every'] != 3600, sum(q['count'] for q in ans['buy'] if q.get('flight')), r.get('floor_held')))
    return out
low, lots, sm = (700, 480, 200), (900, 500, 500), {'sam': 1}; old = {**R1, 'sead_per_bot': 0}
ok('d6f746f1 908 s: waits since 841, the floor stays shut, and the group flies when the money is there', floor([(601, (0,) * 3), (841, low), (893, low), (908, low), (924, low), (939, lots)]) == [(601, False, 0, None), (841, False, 0, None), (893, False, 0, None), (908, False, 0, 307), (924, False, 0, 323), (939, True, 6, None)])
up = {**sm, 'SEAD': 1}; r_ = floor([(604, (0,) * 3, up), (808, low, up), (818, low, sm), (903, low, sm), (908, low, sm), (937, low, sm), (938, low, sm), (953, (220, 0, 200), up)])
ok('6e45aaed 908 s: the same with a SAM known, 90 s into the wait; at 120 s what is covered flies and the floor opens with it', r_ == [(604, False, 0, None), (808, False, 0, None), (818, False, 0, None), (903, False, 0, None), (908, False, 0, 304), (937, False, 0, 333), (938, True, 4, None), (953, True, 0, None)])
r_ = floor([(600, (0,) * 3, up), (1051, low, up), (1101, low, up), (1111, low, sm), (1215, lots, sm)]); ok('14d6e255 1,111 s: open while a SEAD plane is up, shut when a group begins to wait, open with the group', r_ == [(600, False, 0, None), (1051, True, 0, None), (1101, True, 0, None), (1111, False, 0, 511), (1215, True, 6, None)])
r_ = floor([(1127, (0,) * 3, {**up, 'strike': 1}), (1488, low, up), (1535, low, sm), (1544, low, sm), (1559, low, up)]); ok('14d6e255 1,544 s: the same later in the match', r_ == [(1127, False, 0, None), (1488, True, 0, None), (1535, False, 0, 408), (1544, False, 0, 417), (1559, True, 0, None)])
r_ = floor([(600, (0,) * 3, up), (890, (230, 0, 0), up), *[(900 + 10 * k, (230, 0, 0), sm) for k in range(16)]]); ok('too little for two planes, a SAM known for good: held 120 s, then open and open it stays', [x[1] for x in r_] == [False, False] + [False] * 12 + [True] * 4)
ok('without sead_per_bot nothing changes: open at 300 s', [x[1] for x in floor([(601, (0,) * 3, sm), (900, (230, 0, 0), sm), (901, (230, 0, 0), sm)], old)] == [False, False, True]); ok('   and with strike_gap_max 0 there is no floor to hold', all(x[1] is False and x[3] is None for x in floor([(601, (0,) * 3), (841, low), (908, low)], {**R1, 'strike_gap_max': 0})))
for q_, v_ in (('absent', R0), ('0', {**R0, 'sead_floor_waits': 0})): r_ = floor([(601, (0,) * 3), (841, low), (893, low), (908, low), (924, low)], v_); ok(f'sead_floor_waits {q_}: the floor opens at 908 s while the group waits, as until 1 January 19:03, and nothing is written of a hold', [x[1] for x in r_] == [False, False, False, True, True] and all(x[3] is None for x in r_))
ok('sead_floor_waits is known and off when nobody sends it', sead.NAMES['sead_floor_waits'] == 0)
# Virgil V1047: build 632 on is led as 626, with sead_per_bot only
L = lambda b, **a: sead.leads({'build': b, **{k: v for k, v in a.items() if k == 'words'}}, {**R, **{k: v for k, v in a.items() if k != 'words'}})
ok('led: the public three, and from 632 on', [b for b in (609, 611, 615, 616, 620, 626, 630, 631, 632, 633, 700) if L(b)] == [615, 626, 631, 632, 633, 700]); ok('   without sead_per_bot only the public three', [b for b in (615, 626, 631, 632, 700) if L(b, sead_per_bot=0)] == [615, 626, 631]); ok('   without sead_two_at 632 is left alone', not L(632, sead_two_at=0))
ok('   a game that says it does it for each player is left alone, a public one never says so', not L(640, words=['x', 'sead_per_bot']) and L(640, words=['x']) and L(626, words=['sead_per_bot'])); ok('   no number, odd numbers', not any(L(b) for b in (None, '632', 632.0, True)))
def both(build):
    g = sead.Groups(); g.ready({'v': 2, 'build': build, 't': 0, 'bots': [bot(k, 0, sead_planes=P, deck='SEAD = MiG-29K 240 max 9 | x') for k in (8, 9, 10)]}, R); o = []
    for t, f in ((590, 500), (600, 500), (620, 300), (700, 900), (1510, 900)): a = {'buy': [], 'tune': dict(same)}; st = {'v': 2, 'build': build, 't': t, 'bots': [bot(k, f) for k in (8, 9, 10)], 'long_range_sams': [{}]}; r = g.step(st, a, R); o.append((a, r))
    return o
ok('   632 gets what 626 gets: six at 10:00, nine at 25:00', both(632) == both(626) and [sum(q['count'] for q in a['buy'] if q.get('flight')) for a, r in both(632)] == [0, 6, 0, 6, 9])
print(f'sead_test: {n - bad} of {n} passed'); raise SystemExit(bad > 0)
