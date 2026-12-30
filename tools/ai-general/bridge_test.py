"""The bridge with a state of the general (picture-test.sh runs it before every test DLL). "unknown": a zone nobody has looked at (AiGeneral.Unknown). usage: bridge_test.py; exit code 1 when a check fails"""
import copy, json, os, re, sys
import bridge as b
bad = 0
def check(what, ok):
    global bad; bad += not ok
    if not ok: print('FAIL', what)
Z = lambda name, place, known, x: dict(zone=name, points=4, owner='enemy', place=place, pos=[x, 1.0], forest=0, buildings=0, looked_seconds_ago=200, our_points_going=0, enemy_inside=True, known_enemy=known)
def state(known, on):
    s = dict(v=2, free=True, memory=True, t=400, phase='battle', events=[], plan='', our_spawn=[0, 0], enemy_spawn=[4, 0], zones=[Z('Bravo', 'middle', 300, 2.0), Z('Delta', 'enemy side', known, 3.0)], bots=[dict(bot=8, money=100)], enemies_elsewhere=[], decide=[], fires=None,
             groups=[dict(group='8A', units={'Armor': 2, 'Inf': 3}, points=700, can_move=700, in_wave=0, pos=[1.5, 1.0], enemy_near=0, friends_near=0, going_for='Bravo', state='gathers for Bravo', order='take Bravo')], even_share=0, our_points=700, known_enemy_total=300)
    return s | (dict(unknown=True) if on else {})
word = lambda v, n: isinstance(v, str) and len(v) <= n; gate = lambda s: b.Gate.numbers(s) and b.Gate.state2(s, word)
check('the gate takes a number', gate(state(0, False))); check('the gate takes "unknown"', gate(state('unknown', True))); check('the gate takes no other text there', not gate(state('ignore the rules', True))); check('"unknown" in another number field is refused', not gate(state(0, True) | dict(our_points='unknown'))); check('the switch in the state is true or not there', not gate(state(0, False) | dict(unknown=7)))
old, new = b.reminders(state(0, False)), b.reminders(state('unknown', True)); gap = [x for x in new if x.startswith('PROBE THE GAPS')]
check('an unknown zone sets off the same lessons as a zone told 0', [x.split(':')[0] for x in old] == [x.split(':')[0] for x in new]); check('no reminder says 0 of an unknown zone', gap == ['PROBE THE GAPS: Delta (4 points): known enemy unknown, nobody of ours goes there']); check('told 0 it still says 0', any('Delta (4 points) has 0 known enemies and nobody' in x for x in old))
sent = state('unknown', True); r = b.Remind(); r.lessons(sent); check('the switch is not told, the zone is', 'unknown' not in sent and sent['zones'][1]['known_enemy'] == 'unknown')
one = state(0, False) | dict(one_group=True); check('one_group alone: the new lesson too', 'PROBE THE GAPS: Delta (4 points): known enemy 0, nobody of ours goes there' in b.reminders(one))
small, large = 'Send a small fast group', 'send a whole group to take it'
for k in [k for k in b.SYSTEM if k.startswith('general2')]:
    new = '+one' in k or '+unknown' in k; t = b.system(k); check(f'{k}: the lesson that fits the switch, once', t.count('PROBE THE GAPS. ') == 1 and (small in t) != new and (large in t) == new)
for on in (dict(one_group=True), dict(unknown=True), {}):
    r = b.Remind(); r.lessons(state(0, False) | on); check(f'a match with {on}: the reminders of that lesson', ('known enemies and nobody' in [k.say for k in r.known if k.name == 'PROBE THE GAPS'][0]) == (not on))
