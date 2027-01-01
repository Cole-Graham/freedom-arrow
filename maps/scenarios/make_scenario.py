"""Build every FA scenario. Map-specific data lives in sibling modules; each map's size and ranked pool live in ../maps.json."""
from pathlib import Path
import argparse, json, re, sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
import highway_2v2, chkalovsk_2v2, dead_center_1v1, dead_center_2v2, airport_4v4, baltiisk_3v3, dam_3v3, oil_rush_4v4, cold_harbor_4v4, kadaga_military_base_1v1, klaipeda_rift_1v1, jelgavas_pils_1v1, chernyakhovsky_1v1, bay_of_winds_3v3, coal_mountain_2v2, below_the_mountain_1v1, mountain_1v1, jelgavas_pils_2v2, daugavpils_3v3, pve, ruda_forest_4v4, chernyakhovsky_3v3, kronstadt_4v4, meandering_river_1v1
MAPS=(dead_center_2v2, dead_center_1v1, chkalovsk_2v2, highway_2v2, airport_4v4, baltiisk_3v3, dam_3v3, oil_rush_4v4, cold_harbor_4v4, kadaga_military_base_1v1, klaipeda_rift_1v1, jelgavas_pils_1v1, chernyakhovsky_1v1, bay_of_winds_3v3, coal_mountain_2v2, below_the_mountain_1v1, mountain_1v1, jelgavas_pils_2v2, daugavpils_3v3, ruda_forest_4v4, chernyakhovsky_3v3, kronstadt_4v4, meandering_river_1v1)
SIZES=('1v1','2v2','3v3','4v4')
# Written next to the scenario folders; package.py ships it as UserData/FreedomArrow/maps.json (the game and the ranked hub read it).
REGISTRY_OUT='_maps.json'
# Player vs. AI twins (Lateralus 17 Dec 2026, thread Lateralus2: "if its a vs. AI lobby then it will load the version of that map that supports
# enemy AI"; bots added and removed in the lobby, on either team). The game makes a player a bot in the match only when the map's own player
# slot is a bot slot (PlayerData.IsBot) and no human holds it (PlayerInfo.IsBot = _isBotSlot && no network client, GameAssembly 1.5.0); a
# lobby bot on a normal slot is dropped at the start (dev.7 test, 17 Dec: all 10 players bot=False). So every online map gets a twin,
# "<name before the version> vs AI <version>", with every Alpha / Bravo player object a bot slot. The lobby slots stay open (meta bot=False):
# humans sit in them as before, the host adds or removes bots (VsAiLobby.cs), and the runtime loads the twin in a Player vs. AI lobby. Twins
# are hidden from the map lists; zone values equal the base map's (settings.json).
def twin_name(name):
    base,ver=name.rsplit(' ',1);return f'{base} vs AI {ver}'
# "vs AI DeepSeek" twins (Osama 23 Dec 2026, thread 1567745029781454889: "make a new dev version that has some 2v2 vs Chatgpt? and give chatgpt 2x
# income", then "lets make them 3v3"): a second twin of each map with "deepseek" in maps.json (every 3v3 map). The runtime knows them by name (VsAiLobby.IsGpt): DeepSeek leads the side
# without players, that side has 1.5 x starting points and income (2 x income until dev.4). In every build since 0.9.16-rc.2 (dev builds only before).
def gpt_name(name):
    base,ver=name.rsplit(' ',1);return f'{base} vs AI DeepSeek {ver}'   # "vs AI ChatGPT" until 1.0.0-dev.11; DeepSeek leads them since 0.9.16 (Osama 29 Dec 2026: "the deepseek maps still say chatgpt")
# Osama 31 Dec 2026 (17:5x and 18:16, "Deep seek 1v1 is ok"): 1v1, 2v2 and 4v4 too. Which maps: "deepseek" in ../maps.json.
def gpt_maps():
    src=json.loads((Path(__file__).resolve().parent.parent/'maps.json').read_text())['maps'];return [m for m in MAPS if src[m.__name__].get('deepseek')]
