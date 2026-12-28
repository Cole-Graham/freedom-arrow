"""The number of a loadout option never moves: a saved deck stores it (Virgil 25 Dec 2026, after 0.9.16-dev.11 gave the packages of the Rafale C, Eurofighter Typhoon and Mirage 2000D RMV
new numbers because three new jets were made before them).
1. mod/option-ids.json holds the numbers of the European and preview units (owner 'uk'); pla_graph.Graph gives each row its number from there.
   check(g, ok) in the batch: every row has its line there, every line has its row. New package: run the batch once with BA_PIN_OPTIONS=1, which
   adds the missing lines with the numbers after the last one, changes no line and stops; then run it as usual.
   A package that goes or gets another name: edit its line by hand (a new name keeps its number; one that goes moves to the table with "gone: " before its name, so nothing gets its number).
2. option_ids.py OLD.bamod NEW.bamod VANILLA_DIR, called by package.py: no option of any country has moved since the build before (exit 1 with the list)."""
import json, os, sys, zipfile
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]; sys.path[:0] = [str(ROOT), str(ROOT / 'mod')]
GONE = 'gone: '


def check(g, ok):
    import pla_graph
    for owner, tables in pla_graph.PINS.items():
        rows = {(tab, i): k for (o, tab, i), k in g.keys.items() if o == owner and i in g.t[tab]}
        if not rows: continue   # its section did not run
        lost = [k for tab in tables for k, i in tables[tab].items() if not k.startswith(GONE) and rows.get((tab, i)) != k]
        ok(not lost, ('a line of mod/option-ids.json without its row: renamed or gone? Edit the line by hand (see option_ids.py)', owner, sorted(lost)[:12]))
        new = {(tab, i): k for (tab, i), k in rows.items() if tables[tab].get(k) != i}
        if new and os.environ.get('BA_PIN_OPTIONS') == '1':
            for (tab, i), k in sorted(new.items()): ok(k not in tables[tab], ('a line with this name is there already', tab, k, tables[tab].get(k), i)); tables[tab][k] = max(tables[tab].values(), default=i - 1) + 1   # default: the first number of a new owner's block
            d = json.loads(pla_graph.PIN_FILE.read_text()); d['owners'] = pla_graph.PINS; pla_graph.PIN_FILE.write_text(json.dumps(d, indent=1, ensure_ascii=False) + '\n')
            sys.exit(f'OPTION IDS: {len(new)} new lines for {owner} written to mod/option-ids.json. Run the batch again without BA_PIN_OPTIONS')
        ok(not new, ('rows without their number in mod/option-ids.json; run the batch with BA_PIN_OPTIONS=1 (see option_ids.py)', owner, sorted(new.values())[:12]))
        ok(all(len(set(x.values())) == len(x) for x in tables.values()), ('two lines with one number', owner))
    return {o: len(x['OptionsJson']) for o, x in pla_graph.PINS.items()}


def moved(old, new):
    """old, new: tables Units, ModificationsJson, OptionsJson. The options that both have under one name with two numbers, and the numbers that now belong to another unit."""
    def names(t):
        out = {}
        for i, o in t['OptionsJson'].items():
            m = t['ModificationsJson'].get(o['ModificationId']); u = m and t['Units'].get(m['UnitId'])
            if u: out[i] = (u['Name'], m['Name'], o['Name'])
        return out
    a, b = names(old), names(new); at = {}
    for i, k in b.items(): at.setdefault(k, []).append(i)
    was = {}
    for i, k in a.items(): was.setdefault(k, []).append(i)
    return sorted([(k, i, at[k][0]) for k, (i, *more) in was.items() if not more and len(at.get(k, ())) == 1 and at[k][0] != i] + [(a[i], i, b[i]) for i in a if i in b and a[i][0] != b[i][0]], key=str)


if __name__ == '__main__':
    from pipeline.tables import FIELD_TO_FILE
    def read(package):
        t, z = {}, zipfile.ZipFile(package)
        for tab in ('Units', 'ModificationsJson', 'OptionsJson'):
            t[tab] = {r['Id']: r for r in json.loads((Path(sys.argv[3]) / (tab + '.json')).read_text())}
            for k, v in json.loads(z.read('UserData/FreedomArrow/constants/' + FIELD_TO_FILE[tab])).items():
                if v is None: t[tab].pop(int(k), None)
                else: t[tab].setdefault(int(k), {'Id': int(k)}).update(v)
        return t
    bad = moved(read(sys.argv[1]), read(sys.argv[2]))
    for x in bad: print('moved:', *x)
    print('options that moved since the build before', len(bad)); sys.exit(1 if bad and not os.environ.get('BA_OPTIONS_MOVED') else 0)
