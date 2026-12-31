"""per vehicle from the built files: what is drawn at each level (hull + turret + base armour), bones each skin follows, objects, triangles, textures, file size. nums.py PULL"""
import sys,os,glob,UnityPy,collections
D=sys.argv[1].rstrip('/')+'/';OLD='../build-inputs/native-sets/0.2.207/Native/USRU2/fa_usru2_assets_fa_usru2_';N=D+'fa_ukv_assets_fa_ukv_'
def look(name,files,shared):
    lev=collections.defaultdict(lambda:[0,0,0,0,0]);tex={};go=mb=0;size=0
    for f in files+shared:
        e=UnityPy.load(f);O={o.path_id:o for o in e.objects};R={i:o.read_typetree() for i,o in O.items() if o.type.name in('GameObject','Transform','SkinnedMeshRenderer','MeshRenderer','MeshFilter','LODGroup','Mesh','Texture2D')};size+=os.path.getsize(f)
        T={R[i]['m_GameObject']['m_PathID']:i for i in R if O[i].type.name=='Transform'};MF={R[i]['m_GameObject']['m_PathID']:R[i]['m_Mesh']['m_PathID'] for i in R if O[i].type.name=='MeshFilter'}
        def up(g):
            while 1:
                yield R[g]['m_Name'];p=R[T[g]]['m_Father']['m_PathID']
                if not p:return
                g=R[p]['m_GameObject']['m_PathID']
        for i in R:
            t=O[i].type.name
            if t=='GameObject' and not any('Destroyed' in x for x in up(i)):go+=1
            if t=='Texture2D':tex[R[i]['m_Name']]=(R[i]['m_CompleteImageSize'],R[i]['m_Width'],'wreck' if ('Rust' in R[i]['m_Name'] or 'wreck' in R[i]['m_Name']) else 'track' if 'rack' in R[i]['m_Name'] else 'body')
            if t!='LODGroup':continue
            path=list(up(R[i]['m_GameObject']['m_PathID']))
            if any('Destroyed' in x or 'Brat' in x or 'TOW' in x for x in path):continue
            for k,l in enumerate(R[i]['m_LODs']):
                for x in l['renderers']:
                    r=R.get(x['renderer']['m_PathID'])
                    if r is None:continue
                    g=r['m_GameObject']['m_PathID']
                    if any('Brat' in y for y in up(g)):continue
                    sk='m_Bones' in r;m=r['m_Mesh']['m_PathID'] if sk else MF.get(g,0)
                    if m not in R:continue
                    q=lev[k];q[0]+=1;q[1]+=len(r['m_Materials']);q[2]+=sk;q[3]+=len(r['m_Bones']) if sk else 0;q[4]+=sum(s['indexCount']//3 for s in R[m]['m_SubMeshes'])
        mb+=sum(o.type.name=='MonoBehaviour' for o in e.objects)
    print('==',name,'files KB',size//1024,'objects',go,'game scripts',mb)
    for k in sorted(lev):print('   level',k,'drawn parts %d, draws %d, skinned %d, bone links %d, triangles %d'%tuple(lev[k]))
    s=collections.Counter()
    for n,(b,w,c) in tex.items():s[c]+=b
    print('   textures MiB',{k:round(v/2**20,2) for k,v in s.items()},'total',round(sum(s.values())/2**20,2))
if __name__=='__main__':
    look("today",[OLD+'ukajaxv2.bundle',OLD+'t_ajaxv2_sight.bundle'],glob.glob(OLD+'shared_m_ajaxv2_lo*'))
    S=glob.glob(N+'shared_m_ajaxv2_lo*');look('N1',[N+'ukajaxn1.bundle',N+'t_ajaxn_sight.bundle'],S);look('N2',[N+'ukajaxn2.bundle',N+'t_ajaxn_sight.bundle'],S)
    look('today Armory',[OLD+'ukajaxv2_armory.bundle',OLD+'t_ajaxv2_sight.bundle'],glob.glob(OLD+'shared_m_ajaxv2_lo*'));look('N1 Armory',[N+'ukajaxn1_armory.bundle',N+'t_ajaxn_sight_armory.bundle'],glob.glob(N+'shared_m_ajaxv2_static*')+S)
