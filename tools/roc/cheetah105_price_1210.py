"""Cheetah 105 card price 85 -> 70 (Tim Gery 10 Dec 2026 05:1x #roc: "Reduce Cheetah 105 price from 85 to 70."). The card copied the Stryker MGS
price (85); OriginalCost is 0, so Units.Cost is the card price. Options (Experimental Autoloader +20) add on top. The Stryker MGS stays 85."""
NAME, WAS, NOW, PARENT = 'ROC Cheetah 105', 85, 70, 24


def apply(t, g, ok, rec):
    U = t['Units']; uid = rec['roc']['cards'][NAME]['unit']
    ok(U[uid]['Name'] == NAME and U[uid]['Cost'] == WAS and not U[uid].get('OriginalCost') and U[PARENT]['Cost'] == WAS, (NAME, 'price before', U[uid]['Cost']))
    g.put('Units', uid, {'Cost': NOW})
    ok(U[uid]['Cost'] == NOW and U[PARENT]['Cost'] == WAS, (NAME, 'price readback, Stryker MGS unchanged'))
    rec['roc']['cards'][NAME]['cost'] = NOW
    return {'unit': uid, 'cost': (WAS, NOW), 'stryker_mgs': U[PARENT]['Cost']}
