"""the before / after sheet from the BUILT files: today's Ajax v2, N1 (belt), N2 (modelled links); turret 0 / 70 / 180, far level, wreck, station with bar armour. sheet.py PULLDIR"""
import sys,os,json,glob,shutil,struct,re,numpy as np
W='/home/sam/tars/work/ba-dev/replicas/codex/work/';os.chdir(W);D=sys.argv[1].rstrip('/')+'/';sys.path[:0]=[W+'ajax-native']
import posed2,posed,pose,UnityPy
from pathlib import Path
from PIL import Image
A=W+'ajax-native/';P=Path(A+'png');P.mkdir(exist_ok=True);pose.P=P;L=Path(A+'look');L.mkdir(exist_ok=True);sx=lambda x:struct.pack('<i',len(x.encode()))+x.encode()
for f in glob.glob(D and A+'run1/veh/UK_Ajax/Textures/*_c.png'):
    b=Path(f).name[:-6];shutil.copy(f,P/(b+'.png'));[shutil.copy(f[:-6]+x,P/(b+x)) for x in('_n.png','_mask.png') if os.path.exists(f[:-6]+x)]
OLD=W+'build-inputs/native-sets/0.2.207/Native/USRU2/fa_usru2_assets_fa_usru2_'
def wreck_today():
    f=OLD+'ukajaxv2.bundle';t=next(x for x in posed2.load(f) if x.name=='Destroyed_Bradley');e=UnityPy.load(f)
    for o in e.objects:
        if o.type.name=='Texture2D':
            d=o.read()
            if d.m_Name.startswith('__Rust'):
                im=d.image.convert('RGBA');k={'BaseMap':'','Normal':'_n','MaskMap':'_mask'}[d.m_Name.split('_')[3]]
                if k=='_n':r,g,b,a=im.split();im=Image.merge('RGB',(a,g,Image.new('L',im.size,255))) if a.getextrema()!=(255,255) else im.convert('RGB')
                im.save(P/('Destroyed_unit'+k+'.png'))
    return posed2.draw([t],0)
def fam(out,parts,emis=None):
    b=b'FAM1'+struct.pack('<i',1)+sx('root')+struct.pack('<i',len(parts));mj={}
    for m,p,n,uv,t,_ in parts:
        s=re.sub(r'^FAM_|_[0-9a-f]{8}$','',m) or 'm_ajaxv2_lo_static_tex0';s=s.removesuffix('.png');pose.png(s);mj[s+'.png|1.0000,1.0000,1.0000,1.0000']=dict(metallic=1 if (P/(s+'_mask.png')).exists() else 0,smoothness=0 if (P/(s+'_mask.png')).exists() else .15)
        b+=sx(s+'.png')+struct.pack('<4f',1,1,1,1)+struct.pack('<i',len(p))+p.astype('<f4').tobytes()+n.astype('<f4').tobytes()+uv.astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<i4').tobytes()
    o=L/(out+'.fam');o.write_bytes(b);o.with_suffix('.mat.json').write_text(json.dumps(mj));return dict(fam=str(o),dir=str(P))
SH=glob.glob(D+'*_shared_*_mat.bundle');O=[];V=[]
def add(n,parts,dist=11.5,az=-40,el=20,aim=(0,0,1.3)):O.append(fam(n,parts));V.append(dict(out=str(L/(n+'.jpg')),only=[len(O)-1],az=az,el=el,dist=dist,aim=list(aim),lens=50));print(n,'parts',len(parts),'triangles',sum(len(x[4]) for x in parts))
if __name__=='__main__':
    for tag,y,p in(('0',0,0),('70',70,15),('180',180,0)):
        add('old_'+tag,posed.model(OLD,'ukajaxv2','t_ajaxv2_sight',('BaseArmor',),y,p)[0])
        for h in('ukajaxn1','ukajaxn2'):add(h[-2:]+'_'+tag,posed2.vehicle(D,h,'t_ajaxn_sight',y,p,arms=dict(L001=.12,L003=-.05,L005=.1,L007=-.04) if tag=='70' else None,shared=SH)[0])
    add('old_far',posed.model(OLD,'ukajaxv2','t_ajaxv2_sight',('BaseArmor',),0,0,level=2)[0]);[add(h[-2:]+'_far',posed2.vehicle(D,h,'t_ajaxn_sight',level=2,shared=SH)[0]) for h in('ukajaxn1','ukajaxn2')]
    add('old_wreck',wreck_today());w=[t for t in posed2.load(D+'fa_ukv_assets_fa_ukv_ukajaxn1.bundle',SH) if t.name=='Destroyed_Ajax'];add('n1_wreck',posed2.draw(w,0));w=[t for t in posed2.load(D+'fa_ukv_assets_fa_ukv_ukajaxn2.bundle',SH) if t.name=='Destroyed_Ajax'];add('n2_wreck',posed2.draw(w,0))
    add('old_cage',posed.model(OLD,'ukajaxv2','t_ajaxv2_rws',('Brat',),-60,10)[0],12.5);[add(h[-2:]+'_cage',posed2.vehicle(D,h,'t_ajaxn_rws',-60,10,kit='Brat',shared=SH)[0],12.5) for h in('ukajaxn1','ukajaxn2')]
    json.dump({'objects':O,'views':V,'size':[840,560],'samples':16,'threads':8},open(L/'job.json','w'))
