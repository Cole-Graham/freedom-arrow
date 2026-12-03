"""Export ZTZ-80, PTL-02, PLZ-83 and PLZ-70 turret sectors into a developer overlay."""
import argparse
import hashlib
import json
import os
import tempfile
from pathlib import Path


UNIT, ORIGINAL, NEW_TURRET = 1061, 2010846, 2091061
UNIT_LINK, OLD_WEAPON_LINK, NEW_WEAPON_LINK, GUN = 2010847, 2010848, 2091062, 2010845
ARC = dict(FullRotation=True, LeftHorizontalAngle=-180.0, RightHorizontalAngle=180.0)
TABLES = {'TurretsJson':'turrets', 'TurretWeaponsJson':'turret_weapons', 'TurretUnitsJson':'turret_units'}
ARTILLERY = (
    (1059,'PLA Catalogue PTL-02','PTL-02',2010791,2010790,'PLA PTL-02 mount 0',ARC),
    (1041,'PLA Catalogue PLZ-83','PLZ-83',2010517,2010516,'PLA PLZ-83 mount 0',ARC),
    (1040,'PLA Catalogue PLZ-70','PLZ-70',2010503,2010502,'PLA PLZ-70 mount 0',
     dict(FullRotation=False,LeftHorizontalAngle=-22.5,RightHorizontalAngle=22.5)),
)
ORIGINAL_ARCS={2010790:{'FullRotation':False,'LeftHorizontalAngle':-10.0,'RightHorizontalAngle':10.0},
               2010516:{'FullRotation':False,'LeftHorizontalAngle':-15.0,'RightHorizontalAngle':15.0},
               2010502:ARC}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    return json.loads(path.read_bytes())


def adjust(tables):
    raw, arms, links = (tables[t] for t in TABLES)
    donor = raw[str(ORIGINAL)]
    weapon = arms[str(OLD_WEAPON_LINK)]
    link = links[str(UNIT_LINK)]
    require(donor.get('ModelFileName')=='DLC3_T62M/DLC3_T62M_NoATGM' and
            donor.get('Name')=='PLA Type 59D mount 0', 'Unexpected source station')
    require((donor.get('FullRotation'),donor.get('LeftHorizontalAngle'),donor.get('RightHorizontalAngle'))==
            (False,-10.0,10.0),'Source ZTZ-80 station has a changed sector')
    require(weapon.get('TurretId')==ORIGINAL and weapon.get('WeaponId')==GUN and
            {k for k,v in arms.items() if v and v.get('TurretId')==ORIGINAL}=={str(OLD_WEAPON_LINK)},
            'Source station weapon bindings changed')
    require(link.get('UnitId')==UNIT and link.get('Order')==0 and link.get('TurretId') in (ORIGINAL,NEW_TURRET),
            'Unexpected slot 0 for unit 1061')
    require(not any(k!=str(UNIT_LINK) and v and v.get('TurretId')==NEW_TURRET for k,v in links.items()),
            'Private station already assigned to another unit or slot')
    require(not any(k!=str(NEW_WEAPON_LINK) and v and v.get('TurretId')==NEW_TURRET for k,v in arms.items()),
            'Another weapon already uses the private station')
    require(not any(v and v.get('ParentTurretId') in (ORIGINAL,NEW_TURRET) for v in raw.values()),
            'Station now has a hierarchical dependency')
    new_turret = {**donor,**ARC}
    new_weapon = {**weapon,'TurretId':NEW_TURRET}
    new_link = {**link,'TurretId':NEW_TURRET}
    for table,key,expected in ((raw,NEW_TURRET,new_turret),(arms,NEW_WEAPON_LINK,new_weapon)):
        require(str(key) not in table or table[str(key)]==expected,f'Conflicting upstream row {key}')
        table[str(key)] = expected
    links[str(UNIT_LINK)] = new_link
    changes=[('TurretsJson',NEW_TURRET,new_turret),('TurretWeaponsJson',NEW_WEAPON_LINK,new_weapon),
             ('TurretUnitsJson',UNIT_LINK,{'TurretId':NEW_TURRET})]
    for unit,_,_,link_id,station,label,arc in ARTILLERY:
        require({k for k,v in links.items() if v and v.get('TurretId')==station}=={str(link_id)}
                and links[str(link_id)].get('UnitId')==unit and links[str(link_id)].get('Order')==0,
                f'Unexpected owners or slots for {label}')
        row=raw[str(station)]
        require(row.get('Name')==label and all(k in row for k in arc),f'Unexpected station {station}')
        require({k:row[k] for k in arc} in (ORIGINAL_ARCS[station],arc),
                f'Unexpected upstream sector for {label}')
        row.update(arc)
        changes.append(('TurretsJson',station,arc))
    return changes


