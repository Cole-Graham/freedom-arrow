"""[FA] [1v1] Meandering River: Lateralus's new 1v1 map on the River terrain, the first FA map on it (1 Jan 2027 15:29 PST,
FA_1v1_Meandering_River_0.1.zip in thread 1580640410185764885: "add this map to the mod, don't include it in ranked / A B - 2 / C D - 5 /
E F G H - 4").
- Saved by the BA 1.5.0.2 editor. No DLC.
- His nine test units (five Stryker ICV, four Stryker ESV) and three waypoints are removed; the editor's Neutral and Spectators teams too.
- The play area is 6000 x 9000 (X 3000 to 9000) of the 9000 x 9000 terrain.
- Each team has 3 ground spawns, 1 helicopter and 1 plane spawn. Spawn point 8 (Bravo, west) faced 70 degrees away from the zones and is turned
  to their centre; the other facings are his. The plane spawns follow the 11 km rule (plane_spawns.py).
- All zones and ground spawns lie on ground that vehicles can reach from every spawn (the game's own navigation grid).
- The start camera sits over each team's ground spawns. Not in the ranked pool. Not checked in game."""
import uuid
import common as C
NAME='[FA] [1v1] Meandering River 0.1'
SKIRMISH_NAME='[FA] [1v1] Meandering River Skirmish 0.1'
VALUES=dict(Alpha=2,Bravo=2,Charlie=5,Delta=5,Echo=4,Foxtrot=4,Golf=4,Hotel=4)
LETTERS={n:(n,v) for n,v in VALUES.items()}
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='River' and head['author']=='Lateralus' and meta['gameVersion']=='1.5.0.2' and head['dlc']==meta['dlc']==[],(head['map'],meta['gameVersion'],head['dlc'])
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type')==18],'authored map has a script or cameras now. Check this merge.'
    C.remove_units_and_waypoints(objects,units=9,waypoints=3)
    C.strip_editor_teams(objects,meta)
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==ord(o['_dname'][0])-ord('A')+1,o['_dname']
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    assert head['spz']==next(o['_uid'] for o in objects if o.get('_type')==7)
    assert C.face_spawn_outliers(objects)=={'Spawn point 8':-70},'only Spawn point 8 faced away from the zones when added'
    C.add_team_cameras(objects,ground=True)
    if C.GRAFT_UIDS&{o['_uid'] for o in objects}:C.free_uids(objects,nodes)
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Lateralus',desc=C.describe(VALUES),prepare=prepare,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
