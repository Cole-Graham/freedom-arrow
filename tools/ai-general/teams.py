# the anti-tank squads from the game's own tables: name, men, range, and if the code treats it as an anti-tank team (MissileTeam in CommanderWatch.cs: range 450 or more, and the role anti-tank squad or 5 men and fewer). Range as in AiFacts.AtRange: the
# longest ground range of a round of the squad's own weapons that hits vehicles with a penetration of 100 or more; the unit of the map, the card shows twice as much. A squad of kind AT that is no team gets no post and goes with its group
# table: python3 tools/ai-sim/merge.py PACKAGE VANILLA_DIR work/llm-general-1222/tables/VERSION (game data, never in the repository). usage: teams.py [UNIT TYPE ...]
import json,sys,functools
D='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/tables/0.9.16-dev.3/'; ATGM_INF=35
@functools.lru_cache(None)
def table():
    rows=lambda n:json.load(open(D+n+'.json')); ammo={r['Id']:r for r in rows('AmmunitionsJson')}; rounds={}; men={}; reach={}
    for r in rows('WeaponAmmunitionsJson'): rounds.setdefault((r['UnitId'],r['WeaponId']),[]).append(r['AmmunitionId'])
    for r in rows('SquadMembersJson'):
        u=r['UnitId']; men[u]=men.get(u,0)+1
        for w in (r['PrimaryWeaponId'],r['SpecialWeaponId']):
            for a in rounds.get((u,w),[]):
                a=ammo.get(a)
                if a and a['TargetType']&4 and a['PenetrationAtGroundRange']>=100: reach[u]=max(reach.get(u,0),a['GroundRange'])
    return {r['Id']:(r.get('HUDName') or r['Name'],men[r['Id']],reach.get(r['Id'],0),reach.get(r['Id'],0)>=450 and (r['Role']==ATGM_INF or men[r['Id']]<=5)) for r in rows('Units') if r['Id'] in men}
def reach(kind): return table().get(kind,('?',0,0,False))[2]
def team(kind): return table().get(kind,('?',0,0,False))[3]
def name(kind): return table().get(kind,('?',0,0,False))[0]
def squads(snap,side='Alpha'):
    """unit -> type for every squad of kind AT in the track of a side, and for the teams the bot took in as plain infantry (vehicles of kind AT are left out)"""
    k={}
    for s in snap.values():
        for x in s.get(side,[]):
            if x[2] in table() and (x[3]=='AT' or x[3]=='Inf' and team(x[2])): k[x[0]]=x[2]
    return k
if __name__=='__main__':
    for k in map(int,sys.argv[1:]): print(k,table().get(k))
