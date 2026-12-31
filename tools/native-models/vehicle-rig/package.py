"""blender -b --python package.py : lays out the Unity folder of the Ares (FBX, textures, door animation + controller, link list). Opening it in Unity and making the prefabs comes after."""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/ares-native')
from common import *
import shutil,json,uuid,math
P=A+'unity/Assets/FreedomArrow/Vehicles/UK_Ares/'
for d in('Models','Textures','Animation'):os.makedirs(P+d,exist_ok=True)
for f in os.listdir(A+'fbx'):shutil.copy(A+'fbx/'+f,P+'Models/')
def img(src,dst,normal=False,nc=False):
    m=bpy.data.images.load(src);m.colorspace_settings.name='Non-Color' if normal or nc else 'sRGB';w,h=m.size;a=np.empty(w*h*4,'f4');m.pixels.foreach_get(a)
    if normal:
        a=a.reshape(-1,4);x=a[:,:2]*2-1;a[:,2]=np.sqrt(np.clip(1-(x**2).sum(1),0,1))/2+.5;a[:,3]=1;o=bpy.data.images.new('o',w,h,alpha=False);o.colorspace_settings.name='Non-Color';o.pixels.foreach_set(a.ravel());o.filepath_raw=P+'Textures/'+dst;o.file_format='PNG';o.save()
    else:shutil.copy(src,P+'Textures/'+dst)
    print('PKG',dst,w,h,'mean',np.round(a.reshape(-1,4).mean(0),2).tolist())
