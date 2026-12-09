"""Marine Frogmen CQC shown in the Armory and the Scenario Editor (Tim Gery 9 Dec 2026 06:1x, #roc: "I cannot see the "Marine Frogmen CQC" unit
... in the Armory. Could you please add it to the Armory so that it becomes visible? Additionally, I would like to be able to use the "Marine
Frogmen CQC" unit within the Scenario Editor as well.")
The card is a copy of vanilla 'Force Recon CQC' (336), which in vanilla is only the CQC squad loadout of Force Recon (option 1476 swaps to it), so
its row is IsUnitModification. The copy kept that flag although it has its own ROC deck card (4 cards, 70) and no option swaps to it, so the game
treated it as a hidden loadout variant. This clears the flag, as cm33_cm34_armory_1205.py did for the CM-33 / CM-34: the unit then has the state
of the Marine Frogmen card (DisplayInArmory, not a unit modification, ROC spec row). Price, squad, weapons and card count are unchanged.
The same check found 'ROC SF Snipers M107' (a copy of a vanilla sniper-squad loadout unit) in the same state, so it is fixed the same way
(compared with the 'ROC SF Snipers' card). Afterwards no ROC deck card is a hidden unit modification. Runs inside g.scope('roc') after every other ROC row (field edit only)."""
FIX = {'ROC Marine Frogmen CQC': 'ROC Marine Frogmen', 'ROC SF Snipers M107': 'ROC SF Snipers'}   # card: the ROC card it should match


def apply(t, g, ok, rec):
    U, O, SA = t['Units'], t['OptionsJson'], t['SpecializationAvailabilitiesJson']
    uid = {u['Name']: i for i, u in U.items() if u and u.get('Name') in (*FIX, *FIX.values())}
    card = lambda u: sorted((r['SpecializationId'], r['MaxAvailabilityXp0']) for r in SA.values() if r and r['UnitId'] == u)
    state = lambda u: (U[u]['DisplayInArmory'], U[u]['IsUnitModification'], U[u]['Type'], U[u]['CategoryType'], card(u)[0][0] if card(u) else None)
    out = {}
    for name, like_name in FIX.items():
        u, like = uid[name], uid[like_name]
        before = state(u)
        ok(before[:2] == (True, True) and card(u) and not any(o and o.get('ReplaceUnitId') == u for o in O.values()),
           (name, 'hidden loadout flag from its vanilla parent, own deck card, no option swaps to it', before, card(u)))
        g.put('Units', u, {'IsUnitModification': False})
        ok(state(u) == state(like), (name, 'Armory state like', like_name, state(u), state(like)))
        out[U[u]['HUDName']] = {'unit': u, 'before': before, 'after': state(u), 'card': card(u), 'cost': U[u]['Cost']}
    roc = {r['UnitId'] for r in SA.values() if r and r['SpecializationId'] == card(uid['ROC Marine Frogmen'])[0][0]}
    hidden = sorted(U[x]['Name'] for x in roc if U[x]['IsUnitModification'])
    ok(hidden == [], ('ROC deck cards that are hidden unit modifications', hidden))
    rec['roc_frogmen_cqc_armory_1209'] = out
    print('ROC FROGMEN CQC ARMORY', rec['roc_frogmen_cqc_armory_1209'])