# "Bot income" (Lateralus 28 Dec 2026, thread 1568104480459722894: a setting for the income of all bots in "regular Freedom Arrow AI lobbies", "100% to 200%"): a slider in our own box in the lobby (LobbyOptionsBox.cs), on the vs AI twins in place of
# the native Income slider, which does nothing on our maps (FlatEconomy.cs pays a flat 200) and which players still set to 600. BotIncome.cs finds it by its name: the two texts must be the ones there. English first, then Chinese (LangNames.cs).
BOT_INCOME=('Bot income (%) AI收入（%）','Income and starting points of every bot on both teams. 100 is the normal 200 per minute and 1500 to start. Players are not affected. 双方所有AI的收入和初始点数，100为正常的每分钟200和初始1500。玩家不受影响。')
def bot_income(name,objects,nodes,meta):
    title,text=BOT_INCOME;code=(Path(__file__).resolve().parents[2]/'mod/source/conquest/BotIncome.cs').read_text()
    assert f'Title = "{title}"' in code and f'Text = "{text}"' in code,'make_scenario.py and BotIncome.cs name the setting differently'
    opt=[o for o in meta['pblOpt'] if o['desc']=='ui_lobby_Income_desc'];obj=[o for o in objects if o.get('desc')=='ui_lobby_Income_desc']
    assert len(opt)==len(obj)==1 and opt[0]['id']==obj[0]['_uid'],(name,len(opt),len(obj))
    uid=obj[0]['_uid'];used=[b['id'] for b in nodes['b'] if any(str(p.get('v')) in (str(uid),f'c{uid}') for p in b.get('props_v2',[]))]
    assert not used,(name,'the script reads the Income option',used)
    lo,hi,step=100,200,25;opt[0].pop('nt',None);opt[0].update(name=title,desc=text,defV=lo,mnv=lo,mxv=hi,sv=step)
    obj[0].update(_dname=title,desc=text,nt=0,defV=lo,tstV=lo,minV=lo,maxV=hi,stepV=step,OptionDescription=text,OptionDefaultValue=lo,OptionNetworkType=0,GetValue=lo)
def twins(out):
    import common as C,shutil,uuid
    for m,twin in [(m,twin_name(m.NAME)) for m in MAPS]+[(m,gpt_name(m.NAME)) for m in gpt_maps()]:
        src,dst=out/m.NAME,out/twin
        if dst.exists():shutil.rmtree(dst)
        shutil.copytree(src,dst);(dst/(m.NAME+'.bascr')).unlink()
        head,nodes,objects,meta=C.read_bascr(src,m.NAME)
        fight={o['_uid'] for o in objects if o.get('_type')==3 and o['_dname'] in ('Alpha team','Bravo team')}
        n=0
        for o in objects:
            if o.get('_type')==13 and o.get('ownTeam',{}).get('id') in fight:o['isBot']=True;n+=1
        assert n>=2,(m.NAME,n)
        assert all(not s.get('bot') for t in meta['teams'] for s in t['slots']),(m.NAME,'twin lobby slots must stay open for humans')
        if twin==twin_name(m.NAME):bot_income(twin,objects,nodes,meta)
        name=twin;desc=('DeepSeek leads the enemy team, which has 1.5 x starting points and income. ' if name!=twin_name(m.NAME) else '')+head.get('desc','')
        C.stamp(head,meta,name,str(uuid.uuid5(uuid.NAMESPACE_URL,name)),desc,meta.get('author','Freedom Arrow'),2,meta.get('public',True))
        C.write(out,name,head,objects,nodes,meta)
        print(f'{name}: {n} bot-capable player slots')
