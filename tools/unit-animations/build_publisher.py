"""Merge the field-tested bindings into the producer's current model catalogue."""
import argparse
import hashlib
import json
import shutil
import tempfile
import zipfile
from pathlib import Path
from fam import split_fam
from paint_materials import repair_paint, write_material
from merge_ztz80 import export as traverse
from merge_launchers import export as launchers
import field_followup

KIT = Path(__file__).resolve().parent
MODELS = Path('UserData/FAModels')
FA = Path('UserData/FreedomArrow')


def read(path):
    return json.loads(path.read_bytes())


def write(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=1)+'\n', encoding='utf8')


def digest(data):
    return hashlib.sha256(data).hexdigest()


def export(game, output):
    game, output = game.resolve(), output.resolve()
    if output.exists() or game in output.parents or output in game.parents:
        raise ValueError('Choose a new output directory separate from the FA source')
    source = game / MODELS
    model_map = read(source/'models.json')
    followup = field_followup.load_index()
    revised = {(unit, config, slot, previous): target for unit, config, slot, previous, target in followup['references']}
    rows = read(KIT/'QA/publisher-slot-audit.json')['rows']
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent, prefix='fa-publisher-') as work:
        stage = Path(work)/'overlay'
        models = stage/MODELS
        models.mkdir(parents=True)
        with zipfile.ZipFile(KIT/'publisher-bindings.zip') as archive:
            rules = json.loads(archive.read('rules.json'))
            generated = set()
            previously_revised = set()
            for row in rows:
                name = row['export']
                if name not in rules:
                    continue
                entry = model_map[row['unit']]
                configs = [x for x in [entry]+entry.get('variants',[])
                           if x.get('options',[]) == row['options']]
                if len(configs) != 1:
                    raise ValueError('Changed option selection: '+row['unit'])
                cfg = configs[0]
                slot = row['slot']
                key = {'armory':'file','battle':'battle','lod1':0,'lod2':1}[slot]
                holder = cfg['lods'] if isinstance(key,int) else cfg
                current = holder[key]
                rule = rules[name]
                config = ([entry]+entry.get('variants',[])).index(cfg)
                if current == revised.get((row['unit'],config,key,name)):
                    # The follow-up pass verifies and exports this already-revised asset.
                    previously_revised.add(name)
                    continue
                if current not in (rule['source'],name):
                    raise ValueError('Changed asset selection: '+current)
                if name not in generated:
                    data = (source/current).read_bytes()
                    actual = digest(data)
                    if actual == rule['result']:
                        result = data
                    elif actual == rule['sha256']:
                        result = split_fam(data,json.loads(archive.read(name+'.json')))
                    else:
                        raise ValueError('Mesh needs a new binding comparison: '+current)
                    if digest(result) != rule['result']:
                        raise ValueError('Unexpected binding output: '+name)
                    (models/name).write_bytes(result)
                    material = (source/current).with_suffix('.mat.json')
                    if material.is_file():
                        dest = (models/name).with_suffix('.mat.json')
                        if '_faa_' in current:
                            import re
                            model = re.sub(r'(?:_lo)?(?:_static)?(?:_l[12])?$','',
                                           current.split('_faa_')[0].removeprefix('m_'))
                            props = read(material)
                            if repair_paint(model,props):
                                write(dest,props)
                            else:
                                shutil.copyfile(material,dest)
                        else:
                            write_material(material,dest)
                    generated.add(name)
                holder[key] = name
                if row['unit']=='Abrams X':
                    entry['align']=False
            if (generated | previously_revised) != set(rules):
                raise ValueError('A listed model binding has no matching unit')
        field_followup.apply(source, models, model_map)
        write(models/'models.json',model_map)
        (stage/'Mods').mkdir()
        shutil.copyfile(KIT/'FAUnitAnimationPivots.dll',stage/'Mods/FAUnitAnimationPivots.dll')
        traverse(game/FA,stage)
        launchers(game/FA,stage)
        package = game/FA/'pla-package-manifest.json'
        if package.is_file():
            manifest = read(package)
            for file in stage.rglob('*'):
                if file.is_file():
                    key = file.relative_to(stage).as_posix()
                    if key in manifest['sha256'] or key.startswith(MODELS.as_posix()+'/'):
                        manifest['sha256'][key] = digest(file.read_bytes())
            write(stage/FA/package.name,manifest)
        stage.rename(output)
    print(f"{len(rules)} original binding recipes and {len(followup['files'])} follow-up meshes verified; "
          f"{len(model_map)} unit entries exported to {output}")


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--game',type=Path,required=True,help='Producer staging tree containing UserData and Mods')
    cli.add_argument('--out',type=Path,required=True,help='New directory for the cumulative overlay')
    args=cli.parse_args()
    export(args.game,args.out)
