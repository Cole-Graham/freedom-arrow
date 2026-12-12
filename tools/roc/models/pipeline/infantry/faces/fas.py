"""Read/write FAS1 skinned bodies (FAModels): bones, then per material: name, vertices (pos3 nrm3 uv2 idx4 w4 = 64 bytes), indices."""
import struct,numpy as np
VT=np.dtype([('p','<f4',3),('n','<f4',3),('uv','<f4',2),('bi','<i4',4),('bw','<f4',4)])
def read(path):
    f=open(path,'rb');assert f.read(4)==b'FAS1'
    n=lambda:struct.unpack('<i',f.read(4))[0];s=lambda:f.read(n()).decode()
    bones=[s() for _ in range(n())];mats=[]
    for _ in range(n()):
        name=s();nv=n();v=np.frombuffer(f.read(nv*64),VT).copy();ni=n();ix=np.frombuffer(f.read(ni*4),'<i4').copy();mats.append([name,v,ix])
    assert not f.read();return bones,mats
def write(path,bones,mats):
    def ws(f,t):b=t.encode();f.write(struct.pack('<i',len(b))+b)
    with open(path,'wb') as f:
        f.write(b'FAS1'+struct.pack('<i',len(bones)))
        for b in bones:ws(f,b)
        f.write(struct.pack('<i',len(mats)))
        for name,v,ix in mats:
            ws(f,name);f.write(struct.pack('<i',len(v)));f.write(v.astype(VT).tobytes());f.write(struct.pack('<i',len(ix)));f.write(ix.astype('<i4').tobytes())
