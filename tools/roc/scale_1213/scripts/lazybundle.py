"""Open a UnityFS bundle without decompressing it whole: blocks are LZ4-decompressed on demand (small LRU cache), and each node is a
seekable stream, so UnityPy reads only the objects it touches. Patch is local to this process."""
import io,bisect,collections
import importlib;BFM=importlib.import_module("UnityPy.files.BundleFile")
class _NS: pass
BF=_NS();BF.BundleFile=BFM.BundleFile
from UnityPy.streams import EndianBinaryReader
from UnityPy.helpers import ImportHelper
SerializedFile=importlib.import_module("UnityPy.files.SerializedFile")

class Blocks:
    def __init__(self,path,start,infos,bf,cache=96):
        self.f=open(path,'rb');self.infos=infos;self.bf=bf;self.cache=collections.OrderedDict();self.max=cache
        self.coff=[];self.uoff=[];c=start;u=0
        for b in infos:self.coff.append(c);self.uoff.append(u);c+=b.compressedSize;u+=b.uncompressedSize
        self.total=u
    def block(self,i):
        if i in self.cache:self.cache.move_to_end(i);return self.cache[i]
        b=self.infos[i];self.f.seek(self.coff[i]);raw=self.f.read(b.compressedSize)
        d=self.bf.decompress_data(raw,b.uncompressedSize,b.flags,i);self.cache[i]=d
        if len(self.cache)>self.max:self.cache.popitem(last=False)
        return d
    def read(self,pos,n):
        out=[];i=bisect.bisect_right(self.uoff,pos)-1
        while n>0 and i<len(self.infos):
            d=self.block(i);o=pos-self.uoff[i];chunk=d[o:o+n];out.append(chunk);pos+=len(chunk);n-=len(chunk);i+=1
        return b''.join(out)

class Node(io.RawIOBase):
    def __init__(self,blocks,off,size):self.b=blocks;self.off=off;self.size=size;self.p=0
    def readable(self):return True
    def seekable(self):return True
    def tell(self):return self.p
    def seek(self,p,wh=0):
        self.p=p if wh==0 else (self.p+p if wh==1 else self.size+p);return self.p
    def read(self,n=-1):
        if n is None or n<0:n=self.size-self.p
        n=max(0,min(n,self.size-self.p));d=self.b.read(self.off+self.p,n);self.p+=len(d);return d
    def readinto(self,b):
        d=self.read(len(b));b[:len(d)]=d;return len(d)

_orig=BF.BundleFile.read_fs
def read_fs(self,reader):
    # same header/blocks-info parsing as UnityPy, but no data join
    M=BFM
    size=reader.read_long();cs=reader.read_u_int();us=reader.read_u_int();fl=reader.read_u_int()
    self.dataflags=M.ArchiveFlags(fl);self.decryptor=None
    if self.version>=7:reader.align_stream(16);self._uses_block_alignment=True
    start=reader.Position
    if self.dataflags & M.ArchiveFlags.BlocksInfoAtTheEnd:
        reader.Position=reader.Length-cs;bib=reader.read_bytes(cs);reader.Position=start
    else:bib=reader.read_bytes(cs)
    bib=self.decompress_data(bib,us,self.dataflags);r=EndianBinaryReader(bib)
    r.read_bytes(16);n=r.read_int()
    infos=[M.BlockInfo(r.read_u_int(),r.read_u_int(),r.read_u_short()) for _ in range(n)]
    nn=r.read_int();dirs=[M.DirectoryInfoFS(r.read_long(),r.read_long(),r.read_u_int(),r.read_string_to_null()) for _ in range(nn)]
    if infos:self._block_info_flags=infos[0].flags
    if self.dataflags & M.ArchiveFlags.BlockInfoNeedPaddingAtStart:reader.align_stream(16)
    self._lazy=Blocks(self._path,reader.Position,infos,self)
    return dirs,None

def read_files(self,reader,files):
    for node in files:
        name=node.path
        nr=EndianBinaryReader(io.BufferedReader(Node(self._lazy,node.offset,node.size),buffer_size=1<<16))
        f=ImportHelper.parse_file(nr,self,name,is_dependency=self.is_dependency)
        if isinstance(f,(EndianBinaryReader,SerializedFile.SerializedFile)) and self.environment:self.environment.register_cab(name,f)
        f.flags=getattr(node,'flags',0);self.files[name]=f

def open_bundle(path):
    import UnityPy
    BF.BundleFile.read_fs=read_fs;BF.BundleFile.read_files=read_files
    env=UnityPy.Environment()
    with open(path,'rb') as fh:head=fh.read(4096)
    # BundleFile only needs the header from the reader; give it a streaming reader over the real file
    rdr=EndianBinaryReader(open(path,'rb'))
    bf=BF.BundleFile.__new__(BF.BundleFile);bf._path=path
    BF.BundleFile.__init__(bf,rdr,env,name=path.rsplit('/',1)[-1])
    env.files[bf.name]=bf
    return env,bf
