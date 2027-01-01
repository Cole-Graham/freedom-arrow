"""asked_test.py TOOL : a put of files beside the SAME bridge (--with, same hash) against a server that writes every question down, as the real bridge does. usage: asked_test.py bridge_put.py"""
import hashlib,json,os,socket,subprocess,sys,tempfile,time,random
tool=os.path.abspath(sys.argv[1]);T=tempfile.mkdtemp();S=T+'/s';os.makedirs(S);os.makedirs(T+'/bin');P=str(random.randint(20000,29999));G=S+'/general.jsonl'
SRV='''import http.server,json,time
class H(http.server.BaseHTTPRequestHandler):
    def log_message(s,*a): pass
    def do_POST(s):
        s.rfile.read(int(s.headers['Content-Length']))
        with open(%r,'a') as o: o.write(json.dumps({"time":time.time(),"match":"ready-check","level":"general","refused":"match id","size":2,"seconds":0.0})+'\\n')
        s.send_response(403); s.end_headers(); s.wfile.write(b'{"error": "match id"}')
http.server.HTTPServer.allow_reuse_address=True; http.server.HTTPServer(('127.0.0.1',%s),H).serve_forever()
'''%(G,P)
open(T+'/bin/systemctl','w').write(f'''#!{sys.executable}
import subprocess,sys,os,time
T={T!r}; a=sys.argv[2:]
def cur():
    try: p=open(T+'/pid').read(); os.kill(int(p),0); return p
    except Exception: return '0'
if a[0]=='show': print(cur())
else:
    p=cur()
    if p!='0': os.kill(int(p),9); time.sleep(.2)
    q=subprocess.Popen([sys.executable,{S!r}+'/bridge.py'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,start_new_session=True); open(T+'/pid','w').write(str(q.pid)); open(T+'/starts','a').write('x')
''');os.chmod(T+'/bin/systemctl',0o755)
env={**os.environ,'PATH':T+'/bin:'+os.environ['PATH'],'BRIDGE_DIR':S,'BRIDGE_PORT':P};h=lambda p:hashlib.sha256(open(p,'rb').read()).hexdigest()[:12]
real=lambda ago:json.dumps({"time":time.time()-ago,"match":"game-x","level":"general","size":15000,"seconds":2.5})+'\n'
bad=0
def case(name,want,log,check='true',old=3600,extra='',new='',hold=False):
    """log = what lies in general.jsonl before the call, its file time `old` seconds ago; want = (exit code, restarts, files put)"""
    global bad
    for f in('pid','starts','with'):
        if os.path.exists(T+'/'+f):
            if f=='pid':
                try: os.kill(int(open(T+'/pid').read()),9)
                except Exception: pass
            os.unlink(T+'/'+f)
    open(S+'/bridge.py','w').write(SRV);open(G,'w').write(log);subprocess.run([T+'/bin/systemctl','--user','restart','x'],env=env);time.sleep(1.2);open(T+'/starts','w').close()
    os.utime(G,(time.time()-old,)*2);H=h(S+'/bridge.py')
    N=S+'/bridge.py'
    if new: N=T+'/cand.py'; open(N,'w').write(SRV+new)
    k=socket.create_connection(('127.0.0.1',int(P))) if hold else None      # a question that is being answered: nothing in the log yet
    r=subprocess.run([sys.executable,'-B',tool,N,'--expect',H,'--want',h(N),'--quiet-min','1','--check',check,'--with',f'touch {T}/with'+extra,'--undo',f'rm -f {T}/with'],env=env,capture_output=True,text=True,timeout=120)
    if k: k.close()
    got=(r.returncode,len(open(T+'/starts').read()),os.path.exists(T+'/with'));ok=got==want;bad+=not ok
    print('ok ' if ok else 'BAD',name,'| exit, restarts, files put:',got,'wanted',want,'|',(r.stdout+r.stderr).strip().replace('\n',' / ')[:230])
case('quiet for an hour, then our own look: the files go in, one restart',(0,1,True),real(3600))
case('the same, the log ends with 40 of our own looks (a call that waited)',(0,1,True),real(3600)+''.join(json.dumps({"time":time.time()-5*i,"match":"ready-check","level":"general","refused":"match id","size":2,"seconds":0.0})+'\n' for i in range(40,0,-1)),old=5)
case('a match asked 20 s ago: nothing',(1,0,False),real(20),old=20)
case('a match asked 20 s ago and our looks after it: nothing',(1,0,False),real(20)+json.dumps({"time":time.time()-5,"match":"ready-check","level":"general","refused":"match id","size":2,"seconds":0.0})+'\n',old=5)
case('a match asks while the file is tested: nothing',(1,0,False),real(3600),check=f"""python3 -c 'import json,time;open("{G}","a").write(json.dumps(dict(time=time.time(),match="game-y",seconds=1.0))+chr(10))'""")
case('a ready-check that is NOT refused (a real lobby) 20 s ago: nothing',(1,0,False),real(3600)+json.dumps({"time":time.time()-20,"match":"ready-check","level":"general","size":40,"seconds":0.0})+'\n',old=20)
case('a last line that cannot be read, file 20 s old: nothing',(1,0,False),real(3600)+'{"time": 17',old=20)
case('an empty log touched 20 s ago: nothing',(1,0,False),'',old=20)
case('an empty log an hour old: our first look is the oldest line, so this call says no (put_live.sh asks again)',(1,0,False),'')
look=lambda ago:json.dumps({"time":time.time()-ago,"match":"ready-check","level":"general","refused":"match id","size":2,"seconds":0.0})+'\n'
case('a log of nothing but our looks, the oldest 70 s ago: the files go in',(0,1,True),''.join(look(x) for x in range(70,0,-5)),old=5)
case('a log of nothing but our looks, the oldest 30 s ago: nothing',(1,0,False),''.join(look(x) for x in range(30,0,-5)),old=5)
case('a line that finished 20 s ago (began 100 s ago, took 80): nothing',(1,0,False),json.dumps({"time":time.time()-100,"match":"game-x","seconds":80.0})+'\n',old=20)
row=lambda ago,g,t:json.dumps({"time":time.time()-ago,"match":g,"state":{"t":t,"phase":"deployment" if t<0 else "battle"},"seconds":2.0})+'\n'
case('a match in its setup asked 100 s ago: nothing',(1,0,False),row(100,'game-a',-1),old=98)
case('a match in its setup asked 330 s ago and never again (left): the files go in',(0,1,True),row(330,'game-a',-1),old=328)
case('one match is over for 90 s, another is in its setup since 120 s: nothing',(1,0,False),row(130,'game-b',2600)+row(120,'game-a',-1)+row(90,'game-b',2632),old=88)
case('a match that had its setup and asked 90 s ago in the battle: the files go in',(0,1,True),row(300,'game-a',-1)+row(90,'game-a',20),old=88)
ask=f"""; python3 -c 'import json,time;open("{G}","a").write(json.dumps(dict(time=time.time(),match="game-z",seconds=1.0))+chr(10))'"""
case('a question is being answered (open connection, no line yet): nothing',(1,0,False),real(3600),hold=True)
case('a match asks while the files go in: taken back, no restart',(1,0,False),real(3600),extra=ask)
case('another bridge: quiet, goes live with its files',(0,1,True),real(3600),new='# new')
case('another bridge: a question is being answered: nothing',(1,0,False),real(3600),new='# new',hold=True)
case('another bridge: a match asks while the files go in: taken back, no restart',(1,0,False),real(3600),new='# new',extra=ask)
try: os.kill(int(open(T+'/pid').read()),9)
except Exception: pass
print('BAD',bad);sys.exit(bad>0)
