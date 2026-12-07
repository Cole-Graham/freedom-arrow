"""HE / HEAT / hybrid ammunition classes from Lateralus's sheet (6 Dec 2026, thread Lateralus3; final sheet 15:53 PST, "ok queue it" 15:5x).
Rule (Lateralus): a shaped charge does HEAT damage to vehicles, no shaped charge does HE damage (KE armour); ballistic and cruise missiles are HE;
cluster munitions are HEAT; hybrid rounds (tank HEAT, HESH, HEDP, M72A7, Carl Gustaf m/84, RMG) are HEAT against vehicles and use a hidden 20 mm
penetration and their own Infantry Damage against infantry (Infantry Damage = current Damage for now; Lateralus tunes it per weapon).
Sheet: https://docs.google.com/spreadsheets/d/1rnM0sljJ7cFtk1Znuc1_QKzIiUmOayHa2TupR9RiLLo  Data: ammo_class_1206.json.
- HE rows join the HE/HEAT split (he-split.json "rounds", kind "class"): HeSplit.cs uses the KE armour of the face hit, capped at 250, in the same
  formula, and AmmoTypeLabel.cs shows "### mm HE" and hides the HEAT type icon. No data field changes: ArmorTargeted stays HEAT, penetration,
  damage and OverpressureRadius stay as they are (the 1204 bomb/cruise/artillery changes are unchanged).
- Hybrid rows go to he-split.json "hybrid": HeSplit.cs applies them to infantry targets only; AmmoTypeLabel.cs adds "Infantry Damage" above Damage.
- Checks: every listed round exists and targets HEAT armour (ArmorTargeted 2); no round is in two classes; no HEAT or hybrid round is in the
  1204 split scope; hybrid rounds can target infantry (TargetType bit 2)."""
import json
from pathlib import Path
DATA = Path(__file__).with_name('ammo_class_1206.json')


def apply(t, ok, rec, he_split_text):
    A = t['AmmunitionsJson']
    d = json.loads(DATA.read_text())
    he, heat, hyb = set(d['HE']), set(d['HEAT']), {int(k): v for k, v in d['hybrid'].items()}
    ok(not (he & heat) and not (he & set(hyb)) and not (heat & set(hyb)), 'ammo class lists overlap')
    missing = sorted(i for i in he | heat | set(hyb) if not A.get(i))
    ok(not missing, ('ammo class rows missing from the data', missing))
    split = json.loads(he_split_text)
    old = {int(k) for k in split['rounds']}
    ok(not (old & (heat | set(hyb))), ('HEAT/hybrid rounds in the 1204 HE split scope', sorted(old & (heat | set(hyb)))))
    wrong = sorted(i for i in he | set(hyb) if A[i].get('ArmorTargeted') != 2 and i not in old)
    ok(not wrong, ('HE/hybrid rounds that do not target HEAT armour', wrong))
    noinf = sorted(i for i in hyb if not (A[i].get('TargetType') or 0) & 2)
    ok(not noinf, ('hybrid rounds that cannot target infantry', noinf))
    for i in sorted(he - old):
        split['rounds'][str(i)] = 'class'
    split['rounds'] = {k: split['rounds'][k] for k in sorted(split['rounds'], key=int)}
    split['hybrid'] = {str(i): {'pen': float(v['infantryPenetration']), 'damage': float(v['infantryDamage'])} for i, v in sorted(hyb.items())}
    rec['ammo_class_1206'] = {'he_total': len(split['rounds']), 'he_added': len(he - old), 'heat': len(heat), 'hybrid': len(hyb)}
    print('AMMO CLASS', rec['ammo_class_1206'])
    return json.dumps(split, indent=0) + '\n'