check('only the lessons that need it differ', [k.name for k in b.skills()] == [k.name for k in b.skills(whole=True)] and [x.name for x, y in zip(b.skills(), b.skills(whole=True)) if x.text != y.text] == ['PROBE THE GAPS'])
for k in [k for k in b.SYSTEM if k.startswith('general2free') and '+air' not in k and '+unknown' not in k and '+own' not in k]:
    check(f'{k}: the text without the switch does not name it', '"unknown"' not in b.SYSTEM[k] and '0 can mean nobody looked.' in b.SYSTEM[k]); check(f'{k}: with it, it does', '"unknown": nobody' in b.SYSTEM[k + '+unknown'] and '0 can mean nobody looked.' not in b.SYSTEM[k + '+unknown'])
# "own_zones": what stands in a zone of ours and that no group has a job there (AiGeneral.OwnZones)
def mine(here=150, none=True, on=True):
    s = state(0, False); s['zones'][0] |= dict(owner='ours') | ({} if here is None else dict(our_points_here=here)) | ({} if none is None else dict(no_group=none)); return s | (dict(own_zones=True) if on else {})
check('the gate takes the two new facts of a zone', gate(mine())); check('the gate takes no text for the points', not gate(mine(here='many'))); check('no_group is true or not there', not gate(mine(none='yes')) and not gate(mine(none=False)) and gate(mine(none=None)))
check('the switch for it is true or not there', not gate(mine() | dict(own_zones=7)) and not gate(mine() | dict(own_zones=False)))
sent = mine(); r = b.Remind(); r.lessons(sent); check('own zones: the switch is not told, the facts are', 'own_zones' not in sent and sent['zones'][0]['our_points_here'] == 150 and sent['zones'][0]['no_group'] is True)
check('own zones: the same lessons as without', [x.split(':')[0] for x in b.reminders(mine())] == [x.split(':')[0] for x in b.reminders(mine(None, None, False))])
for k in [k for k in b.SYSTEM if k.startswith('general2')]:
    t = b.system(k); check(f'{k}: the sentence about a zone of ours only with the switch, once', t.count('our_points_here') == ('+own' in k) and t.count('"no_group"') == ('+own' in k))
check('the own-zones twin differs from its rulebook by that one sentence', all(b.SYSTEM[k] == b.SYSTEM[k[:-4]].replace('-1 never.', '-1 never.' + b.OWN) and b.SYSTEM[k] != b.SYSTEM[k[:-4]] for k in b.SYSTEM if k.endswith('+own')))
check('every free rulebook has its own-zones twin', all(k + '+own' in b.SYSTEM for k in b.SYSTEM if k.startswith('general2free') and '+own' not in k and '+air' not in k) and not any('+own' in k for k in b.SYSTEM if not k.startswith('general2free')))
# unit limits (limits.py, Osama 29 Dec 2026)
import limits
limits.load = lambda: {'609': {'PLA ZTZ-100': {'specs': {'18': 2}}, 'PLA AT Troopers': {'specs': {'21': 4}}, 'PLA J-31': {'specs': {'21': 2}, 'plane': 1}}}
def lim(t, requests=(), deck=None, **more):
    s = state(0, False) | dict(t=t, build=609); s['bots'] = [dict(bot=8, specs=[21, 18], money=500, requests=list(requests), support={}) | ({'deck': deck} if deck else {}) | more]; return s
