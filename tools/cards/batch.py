"""batch.py QUALITY(low|high) [slug...]: renders g/<slug>.png (with floor shadow) and g/<slug>_basic.png (vehicle only)"""
import json,os,subprocess,sys,concurrent.futures as cf
BL='/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender'
U=json.load(open('units.json')); hi=sys.argv[1]=='high'; L=sys.argv[2:] or list(U); os.makedirs('g',exist_ok=True)
X=json.load(open('env.json')) if os.path.exists('env.json') else {}
def run(a):
    k,basic=a; i,f,y=U[k]; e=dict(os.environ,FIXED='1',AUTOCAM='1',WIDE='1.3',YAW=str(y),**X.get('*',{}),**X.get(k,{}));e['SAMPLES']='36' if hi else '10'
    if basic: e['NOCATCH']='1'
    else: e['SAMPLES']='8'
    o=f'g/{k}{"_basic" if basic else ""}.png'; r=subprocess.run(['nice','-n','10',BL,'-b','-noaudio','-t','7','--python',os.path.join(os.path.dirname(os.path.abspath(__file__)),'render.py'),'--',f'm/{k}/{f}.fam',o],env=e,capture_output=True,text=True,timeout=1500)
    d=[l for l in r.stdout.splitlines() if 'dims_game' in l]; err=[l for l in (r.stdout+r.stderr).splitlines() if 'Error' in l]
    return k,basic,d,err[-1:]
J=[j for j in [(k,True) for k in L]+([(k,False) for k in L] if hi else []) if not os.path.exists(f'g/{j[0]}{"_basic" if j[1] else ""}.png')]
with cf.ThreadPoolExecutor(3) as ex:
    for r in ex.map(run,J): print(*r,flush=True)
