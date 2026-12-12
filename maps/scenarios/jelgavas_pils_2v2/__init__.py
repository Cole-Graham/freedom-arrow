"""[FA] [2v2] Jelgavas Pils: Lateralus's Jelgavas Pils layout on the Jelgava terrain (27 November 2026, FA_2v2_Jelgavas_Pils_0.1.zip in thread
1572962048705429598), with FA conquest and a camera per team.
Lateralus 27 Nov 2026: "add this map to the mod / A B - 2 points / C D - 4 points".
- His nine test units (Konkurs, BTR-82A, Stryker ESV and ICV) and three waypoints are removed; the editor's Neutral and Spectators teams too.
- 2 ground, 1 helicopter and 1 air spawn per team. The start camera sits between each team's two ground spawns (C.add_team_cameras(ground=True)).
- Bravo's Spawn point 5 (ground) faced 51 degrees away from the zones; it now faces them. His other facings are kept.
- No DLC listed. Not checked in game.
0.2 (Lateralus 1 Dec 2026: "give the 2v2 version of Jelgavas Pils the same new Alpha position update. Make sure all of them are version
bumped"): zone Alpha takes the position and rotation of Alpha in his [1v1] Jelgavas Pils 0.2 (4492.8, 4235.2 -> 4520.6, 4099.0; turned
about 4.6 degrees; size 1200 x 500 unchanged). Everything else as 0.1."""
import uuid
import common as C
NAME='[FA] [2v2] Jelgavas Pils 0.3'
SKIRMISH_NAME='[FA] [2v2] Jelgavas Pils Skirmish 0.3'
# Alpha from FA_1v1_Jelgavas_Pils_0.2 (Lateralus 1 Dec 2026).
ALPHA_POS={'X':4520.556,'Y':99.99995,'Z':4098.99854,'SqrMagnitude':37247216.0}
ALPHA_ROTATE={'X':0.0,'Y':0.675876856,'Z':0.0,'W':0.7370146}
# 0.3 (Lateralus 11 Dec 2026, thread Lateralus3: zone values and version bump): A 2 -> 3, B 2 -> 3, C 4 -> 5, D 4 -> 5.
VALUES=dict(Alpha=3,Bravo=3,Charlie=5,Delta=5)
LETTERS={n:(n,v) for n,v in VALUES.items()}
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='Jelgava' and meta['gameVersion'] in C.SOURCE_VERSIONS and not head['dlc'] and not meta['dlc']
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type')==18],'authored map has a script or cameras now. Check this merge.'
    alpha=next(o for o in objects if o.get('_type')==15 and o['_dname']=='Alpha')
    assert (alpha['pos']['X'],alpha['pos']['Z'])==(4492.789,4235.15869) and (alpha['scale']['X'],alpha['scale']['Z'])==(1200.0,500.0),alpha['pos']
    alpha['pos']=dict(ALPHA_POS);alpha['rotate']=dict(ALPHA_ROTATE)
    C.remove_units_and_waypoints(objects,units=9,waypoints=3)
    C.strip_editor_teams(objects,meta)
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==ord(o['_dname'][0])-ord('A')+1,o['_dname']
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    assert head['spz']==next(o['_uid'] for o in objects if o.get('_type')==7)
    assert C.face_spawn_outliers(objects)=={'Spawn point 5':51}
    C.add_team_cameras(objects,ground=True)
    if C.GRAFT_UIDS&{o['_uid'] for o in objects}:C.free_uids(objects,nodes)
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Lateralus',desc=C.describe(VALUES),prepare=prepare,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