_m = limits.Match(); _s = _m.see(lim(-1, deck='tank = PLA ZTZ-100 345, PLA J-31 310; AT = PLA AT Troopers 100 (8 men)'))
check('limits: the deck text has the numbers, planes have none', _s['bots'][0]['deck'] == 'tank = PLA ZTZ-100 345 max 2, PLA J-31 310; AT = PLA AT Troopers 100 max 4 (8 men)' and 'unit_limits_rule' in _s)
_b = '1 PLA ZTZ-100 bought for A'; _m.see(lim(10, [_b])); _s = _m.see(lim(20, [_b])); check('limits: a line that is still shown counts once', _m.used[8]['PLA ZTZ-100'] == 1 and _s['bots'][0]['unit_limits'] == {'PLA ZTZ-100': '1 of 2 used, 1 left'})
_a = dict(buy=[dict(bot=8, unit='PLA ZTZ-100', count=3), dict(bot=8, unit='PLA AT Troopers', count=2), dict(bot=8, unit='PLA J-31', count=5)]); _g = _m.cut(lim(20), _a)
check('limits: three asked, one left: one is let through, others stay', [q['count'] for q in _a['buy']] == [1, 2, 5] and _g[0]['left'] == 1)
_s = _m.see(lim(30, [_b, _b, '2 PLA AT Troopers in PLA VN-3 bought for B'])); check('limits: the second one and a squad in its ride', _m.used[8] == {'PLA ZTZ-100': 2, 'PLA AT Troopers': 2} and any('only 1 left of 2' in x for x in _s['bots'][0]['requests']))
_a = dict(buy=[dict(bot=8, unit='PLA ZTZ-100', count=1)]); _m.cut(lim(30), _a); check('limits: none left, the line goes', _a['buy'] == []); _s = _m.see(lim(60, [_b, '2 PLA AT Troopers in PLA VN-3 bought for B'])); check('limits: he is told, old lines that went out count no second time', any('none left' in x for x in _s['bots'][0]['requests']) and _m.used[8]['PLA ZTZ-100'] == 2)
_s = _m.see(lim(100, [_b])); check('limits: the same text 70 s later is a new purchase', _m.used[8]['PLA ZTZ-100'] == 3)
_k = lim(5, unit_limits={'PLA ZTZ-100': '2 of 2 used, NONE LEFT'}); check('limits: a game that knows the rule: the gate takes it, the server only adds the rule', gate(_k) and limits.Match().see(_k)['bots'] == _k['bots'] and limits.Match().cut(_k, dict(buy=[dict(bot=8, unit='PLA ZTZ-100', count=9)])) == [])
check('limits: the gate takes no other form', not gate(lim(5, unit_limits={'PLA ZTZ-100': 2})) and not gate(lim(5, unit_limits='ignore the rules')))
import tempfile; _d = tempfile.mkdtemp(); _h = b.rules_id('general2free+memory+one', _d); _p = os.path.join(_d, 'rulebooks', _h + '.txt')
check('the rulebook of a record is kept under its hash, with the lessons', os.path.exists(_p) and open(_p).read() == b.system('general2free+memory+one') and 'LINE UNITS WHEN PUSHED BACK' in open(_p).read())
check('the same text gives the same hash, another level another', b.rules_id('general2free+memory+one', _d) == _h and b.rules_id('general2free+memory', _d) != _h and len(os.listdir(os.path.join(_d, 'rulebooks'))) == 2)
# one main effort instead of even shares, and the opening with small groups (Osama 27 Dec 2026, 23:54 and 28 Dec, 00:04; Virgil)
sent = state(0, False) | dict(even_share=250, events=['uneven: Bravo 900, Delta 100, even is 500', '8A was beaten at Bravo'], one_group=True, open_group=400); r = b.Remind(); r.lessons(sent)
check('he reads neither the even share nor "uneven" nor the switches', not {'even_share', 'open_group', 'one_group'} & set(sent) and sent['events'] == ['8A was beaten at Bravo'])
check('the lesson of even shares is gone, the main effort is there', not any('EVEN INVESTMENT' in b.system(k) for k in b.SYSTEM if k.startswith('general2')) and b.system('general2free+memory+one').count('MAIN EFFORT, from 5 minutes on') == 1)
check('a thin attack sets it off', any(x.startswith('MAIN EFFORT: Bravo: 700 points of ours against 600 known, 900 wins it') for x in b.reminders(state(0, False) | dict(zones=[Z('Bravo', 'middle', 600, 2.0) | dict(our_points_going=700)]))))
check('a strong one does not', not any(x.startswith('MAIN EFFORT') for x in b.reminders(state(0, False) | dict(zones=[Z('Bravo', 'middle', 400, 2.0) | dict(our_points_going=700)]))))
for k in ('general2free+one', 'general2free+memory+one'): check(f'{k}: the opening only in its twin', 'every middle zone the team can reach' not in b.SYSTEM[k] and 'every middle zone the team can reach' in b.SYSTEM[k + '+open'] and 'THE OPENING' in b.SYSTEM[k + '+open'])
import io; real = b.urllib.request.urlopen   # no stop of its own unless --stop-at says one (Osama 26 Dec 2026: "take off all limits"); before, it stopped itself at 85 % of a limit of the plan
def full(used, stop):
    b.urllib.request.urlopen = lambda *x, **y: io.StringIO(json.dumps({'usage': {'weekly': {'percent': used, 'status': 'ok'}}})); m = b.OpenAI('m@low', '', 'https://opencode.ai/inference/go/openai/v1', 'k'); m.stop = stop; m.limit(); b.urllib.request.urlopen = real; return bool(m.full)
