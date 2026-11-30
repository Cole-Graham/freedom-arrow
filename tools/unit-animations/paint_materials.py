"""Opaque vehicle paint adjustments for the affected FA model exports."""
import re
import shutil
import json

PAINT_ATLASES = {'ztd05':{0,1,5,6},'z59d1':{0,3,5,9},'ztz80':{1},
                 'ztz98n':{1,3,7,11,12},'ztz99':{0,1}}


def repair_paint(model, materials):
    """Limit the reflected light of opaque painted bodywork in the HDRP mask."""
    corrected=0
    for name,props in materials.items():
        texture=re.search(r'_tex(\d+)\.png\|',name,re.I)
        if not texture or int(texture.group(1)) not in PAINT_ATLASES.get(model,()):continue
        if props.get('alpha')!='OPAQUE' or props.get('unlit'):continue
        old_s=props.get('smoothnessRemap',[0.,1.])
        old_m=props.get('metallicRemap',[0.,1.])
        new_s=[min(old_s[0],.23),min(old_s[1],.47)]
        new_m=[min(old_m[0],.04),min(old_m[1],.14)]
        if old_s==new_s and old_m==new_m:continue
        props.update(smoothnessRemap=new_s,metallicRemap=new_m)
        corrected+=1
    return corrected


def write_material(source, dest):
    model=re.sub(r'(?:_lo)?(?:_static)?(?:_l[12])?$', '', source.name.removesuffix('.mat.json').removeprefix('ol_').removeprefix('m_'))
    if model in PAINT_ATLASES:
        materials=json.loads(source.read_text('utf-8-sig'))
        count=repair_paint(model,materials)
        if count:
            dest.write_text(json.dumps(materials,ensure_ascii=False,indent=1)+'\n','utf8')
            return count
    shutil.copyfile(source,dest)
    return 0
