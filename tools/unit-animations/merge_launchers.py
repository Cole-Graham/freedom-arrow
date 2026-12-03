"""Merge privately scoped FA launcher configuration into an animation overlay."""
import argparse
import hashlib
import json
import os
import tempfile
from pathlib import Path

TABLES = {'TurretsJson': 'turrets', 'WeaponsJson': 'weapons',
          'TurretWeaponsJson': 'turret_weapons', 'TurretUnitsJson': 'turret_units',
          'OptionsJson': 'options'}
PHL = ((139, 93, 'HE'), (782, 572, 'Cluster'), (932, 677, 'HE Guid'),
       (933, 678, 'Clus Guid'))
FIXED = dict(FullRotation=False, LeftHorizontalAngle=0.0, RightHorizontalAngle=0.0,
             HorizontalRotationSpeed=0.0)
# The native hull turn stops within roughly one degree. Its fire-mission
# system still checks the weapon angle. Allow that final correction while
# keeping the visible rack fixed to the chassis.
PHL_FORWARD = dict(FullRotation=False, LeftHorizontalAngle=-1.4,
                   RightHorizontalAngle=1.4, HorizontalRotationSpeed=60.0)


def adjust(tables):
    changes = []

    def edit(table, key, fields, new=False, previous=None):
        data = tables[table]
        row = data.get(str(key))
        if new and row is not None and row != fields and row != previous:
            raise ValueError(f'Conflicting private row {table}/{key}')
        if row is None and not new:
            raise ValueError(f'Missing FA row {table}/{key}')
        for name, value in fields.items():
            before = None if row is None else row.get(name)
            changes.append((table, str(key), name, before, value, new))
        data[str(key)] = {**(row or {}), **fields}

    units = tables['TurretUnitsJson']
    if {v['UnitId'] for v in units.values() if v and v.get('TurretId') == 2014551} != {1234}:
        raise ValueError('HQ-9A station is no longer private')
    if tables['TurretWeaponsJson']['2014553']['WeaponId'] != 2014549:
        raise ValueError('Unexpected HQ-9A weapon')
    # Stock S-300PM station 955 and weapon 690: preserve the FA weapon,
    # ammunition, balancing values and default equipment selection.
    edit('TurretsJson', 2014551, dict(ModelFileName='RU_S300PM/RU_S300PM_4', **FIXED))
    edit('WeaponsJson', 2014549, dict(IsVerticalLauncher=True, LowerVerticalAngle=-10,
                                      UpperVerticalAngles=90, VerticalRotationSpeed=0))
    for i, (stock, weapon, name) in enumerate(PHL):
        station = 3901300 + i
        link = units[str(2018326 + i)]
        option = tables['OptionsJson'][str(31016 + i)]
        if (link['UnitId'] != 908 or link['TurretId'] not in (stock, station) or
                option['ModificationId'] != 2018334 or option['Turret0Id'] not in (stock, station)):
            raise ValueError('Unexpected PHL-03 selection or option')
        fields = dict(Name='PHL-03 ' + name, ModelFileName=None, IsDefault=i == 0,
                      IsDynamicTurret=False, ParentTurretId=None, **PHL_FORWARD)
        edit('TurretsJson', station, fields, new=True, previous=fields | FIXED)
        edit('TurretWeaponsJson', 3901304 + i, dict(WeaponId=weapon, TurretId=station,
             Order=0, WeaponChannel=0, WeaponPriority=0), new=True)
        edit('TurretUnitsJson', 2018326 + i, {'TurretId': station})
        edit('OptionsJson', 31016 + i, {'Turret0Id': station})
    from sam_field_vertical import adjust as adjust_vertical
    changes.extend(adjust_vertical(tables))
    from type86_field_options import adjust as adjust_type86
    changes.extend(adjust_type86(tables))
    return changes


def export(fa_source, output):
    fa_source = Path(fa_source).resolve()
    target = (Path(output) / 'UserData/FreedomArrow').resolve()
    if target == fa_source:
        raise ValueError('Use a separate overlay directory')

    def read(relative):
        path = target / relative
        if not path.is_file():
            path = fa_source / relative
        return json.loads(path.read_bytes()) if path.is_file() else None

    tables = {k: read('constants/' + v + '.json') for k, v in TABLES.items()}
    changes = adjust(tables)
    results = {'constants/' + v + '.json': tables[k] for k, v in TABLES.items()}
    receipt = read('runtime-receipt.json')
    if receipt is not None:
        index = {(r['table'], str(r['id']), r['field']): r for r in receipt['changes']}
        for table, key, field, before, after, new in changes:
            prev = index.get((table, key, field))
            if prev is None:
                receipt['changes'].append(dict(table=table, id=key, field=field,
                      before=before, after=after, action='add_row' if new else 'edit'))
            elif prev['after'] in (before, after):
                prev['after'] = after
            else:
                raise ValueError(f'Unexpected receipt {table}/{key}/{field}')
        receipt['fields'] = len(receipt['changes'])
        results['runtime-receipt.json'] = receipt
        del index
    manifest = read('payload-manifest.json')
    staged = []
    def stage(name, value):
        dest = target / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=dest.parent, mode='w', encoding='utf8', newline='\n', delete=False) as f:
            path = Path(f.name)
            staged.append((path, dest))
            json.dump(value, f, ensure_ascii=False, indent=2)
            f.write('\n')
        return path
    try:
        for name, value in results.items():
            path = stage(name, value)
            key = 'UserData/FreedomArrow/' + name
            if manifest and key in manifest['sha256']:
                digest = hashlib.sha256()
                with path.open('rb') as f:
                    for block in iter(lambda: f.read(1024 * 1024), b''):
                        digest.update(block)
                manifest['sha256'][key] = digest.hexdigest()
        if manifest:
            stage('payload-manifest.json', manifest)
        for src, dest in staged:
            os.replace(src, dest)
    finally:
        for src, _ in staged:
            src.unlink(missing_ok=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--fa-source', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    options = parser.parse_args()
    export(options.fa_source, options.output)
