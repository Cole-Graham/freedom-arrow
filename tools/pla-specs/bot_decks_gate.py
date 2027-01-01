"""The host's deck choice for the bots (BotDecks.cs) is for dev builds only: Osama 1 Jan 2027, 15:56: "don't launch the ai deck picking feature for next rc just keep it dev" (Virgil V994). package.py runs this before every pack: it reads the switch in the source and stops an rc or a
release in which the choice would be on. Opening it for an rc or a release needs Osama's word, and then this file changes in the same commit.
usage: bot_decks_gate.py VERSION | --test"""
import re,sys
from pathlib import Path
SRC=Path(__file__).resolve().parents[2]/'mod/source/runtime-qa'
# the only form of the switch this gate knows; anything else counts as on
SWITCH='internal static bool On(string version) => TestSpec.Dev(version);';DEV='internal static bool Dev(string version) => version.Contains("-dev.");'
USES=('on=BotDeckPicks.On(Runtime.DllVersion)','if(broken||!on)return;','internal static string Of(string slot)=>BotDeckPicks.Of(slot,Runtime.DllVersion);')


def state(version,src=SRC,read=lambda p:p.read_text()):
    picks,spec,ui=(read(src/f) for f in('BotDeckPicks.cs','TestSpec.cs','BotDecks.cs'));known=SWITCH in picks and DEV in spec and 'On(version) && picks.TryGetValue' in picks and all(u in ui for u in USES)
    return ('on' if '-dev.' in version else 'off') if known else 'on, its switch is not the one this gate knows'


def gate(version,**k):
    s=state(version,**k);print(f'bot decks: {s}',flush=True)
    if s!='off' and '-dev.' not in version:raise SystemExit(f'{version} would let the host choose the decks of the bots ({s}). That is for dev builds only until Osama says otherwise (tools/pla-specs/bot_decks_gate.py).')


if __name__=='__main__':
    if sys.argv[1:]!=['--test']:gate(sys.argv[1]);sys.exit()
    bad=0
    def check(what,ok):
        global bad;bad+=not ok;print('ok  ' if ok else 'FAIL',what)
    def stops(v,**k):
        try:gate(v,**k);return False
        except SystemExit:return True
    for v,want in(('1.0.1-dev.12','on'),('1.0.1-rc.1','off'),('1.0.1','off')):check(f'{v}: {want}',state(v)==want and not stops(v))
    broken=lambda a,b:dict(read=lambda p:p.read_text().replace(a,b));check('the switch always on: an rc and a release stop, a dev build goes',all(stops(v,**broken(SWITCH,'internal static bool On(string version) => true;'))==(v!='1.0.1-dev.12') for v in('1.0.1-dev.12','1.0.1-rc.1','1.0.1')))
    check('the dropdown without the switch: stops',stops('1.0.1-rc.1',**broken('if(broken||!on)return;','if(broken)return;')));check('a pick read past the switch: stops',stops('1.0.1',**broken('On(version) && picks','picks')));sys.exit(bad>0)
