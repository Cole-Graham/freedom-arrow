"""The unit limits on the server (limits.py; Virgil V394, TARS #862). bridge_test.py runs it. The count was also played against the real purchase code of gameplay/1.0.0 (AiBuy.cs in tools/ai-sim, 240 made-up matches); here a small model of the game's list stands for it"""
import copy, json, os, random, re, sys, tempfile
import limits as L
bad = 0
def check(what, ok):
    global bad; bad += not ok
    if not ok: print('FAIL', what)
T = json.load(open(L.FILE)); check('the table of the public 1.0.0 is there, none of a build that counts itself', '609' in T and not any(int(b) == 611 or int(b) > 612 for b in T))
def st(t, requests=(), build=609, specs=(21, 18), **bot): return dict(v=2, build=build, t=t, phase='deployment' if t < 0 else 'battle', bots=[dict(bot=8, specs=list(specs), money=500, requests=list(requests)) | bot])
# 1 every unit of the table: its purchase line, alone and in a ride, is that unit's and no other's; its limit is found, in the deck text too
for b in T:
    m = L.Limits(); m.tab = L.table(int(b)); names = [r['name'] for r in m.tab.values()]; check(f'{b}: no two units fall together', len(m.tab) == len(T[b])); wrong = []; some = random.Random(1).sample(names, 12)
    for n in names:
        r = m.tab[L.plain(n)]; spec = next(iter(r['specs'])); bot = dict(bot=8, specs=[int(spec)])
        for line, k in [(f'1 {n} bought for A', 1), (f'12 {n}  bought for D', 12)] + [(f'3 {n} in {ride} bought for B', 3) for ride in some]:
            if m.bought(line) != (L.plain(n), k): wrong.append((line, m.bought(line)))
        if m.limit(bot, L.plain(n)) != (None if r.get('plane') else r['specs'][spec]): wrong.append((n, 'limit'))
        if m.meant(bot, n.upper()) != [L.plain(n)]: wrong.append((n, 'asked for'))
        text = m.deck(bot | dict(deck=f'Armor: heavy tank = {n} 145 (6 men), Other thing 20 | x = {n} Plus 90; rides for squads (price/seats): {n} 35/8')); want = '' if r.get('plane') else f" max {r['specs'][spec]}"
        if f'= {n} 145{want} (6 men)' not in text or not text.endswith(f'{n} 35/8'): wrong.append((n, text))
    check(f'{b}: all {len(names)} units {wrong[:3]} ({len(wrong)})', not wrong)
check('two limits: the first of the two specs counts', (lambda m: (setattr(m, 'tab', {'x': dict(name='X', specs={'1': 2, '2': 5})}), m.limit(dict(specs=[2, 1]), 'x'), m.limit(dict(specs=[1, 2]), 'x'), m.limit(dict(specs=[3]), 'x'))[1:])(L.Limits()) == (5, 2, None))
# 2 the count: a model of the game's list. Lines come with the time, each stands 45 s, stamps come in with the answer; few names, so equal lines stand side by side all the time
def play(seed, gaps, stamps=True):
    r = random.Random(seed); m = L.Limits(); lines, true, t, alike = [], 0, 0.0, 0; m.see(st(-20)); names = ['PLA ZTZ-100', 'PLA AT Troopers']; true = {}
    while t < 1500:
        shown = [x for a, x in lines if t - a < 45]; alike += len(shown) - len(set(shown)); s = st(int(t), shown); keep = copy.deepcopy(s); seen = m.see(s)
        if m.off or s != keep or '~' in json.dumps(seen['bots']): return 'broken ' + m.off, m
        yield_ = {k: v for k, v in m.used.get(8, {}).items()}
        if gaps <= 22 and stamps and yield_ != {L.plain(k): v for k, v in true.items()} or any(v > {L.plain(k): x for k, x in true.items()}.get(k, 0) for k, v in yield_.items()): return f't={int(t)} counted {yield_}, bought {true}', m
        ans = dict(buy=[dict(bot=8, unit='nothing', count=1)]); m.cut(s, ans); end = t + r.uniform(4, gaps); at = t + r.uniform(1, 3)
        if stamps: lines += [(at, f"flight of {q['unit']}: no SEAD plane of that name in the deck") for q in ans['buy'] if '~' in q['unit']]
        for _ in range(r.choice([0, 0, 1, 2, 4])): n = r.choice(names); k = r.choice([1, 1, 2]); a = r.uniform(t, end); lines.append((a, f'{k} {n}{r.choice(["", " in PLA VN-3"])} bought for A')); true[n] = true.get(n, 0) + k
        lines.sort(key=lambda x: x[0]); t = end
    return '', m
