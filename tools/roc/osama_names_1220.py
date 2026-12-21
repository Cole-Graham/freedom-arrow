"""ROC card name (Osama 20 Dec 2026 19:4x PST, thread 1567745029781454889): "Reserver renamed ROC Reserver".
The card of unit 'ROC Reserver' reads "ROC Reserver", like ROC Riflemen, ROC Marines and ROC AA Team. HUDName only; the internal Name stays.
Its off-deck twin 'ROC Reserver Kestrel' (no card since 27 Nov) keeps its name. Runs last in the ROC scope."""
UNIT, OLD, NEW = 'ROC Reserver', 'Reserver', 'ROC Reserver'


def apply(t, g, ok, rec):
    U = t['Units']
    u = rec['roc']['cards'][UNIT]['unit']
    ok(U[u]['Name'] == UNIT and U[u]['HUDName'] == OLD, (UNIT, 'before: card name Reserver', U[u]['HUDName']))
    g.put('Units', u, {'HUDName': NEW})
    ok(U[u]['HUDName'] == NEW and U[u]['Name'] == UNIT, (UNIT, 'card name ROC Reserver'))
    return {'unit': u, 'rename': [OLD, NEW]}