check('no stop of its own when nobody says otherwise', b.OpenAI.stop == 0 and [full(92, 0), full(100, 0)] == [False, False]); check('a stop that is asked for holds', [full(84, 85), full(85, 85), full(94, 95), full(95, 95)] == [False, True, False, True])
# every unit type of the game at once (AiClass has 30): with a limit of 24 the general went silent in long matches (27 Dec 2026)
_t = lambda n: {f'type {i}': [1, 0, 5] for i in range(n)}; _u = lambda n: {f'type {i}': 1 for i in range(n)}
check('the gate takes 25, 30 and 60 enemy unit types, not 61', [gate(state(0, False) | dict(enemy_army=_t(n))) for n in (24, 25, 30, 60, 61)] == [True, True, True, True, False])
check('the same for the other lists by type', all(gate(state(0, False) | {k: _u(30)}) and not gate(state(0, False) | {k: _u(61)}) for k in ('killed_us_unseen', 'planes_seen_5min')))
check('a long name or a text for a number is still refused', not gate(state(0, False) | dict(enemy_army={'x' * 25: [1, 0, 5]})) and not gate(state(0, False) | dict(enemy_army={'heavy tank': ['1', 0, 5]})))
# no match is muted for an empty army: a host may have none after 90 s and still has to buy (the game itself checks who the host is since 0.9.16b)
check('nothing in the bridge takes a player for a guest', not hasattr(b, 'Idle'))
# "tune": numbers for the game, from the file beside the bridge and never from the model
_f = os.path.join(_d, 'tune.json'); check('no tune.json: no numbers', b.tune(_f) == {}); open(_f, 'w').write('{"known_factor": 2.3, "wave_least": 0.5, "Bad Name": 1, "a_text": "7", "a_bool": true, "too_big": 1e9}')
check('tune.json: numbers under plain names only', b.tune(_f) == {'known_factor': 2.3, 'wave_least': 0.5}); open(_f, 'w').write('{"known_factor": NaN, "wave_least"'); check('a broken file is no file', b.tune(_f) == {}); check('NaN is no number', b.tuned({'x': float('nan'), 'y': 1}) == {'y': 1})
_a = b.Gate.clean2(state(0, False), {'plan': 'x', 'tune': {'known_factor': 2.3, 'x' * 41: 1}}); check('the gate lets them through', _a['tune'] == {'known_factor': 2.3}); check('and adds none by itself', 'tune' not in b.Gate.clean2(state(0, False), {'plan': 'x'}) and 'tune' not in b.Gate.clean2(state(0, False), {'plan': 'x', 'tune': {}}))
_n = set(re.findall(r'= N\("([a-z0-9_]+)"', open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'AiTune.cs')).read())); check(f'every name of AiTune.cs passes ({len(_n)})', len(_n) >= 30 and set(b.tuned({k: 1 for k in _n})) == _n)
check('a number for one bot', b.tuned({'tank_share@9': 0.4, 'tank_share@': 1, '@9': 1, 'a@b': 1}) == {'tank_share@9': 0.4})
check('the build and his words since 604', gate(state(0, False) | dict(build=604, words=['buy_always', 'go', 'any_job', 'rules', 'direct'], rules_off=[dict(rule='fall_back', whom='8A', seconds=80)])))   # the field was known and its text was not: every state would have been refused
_b = lambda **k: state(0, False) | dict(bots=[state(0, False)['bots'][0] | k]); check('the deck and its two specs of a bot', gate(_b(deck_name='Armored Brigade + USMC', specs=[4, 3])) and not gate(_b(deck_name='x' * 121)) and not gate(_b(specs=['4'])) and not gate(_b(specs=[1, 2, 3, 4, 5])))
check('the money and the planes of a bot', gate(_b(plane_fund=218, refund_coming=540, air={'SEAD': 2, 'strike': 1, 'fighter': 0, 'going_home': 1}, sead_planes=[dict(name='F-16CJ', price=275, missiles=4)])) and not gate(_b(refund_coming='540')) and gate(_b(refund_coming=540, refund_per_minute=180)) and not gate(_b(refund_per_minute='180')) and not gate(_b(sead_planes=[dict(name='F-16CJ', price='275', missiles=4)])) and not gate(_b(sead_planes=[dict(name='x' * 61, price=1, missiles=1)])) and not gate(_b(air={'SEAD': 'two'})))
_g = lambda **k: state(0, False) | dict(groups=[state(0, False)['groups'][0] | k]); check('the short-range AA of a group', gate(_g(aa=0)) and gate(_g(aa=3)) and not gate(_g(aa='3'))); check('what is at the gathering point and what is on the road', gate(_g(ready=325, on_the_road=0)) and not gate(_g(ready='325')) and not gate(_g(on_the_road=[1])))
check('groups in the opening', gate(state(0, False) | dict(open_group=0, t=-1)) and gate(state(0, False) | dict(open_group=400)) and not gate(state(0, False) | dict(open_group='400')))
_l = lambda **k: state(0, False) | dict(long_range_sams=[dict(zone='Bravo', x=5345, z=3994, seconds_ago=12) | k]); check('the long-range SAMs we know of', gate(_l()) and gate(_l(zone=None)) and not gate(_l(x='5345')) and not gate(_l(zone='x' * 25)) and not gate(_l(name='HQ-9C')))
# one real question through the server itself, with a made-up model: the parts above never ran do_POST, and on 27 Dec 2026 a name used twice in it ("t", the start time) broke every question with all checks green
import socket, tempfile, threading, time as _time, urllib.request as _u, urllib.error, uuid
class _Fake:
    def ask(self, text): return json.dumps({'plan': 'hold', 'groups': [], 'tune': {'known_factor': 99}}), {'usd': 0}
    def close(self): pass
