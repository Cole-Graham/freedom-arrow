"""Extract the vanilla UnitV3 virtual-detail normal (_VirtualDetailNormal of TU_22M3_Body / US_UH-1Y_Body*, path_id -4517434391669259093)."""
import glob,UnityPy,time,os
B=glob.glob('/home/sam/tars/work/ba-dev/game/BrokenArrow_Data/StreamingAssets/aa/PC/units_assets_all_*.bundle')[0];t=time.time();env=UnityPy.load(B)
for o in env.objects:
        if o.path_id==-4517434391669259093:
            x=o.read();im=x.image;print(x.m_Name,x.m_Width,x.m_Height,x.m_TextureFormat,im.mode,round(time.time()-t,1),'s');im.save(os.environ.get('OUT','.')+'/FA_ROC_VIRTUALDETAIL_N.png');raise SystemExit
print('not found')
