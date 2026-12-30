"""Taiwan voice lines into the gameplay payload (Osama 30 Dec 2026 01:24 and 02:00; Virgil V416 to V426). Source: work/china-voices/roc/full (roc/full.py: lines by Virgil, every clip checked word for word,
calm lines at -17.5 LUFS, combat lines at -15).
- roc/full/ROC/Infantry/<Trigger>/NN.mp3 -> ChinaVoice/ROC/Infantry/<Trigger>/NN.mp3, the set of every Taiwanese squad
- roc/full/Units/ROC-<kind>/Selection/NN.mp3 -> ChinaVoice/Units/ROC-<kind>/Selection/NN.mp3, selection lines on top of it (UNITS says which squad has which)
and the squads into china-voices.json, by unit number. Vehicles and aircraft have no lines yet and keep the game's.
stage.py calls add() after its own work. Alone: stage_roc.py VOICES_DIR UNITS_JSON USERDATA_DIR changes the Taiwanese part only."""
import json, shutil, sys
from pathlib import Path
SET = 'ROC/Infantry'
# folder: (squads by internal Name, clips: (folder of roc/full/Units, numbers or None = all))
UNITS = {
    'ROC-Marines': (['ROC Marine'], [('ROC-Marines', None)]),
    'ROC-Marine-AT': (['ROC Marine AT'], [('ROC-Marines', None), ('ROC-Marine-AT', None)]),
    'ROC-Reserve-Marine': (['ROC Reserve Marine'], [('ROC-Reserve-Marine', None)]),
    'ROC-Marine-Frogmen': (['ROC Marine Frogmen', 'ROC Marine Frogmen CQC', 'ROC Marine Frogmen Fire Support'], [('ROC-Marine-Frogmen', None)]),
    'ROC-SF-Section': (['ROC SF Section', 'ROC SF Section LR'], [('ROC-SF-Section', (1, 2, 3))]),
    'ROC-ASSC': (['ROC ASSC', 'ROC ASSC Stand-off'], [('ROC-SF-Section', (2, 3, 4))]),          # 04 is the Liangshan unit's own line
    'ROC-Scout': (['ROC SF Scout'], [('ROC-SF-Scout', (2, 3))]),                                  # the card is "Reserve Scout" since 28 Dec 2026: not 01, "special forces recon"
    'ROC-SF-Snipers': (['ROC SF Snipers'], [('ROC-SF-Snipers', None)]),
    'ROC-SF-M107': (['ROC SF Snipers M107'], [('ROC-SF-Snipers', None), ('ROC-SF-M107', None)]),
    'ROC-Mech-Riflemen': (['ROC Mech. Riflemen', 'ROC Mech. Riflemen T112'], [('ROC-Mech-Riflemen', None)]),
    'ROC-Reservists': (['ROC Reserver', 'ROC Reserver Kestrel'], [('ROC-Reservists', None)]),
    'ROC-AA-Team': (['ROC DMS Team'], [('ROC-AA-Team', None)]),                                   # its card is "ROC AA Team"
    'ROC-FGM-148-Team': (['ROC FGM-148 Team'], [('ROC-FGM-148-Team', None)]),
    'ROC-Kestrel-ATGM-Team': (['ROC Kestrel ATGM Team'], [('ROC-Kestrel-ATGM-Team', None)]),
    'ROC-TOW-Team': (['ROC TOW-2A Team'], [('ROC-TOW-Team', None)]),
    'ROC-Spike-Team': (['ROC Spike Team'], [('ROC-Spike-Team', None)]),
    'ROC-SMAW-Team': (['ROC SMAW Team'], [('ROC-SMAW-Team', None)]),
}


def add(voices, units, out, cfg):
    """units: {number: unit row}; cfg: china-voices.json, changed in place"""
    src, root = voices / 'roc/full', out / 'ChinaVoice'; n = 0
    for d in [root / 'ROC', *(root / 'Units').glob('ROC-*')]:
        if d.exists(): shutil.rmtree(d)
    def put(a, b): b.parent.mkdir(parents=True, exist_ok=True); shutil.copyfile(a, b)
    for f in sorted((src / SET).glob('*/*.mp3')): put(f, root / SET / f.parent.name / f.name); n += 1
    byname = {u.get('Name'): i for i, u in units.items()}; squads = {u['Name'] for u in units.values() if str(u.get('Name') or '').startswith('ROC ') and u.get('Type') == 2}
    named = [s for names, _ in UNITS.values() for s in names]; assert sorted(named) == sorted(squads), ('every Taiwanese squad has one folder', set(named) ^ squads)
    for k in [k for k, e in cfg['units'].items() if e['set'] == SET]: del cfg['units'][k]
    for folder, (names, clips) in UNITS.items():
        k = 0
        for part, numbers in clips:
            for f in sorted((src / 'Units' / part / 'Selection').glob('*.mp3')):
                if numbers is None or int(f.stem) in numbers: k += 1; put(f, root / 'Units' / folder / 'Selection' / f'{k:02d}.mp3')
        n += k
        for s in names: cfg['units'][str(byname[s])] = {'set': SET, **({'unit': folder} if k else {})}
    return n


if __name__ == '__main__':
    V, UJ, OUT = map(Path, sys.argv[1:4]); f = OUT / 'china-voices.json'; cfg = json.loads(f.read_text())
    print('Taiwan clips', add(V, {int(k): v for k, v in json.loads(UJ.read_text()).items() if v}, OUT, cfg), 'units mapped', sum(e['set'] == SET for e in cfg['units'].values()))
    f.write_text(json.dumps(cfg, indent=1, ensure_ascii=False) + '\n')
