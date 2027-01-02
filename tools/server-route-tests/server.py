"""Three addresses of one fake hub on port 443. argv: a mode for each of main, worker, third: ok | block (plain 302 on the TLS port, as CUJO) | wrong (block page with a false certificate) | silent | nohello (socket, then nothing) | 502 | refuse (closes at once) | slow (4 s before TLS) | losthello (breaks at the player's hello) | bound (the server says no to the hello) | fat (1 KB every 0.3 s, so ArrowQueue rotates) | block:12 (free after 12 s)"""
import os,socket,ssl,sys,threading,re,hashlib,base64,json,struct,time,collections
T0=time.time();count=collections.Counter();NAMES=('main','worker','third')
def say(*a):count[a]+=1
def frame(t):b=t.encode();n=len(b);return b'\x81'+(bytes([n]) if n<126 else b'\x7e'+struct.pack('>H',n))+b
def readf(f):
    h=f.read(2)
    if len(h)<2:return None
    n=h[1]&127
    if n==126:n=struct.unpack('>H',f.read(2))[0]
    elif n==127:n=struct.unpack('>Q',f.read(8))[0]
    m=f.read(4);d=f.read(n);return h[0]&15,bytes(c^m[i%4] for i,c in enumerate(d))
def serve(c,name,mode):
    try:
        if ':' in mode:m,t=mode.split(':');mode=m if time.time()-T0<float(t) else 'ok'
        say(name,'connection')
        if mode=='block':c.recv(600);c.sendall(b'HTTP/1.1 302 Found\r\nLocation: http://safebrowse.io/warn.html\r\nContent-Length: 0\r\n\r\n');c.close();return
        if mode=='silent':time.sleep(60);return
        if mode=='refuse':c.close();return
        if mode=='slow':time.sleep(4)
        x=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);x.load_cert_chain(('wrong' if mode=='wrong' else name)+'.pem');c=x.wrap_socket(c,server_side=True);f=c.makefile('rb')
        while True:
            head=b''
            while not head.endswith(b'\r\n\r\n'):
                l=f.readline()
                if not l:return
                head+=l
            h=head.decode();req=h.split('\r\n')[0];host=re.search(r'(?im)^host: *(\S+)',h)[1];n=int((re.search(r'(?im)^content-length: *(\d+)',h) or [0,0])[1]);body=f.read(n);k=re.search(r'(?i)Sec-WebSocket-Key: *(\S+)',h)
            path=req.split()[1].split('?')[0]
            if mode=='502':c.sendall(b'HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\n\r\n');continue
            if not k:
                say(name,re.sub(r'/g-\d+','',path),'host ok' if host in HOST[name] else 'WRONG HOST '+host)
                ok=path.startswith(('/hubs/ai','/logs/upload','/replays/upload','/manifest')) 
                b=b'{"current":"1.0.0d","from":"'+name.encode()+b'"}';c.sendall((f'HTTP/1.1 {"200 OK" if ok else "404 Not Found"}\r\nContent-Length: {len(b)}\r\n\r\n').encode()+b);continue
            say(name,'websocket','host ok' if host in HOST[name] else 'WRONG HOST '+host)
            a=base64.b64encode(hashlib.sha1((k[1]+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').encode()).digest()).decode();c.sendall(f'HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {a}\r\n\r\n'.encode())
            if mode=='nohello':time.sleep(60);return
            lock=threading.Lock();up=[1]
            def send(t):
                with lock:c.sendall(frame(t+'\x1e'))
            def fat():
                while up[0]:
                    time.sleep(.3)
                    try:send('{"type":6,"x":"'+'x'*1000+'"}')
                    except OSError:return
            while True:
                r=readf(f)
                if not r or r[0]==8:up[0]=0;return
                if r[0]==9:continue
                for t in r[1].decode().split('\x1e'):
                    if not t:continue
                    j=json.loads(t)
                    if 'protocol' in j:
                        send('{}')
                        if mode=='fat':threading.Thread(target=fat,daemon=True).start()
                    elif j.get('type')==1 and 'invocationId' in j:
                        if 'Hello' in j['target']:
                            say(name,j['target'])
                            if mode=='losthello':c.close();return
                            if mode=='bound':send(json.dumps({'type':3,'invocationId':j['invocationId'],'error':'This Steam account is bound to another key.'}));continue
                        send(json.dumps({'type':3,'invocationId':j['invocationId'],'result':None}))
    except (OSError,ssl.SSLError):pass
    finally:
        try:c.close()
        except Exception:pass
HOST=dict(main=('freedomarrow.app',),worker=('fa-mirror.freedomarrow.workers.dev',),third=('198.51.100.7',))
def listen(ip,name,mode):
    s=socket.socket(socket.AF_INET6 if ':' in ip else socket.AF_INET);s.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1);s.bind((ip,443));s.listen(50)
    while True:c,_=s.accept();threading.Thread(target=serve,args=(c,name,mode),daemon=True).start()
for i,(n,m) in enumerate(zip(NAMES,sys.argv[1:4])):threading.Thread(target=listen,args=(('127.0.0.11','127.0.0.12','198.51.100.7')[i],n,m),daemon=True).start()
if os.environ.get('MODE') in('healthy6','three6','two4'):threading.Thread(target=listen,args=({'healthy6':'::1','three6':'fd00::c','two4':'127.0.0.13'}[os.environ['MODE']],'main',os.environ.get('V6','slow')),daemon=True).start()   # main has one more address
sys.stdin.read();print('   server saw: '+'; '.join(f'{" ".join(k)} x{v}' for k,v in sorted(count.items())),flush=True)