def update_receipt(receipt, changed):
    rows = {(r['table'],str(r['id']),r['field']):r for r in receipt['changes']}
    for table,key,fields in changed:
        for field,value in fields.items():
            item = rows.get((table,str(key),field))
            if item is None:
                if key==UNIT_LINK and field=='TurretId':
                    new={'table':table,'id':str(key),'field':field,'before':ORIGINAL,'after':value,'action':'edit'}
                elif key in ORIGINAL_ARCS:
                    new={'table':table,'id':str(key),'field':field,'before':ORIGINAL_ARCS[key][field],'after':value,'action':'edit'}
                else:
                    new={'table':table,'id':str(key),'field':field,'before':None,'after':value,'action':'add_row'}
                receipt['changes'].append(new)
            else:
                require(item['after']==value or (key==UNIT_LINK and item['after']==ORIGINAL) or
                        (key in ORIGINAL_ARCS and item['after']==ORIGINAL_ARCS[key][field]),
                        f'Conflicting receipt entry {table}/{key}/{field}')
                item['after']=value
    receipt['fields']=len(receipt['changes'])


def export(source,output):
    source=source.resolve()
    target=(output/'UserData/FreedomArrow').resolve()
    require(source!=target,'Use a separate output tree')
    units=load(source/'constants/units.json')
    unit=units[str(UNIT)]
    require(unit.get('Name')=='PLA Catalogue Type 59D' and unit.get('HUDName')=='ZTZ-80',
            'Unit 1061 does not match the visible ZTZ-80')
    for id_,name,hud,*_ in ARTILLERY:
        require(units[str(id_)].get('Name')==name and units[str(id_)].get('HUDName')==hud,
                f'Unit {id_} does not match {hud}')
    tables={k:load(source/'constants'/(v+'.json')) for k,v in TABLES.items()}
    changes=adjust(tables)
    results={Path('constants')/(v+'.json'):tables[k] for k,v in TABLES.items()}
    if (source/'runtime-receipt.json').is_file():
        receipt=load(source/'runtime-receipt.json')
        update_receipt(receipt,changes)
        results[Path('runtime-receipt.json')]=receipt
    staged=[]
    def stage(relative,content):
        path=target/relative
        path.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=path.parent,mode='w',encoding='utf8',newline='\n',delete=False) as f:
            staged.append((Path(f.name),path))
            json.dump(content,f,ensure_ascii=False,indent=2)
            f.write('\n')
    try:
        for relative,content in results.items():
            stage(relative,content)
        if (source/'payload-manifest.json').is_file():
            manifest=load(source/'payload-manifest.json')
            for temp,path in staged:
                key='UserData/FreedomArrow/'+path.relative_to(target).as_posix()
                if key in manifest['sha256']:
                    manifest['sha256'][key]=hashlib.sha256(temp.read_bytes()).hexdigest()
            stage(Path('payload-manifest.json'),manifest)
        for temp,path in staged:
            os.replace(temp,path)
    finally:
        for temp,_ in staged:
            temp.unlink(missing_ok=True)


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--fa-source',type=Path,required=True,help='Developer copy of UserData/FreedomArrow')
    cli.add_argument('--output',type=Path,required=True,help='Overlay root, as used for build_overlay')
    args=cli.parse_args()
    export(args.fa_source,args.output)
    print(f'Exported ZTZ-80, PTL-02, PLZ-83 and PLZ-70 turret sectors into {args.output}')
