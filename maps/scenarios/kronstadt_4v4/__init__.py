"""[FA] [4v4] Kronstadt: Lateralus's new 4v4 map on the Kronstadt terrain (20 Dec 2026 14:3x PST, FA_4v4_Kronstadt_0.1.zip in thread
1580640410185764885: "Add this map to the mod / Don't touch the air spawns for this one (unless there is something obviously wrong with them
that you see) / A B C - 3 points / D E F - 2 points / G H I J- 4 points").
- Saved by the BA 1.5.0.1 editor. The map file lists DLC 4 (head and meta 'dlc'): Kronstadt is a DLC 4 terrain. Not checked in game: whether a
  player without it can join.
- No test units, waypoints, script or cameras in the file. The editor's Neutral and Spectators teams are removed. 5 slots per team as authored
  (mod lobbies open 5 per team). The play area (uid 30) is the whole 9000 x 9000 terrain and is already the start zone.
- The ten zones already have their letters, icons, 15 s capture and neutralize-when-contested.
- Spawns: each team has one ground spawn (type 1), two helicopter spawns (4) and two plane spawns (5). No spawn is moved or turned.
  The plane spawns stay as authored (plane_spawns.AS_AUTHORED): all four lanes cross the play area; they are 913-1,198 m outside it, with
  1,461-2,281 m of approach.
  The zones lie on a line 8 km long from north-west (B) to south-east (J), and the spawns face that line, not its middle: spawns 1, 2, 6
  and 7 face 50-104 degrees away from the centre of the zones, but every spawn faces a zone within 14 degrees. The map is on common.SPAWN_FACING_BY_ZONE, so
  the build checks each spawn against the zones themselves (45 degrees from at least one zone).
- One start camera per team over its ground spawn, looking toward the zones. Not in the ranked pool (not asked). Not checked in game."""
import uuid
import common as C
NAME='[FA] [4v4] Kronstadt 0.1'
SKIRMISH_NAME='[FA] [4v4] Kronstadt Skirmish 0.1'
VALUES=dict(Alpha=3,Bravo=3,Charlie=3,Delta=2,Echo=2,Foxtrot=2,Golf=4,Hotel=4,India=4,Juliett=4)
LETTERS={n:(n,v) for n,v in VALUES.items()}
# spawn name -> (team, spawn type, degrees between its facing and the zone it faces most directly). The build stops if the upload's spawns change.
SPAWNS={'Spawn point 1':('Alpha team',1,14),'Spawn point 2':('Alpha team',4,11),'Spawn point 3':('Alpha team',4,1),'Spawn point 4':('Alpha team',5,0),
        'Spawn point 5':('Alpha team',5,0),'Spawn point 6':('Bravo team',1,8),'Spawn point 7':('Bravo team',4,7),'Spawn point 8':('Bravo team',4,1),
        'Spawn point 9':('Bravo team',5,1),'Spawn point 10':('Bravo team',5,2)}
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='Kronstadt' and head['author']=='Lateralus' and meta['gameVersion']=='1.5.0.1' and head['dlc']==meta['dlc']==[4],(head['map'],meta['gameVersion'],head['dlc'])
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type')==18],'authored map has a script or cameras now. Check this merge.'
    C.remove_units_and_waypoints(objects,units=0,waypoints=0)
    C.strip_editor_teams(objects,meta)
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==ord(o['_dname'][0])-ord('A')+1 and o['capTime']==15 and o['forceNeutral'],o['_dname']
        if o.get('_type')==3 and o['_dname'] in ('Alpha team','Bravo team'):assert len(o['players'])==5,(o['_dname'],len(o['players']))
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    assert head['spz']==next(o['_uid'] for o in objects if o.get('_type')==7)==30
    teams={o['_uid']:o['_dname'] for o in objects if o.get('_type')==3}
    got={o['_dname']:(teams[o['team']['id']],o['spawnType2'][0],round(C.spawn_zone_offset(o,objects))) for o in objects if o.get('_type')==10}
    assert got==SPAWNS,('spawns changed. Check this merge.',got)
    C.add_team_cameras(objects,ground=True)
    assert not C.GRAFT_UIDS&{o['_uid'] for o in objects}   # the map ends at 51; the cameras take the next UIDs
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Lateralus',desc=C.describe(VALUES),prepare=prepare,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
