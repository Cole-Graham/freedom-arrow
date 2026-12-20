"""[FA] [3v3] Chernyakhovsky: Osama's 3v3 map on the Chernyakhovsk terrain (20 Dec 2026 01:00 PST, thread 1567745029781454889: "can you see my
Cherny map? can you add our scenario on it? it's a 3v3 map"). Source: his editor save Scenarios/Cherny on Vengeance (18 Dec 23:35, BA 1.5.0.1
editor, no DLC, no script, no cameras, no units, no waypoints, no play area).
- The ten zones were "Objective zone 1-10" with no icon. Letters are my proposal, which he answered with values by letter: A C E (Alpha's
  side, by straight-line distance to each team's ground spawns), B D F (Bravo's side), G H the south and north flank zones, I J the two
  middle zones. Values are his (20 Dec 01:1x PST: "G I J H are 2 pts, A C E B D F are 4").
- The map had no play area (head spz 0), so the whole 9000 x 6000 terrain was playable. The build needs one active play area: one is added
  over the whole terrain (as vanilla Dam and FA Ruda Forest), which keeps what he made.
- All eight spawns already face within 18 degrees of the zones: none is turned. 5 player slots per team as authored. One start camera per
  team between its two ground spawns. His zones had 5 s capture; write_flavor sets the standard 15 s. Time of day is the terrain's default,
  "Night (Default)", as saved. Zone sizes (175-200 across) are his: "I might need to make zones a bit bigger but it's fine for now".
  Not in the ranked pool. Not checked in game."""
import uuid
import common as C
NAME='[FA] [3v3] Chernyakhovsky 0.1'
SKIRMISH_NAME='[FA] [3v3] Chernyakhovsky Skirmish 0.1'
VALUES=dict(Alpha=4,Bravo=4,Charlie=4,Delta=4,Echo=4,Foxtrot=4,Golf=2,Hotel=2,India=2,Juliett=2)
# authored zone -> letter. Pairs mirror through the centre of the zones: A/B, C/D, E/F, G/H, I/J.
ZONES={'Objective zone 8':'Alpha','Objective zone 10':'Bravo','Objective zone 5':'Charlie','Objective zone 6':'Delta','Objective zone 9':'Echo',
       'Objective zone 7':'Foxtrot','Objective zone 3':'Golf','Objective zone 4':'Hotel','Objective zone 1':'India','Objective zone 2':'Juliett'}
LETTERS={z:(n,VALUES[n]) for z,n in ZONES.items()}
TERRAIN=(9000.0,6000.0)   # Chernyakhovsk MapSize; ground height 100 as the vanilla play areas on this terrain
def prepare(game,spec):
    head,nodes,objects,meta=C.read_layout(__file__)
    assert head['map']=='Chernyakhovsk' and head['author']=='Osama Bin Liftin' and meta['gameVersion']=='1.5.0.1' and not head['dlc'] and not meta['dlc'],(head['map'],meta['gameVersion'])
    assert not nodes['b'] and not nodes['c'] and not [o for o in objects if o.get('_type')==18],'authored map has a script or cameras now. Check this merge.'
    C.remove_units_and_waypoints(objects,units=0,waypoints=0)
    C.strip_editor_teams(objects,meta)
    for o in objects:
        if o.get('_type')==15:assert o['ZoneIcon']==0 and not o['hudText'],o['_dname']
    C.letter_zones(objects,LETTERS,[f['name'] for f in spec['flavors']])
    for o in objects:
        if o.get('_type')==15:o['ZoneIcon']=C.letter_icon(o)
        if o.get('_type')==3 and o['_dname'] in ('Alpha team','Bravo team'):assert len(o['players'])==5,(o['_dname'],len(o['players']))
    assert head['spz']==0 and not [o for o in objects if o.get('_type')==7],'authored map has a play area now. Use it instead of the added one.'
    w,h=TERRAIN
    play=dict(pos=C.vec(dict(X=w/2,Y=100,Z=h/2)),scale=C.vec(dict(X=w,Y=1,Z=h)),_locked=True,v=1,_uid=C.new_uid(objects),_type=7,_dname='Playable zone 1')
    objects.append(play);head['spz']=play['_uid']
    assert C.face_spawn_outliers(objects)=={},'spawn facings changed. Check this merge.'
    C.add_team_cameras(objects,ground=True)
    assert not C.GRAFT_UIDS&{o['_uid'] for o in objects}   # the map ends at 60; the play area and cameras take 61-65
    return C.extract_layout(objects),(head,nodes,objects,meta)
SPEC=dict(author='Osama Bin Liftin',desc=C.describe(VALUES),prepare=prepare,flavors=[
    dict(name=NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),kind=2,public=True,deploy_target=136,deploy_pin='in2'),
    dict(name=SKIRMISH_NAME,guid=str(uuid.uuid5(uuid.NAMESPACE_URL,SKIRMISH_NAME)),kind=3,public=False)])
def build(game,out):C.build_pair(game,out,SPEC)
