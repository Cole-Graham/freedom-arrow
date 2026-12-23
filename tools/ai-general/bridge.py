#!/usr/bin/env python3
"""The models behind the LLM chain of command (mod/source/runtime-qa/AiGeneral.cs). Listens on localhost only; no key ever goes into the mod.
  bridge.py [--port 8977] [--general MODEL] [--officer MODEL] [--log FILE]
MODEL: claude:<id>[@effort] = the Claude Code login of this machine; codex:<id>[@effort] = its ChatGPT login (Codex);
gpt:<id>[@effort] = OpenAI's API, paid per use, key in --gpt-key; openai:<id> = an OpenAI-style API (OpenCode: --url, key in --key-file).
POST /new {"match": "..."} starts fresh sessions; POST /general and /officer take the state and return the orders."""
import argparse, json, os, re, subprocess, tempfile, threading, time, urllib.error, urllib.request, uuid
from concurrent.futures import ThreadPoolExecutor
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

GAME = """This is Broken Arrow, a real-time tactics game (modern combined arms). Your team holds zones on a map; every zone you own gives its points all the time, so the
side that holds more zone points for longer wins. Each group is one player's battle group; "points" is the price of its living units, a measure of strength. Units bought
appear at our spawn and drive to the group's muster point first. known_enemy is only what we have spotted in the last 75 seconds: 0 can mean nobody looked. "km" is the
distance from each group to the zone; groups move about 1 km per minute. A group attacks as one wave. Two groups on one goal add up. Fights are decided by local strength: with twice the
points you destroy the enemy and lose little, with equal points both are ruined, with less you lose everything for nothing. Both teams get the same money, or we get our_income_factor
times his when the state has it; enemy_total_estimate counts that and is what he really has; whatever of it is not in known_enemy is somewhere unseen, most likely behind the zones he holds or moving up. In the first five
minutes nearly all of it is unseen: a zone that looks empty then is not weak. Living units are worth more than a zone: lose no wave for 2 points.
Take ground. The team that decides where the fight happens wins: when a group is stronger than what stands against it, it pushes: clears the enemy out of the zone and drives on
behind it. A group that sits on a zone gives the enemy time. Zones with an enemy inside give nobody points: such a zone must be cleared at once, with a second group when one is not
enough. A group with quiet_seconds over 20 gets a new, contested or enemy zone. After the opening some group should always be pushing.
Push with measure: only where we are stronger than what is known plus what may stand unseen behind it, with a scout ahead and AA near, one hop at a time. A group that has just
lost much holds and refills first. Do not push into something as strong or stronger: hold there and bring a second group. The guns of the team in range shell an enemy position by themselves before our squads go in, and one that is too strong until it is weak enough:
mortars from the start, bigger guns (buy factor Arty) after the first five minutes, worth it against an enemy who sits in a zone. Join two groups against a strong zone and wait until they are together. Never
empty a middle zone we hold: when one group moves on, another stays or comes there. The last group on a middle zone with the enemy near refuses to leave it; left_behind lists
zones where a group left one unit. Fight as a line of neighbouring zones, not as one mass. Only a zone the enemy really threatens deserves a group that waits. "our side" zones that nobody owns are taken by a single vehicle on its own: never send a group there, only when the enemy is inside or near one. The opening is a
race for the "middle" zones, which decide the match: send the groups straight there, spread over them. "enemy side" zones cost the most.
Stances: push = the normal stance for a group that is as strong as what it meets, or stronger: go in earlier, clear the enemy out of the zone, then move the line
forward past it. attack = the wave starts at 70 % of the enemy strength already instead of waiting for equal strength; only for a last chance or when speed decides. hold = take or keep the zone by the careful standard rules (for a group that
is weaker than what stands against it). gather = collect strength near the zone, do not go in. retreat = pull the wave back to the muster point.
An order lasts 90 seconds unless repeated. Groups you give no order decide for themselves, and they are decent at it. Changing a group's zone costs it a minute or more of
driving, and it goes in piecemeal, so do not change an order without a strong reason. After the deployment phase a group's opening zone
stays its zone unless the enemy forces a change. Never swing the whole team from one side of the map to the other: at every moment each half of the front keeps a group. A single
squad or vehicle that slips onto a zone on our side is the business of ONE group, the nearest that holds no contested zone; the others stay where they are."""
SYSTEM = {
 'general': "You are the general of a team in a battle. " + GAME + """
You decide the plan: which zones matter, which group goes where, when to concentrate, and what to buy more of. Officers and soldiers below you do the rest.
Answer with one JSON object and nothing else:
{"plan": "at most 30 words", "orders": [{"group": 1, "zone": "Alpha", "stance": "hold"}], "buy": {"AT": 1.5}, "no_planes": false}
Give every group an order. buy: optional factors 0.25 to 3 on the usual share of Armor, Ifv, Inf, AT, AA, Arty, Recon, Heli, Air, AirAssault; leave a role out for the usual share.""",
 'officer': "You are the field officer of a team in a battle. The general made the plan; you carry it out. " + GAME + """
You may change a group's stance, and move a group to another zone marked "goal" or to a zone of ours in danger. You may not choose a new goal: tell the general in the report instead.
You are asked again as soon as you have answered, about once a minute, and your orders arrive 20-70 seconds after this state: do not react to the moment, find what the general
missed. Compare strengths: which group is about to lose a fight, stands idle, attacks alone where two should, or could take a weak zone next to it? Give an order only when it
clearly changes the outcome, with the reason in the report; otherwise return an empty list. Answer with one JSON object and nothing else:
{"orders": [{"group": 1, "zone": "Alpha", "stance": "retreat"}], "report": "at most 30 words for the general: what he missed and why, or empty"}"""}

