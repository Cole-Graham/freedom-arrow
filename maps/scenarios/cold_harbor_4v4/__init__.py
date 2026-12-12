"""[FA] [4v4] Cold Harbor: Lateralus's Tallinn Harbour layout (13 November 2026), with FA conquest and a camera per team.
His spawn facings are kept.
0.2 (Lateralus 14 Nov 2026): Charlie removed; Delta larger and moved. The other zone values are unchanged."""
# Lateralus 23 Nov 2026 (0.9.6): [5v5] -> [4v4] (ranked team queue 2v2/3v3/4v4; mod lobbies still open 5 slots per team).
# Same layout, script and zone values; the new name is a new map ID, so the [5v5] 0.2 names are retired in Runtime.cs.
import uuid
import common as C
NAME='[FA] [4v4] Cold Harbor 0.3'
SKIRMISH_NAME='[FA] [4v4] Cold Harbor Skirmish 0.3'
# Lateralus 2026-11-13; 0.2 removes Charlie (2026-11-14).
# 0.3 (Lateralus 11 Dec 2026, thread Lateralus3: zone values and version bump): A 3 -> 5, B 3 -> 5.
VALUES=dict(Alpha=5,Bravo=5,Delta=2,Echo=3,Foxtrot=3,Golf=3,Hotel=3,India=2,Juliett=2)
LETTERS={n:(n,v) for n,v in VALUES.items()}
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='Tallinn Harbour' and meta['gameVersion'] in C.SOURCE_VERSIONS
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type') in (1,18)],'authored map has a script, units or cameras now. Check this merge.'
    C.strip_editor_teams(objects,meta)
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==ord(o['_dname'][0])-ord('A')+1,o['_dname']
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    assert head['spz']==next(o['_uid'] for o in objects if o.get('_type')==7)
    C.add_team_cameras(objects)
    # The new cameras and look-at tags can land on 69/70/72, which the FA lobby options need.
    if C.GRAFT_UIDS&{o['_uid'] for o in objects}:C.free_uids(objects,nodes)
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Lateralus',desc=C.describe(VALUES),prepare=prepare,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