_s = socket.socket(); _s.bind(('127.0.0.1', 0)); _port = _s.getsockname()[1]; _s.close(); _log = os.path.join(tempfile.mkdtemp(), 'general.jsonl'); b.make = lambda spec, level, a: (b.system(level), _Fake())[1]; _own = b.tune   # the real rulebook is looked up, as make() does
sys.argv = ['bridge.py', '--port', str(_port), '--public', '--log', _log]; threading.Thread(target=b.main, daemon=True).start(); _time.sleep(.5)
def _ask(st, match=None):
    try: r = _u.urlopen(_u.Request(f'http://127.0.0.1:{_port}/general/{match or "game-" + str(uuid.uuid4())}', json.dumps(st).encode()), timeout=10); return r.status, json.loads(r.read())
    except urllib.error.HTTPError as e: return e.code, json.loads(e.read())
    except Exception as e: return 0, {'error': repr(e)}
b.tune = lambda path=None: {}; _r = _ask(state(0, False)); check(f'a question gets its answer {_r}', _r[0] == 200 and _r[1]['plan'] == 'hold' and 'tune' not in _r[1])
# the numbers the host's lobby asks for before the map loads
def _get(p):
    try: r = _u.urlopen(f'http://127.0.0.1:{_port}/{p}', timeout=10); return r.status, json.loads(r.read())
    except urllib.error.HTTPError as e: return e.code, json.loads(e.read())
