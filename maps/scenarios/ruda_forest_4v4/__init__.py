"""[FA] [4v4] Ruda Forest: Lateralus's new 4v4 map on the Ruda terrain (7 Dec 2026, FA_4v4_Ruda_Forest_0.1.zip in thread 1572962048705429598:
"add this map to the mod, queue it up for 0.9.11-rc.3 / it should be in ranked / A B C D E - 2 Points / F G - 4 Points / H I - 3 points /
J K L M - 4 points / N O - 8 points").
- Saved by the BA 1.3.0.1 editor, like Daugavpils; the build stamps C.GAME_VERSION as for every map. No DLC.
- His 11 test units (5 BTR-82A, 6 Stryker ICV; type 1) are removed; no waypoints; the editor's Neutral and Spectators teams too. 5 slots per
  team as authored (mod lobbies open 5 per team, as Cold Harbor). His spawn facings are kept except spawns 1, 4 and 7, which faced
  47-54 degrees away from the zones and are turned to face them (build check: 45). The play area (uid 32) is already the start zone.
- All 15 zones keep the standard 15 s capture. Not checked in game."""
import uuid
import common as C
NAME='[FA] [4v4] Ruda Forest 0.1'
SKIRMISH_NAME='[FA] [4v4] Ruda Forest Skirmish 0.1'
VALUES=dict(Alpha=2,Bravo=2,Charlie=2,Delta=2,Echo=2,Foxtrot=4,Golf=4,Hotel=3,India=3,Juliett=4,Kilo=4,Lima=4,Mike=4,November=8,Oscar=8)
LETTERS={n:(n,v) for n,v in VALUES.items()}
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='Ruda' and head['author']=='Lateralus' and meta['gameVersion']=='1.3.0.1' and not head['dlc'] and not meta['dlc'],(head['map'],meta['gameVersion'])
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type')==18],'authored map has a script or cameras now. Check this merge.'
    C.remove_units_and_waypoints(objects,units=11,waypoints=0)
    C.strip_editor_teams(objects,meta)
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==ord(o['_dname'][0])-ord('A')+1,o['_dname']
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    assert head['spz']==next(o['_uid'] for o in objects if o.get('_type')==7)
    # Three spawns faced 47-54 degrees away from the zones; the build check allows 45. Only those three are turned (as Jelgava / Coal Mountain).
    assert C.face_spawn_outliers(objects)=={'Spawn point 1':-50,'Spawn point 4':-47,'Spawn point 7':54},'spawn facings changed. Check this merge.'
    C.add_team_cameras(objects)
    # The authored map uses UIDs up to 81, including 69 and 72 (units, removed above); new cameras can land on 69/70/72, which the
    # conquest graft needs, and free_uids can move a UID onto 72 again, so it runs until none is left (as Daugavpils).
    while C.GRAFT_UIDS&{o['_uid'] for o in objects}:C.free_uids(objects,nodes)
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Lateralus',desc=C.describe(VALUES),prepare=prepare,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
