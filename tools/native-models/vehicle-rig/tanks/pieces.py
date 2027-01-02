import sys;sys.path.insert(0,'tanks-0101/rig');from fam import *
for f in sys.argv[2:]:
    m=load('tanks-0101/in/'+f);lo,hi,n=boxes(m);g=np.zeros(len(n),int);g[m['piece']]=m['group'];s=hi-lo;c=(lo+hi)/2
    print('==',f,len(n),'pieces')
    for G in range(len(m['gname'])):
        i=np.where(g==G)[0];print(' group',G,m['gname'][G],len(i),'pieces');
        for k in i[np.argsort(-n[i])][:int(sys.argv[1])]:print('   ',k,n[k],'c',c[k].round(2).tolist(),'s',s[k].round(2).tolist())