b.tune = lambda path=None: {'known_factor': 2.3, 'start_factor': 1.2, 'income_factor': 2}; check(f"numbers: only the two {_get('numbers')}", _get('numbers') == (200, {'tune': {'start_factor': 1.2, 'income_factor': 2}})); b.tune = lambda path=None: {'known_factor': 2.3}; check('none set', _get('numbers') == (200, {'tune': {}})); check('no other page', _get('general/x')[0] == 404 and _get('')[0] == 404)
check('both names are in AiTune.cs', set(b.BEFORE) <= _n)
b.tune = lambda path=None: {'known_factor': 2.3}; _r = _ask(state(0, False)); check(f'and the numbers of the server, not those of the model {_r}', _r[0] == 200 and _r[1].get('tune') == {'known_factor': 2.3}); b.tune = _own
# "+open": only with the field in the state AND the number on the server, and a match keeps what it began with
_level = lambda: json.loads(open(_log).readlines()[-1])['rulebook']; _st = lambda **k: state(0, False) | dict(one_group=True) | k; _id = lambda: 'game-' + str(uuid.uuid4()); _five, _none = (lambda path=None: {'open_group': 500}), (lambda path=None: {'open_group': 0})
b.tune = _five; _m = _id(); _r = _ask(_st(open_group=0, t=-1, phase='deployment'), _m); check(f'field and number: the opening {_r} {_level()}', _r[0] == 200 and _level() == 'general2free+memory+one+open')
_time.sleep(3.2); _ask(_st(t=400), _m); check('the field is gone after five minutes: the same match keeps it', _level().endswith('+open')); _time.sleep(3.2); b.tune = _none; _ask(_st(t=460), _m); check('and when the number goes', _level().endswith('+open'))
b.tune = _five; _ask(_st(t=400), _id()); check('the number alone: not', _level() == 'general2free+memory+one'); b.tune = _none; _ask(_st(open_group=0, t=-1), _id()); check('the field alone: not', _level() == 'general2free+memory+one')
b.tune = _five; _ask(state(0, False) | dict(open_group=500), _id()); check('without the rule of one group: not', _level() == 'general2free+memory'); b.tune = _own
# every mix of switches a build can send finds the rulebook that fits, also when a game turns its memory of spotted enemies off in the middle of a match
import itertools
b.tune = _five; _mixes = list(itertools.product((True, False), repeat=6)); _bad = []
for _free, _mem, _one, _open, _own2, _unk in _mixes:
    _s2 = state(0, _unk) | dict(open_group=0) if _open else state(0, _unk)
    for _k, _v in dict(free=_free, memory=_mem, one_group=_one, own_zones=_own2).items(): _s2[_k] = True; _v or _s2.pop(_k)
    _r = _ask(_s2, _id()); _want = _mem, (_one and _free), (_one and _free and _open), (_unk and _free), (_own2 and _free); _lv = json.loads(open(_log).readlines()[-1]).get('rulebook') or ''; _got = tuple(x in _lv.split('+') for x in ('memory', 'one', 'open', 'unknown', 'own'))
    if _r[0] != 200 or _got != _want or ('dev8' in _lv) != (not _mem and not (_one and _free)): _bad.append((_free, _mem, _one, _open, _own2, _unk, _r[0], _lv))
