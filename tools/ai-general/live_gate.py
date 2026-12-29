"""Would the public bridge take what this build sends? The game of a "vs AI ChatGPT" map asks the live bridge (work/ai-server/bridge.py, its own copy). Its Gate refuses a state with a field it does not know ("not a battle state"), and the general is
silent for the whole match without an error in the build: the bridge of 24 Dec 2026 refuses every state with the memory of spotted enemies (Virgil, 25 Dec 2026: 104 of 104 of match g113). package.py asks this before every dev build, because the
general's code is on codex/development since that day. Exit code 1 with the missing fields. usage: live_gate.py [LIVE BRIDGE]"""
import importlib.util, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); LIVE = '/home/sam/tars/work/ba-dev/replicas/codex/work/ai-server/bridge.py'
def gate(path):
    s = importlib.util.spec_from_file_location('bridge_' + str(abs(hash(path))), path); m = importlib.util.module_from_spec(s); sys.path.insert(0, os.path.dirname(path)); s.loader.exec_module(m); sys.path.pop(0); return m.Gate
def missing(live=LIVE):
    a, b = gate(os.path.join(HERE, 'bridge.py')), gate(live); return {k: sorted(getattr(a, k) - getattr(b, k)) for k in ('TOP2', 'ZONE2', 'GROUP2', 'BOT2', 'TEXT') if getattr(a, k) - getattr(b, k)}
if __name__ == '__main__':
    live = sys.argv[1] if len(sys.argv) > 1 else LIVE
    if not os.path.exists(live): print('live bridge not found:', live); sys.exit(0)
    m = missing(live); print('the live bridge does not know', m, '\nUpdate work/ai-server/bridge.py together with this build (ask Virgil first), else ChatGPT is silent on every "vs AI ChatGPT" map' if m else '') if m else print('the live bridge knows every field of the general'); sys.exit(bool(m))