F3=W+'uk-packs-1229/fin3/ares/'
for k,n in(('Default',''),('Desert','_Desert'),('Green_and_black','_GreenBlack'),('Winter','_Winter')):img(SRC+f'bt_{k}_c.png',f'UK_Ares_battle_c{n}.png')
img(SRC+'bt_n.png','UK_Ares_battle_n.png',1);img(F3+'new/m_ares_lo_static_tex0_mask.png','UK_Ares_battle_mask.png',nc=1)
for i,n in enumerate(('Body','Kits','Running')):img(F3+f'png/m_ares_static_tex{i}.png',f'UK_Ares_{n}_c.png');img(F3+f'png/m_ares_static_tex{i}_n.png',f'UK_Ares_{n}_n.png',1);img(F3+f'new/m_ares_static_tex{i}_mask.png',f'UK_Ares_{n}_mask.png',nc=1)
for f in sorted(os.listdir(A+'tex')):shutil.copy(A+'tex/'+f,P+'Textures/')
V=W+'assetripper-20261107/export-proj/ExportedProject/Assets/';g=lambda n:uuid.uuid5(uuid.NAMESPACE_URL,'freedomarrow/UK_Ares/'+n).hex
clip=open(V+'AnimationClip/Embark_5.anim').read();ang=math.radians(-105)/2;q=lambda s,c:'{x: 0, y: %.7f, z: 0, w: %.7f}'%(s,c)
key=lambda t,s,c:f'''      - serializedVersion: 3
        time: {t}
        value: {q(s,c)}
        inSlope: {{x: 0, y: 0, z: 0, w: 0}}
        outSlope: {{x: 0, y: 0, z: 0, w: 0}}
        tangentMode: 0
        weightedMode: 0
        inWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}}
        outWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}}
'''
i,j=clip.index('  m_RotationCurves:'),clip.index('  m_CompressedRotationCurves:')
clip=clip[:i]+'  m_RotationCurves:\n  - curve:\n      serializedVersion: 2\n      m_Curve:\n'+key(0,0,1)+key(1,math.sin(ang),math.cos(ang))+'      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    path: root/body/door\n'+clip[j:]
i,j=clip.index('  m_ClipBindingConstant:'),clip.index('  m_AnimationClipSettings:');clip=(clip[:i]+'  m_ClipBindingConstant:\n    genericBindings: []\n    pptrCurveMapping: []\n'+clip[j:]).replace('m_Name: Embark','m_Name: UK_Ares_Door')
idle=open(V+'AnimationClip/Default.anim').read().replace('m_Name: Default','m_Name: UK_Ares_Idle')
import re
gm={x:re.search(r'guid: (\w+)',open(V+'AnimationClip/'+x+'.anim.meta').read())[1] for x in('Embark_5','Default')}
ct=open(V+'AnimatorController/RU_BPM97.controller').read().replace('m_Name: RU_BPM97','m_Name: UK_Ares').replace(gm['Embark_5'],g('door')).replace(gm['Default'],g('idle'));left=set(re.findall(r'guid: (\w+)',ct))-{g('door'),g('idle')};print('PKG controller, other references left:',left)
for n,t,k,imp in(('UK_Ares_Door.anim',clip,'door','7400000'),('UK_Ares_Idle.anim',idle,'idle','7400000'),('UK_Ares.controller',ct,'controller','9100000')):
    open(P+'Animation/'+n,'w').write(t);open(P+'Animation/'+n+'.meta','w').write(f'fileFormatVersion: 2\nguid: {g(k)}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: {imp}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
J=json.load(open(A+'joints.json'));r=lambda p:'(%s)'%', '.join('%.4f'%x for x in p);w=lambda s:', '.join(f'{s}R{i:03d}' for i in range(12))
susp='\n'.join(f'| {s}{i:03d} | {1 if s=="L" else 2} | {i} | {r(J[f"{s}{i:03d}"])} |' for s in'LR' for i in range(1,8))
open(P+'LINKS.md','w').write(f'''# UK Ares: what to link in the prefabs

Not opened in Unity yet. Positions are Unity metres; every bone has rotation 0. The vanilla example to keep open beside it is `US_AMPV`.

## Hull prefab (`Models/UK_Ares.fbx`; Armory: `UK_Ares_armory.fbx`)

- Children of `Chassis`, as in vanilla: `BaseArmor`, `Armored`, `L_Track`, `R_Track`. `Armored` starts switched off.
- LOD Group 0.1 / 0.04 / 0.005 / 0.0015 with `*_LOD0`, `*_LOD1`, `*_LOD2`, `LOD3`. The Armory hull has one level.
- `UnitPrefabRoot`: root = `root`, body = `root/body`, all renderers.
- `AnimationManager` wheels, left: {w("L")}. Right: {w("R")}. Tracks: `L_Track`, `R_Track` (level 0). `TracksSpeed` -1.5 (vanilla -2 with 4.08 repeats per metre; our sheet has 2.94). WheelSpeed 70 as the AMPV; compare in motion.
- Suspension, `_maxStroke` 0.2:

| Bone | Side | Axis | DefaultPosition |
|---|---|---|---|
{susp}

- `AnimationHub`: `MathConnect` antenna_0, antenna_1 (root `body`); `DustVFX` dust_point_left, dust_point_right; `ShowVFX` exhaust; `SpawnVFX` death; `ModelReplace` -> `Destroyed_Ares`; `AnimatorConnect` EmbarkStart, EmbarkEnd, Unload, UnloadEnd.
- Animator: `Animation/UK_Ares.controller` (rear door, 1 s, 105 degrees). In the Armory the game plays the same triggers.
- `Entrances` with a Box Collider: `Entrance_door`. Four seats.

## Station prefab (`Models/UK_Ares_station.fbx`; Armory: `UK_Ares_station_armory.fbx`)

- `UnitPrefabTurretInfo` on `turret_0`: weapon `weapon_0`, shell point `weapon_0/shell_spawn_0`. Box Collider on `turret_0`.
- LOD Group 0.1 / 0.04 / 0.001.
- `AnimationHub` `_demoState`: `AxisRandom` on `turret_0` and `weapon_0`, so that it moves in the Armory.

## Wreck (`Models/Destroyed_Ares.fbx`)

- LOD Group with `Destroyed_Ares_LOD0` to `_LOD2`.

## Materials

`UK_Ares_battle` (4 paints), `UK_Ares_Track` (repeats, scrolls), `UK_Ares_Body`, `UK_Ares_Kits`, `UK_Ares_Running` (Armory), `UK_Ares_wreck`, `UK_Ares_wreck_track`. Mask: metal R, shade G, shine A. Normal maps: import as Normal map.
''')
print('PKG done')
