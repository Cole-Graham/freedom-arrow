"""mkrun.py RUNDIR TANK.. : everything one Unity run needs (specs, units, builder, FBX, sheets), for several tanks at once. Addresses are test ones in the set UKV (FA/UKV/<tank>); the real set gets the same specs later"""
import json,shutil,os,glob,sys
H=os.path.dirname(os.path.abspath(__file__))+'/';R=H+sys.argv[1]+'/';shutil.rmtree(R,ignore_errors=True);os.makedirs(R+'in');[shutil.copy(H+'../unity/'+f,R) for f in('BuildVehicle.cs','BuildRocNative.cs')];U=[]
for k in sys.argv[2:]:
    C=json.load(open(H+f'tanks/{k}.json'));J=json.load(open(H+k+'/joints.json'));K=C['name'];V=R+f'veh/{K}/';[os.makedirs(V+x) for x in('Models','Textures')];own='links' in C;WH=bool(C.get('wheeled'));P=C['points'];slug=k+'own'
    def mats(f,kind,sh=None):      # sh: other sheets in the same layout ("battle_sheets": a battle model made from the Armory one must not draw the Armory's 100 MiB)
        ts=sorted({os.path.basename(x)[:-4].split('_')[-1] for x in glob.glob(H+f'../in/{f}_tex?.fat')});ts=[t for t in ts if any(t in open(x,'rb').read().decode('latin1') for x in [H+f'../in/{f}.fam'])];sh=sh or f;m=[dict(slot=f'{K}_{kind}_{t}',tex=f'{sh}_{t}.png',matflat=f'{sh}.matflat.json') for t in ts]
        [shutil.copy(x,R+'in/') for t in ts for x in glob.glob(H+f'../in/{sh}_{t}.fat')+glob.glob(H+f'../in/{sh}_{t}_n.fat')+glob.glob(H+f'../in/{sh}_{t}_mask.fat')];shutil.copy(H+f'../in/{sh}.matflat.json',R+'in/');return m
    base=dict(folder=f'Assets/FAVehicles/{K}',keep=[dict(name='VFXPoint_OnSmokeAbility',at=[0,4.5,7.0],yaw=0)],turn=[dict(name='exhaust',at=[0,0,0],yaw=180)],arms=J['roadL'],wheels=J['roadL'] if WH else J['roadL']+2,firstWheel=int(WH),maxStroke=.2,wheelSpeed=90,wreckName=f'Destroyed_{K}',wreckHeights=[.1,.01,.0015],lodCenter=C['lod']['center'],turretBox=C['turretBox'],guns=C.get('guns',[]))
    trk=[dict(slot=K+'_Track',png=K+'_Track')] if own else []
    wm=[dict(slot=K+'_wreck',png=K+'_wreck',smoothness=.15)]+([] if WH else [dict(slot=K+'_wreck_track',png=K+'_wreck_track',smoothness=.15)])
    json.dump(dict(base,fbx=K,wreck=f'Destroyed_{K}',wreckSlot=K+'_wreck',mats=mats(C['battle'],'battle',C.get('battle_sheets'))+trk+wm,lodSize=C['lod']['size'],heights=[.1,.04,.005,.002],tracksSpeed=0 if WH else C['trackSpeed']),open(R+f'in/{slug}.json','w'),indent=1)
    json.dump(dict(base,fbx=K+'_armory',wreck='',mats=mats(C['armory'],'armory'),lodSize=0,heights=[.0001],tracksSpeed=0 if (own or WH) else C['trackSpeed']),open(R+f'in/{slug}_armory.json','w'),indent=1)
    U+=[dict(name=f'{k} own rig',unit=0,slug=slug+a,address=f'FA/UKV/{slug}{a}',body=C.get('prefab','Assets/Rip/Resources_moved/ModelPrefabs/US/US_M1A2C.prefab'),fams=[],yaw=0,scale=1,offset=[0,0,0],dustPoint=[],turrets=[],vehicle=f'{slug}{a}.json') for a in('','_armory')]
    [shutil.copy(H+k+f'/fbx/{f}.fbx',V+'Models/') for f in(K,K+'_armory','Destroyed_'+K)];[shutil.copy(x,V+'Textures/') for x in glob.glob(H+k+f'/tex/{K}_*.png')]
json.dump(dict(units=U),open(R+'units.json','w'),indent=1);print(*sorted(x[len(R):] for x in glob.glob(R+'**',recursive=True) if os.path.isfile(x)),sep='\n')