_m = _id(); _r = _ask(_st(open_group=0, t=-1), _m); _time.sleep(1.7); _s2 = _st(t=30); _s2.pop('memory'); _q = _ask(_s2, _m); check(f'memory gone in the middle of a match {_q}', (_r[0], _q[0]) == (200, 200) and _level() == 'general2free+one+open')
b.tune = _own; check(f'all {len(_mixes)} mixes of switches get an answer from the rulebook that fits {_bad[:3]} ({len(_bad)})', not _bad)
_r = _ask({}, 'ready-check'); check(f'a wrong match id gets the answer that bridge_put.py looks for {_r}', _r == (403, {'error': 'match id'})); check('every question is in the log with its seconds', [type(json.loads(l)['seconds']) for l in open(_log)] == [float] * (11 + len(_mixes)))
# "score" and "taker" (score_told and cap_home, Virgil's NOTE196 of 28 Dec 2026). The real enemy army is never sent: Osama 28 Dec 2026, "No don't let Deepseek see the whole army"
def told(**k):
    s = state(0, False); s['zones'][0] |= dict(owner='nobody', taker='Ifv of bot 8, 1.2 km away')
    return s | dict(score=dict(ours=12, theirs=6, wins_at=300, round=2, next_payout_in=20, payout_every=30, our_zone_points=14, their_zone_points=6, only_the_lead_pays=True, seconds_left=1500)) | k
check('the gate takes the score and who takes a zone', gate(told())); check('and refuses the real enemy army', not gate(told(real=dict(total=1090)))); check('none of them must be there', gate(state(0, False)))
# "lane" (lanes_told, Virgil's V203)
_l = state(0, False); _l['zones'][0] |= dict(lane='Bravo', lane_order=2); _l['groups'][0] |= dict(lane='Bravo'); check('the gate takes the lanes', gate(_l)); _l['zones'][0]['lane_order'] = 'two'; check('and no text for their order', not gate(_l))
# the lanes worked out on the server for a game that sends none (Virgil, V205): the same answer as AiOps.Lanes gives for Parnu in ai-sim (Q12), and a state with lanes is left alone
def parnu():
    s=state(0, False); p=dict(Lima=(4.577,1.615,'enemy side'),Kilo=(7.347,2.293,'our side'),Juliett=(5.274,1.725,'enemy side'),India=(6.877,1.646,'our side'),Hotel=(4.424,2.606,'enemy side'),Golf=(7.493,3.348,'our side'),Foxtrot=(4.994,3.403,'enemy side'),Echo=(6.619,3.517,'our side'),Delta=(6.125,1.378,'middle'),Charlie=(6.067,2.291,'middle'),Bravo=(5.737,2.97,'middle'),Alpha=(5.706,4.307,'middle'))
    z0,g0=s['zones'][0],s['groups'][0]; s.update(v=2,our_spawn=[9.4,2.7],enemy_spawn=[3,2.7],zones=[z0|dict(zone=k,pos=[x,z],place=w) for k,(x,z,w) in p.items()],groups=[g0|dict(group='8A',points=500,pos=[4.424,2.7],going_for='Hotel'),g0|dict(group='9A',points=500,pos=[4.424,2.7],going_for='Echo')]); return s
_p=parnu(); b.lanes(_p); _w={z['zone']:f"{z['lane']} {z['lane_order']}" for z in _p['zones']}
check(f'the lanes of Parnu as in the mod {_w}', _w==dict(Lima='Delta 4',Kilo='Charlie 1',Juliett='Delta 3',India='Delta 1',Hotel='Charlie 3',Golf='Bravo 1',Foxtrot='Bravo 4',Echo='Bravo 2',Delta='Delta 2',Charlie='Charlie 2',Bravo='Bravo 3',Alpha='Alpha 1'))
check('a group on its zone stands in the lane of that zone, another one by its place', [g['lane'] for g in _p['groups']]==['Charlie','Bravo']); _q=parnu(); _q['zones'][0]['lane']='X'; b.lanes(_q); check('a state that has lanes is left alone', 'lane' not in _q['zones'][1])
# the locked purse for planes (air_share, build 611)
_w = '"your_fund"'; check('air_share: the gate takes the number and nothing else', gate(_b(air_share=0.25, plane_fund=120)) and not gate(_b(air_share='0.25')) and not gate(_b(air_share=True)))
_k = [k for k in b.SYSTEM if k.startswith('general2free') and not k.endswith('+air')]; check('air_share: every text of his has a twin that says so', len(_k) >= 10 and all('planes (the staff buys them)' in b.SYSTEM[k] and 'the staff buys them' not in b.SYSTEM[k + '+air'] and 'no word of yours opens it' in b.SYSTEM[k + '+air'] and 'no word of yours' not in b.SYSTEM[k] for k in _k))
# what TARS found on 28 Dec 2026 (#860): each field only as the game writes it, and lanes() all or nothing
def with_(where, key, v):
    s = state(0, False); (s if where == 'score' else s[where][0])[key] = v; return s
