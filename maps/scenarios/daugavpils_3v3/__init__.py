"""[FA] [3v3] Daugavpils: Lateralus's new 3v3 map on the Daugavpils terrain (6 Dec 2026, FA_3v3_Daugavpils_0.1.zip in thread 1577770382537134193:
"add this map to the mod / A B C D - 2 points / E F G H - 4 points / I J - 8 points / Keep the 5 second capture time on I J (exception to the
standard 15 seconds)").
- The file was saved by the BA 1.3.0.1 editor (the other FA maps: 1.2.2 / 1.2.2.1); the build stamps C.GAME_VERSION as for every map.
- His ten test units (4 Stryker ICV/ESV pairs ... : 3 Stryker ICV, 2 Stryker ESV, 3 BTR-82A, 2 BTR-90; type 1) are removed; no waypoints; the
  editor's Neutral and Spectators teams too. 5 players and 5 spawns per team as authored.
- Golf was saved with the A icon (ZoneIcon 1); it gets G (7) like every other zone's letter. The play area (uid 31) becomes the start zone
  (head spz was 0), as for Bay of Winds.
- India and Juliett keep 5 s capture (CAP_SECONDS below); every other zone gets the standard 15 s in write_flavor.
- DLC 3 listed, like Coal Mountain and Jelgava. Not checked in game."""
import uuid
import common as C
NAME='[FA] [3v3] Daugavpils 0.1'
SKIRMISH_NAME='[FA] [3v3] Daugavpils Skirmish 0.1'
VALUES=dict(Alpha=2,Bravo=2,Charlie=2,Delta=2,Echo=4,Foxtrot=4,Golf=4,Hotel=4,India=8,Juliett=8)
LETTERS={n:(n,v) for n,v in VALUES.items()}
CAP_SECONDS={'India':5.0,'Juliett':5.0}
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='Daugavpils' and head['author']=='Lateralus' and meta['gameVersion']=='1.3.0.1' and head['dlc']==meta['dlc']==[3],(head['map'],meta['gameVersion'])
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type')==18],'authored map has a script or cameras now. Check this merge.'
    C.remove_units_and_waypoints(objects,units=10,waypoints=0)
    C.strip_editor_teams(objects,meta)
    golf=[o for o in objects if o.get('_type')==15 and o['_dname']=='Golf'];assert len(golf)==1 and golf[0]['ZoneIcon']==1;golf[0]['ZoneIcon']=7
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==ord(o['_dname'][0])-ord('A')+1,o['_dname']
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    for o in objects:
        if o.get('_type')==3 and o['_dname'] in ('Alpha team','Bravo team'):assert len(o['players'])==5,(o['_dname'],len(o['players']))
    pz=[o['_uid'] for o in objects if o.get('_type')==7];assert len(pz)==1;head['spz']=pz[0]
    C.face_spawns_to_objectives(objects)
    C.add_team_cameras(objects)
    # The new cameras take UIDs 68-71 here (the map ends at 67), and the conquest graft needs 69, 70 and 72. free_uids moves a UID to max+1,
    # which can be 72 again (69 -> 72), so it runs until none is left.
    while C.GRAFT_UIDS&{o['_uid'] for o in objects}:C.free_uids(objects,nodes)
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Lateralus',desc=C.describe(VALUES),prepare=prepare,cap_seconds=CAP_SECONDS,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
