"""Apply checked, source-specific geometry deltas on top of the publisher merge."""
import hashlib
import json
import shutil
import zipfile
from pathlib import Path
from fam import split_fam
from paint_materials import write_material


def load_index():
    with zipfile.ZipFile(Path(__file__).with_name('field-followup.zip')) as bundle:
        return json.loads(bundle.read('index.json'))


def apply(source, models, catalogue):
    archive = Path(__file__).with_name('field-followup.zip')
    with zipfile.ZipFile(archive) as bundle:
        rules = json.loads(bundle.read('index.json'))
        written = set()
        for unit, config, slot, previous, target in rules['references']:
            entry = catalogue[unit]
            selected = ([entry] + entry.get('variants', []))[config]
            holder = selected['lods'] if isinstance(slot, int) else selected
            if holder[slot] == target:
                if target not in written:
                    original = source / target
                    if hashlib.sha256(original.read_bytes()).hexdigest() != rules['files'][target]['resultSha256']:
                        raise ValueError('Changed previously exported mesh: ' + target)
                    shutil.copyfile(original, models / target)
                    material = original.with_suffix('.mat.json')
                    if material.is_file():
                        shutil.copyfile(material, (models / target).with_suffix('.mat.json'))
                    written.add(target)
                continue
            if holder[slot] != previous:
                raise ValueError('Unexpected model in ' + unit + ': ' + str(holder[slot]))
            holder[slot] = target
            if target in written:
                continue
            original = models / previous
            if not original.exists():
                original = source / previous
            data = original.read_bytes()
            rule = rules['files'][target]
            if hashlib.sha256(data).hexdigest() != rule['sourceSha256']:
                raise ValueError('Changed follow-up mesh: ' + previous)
            for recipe in json.loads(bundle.read(target + '.json')):
                data = split_fam(data, recipe)
            if hashlib.sha256(data).hexdigest() != rule['resultSha256']:
                raise ValueError('Geometry verification failed: ' + target)
            (models / target).write_bytes(data)
            material = original.with_suffix('.mat.json')
            if material.exists():
                dest = (models / target).with_suffix('.mat.json')
                if '_faa_' in previous:
                    shutil.copyfile(material, dest)
                else:
                    write_material(material, dest)
            written.add(target)
        if written != set(rules['files']):
            raise ValueError('Unreferenced follow-up mesh')