out = [play(s, 16)[0] for s in range(150)] + [play(1000 + s, 22)[0] for s in range(150)]; check(f'300 matches, questions up to 22 s apart (the game asks every 16 s at the latest): each purchase once, never twice, never two as one {[x for x in out if x][:2]} ({sum(map(bool, out))})', not any(out))
out = [play(2000 + s, [44, 100][s % 2])[0] for s in range(300)] + [play(3000 + s, 16, False)[0] for s in range(100)]; check(f'400 matches with longer pauses or without stamps: never more than was bought {[x for x in out if x][:2]}', not any(out)); _m = [play(2000 + s, [44, 100][s % 2])[1] for s in range(20)]; check('and the record says that there were pauses', sum(m.record()['gaps'] for m in _m) > 0)
# 3 nothing stops a question
_d = tempfile.mkdtemp()
for what, text in dict(missing=None, empty='', half='{"609": {"PLA', a_list='[]', a_word='{"609": "x"}', no_specs='{"609": {"PLA ZTZ-100": {}}}', a_text='{"609": {"PLA ZTZ-100": {"specs": {"18": "2"}}}}', null='{"609": {"PLA ZTZ-100": null}}', zero='{"609": {"PLA ZTZ-100": {"specs": {"18": 0}}}}').items():
    p = os.path.join(_d, what)
    if text is not None: open(p, 'w').write(text)
    m = L.Limits(p); s = st(-20); a = dict(buy=[dict(bot=8, unit='PLA ZTZ-100', count=9)]); b = copy.deepcopy(a); check(f'table {what}: off with the reason, the question and the answer as they came', m.see(s) is s and m.cut(s, a) == [] and a == b and m.off and m.record() == {'off': m.off})
for what, s in {'a build without a table': st(-20, build=611), 'no build': {k: v for k, v in st(-20).items() if k != 'build'}, 'a match that was running already': st(300), 'a build that is no number': st(-20, build='609')}.items(): m = L.Limits(); check(f'{what}: off', m.see(s) is s and bool(m.off))
def later(*states):
    m = L.Limits(); m.see(st(-20))
    for s in states: m.see(s)
    return m
_b = '1 PLA ZTZ-100 bought for A'; check('the clock goes back: off', bool(later(st(30), st(20)).off)); check('without a stamp, lines in another order: counted as new ones at most once', not (m := later(st(20), st(30, [_b, '1 PLA AT Troopers bought for A']), st(35, ['1 PLA AT Troopers bought for A', _b]))).off and m.used[8] == {'pla ztz-100': 2, 'pla at troopers': 1}); check('lines behind a stamp that change: off', bool(later(st(30, ['flight of ~1~: no', _b]), st(35, ['flight of ~1~: no', '1 PLA AT Troopers bought for A'])).off)); check('the same state twice counts once', later(st(30, [_b]), st(30, [_b])).used[8] == {'pla ztz-100': 1})
m = later(st(30, [_b])); check('odd rows of a state: no fault gets out', all(isinstance(x, dict) for x in (m.see(st(31, [5, None, _b])), m.see(dict(v=2, t=33)), m.see(dict(v=2, t=34, bots=None)), m.see(dict(v=2, t=35, bots=[{}])))) and bool(m.off)); m = later(st(30)); a = dict(buy=[5]); check('odd rows of an answer: it stays', m.cut(st(30), a) == [] and a == dict(buy=[5]) and bool(m.off))
# his_buys_always: a list stands there until it is bought, and an answer with only a stamp for a bot would wipe it (Virgil V399). The limits step aside for the match, from the first word of it on: by the state, or by the numbers of the same answer
m = L.Limits(); s = st(-20) | dict(words=['buy_always', 'go']); a = dict(buy=[dict(bot=8, unit='PLA ZTZ-100', count=9)]); b = copy.deepcopy(a); check('his_buys_always in the state: off, all as it came', m.see(s) is s and m.cut(s, a) == [] and a == b and 'his_buys_always' in m.record()['off'])
for k in ('his_buys_always', 'his_buys_always@8'):
    m = later(s := st(30)); a = dict(buy=[dict(bot=8, unit='PLA ZTZ-100', count=9)], tune={k: 1}); b = copy.deepcopy(a); check(f'{k} in the numbers of this answer: off before the first stamp', m.cut(s, a) == [] and a == b and 'his_buys_always' in m.off)