def registry(out):
    """Lateralus 23 Nov 2026: map size from data, not from the [NvN] tag. Check every built map against maps.json and list the exact
    names and IDs for the game and the hub."""
    src=json.loads((Path(__file__).resolve().parent.parent/'maps.json').read_text())['maps']
    ids=[m.__name__ for m in MAPS]
    for i,e in src.items():assert re.fullmatch('[b-z]?',e.get('rev','')),(i,'rev: one letter from b on',e['rev'])
    assert sorted(ids)==sorted(src),('maps.json and make_scenario.py list different maps',sorted(set(ids)^set(src)))
    rows=[]
    for m in MAPS:
        e=src[m.__name__];assert e['size'] in SIZES,(m.__name__,e['size'])
        for name,skirmish in ((m.NAME,False),(m.SKIRMISH_NAME,True)):
            assert name.startswith(f"[FA] [{e['size']}] {e['base']} "),(m.__name__,name,'name tag/base must match maps.json',e)
            meta=json.loads((out/name/'meta.json').read_text())
            assert meta['scenario']==name,(name,meta['scenario'])
            rows.append(dict(id=m.__name__,name=name,guid=meta['guid'],size=e['size'],base=e['base'],ranked=bool(e['ranked']) and not skirmish,skirmish=skirmish))
        for name in [twin_name(m.NAME)]+([gpt_name(m.NAME)] if m in gpt_maps() else []):
            meta=json.loads((out/name/'meta.json').read_text());assert meta['scenario']==name,(name,meta['scenario'])
            rows.append(dict(id=m.__name__,name=name,guid=meta['guid'],size=e['size'],base=e['base'],ranked=False,skirmish=False,vsai=True))
    for r in rows:
        if src[r['id']].get('rev'):r['rev']=src[r['id']]['rev']   # internal only: never in a name, no screen shows it
    for name in pve.ALL_NAMES:
        meta=json.loads((out/name/'meta.json').read_text())
        rows.append(dict(id='pve',name=name,guid=meta['guid'],size='PvE',base='',ranked=False,skirmish='Skirmish' in name))
    for r in rows:
        dlc=json.loads((out/r['name']/'meta.json').read_text())['dlc']   # the host needs these (MapDlc.cs, hub Ranked.cs; Lateralus 1 Jan 2027)
        if dlc:r['dlc']=dlc
    built={p.name for p in out.iterdir() if p.is_dir()}
    assert built=={r['name'] for r in rows},('built scenarios missing from maps.json',sorted(built^{r['name'] for r in rows}))
    for s in SIZES:assert any(r['ranked'] and r['size']==s for r in rows),('no ranked map for',s)
    for s in SIZES:assert sum(' vs AI DeepSeek ' in r['name'] and r['size']==s for r in rows)>=4,('fewer than four DeepSeek maps for',s)
    # A joining client with no local scenario name finds its map by the exact set of zone IDs (conquest Settings.ResolveMap). Online maps
    # that share a set must have the same zone values (the PvE copies share their base map's), so a new map cannot reuse another's IDs.
    W=json.loads((Path(__file__).resolve().parent.parent/'source/UserData/FAConquestPrototype/settings.json').read_text())['MapZoneWeights'];by={}
    for r in rows:
        if not r['skirmish']:assert r['name'] in W,(r['name'],'has no zone values in settings.json');by.setdefault(frozenset(W[r['name']]),[]).append(r['name'])
    for names in by.values():assert len({json.dumps(W[n],sort_keys=True) for n in names})==1,('online maps with the same zone IDs and different values',names)
    (out/REGISTRY_OUT).write_text(json.dumps(dict(version=1,maps=rows),indent=1,ensure_ascii=False)+'\n')
    print('maps.json:',len(rows),'scenarios;',{s:sorted(r['base'] for r in rows if r['ranked'] and r['size']==s) for s in SIZES})
def main():
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('--game-dir',required=True,type=Path);ap.add_argument('--out',required=True,type=Path)
    a=ap.parse_args()
    import plane_spawns,vanilla_ai
    assert plane_spawns.AS_AUTHORED.isdisjoint(plane_spawns.LAYOUTS),'a map is both matched and kept as authored'
    for mod in MAPS:
        if mod.__name__ not in plane_spawns.AS_AUTHORED:mod.SPEC['plane_layout']=mod.__name__
    for mod in (*MAPS,pve):mod.build(a.game_dir,a.out)
    twins(a.out)
    vanilla_ai.add(a.game_dir,a.out,[mod.SKIRMISH_NAME for mod in MAPS])   # last: the PvE maps are built from the Skirmish maps without it
    registry(a.out)
if __name__=='__main__':main()