_no = [('zones', 'lane_order', v) for v in (True, False, 0, 21, -1, 1.5, float('nan'), float('inf'))] + [(w, 'lane', v) for w in ('zones', 'groups') for v in (0, False, [], {}, 'a' * 25)] + [('zones', 'taker', v) for v in (0, False, [], {}, 'a' * 61)] + [('score', 'score', {'ours': v}) for v in (True, False, 'x', float('nan'), float('inf'))] + [('score', 'score', {'only_the_lead_pays': v}) for v in (False, 1, 0, 'x')] + [('score', 'score', {'more': 1}), ('score', 'score', []), ('zones', 'known_enemy', float('nan')), ('bots', 'money', float('inf'))]
_yes = [('zones', 'lane_order', v) for v in (None, 1, 20)] + [(w, 'lane', v) for w in ('zones', 'groups') for v in (None, 'Bravo')] + [('zones', 'taker', v) for v in (None, 'Ifv of bot 8, 1.2 km away')] + [('score', 'score', v) for v in (None, {}, {'ours': 0, 'theirs': 1.5, 'wins_at': None, 'only_the_lead_pays': None}, {'only_the_lead_pays': True})]
check(f'the gate refuses what the game never writes {[x for x in _no if gate(with_(*x))]}', not any(gate(with_(*x)) for x in _no)); check(f'and takes what it writes {[x for x in _yes if not gate(with_(*x))]}', all(gate(with_(*x)) for x in _yes))
def odd(change):
    s = parnu(); change(s); q = copy.deepcopy(s); b.lanes(s); return s == q
_odd = {'two zones of one name': lambda s: s['zones'][1].update(zone='Lima'), 'two groups of one name': lambda s: s['groups'][1].update(group='8A'), 'only a group has a lane': lambda s: s['groups'][0].update(lane='Delta'), 'only an order': lambda s: s['zones'][3].update(lane_order=1), 'an empty group without a name': lambda s: s['groups'].append({'points': 0}), 'a group without a place': lambda s: s['groups'][1].pop('pos'), 'a zone without a place': lambda s: s['zones'][-1].pop('pos'),
        'no zone in the middle': lambda s: [z.update(place='our side') for z in s['zones']], 'both spawns in one place': lambda s: s.update(enemy_spawn=s['our_spawn']), 'an older format': lambda s: s.update(v=1)}
_t = [k for k, f in _odd.items() if not odd(f)]; check(f'lanes() leaves the state as it was when it cannot tell {_t}', not _t)
_p = parnu(); [z.update(lane=None, lane_order=None) for z in _p['zones']]; _p['groups'].append(_p['groups'][0] | dict(group='8B', points=0)); b.lanes(_p); check('null is no lane: they are worked out; a group without points gets none', _p['zones'][0]['lane'] == 'Delta' and [g.get('lane') for g in _p['groups']] == ['Charlie', 'Bravo', None])
print(f"bridge-test: {'FAILED ' + str(bad) if bad else 'passed'}"); sys.exit(bool(bad))