m = later(s := st(30)); a = dict(buy=[dict(bot=8, unit='PLA AT Troopers', count=1)], tune={'his_buys_always': 0, 'known_factor': 2}); m.cut(s, a); check('at 0 it is not on', not m.off and len(a['buy']) == 2); m = later(st(30)); m.see(st(41) | dict(words=['go'])); check('other words: nothing', not m.off); m.see(st(52) | dict(words=['go', 'buy_always'])); check('in the middle of a match: off from there on', bool(m.off))
# 4 his answer
def ask(m, s, *q): a = dict(buy=[dict(bot=8, unit=u, count=n, group=g) for u, n, g in q]); g = m.cut(s, a); return [(x['unit'], x['count']) for x in a['buy'] if '~' not in x['unit']], [x for x in a['buy'] if '~' in x['unit']], g
m = later(s := st(30, [_b])); check('one of two bought: one more, not three; others stay', ask(m, s, ('PLA ZTZ-100', 3, 'A'), ('PLA AT Troopers', 2, 'A'), ('PLA J-31', 5, 'A'))[0] == [('PLA ZTZ-100', 1), ('PLA AT Troopers', 2), ('PLA J-31', 5)]); check('he is told with the next state, once', 'PLA ZTZ-100: only 1 left of 2, not 3' in m.see(st(31, [_b]))['bots'][0]['requests'] and 'PLA ZTZ-100: only 1 left of 2, not 3' not in m.see(st(32, [_b]))['bots'][0]['requests'])
m = later(s := st(30, [_b, _b])); q, mark, g = ask(m, s, ('PLA ZTZ-100', 1, 'A')); check('none left: the line goes, a stamp comes', q == [] and g == [dict(bot=8, unit='PLA ZTZ-100', asked=1, left=0, limit=2)] and m.see(st(31, [_b, _b]))['bots'][0]['unit_limits'] == {'PLA ZTZ-100': '2 of 2 used, NONE LEFT'})
m = later(s := st(30)); q, mark, g = ask(m, s, ('PLA AT Troopers', 1, 'A'), ('PLA ZTZ-100', 1, 'A'), ('PLA PGZ-95', 1, 'A'), ('PLA HQ-7B', 1, 'A')); check(f'the stamp is one line, before his three', len(q) == 3 and len(mark) == 1 and mark[0]['flight'] is True and mark[0]['bot'] == 8); check('no two stamps are the same', mark[0]['unit'] != ask(m, s, ('PLA HQ-7B', 1, 'A'))[1][0]['unit'])
m = later(); check('no stamp in the deployment phase', ask(m, st(-20), ('PLA AT Troopers', 1, 'A'))[1] == []); m = later(s := st(30)); check('nothing asked for, no stamp', ask(m, s) == ([], [], []))
m = later(); ask(m, st(-20), ('PLA ZTZ-100', 1, 'B')); m.see(s := st(60, still_to_buy=['1 PLA ZTZ-100 for B'])); check('what still stands on the opening list for another group counts', not m.off and ask(m, s, ('PLA ZTZ-100', 2, 'A'))[0] == [('PLA ZTZ-100', 1)]); m = later(s := st(100, still_to_buy=['2 PLA ZTZ-100 for B'])); check('a later line for another group does not: this answer replaces it (TARS #862 E)', ask(m, s, ('PLA ZTZ-100', 2, 'A'))[0] == [('PLA ZTZ-100', 2)]); m = later(s := st(60, still_to_buy=['2 PLA ZTZ-100 for A'])); check('the same line again does not', ask(m, s, ('PLA ZTZ-100', 2, 'A'))[0] == [('PLA ZTZ-100', 2)])
m = later(s := st(30, [_b, _b])); q = ask(m, s, ('ZTZ', 1, 'A'))[0]; check(f'a short name that fits several: one that has some left, by its full name {q}', len(q) == 1 and q[0][0] != 'ZTZ' and 'ZTZ' in q[0][0] and q[0][0] != 'PLA ZTZ-100')
x = later(st(30)).see(st(41, ['flight of ~1~: no SEAD plane of that name in the deck', _b], still_to_buy=['1 ~2~ for A', '1 PLA HQ-7B for A'])); check('he never reads a stamp', x['bots'][0]['requests'] == [_b] and x['bots'][0]['still_to_buy'] == ['1 PLA HQ-7B for A'])
# Reusing a completed opening line does not make a later order permanent.
u = 'PLA Mengshi Recon'
m = later()
ask(m, st(-20), (u, 1, 'A'))
m.see(st(60, still_to_buy=[f'1 {u} for A']))
paid = f'1 {u} bought for A'
m.see(st(75, [paid]))
m.see(s := st(90, [paid]))
ask(m, s, (u, 3, 'A'))
m.see(s := st(102, [paid] * 3, still_to_buy=[f'1 {u} for A']))
check('completed opener then redirected battle order', not m.off and ask(m, s, (u, 1, 'B'))[0] == [(u, 1)])
if __name__ == '__main__': print(f"limits-test: {'FAILED ' + str(bad) if bad else 'passed'}"); sys.exit(bool(bad))
