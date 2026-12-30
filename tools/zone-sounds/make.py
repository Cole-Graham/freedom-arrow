# The five zone sounds (Lateralus 29 Dec 2026, "combine the pitch/tone of 9B with the grouped pattern of 9D"; docs/engine/zone-sounds.md).
# python tools/zone-sounds/make.py OUTDIR      numpy + ffmpeg. Every pulse holds its level (an alarm, not an instrument); urgency = more pulses, less gap.
import sys,wave,subprocess,os
import numpy as np
SR=48000;rng=np.random.default_rng(11);REF=10**(-17/20)   # loudest 50 ms of zone-attack-4
def T(d):return np.arange(int(d*SR))/SR
def filt(x,lo,hi,o=4):
    F=np.fft.rfft(x);f=np.fft.rfftfreq(len(x),1/SR);return np.fft.irfft(F/np.sqrt(1+(lo/np.maximum(f,1))**(2*o))/np.sqrt(1+(f/hi)**(2*o)),len(x))
def st(l,r):return np.stack([l,r],1)
def lay(d,*p):
    o=np.zeros((int(d*SR),2))
    for at,x in p:i=int(at*SR);n=min(len(x),len(o)-i);o[i:i+n]+=x[:n]
    return o
def hall(x,wet=.22,size=.7,hi=4500):
    n=len(x)+int(size*SR);o=np.zeros((n,2));o[:len(x)]=x;t=T(size);m=2*n
    for s in(0,1):
        ir=filt(rng.standard_normal(len(t))*np.exp(-t/(size/5.5))*np.minimum(1,t/.012),220,hi);ir/=np.sqrt((ir**2).sum());o[:,s]+=wet*np.fft.irfft(np.fft.rfft(.7*x[:,s]+.3*x[:,1-s],m)*np.fft.rfft(ir,m),m)[:n]
    return o
def hold(d,a=.009,r=.028):   # flat top, rounded edges
    x=T(d);e=np.minimum(1,np.minimum(x/a,(d-x)/r));return .5-.5*np.cos(np.pi*np.clip(e,0,1))
def sig(fs,d,g=1,roll=1.7,cut=3200,a=.009,r=.028,bend=1.0,vib=0):   # signal tone: one or two pitches together, harmonics rolled off, a hair of stereo width
    x=T(d);o=[]
    for s in(-1,1):
        y=0
        for j,f in enumerate(fs):
            w=min(.0012,.06/(f*max(d,.05)));fr=f*(1+s*w)*(1+(bend-1)*np.minimum(1,x/(d*.85)))*(1+vib*np.sin(2*np.pi*5.5*x));p=2*np.pi*np.cumsum(fr)/SR
            y=y+(1 if j==0 else .72)*sum(np.sin(k*p+.08*s*k)/k**roll/(1+(f*k/cut)**4) for k in range(1,8))
        o.append(y)
    return g*st(*o)*hold(d,a,r)[:,None]
def seq(groups,mk):   # groups = [(start, number of pulses, spacing)]
    p=[(t0+i*s,mk(gi,i,n)) for gi,(t0,n,s) in enumerate(groups) for i in range(n)];return lay(max(t for t,_ in p)+.45,*p)
def out(x,wet=.13,size=.42):return hall(x,wet,size,5000)
def loud(x):
    m=np.mean([filt(np.r_[x[:,i],np.zeros(4800)],150,7000)**2 for i in(0,1)],0);n=int(.05*SR);c=np.cumsum(np.r_[0,m]);return np.sqrt((c[n:]-c[:-n]).max()/n)
K=.79;f=lambda x:(x*K,)
g=lambda hz,groups,d,roll,r:out(seq(groups,lambda q,i,m:sig((hz,),d,1,roll,3200,.009,r)))
SOUNDS={   # name: (samples, dB against zone-attack-4)
'zone-own':(out(lay(.75,(0,sig(f(698),.085,.8,2.0)),(.11,sig(f(932),.22,.9,2.0,r=.11))),.2),-1),
'zone-enemy':(out(lay(.9,(0,sig(f(784),.075,1,1.8)),(.105,sig(f(784),.075,1,1.8)),(.23,sig(f(587),.28,1,1.7,r=.12))),.16),0),
'zone-attack-1':(g(587,[(0,2,.150),(.42,2,.150)],.090,1.9,.028),-2),
'zone-attack-4':(g(659,[(0,3,.125),(.50,3,.125)],.080,1.6,.028),0),
'zone-attack-6':(g(698,[(0,4,.102),(.50,4,.102),(1.0,4,.102)],.066,1.5,.022),.6)}
os.makedirs(sys.argv[1],exist_ok=True)
for name,(x,db) in SOUNDS.items():
    end=np.nonzero(abs(x).max(1)>abs(x).max()*.006)[0][-1];x=x[:end+1].copy();k=int(.05*SR);x[-k:]*=np.linspace(1,0,k)[:,None];x*=REF*10**(db/20)/loud(x)
    p=os.path.join(sys.argv[1],name);assert abs(x).max()<.7
    with wave.open(p+'.wav','wb') as w:w.setnchannels(2);w.setsampwidth(2);w.setframerate(SR);w.writeframes((x*32767).astype('<i2').tobytes())
    subprocess.run(['ffmpeg','-v','error','-y','-i',p+'.wav','-c:a','libvorbis','-q:a','6','-map_metadata','-1',p+'.ogg'],check=True);os.remove(p+'.wav')
    print(f'{name}.ogg {len(x)/SR:.2f} s, peak {20*np.log10(abs(x).max()):.1f} dB')
