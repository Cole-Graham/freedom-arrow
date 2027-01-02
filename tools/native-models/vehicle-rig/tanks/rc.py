"""shared by the Blender steps: work/ajax-native/common.py plus the tank's folder and settings"""
import sys,json,os
H=os.path.dirname(os.path.abspath(__file__))+'/';sys.path[:0]=[H,H+'../../ajax-native']
import common as _c
globals().update({k:v for k,v in vars(_c).items() if not k.startswith('__')})
from fam import load,comps as pieces
def tank(k):
    c=json.load(open(H+f'tanks/{k}.json'));return c,H+k+'/',H+'../in/'
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else sys.argv[1:]