class Claude:
    """one Claude Code session per battle: it remembers its earlier states and orders"""
    def __init__(self, model, system, reset=0):
        self.reset, self.n = reset, 0; self.model, _, self.effort = model.partition('@'); self.system = system; self.p = None; self.lock = threading.Lock(); self.start()
    def start(self):
        self.n = 0
        self.p = subprocess.Popen(['claude', '-p', '--model', self.model, *(['--effort', self.effort] if self.effort else []), '--tools', '', '--strict-mcp-config', '--setting-sources', '', '--no-session-persistence',
            '--system-prompt', self.system, '--input-format', 'stream-json', '--output-format', 'stream-json', '--verbose'], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, cwd=tempfile.gettempdir())
    def ask(self, text):
        with self.lock:
            if self.reset and self.n >= self.reset: self.close()   # an officer asked every 6 s: its session would grow for ever; the state holds the plan
            if self.p.poll() is not None or self.n >= self.reset > 0: self.start()
            self.n += 1
            self.p.stdin.write(json.dumps({'type': 'user', 'message': {'role': 'user', 'content': text}}) + '\n'); self.p.stdin.flush()
            for line in self.p.stdout:
                d = json.loads(line)
                if d.get('type') == 'result':
                    if d.get('is_error'): raise RuntimeError(str(d.get('result'))[:300])
                    u = d.get('usage', {}); return d['result'], {'in': sum(u.get(k, 0) for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens')), 'out': u.get('output_tokens', 0), 'session_usd': d.get('total_cost_usd')}
            raise RuntimeError('session ended')
    def close(self):
        if self.p and self.p.poll() is None: self.p.stdin.close(); self.p.terminate()

class Codex:
    """one ChatGPT session per battle through the Codex login (Osama 23 Dec 2026: "can we hook this up to chatgpt? medium?"). codex app-server speaks JSON lines; no tools, nothing written"""
    def __init__(self, model, system): self.model, _, self.effort = model.partition('@'); self.effort = self.effort or 'medium'; self.system = system; self.p = None; self.n = 0; self.lock = threading.Lock(); self.start()
    def send(self, method, params, wait=True):
        self.n += 1; m = {'method': method, 'params': params}
        if wait: m['id'] = self.n
        self.p.stdin.write(json.dumps(m) + '\n'); self.p.stdin.flush(); return self.n
    def lines(self):
        for line in self.p.stdout:
            d = json.loads(line)
            if 'id' in d and 'method' in d: self.p.stdin.write(json.dumps({'id': d['id'], 'error': {'code': -32601, 'message': 'no tools here'}}) + '\n'); self.p.stdin.flush(); continue
            yield d
        raise RuntimeError('codex ended')
    def call(self, method, params):
        i = self.send(method, params)
        for d in self.lines():
            if d.get('id') == i:
                if 'error' in d: raise RuntimeError(str(d['error'])[:300])
                return d['result']
    def start(self):
        self.p = subprocess.Popen(['codex', 'app-server'], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, cwd=tempfile.gettempdir())
        self.call('initialize', {'clientInfo': {'name': 'freedom-arrow-ai-general', 'title': 'Freedom Arrow', 'version': '1.0'}}); self.send('initialized', {}, False)
        r = self.call('thread/start', {'model': self.model, 'baseInstructions': self.system, 'ephemeral': True, 'sandbox': 'read-only', 'approvalPolicy': 'never', 'cwd': tempfile.mkdtemp(prefix='fa-general-'),
            'config': {'web_search': 'disabled', 'features': {'shell_tool': False, 'plugins': False, 'apps': False, 'multi_agent': False, 'memories': False}, 'project_doc_max_bytes': 0}}); self.thread = r['thread']['id']; self.real = r.get('model')
    def ask(self, text):
        with self.lock:
            if ((getattr(self, 'limits', None) or {}).get('primary') or 0) >= 90: raise RuntimeError('ChatGPT weekly limit 90 % used')   # shared with other work
            if self.p.poll() is not None: self.start()
            self.send('turn/start', {'threadId': self.thread, 'effort': self.effort, 'summary': 'none', 'input': [{'type': 'text', 'text': text}]}); out, use = '', {}
            for d in self.lines():
                m, q = d.get('method'), d.get('params', {})
                if 'error' in d: raise RuntimeError(str(d['error'])[:300])
                if m == 'item/completed' and q['item'].get('type') == 'agentMessage': out = q['item']['text']
                elif m == 'thread/tokenUsage/updated': u = q['tokenUsage']['last']; use = {'in': u.get('inputTokens', 0), 'cached': u.get('cachedInputTokens', 0), 'out': u.get('outputTokens', 0), 'thought': u.get('reasoningOutputTokens', 0)}
                elif m == 'account/rateLimits/updated': r = q.get('rateLimits') or {}; self.limits = {k: (r.get(k) or {}).get('usedPercent') for k in ('primary', 'secondary')}
                elif m == 'turn/completed':
                    if q['turn'].get('status') != 'completed': raise RuntimeError(str(q['turn'].get('error'))[:300])
                    return out, {**use, 'model': self.real, 'limits': getattr(self, 'limits', None)}
    def close(self):
        if self.p and self.p.poll() is None: self.p.stdin.close(); self.p.terminate()

class Gpt:
    """OpenAI's API for matches of any host (Osama 23 Dec 2026: "I want anyone who plays the map to be able to use chatgpt", "No limits it's fine. Maybe the AI lives sever side?"). No
    session: every question stands alone (the state holds the plan and the orders), which costs about a third of a growing one; the decks come only in the first state, so they are kept here"""
    PRICE = (8.0, 0.4, 40.0)   # USD per million tokens: input, cached input, output (gpt-6.3-astra, Dec 2026, third-party price lists)
    def __init__(self, model, system, key): self.model, _, self.effort = model.partition('@'); self.effort = self.effort or 'medium'; self.system, self.key, self.decks, self.usd = system, key, {}, 0.0
    def ask(self, text):
        st = json.loads(text)
        for g in st['groups']:
            if g.get('deck'): self.decks[g['group']] = g.pop('deck')
        m = [{'role': 'system', 'content': self.system}] + ([{'role': 'system', 'content': 'What each group can buy: ' + json.dumps(self.decks)}] if self.decks else []) + [{'role': 'user', 'content': json.dumps(st)}]
        q = urllib.request.Request('https://api.openai.com/v1/chat/completions', json.dumps({'model': self.model, 'messages': m, 'reasoning_effort': self.effort, 'max_completion_tokens': 4000, 'response_format': {'type': 'json_object'}}).encode(),
            {'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.key})
        try: d = json.load(urllib.request.urlopen(q, timeout=45))
        except urllib.error.HTTPError as e: raise RuntimeError(f'OpenAI {e.code}: ' + e.read().decode(errors='replace')[:200])
        u = d['usage']; c = (u.get('prompt_tokens_details') or {}).get('cached_tokens', 0); usd = ((u['prompt_tokens'] - c) * self.PRICE[0] + c * self.PRICE[1] + u['completion_tokens'] * self.PRICE[2]) / 1e6; self.usd += usd
        return d['choices'][0]['message']['content'], {'in': u['prompt_tokens'], 'cached': c, 'out': u['completion_tokens'], 'model': d.get('model'), 'usd': round(usd, 5), 'match_usd': round(self.usd, 4)}
    def close(self): pass

class Gate:
    """what a stranger's game may ask (--public): a real battle state, one question every 8 s for a match, two hours at most. Not a budget (Osama: "No limits"): it keeps others from using the key for
    something else. The file STOP beside the log switches it off."""
    TOP = {'t', 'phase', 'events', 'plan', 'report', 'zones', 'groups', 'our_points', 'our_income_factor', 'known_enemy_total', 'we_lost', 'we_destroyed', 'enemy_total_estimate', 'known_enemy_away_from_zones'}
    ZONE = {'zone', 'points', 'owner', 'place', 'enemy_inside', 'known_enemy', 'goal', 'km'}; GROUP = {'group', 'points', 'in_wave', 'left_behind', 'quiet_seconds', 'going_for', 'state', 'order', 'money', 'army', 'deck'}
    def __init__(self, stop, day_usd): self.stop, self.day_usd, self.seen, self.day, self.spent = stop, day_usd, {}, '', 0.0
    def paid(self, usd):
        d = time.strftime('%F')
        if d != self.day: self.day, self.spent = d, 0.0
        self.spent += usd
    def check(self, match, text):
        if os.path.exists(self.stop): raise PermissionError('switched off')
        if self.day == time.strftime('%F') and self.spent >= self.day_usd: raise PermissionError('emergency stop: unusual use today')
        if not re.fullmatch(r'game-[0-9a-f-]{20,60}', match): raise PermissionError('match id')
        if len(text) > 24000: raise PermissionError('too long')
        s = json.loads(text); word = lambda v, n: isinstance(v, str) and len(v) <= n
        ok = (isinstance(s, dict) and set(s) <= self.TOP and isinstance(s.get('t'), int) and 1 <= len(s['zones']) <= 20 and 1 <= len(s['groups']) <= 5 and len(s['events']) <= 40 and all(word(e, 80) for e in s['events']) and word(s['plan'], 400) and word(s.get('report') or '', 400)
              and all(isinstance(z, dict) and set(z) <= self.ZONE and word(z['zone'], 24) and z['owner'] in ('ours', 'nobody', 'enemy') and z['place'] in ('our side', 'enemy side', 'middle') for z in s['zones'])
              and all(isinstance(g, dict) and set(g) <= self.GROUP and isinstance(g['group'], int) and word(g.get('state') or '', 160) and word(g.get('army') or '', 400) and word(g.get('deck') or '', 3000) and word(g.get('going_for') or '', 24) for g in s['groups']))
        if not ok: raise PermissionError('not a battle state')
        now = time.time(); self.seen = {k: v for k, v in self.seen.items() if now - v[1] < 7200}; first, last = self.seen.get(match, (now, 0))
        if now - last < 8: raise PermissionError('too soon')
        if now - first > 7200: raise PermissionError('match too long')
        self.seen[match] = (first, now); return s
    @staticmethod
    def clean(s, a):
        """only orders leave: known groups, zones and stances, factors, a short plan"""
        zs, gs = {z['zone'] for z in s['zones']}, {g['group'] for g in s['groups']}
        return {'plan': str(a.get('plan', ''))[:300], 'orders': [{'group': o['group'], 'zone': o['zone'], 'stance': o['stance']} for o in a.get('orders', []) if isinstance(o, dict) and o.get('group') in gs and o.get('zone') in zs and o.get('stance') in ('push', 'attack', 'hold', 'gather', 'retreat')][:5],
                'buy': {k: v for k, v in (a.get('buy') or {}).items() if k in ('Armor', 'Ifv', 'Inf', 'AT', 'AA', 'Arty', 'Recon', 'Heli', 'Air', 'AirAssault') and isinstance(v, (int, float))}, 'no_planes': a.get('no_planes') is True}

UA = 'freedom-arrow-ai-general/1.0'
class OpenAI:
    """OpenAI-style chat API, no memory: the state holds the plan. OpenCode Go (Osama 23 Dec 2026: "just use the subscription"): it wants a client's own name and one
    session id per conversation, here one per battle. The plan is shared with other work, so nothing is asked any more once a limit of it is 85 % used."""
    def __init__(self, model, system, url, key): self.model, _, self.effort = model.partition('@'); self.effort = self.effort or 'high'; self.system, self.url, self.key, self.session, self.checked, self.full = system, url, key, str(uuid.uuid4()), 0, ''
    def limit(self):
        if 'opencode.ai/inference/go' not in self.url or time.time() - self.checked < 300: return
        self.checked = time.time(); q = urllib.request.Request('https://opencode.ai/inference/go/v1/usage', headers={'Authorization': 'Bearer ' + self.key, 'User-Agent': UA})
        used = json.load(urllib.request.urlopen(q, timeout=10))['usage']; self.full = ', '.join(f'{k} {v["percent"]} %' for k, v in used.items() if v['percent'] >= 85 or v['status'] != 'ok')
    def ask(self, text):
        self.limit()
        if self.full: raise RuntimeError('OpenCode plan nearly used up: ' + self.full)
        body = {'model': self.model, 'messages': [{'role': 'system', 'content': self.system}, {'role': 'user', 'content': text}], 'max_tokens': 16000, 'reasoning_effort': self.effort}   # high: 22-114 s an answer; without thinking 2 s, but it only repeated the plan (Osama 23 Dec: high effort)
        q = urllib.request.Request(self.url.rstrip('/') + '/chat/completions', json.dumps(body).encode(), {'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.key, 'User-Agent': UA, 'x-opencode-session': self.session})
        d = json.load(urllib.request.urlopen(q, timeout=40)); u = d.get('usage', {}); return d['choices'][0]['message']['content'], {'in': u.get('prompt_tokens', 0), 'out': u.get('completion_tokens', 0)}
    def close(self): pass

ONE = """You are the officer of ONE battle group in a real-time tactics game (points = strength). Decide quickly, in a few sentences of thought. push = attack now, only with about 1.2 times
the enemy at the goal or more. hold = defend or take it carefully. gather = wait for strength. retreat = leave a lost fight, when the enemy there is over 1.5 times you. Friends going to the
same zone add up. order_age is how many seconds ago the general gave the order; a fresh one stands unless it is clearly wrong. Change the order only for a clear reason.
Answer with JSON only: {"change": true or false, "stance": "push|hold|gather|retreat", "why": "at most 12 words"}"""
class PerGroup:
    """the officer: one short question for each group, all at once. Match g17: the whole team in one question took Flash 65-126 s in battle at high effort and every order came
    too late; one group takes 3-5 s, still at high effort"""
    def __init__(self, m): self.m = m; m.system = ONE; self.since = {}
    def ask(self, text):
        st = json.loads(text); gs = [g for g in st['groups'] if g.get('going_for') and g.get('points', 0) >= 100]; now = st['t']
        for g in gs:
            key = (g['going_for'], g.get('order'))
            if self.since.get(g['group'], (None,))[0] != key: self.since[g['group']] = (key, now)
        self.m.limit()
        def one(g):
            zone = next((z for z in st['zones'] if z['zone'] == g['going_for']), None); friends = sum(h.get('points', 0) for h in gs if h is not g and h['going_for'] == g['going_for'])
            try: raw, u = self.m.ask(json.dumps({'t': now, 'plan': st.get('plan'), 'group': g, 'goal': zone, 'friends_going_there': friends, 'order_age': now - self.since[g['group']][1]})); return g, json.loads(re.search(r'\{.*\}', raw, re.S).group(0)), u
            except Exception as e: return g, None, {'in': 0, 'out': 0, 'error': str(e)[:100]}
        with ThreadPoolExecutor(4) as p: res = list(p.map(one, gs))
        if res and all(a is None for _, a, _ in res): raise RuntimeError(res[0][2]['error'])
        orders, why = [], []
        for g, a, _ in res:
            if a and a.get('change') and a.get('stance') in ('push', 'hold', 'gather', 'retreat') and a['stance'] != g.get('order'):
                orders.append({'group': g['group'], 'zone': g['going_for'], 'stance': a['stance']}); why.append(f"{g['group']} {a['stance']} {g['going_for']}: {a.get('why', '')}")
        return json.dumps({'orders': orders, 'report': '; '.join(why)}), {'in': sum(u['in'] for *_, u in res), 'out': sum(u['out'] for *_, u in res)}
    def close(self): pass

def make(spec, level, a):
    kind, _, model = spec.partition(':')
    if kind == 'claude': return Claude(model, SYSTEM[level], 12 if level == 'officer' else 0)
    if kind == 'codex': return Codex(model, SYSTEM[level])
    if kind == 'gpt': return Gpt(model, SYSTEM[level], open(os.path.expanduser(a.gpt_key)).read().strip())
    if kind == 'openai':
        m = OpenAI(model, SYSTEM[level], a.url, open(os.path.expanduser(a.key_file)).read().strip()); return PerGroup(m) if level == 'officer' else m
    raise SystemExit('unknown model ' + spec)

def main():
    p = argparse.ArgumentParser(); p.add_argument('--port', type=int, default=8977); p.add_argument('--general', default='claude:claude-opus-5-6@medium'); p.add_argument('--officer', default='claude:claude-sonnet-5-5@low')
    p.add_argument('--url', default='https://opencode.ai/inference/go/openai/v1'); p.add_argument('--key-file', default='~/.config/ba-codex/opencode.key'); p.add_argument('--log', default='/tmp/ai-general.jsonl');
    p.add_argument('--gpt-key', default='~/.config/ba-codex/openai.key'); p.add_argument('--public', action='store_true', help='questions come from any host: Gate'); p.add_argument('--day-usd', type=float, default=150.0, help='emergency stop for abuse, not a budget'); a = p.parse_args()
    live, lock = {}, threading.Lock(); gate = Gate(os.path.join(os.path.dirname(os.path.abspath(a.log)), 'STOP'), a.day_usd) if a.public else None
    def model(match, level):
        with lock:
            if (match, level) not in live: live[match, level] = make(getattr(a, level), level, a)
            return live[match, level]
    class H(BaseHTTPRequestHandler):
        def log_message(self, *x): pass
        def do_POST(self):
            path, _, match = self.path.strip('/').partition('/'); text = self.rfile.read(int(self.headers.get('Content-Length', 0))).decode(); t = time.time(); rec = dict(time=round(t, 1), match=match, level=path); code, out = 200, '{}'
            try:
                if gate and path != 'general': raise PermissionError('only general')
                if path == 'end':
                    with lock:
                        for k in [k for k in live if k[0] == match]: live.pop(k).close()
                else:
                    if gate:
                        with lock: gs = gate.check(match, text)
                        with lock:
                            for k in [k for k in live if k[0] not in gate.seen]: live.pop(k).close()
                    raw, use = model(match, path).ask(text); m = re.search(r'\{.*\}', raw, re.S); ans = json.loads(m.group(0)); out = json.dumps(Gate.clean(gs, ans) if gate else ans)
                    if gate:
                        with lock: gate.paid(use.get('usd', 0))
                    rec.update(state=json.loads(text), answer=json.loads(out), **use)
            except PermissionError as e: code, out = 403, json.dumps({'error': str(e)}); rec['refused'] = str(e)
            except Exception as e: code, out = 502, json.dumps({'error': str(e)[:300]}); rec['error'] = str(e)[:300]
            rec['seconds'] = round(time.time() - t, 2)
            with lock, open(a.log, 'a') as f: f.write(json.dumps(rec) + '\n')
            b = out.encode(); self.send_response(code); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(b))); self.end_headers(); self.wfile.write(b)
    print(f'general {a.general}, officer {a.officer}, http://127.0.0.1:{a.port}', flush=True); ThreadingHTTPServer(('127.0.0.1', a.port), H).serve_forever()
if __name__ == '__main__': main()
