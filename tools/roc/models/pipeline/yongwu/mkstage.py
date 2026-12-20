"""mkstage.py: final file sets of the Yongwu / M60A3 MLU turret finish.
final/src/<slug>/  = what goes into work/roc-20261125/<slug>/ (the folders stage_roc.py copies; battle sheets at their full size there)
final/stage/       = what goes into the stage: the same files, battle sheets with their top mip levels dropped exactly as stage_roc.py's
                     battle budget step drops them today (same sizes as the staged files, no re-encoding), so a restage gives these bytes.
Inputs: src_fat_<slug>, src_fatlo_<slug> (compose.py + block_island.py with OLD=.../roc-20261125/{slug}/ PRE=src_) and fam_yongwu (block_uv.py)."""
import os,shutil,struct,glob
W='/home/sam/tars/work/ba-dev/replicas/codex/work/';ST=W+'build-inputs/roc-stage/UserData/FAModels/';R=W+'roc-20261125/'
shutil.rmtree('final',ignore_errors=True);rows=[]
for slug in('yongwu','yongwu2'):
    os.makedirs(f'final/src/{slug}');os.makedirs('final/stage',exist_ok=True)
    fs=glob.glob(f'src_fat_{slug}/*.fat')+glob.glob(f'src_fatlo_{slug}/*.fat')+(glob.glob('fam_yongwu/*.fam') if slug=='yongwu' else [])
    for f in sorted(fs):
        n=os.path.basename(f);b=open(f,'rb').read();open(f'final/src/{slug}/{n}','wb').write(b);so=R+slug+'/'+n;to=ST+n
        if n.endswith('.fam'):assert open(so,'rb').read()==open(to,'rb').read() and len(b)==os.path.getsize(to);out=b;d=0
        elif not os.path.exists(to):assert not os.path.exists(so);out=b;d=0   # new file (Arsenal turret normal / mask)
        else:
            w,h,fmt,mips,lin,nb=struct.unpack('<6i',b[4:28]);assert os.path.getsize(so)==len(b),(n,'source size')
            tw,th,tf,tm,tl,tn=struct.unpack('<6i',open(to,'rb').read(28)[4:]);d=mips-tm;assert d>=0 and (w>>d,h>>d,fmt)==(tw,th,tf),(n,w,h,tw,th)
            lv=[((max(1,w>>L)+3)//4)*((max(1,h>>L)+3)//4)*16 for L in range(mips)];assert sum(lv)==nb
            data=b[28+sum(lv[:d]):];out=b'FAT1'+struct.pack('<6i',w>>d,h>>d,fmt,mips-d,lin,len(data))+data;assert len(out)==os.path.getsize(to),(n,'stage size')
        open('final/stage/'+n,'wb').write(out)
        rows.append((slug,n,'REPLACE' if os.path.exists(to) else 'ADD',os.path.getsize(to) if os.path.exists(to) else 0,len(out),os.path.getsize(so) if os.path.exists(so) else 0,len(b),d))
with open('REPLACE-LIST.txt','w') as o:
    o.write('Yongwu / M60A3 MLU turret finish, 20 Dec 2026: files to replace or add. Not applied: needs a yes from Osama or Lateralus.\n')
    o.write('STAGE = work/build-inputs/roc-stage/UserData/FAModels   SOURCE = work/roc-20261125/<slug>   (bytes old -> new; battle sheets: top mip levels dropped in the stage)\n')
    for slug,n,k,a,b,c,e,d in rows:o.write(f'{k:7s} {n}  STAGE {a} -> {b}  SOURCE {slug}/ {c} -> {e}'+(f'  (stage drops {d} mip level{"s" if d>1 else ""})' if d else '')+'\n')
rp=[r for r in rows if r[2]=='REPLACE'];ad=[r for r in rows if r[2]=='ADD']
print('replace',len(rp),'files: stage %.1f MB (same sizes: %s), source %.1f MB (same sizes: %s)'%(sum(r[3] for r in rp)/1e6,all(r[3]==r[4] for r in rp),sum(r[5] for r in rp)/1e6,all(r[5]==r[6] for r in rp)),'| add',len(ad),'files %.1f MB in each place'%(sum(r[4] for r in ad)/1e6))
