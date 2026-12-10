"""ROC wheeled IFV speed (Tim Gery 10 Dec 2026 02:3x PST, #roc): "Adjust the speed of the CM32, CM33, CM34, Cheetah 105, and CM34 AACV to 105
forward and 30 in reverse." Card road speed MaxSpeedRoad 100 -> 105, MaxSpeedReverse 25 -> 30, on every movement row these cards use: the
UnitPropulsions rows and the armour options' rows (Default = Stryker Base copy, Add-on Armor = Stryker Armored copy, which was road 90).
Tim Gery 10 Dec 02:3x: "Add-on armor does not reduce speed": off-road MaxCrossCountrySpeed 50 on every row too (Add-on Armor rows were
40), so Add-on Armor drives exactly like the default. Water speed (20) stays. Rows used by any other unit are copied first (airdrop_1209.private). Runs inside
g.scope('roc') right after airdrop_1209.py."""
import importlib.util, pathlib
_s = importlib.util.spec_from_file_location('roc_airdrop_lib', pathlib.Path(__file__).with_name('airdrop_1209.py')); ad = importlib.util.module_from_spec(_s); _s.loader.exec_module(ad)
NAMES = ('ROC CM-32', 'ROC CM-33', 'ROC CM-34', 'ROC Cheetah 105', 'ROC CM-34 AACV')
SPEED = {'MaxSpeedRoad': 105.0, 'MaxSpeedReverse': 30.0, 'MaxCrossCountrySpeed': 50.0}


def apply(t, g, ok, rec):
    U = t['Units']
    us = {u['Name']: i for i, u in U.items() if u and i >= 5000 and u.get('Name') in NAMES}
    ok(set(us) == set(NAMES), ('ROC speed cards', sorted(set(NAMES) - set(us))))
    ids = set(us.values())
    out = ad.private(g, t, ids, '(ROC 105/30)', SPEED)
    M = t['MobilityJson']
    ok(all(all(M[m][k] == v for k, v in SPEED.items()) and not M[m]['IsAirDroppable'] for _, _, m, _ in ad.links(t, ids)), ('speed 105/30/50 readback, still no airdrop', out))
    rec['roc_speed_1210'] = out
    return out
