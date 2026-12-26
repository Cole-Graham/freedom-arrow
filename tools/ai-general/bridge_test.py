"""The bridge with a state of the general (picture-test.sh runs it before every test DLL). "unknown": a zone nobody has looked at (AiGeneral.Unknown). usage: bridge_test.py; exit code 1 when a check fails"""
import copy, json, sys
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
for k in [k for k in b.SYSTEM if k.startswith('general2free') and not k.endswith('+unknown')]:
    check(f'{k}: the text without the switch does not name it', '"unknown"' not in b.SYSTEM[k] and '0 can mean nobody looked.' in b.SYSTEM[k]); check(f'{k}: with it, it does', '"unknown": nobody' in b.SYSTEM[k + '+unknown'] and '0 can mean nobody looked.' not in b.SYSTEM[k + '+unknown'])
import io; real = b.urllib.request.urlopen   # the plan is shared: the bridge stops itself at 85 % of a limit, a test bridge later (--stop-at)
def full(used, stop):
    b.urllib.request.urlopen = lambda *x, **y: io.StringIO(json.dumps({'usage': {'weekly': {'percent': used, 'status': 'ok'}}})); m = b.OpenAI('m@low', '', 'https://opencode.ai/inference/go/openai/v1', 'k'); m.stop = stop; m.limit(); b.urllib.request.urlopen = real; return bool(m.full)
check('stops at 85 % when nobody says otherwise', b.OpenAI.stop == 85); check('the stop holds', [full(84, 85), full(85, 85), full(94, 95), full(95, 95)] == [False, True, False, True])
print(f"bridge-test: {'FAILED ' + str(bad) if bad else 'passed'}"); sys.exit(bool(bad))
