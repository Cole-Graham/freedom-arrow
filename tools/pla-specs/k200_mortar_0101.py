"""K200 120 mm mortar carrier for both Korean specs, dev builds only. Orders of Osama by way of Virgil: V814 (rows of the M1064A3, 75 points, both Korean specs), V853 (the look), V855 B (1 Jan 2027: on the roof no gun or the M2 for 10 points,
no M240, no Mk 19, no bar armour; nobody at the mortar). Every number is the M1064A3's row, not one changed (his rule of 28 Dec 2026 on new weapons). Own rows only for what carries a model of ours: the two roof stations.
The model is a vehicle the vanilla way (docs/models/vanilla-unity-package.md): hull with the mortar on its own joints, two roof stations, own wreck; made in work/k200-mortar, native set KRV. The cards wait until the newest native set has it.
A number block of its own (koreamortar), so that no other unit gets another number when it comes (KF-21EX of pacific_toys_1231 waits for a model too). The Marines' card is a unit of its own, as with the K55A1."""
from pathlib import Path
import pacific_union_1230 as PU
ICON = 'FA_PLA_VEH_KR_K200M'   # drawn from the model; the tube stands 0.45 m higher in it than on the vehicle, so that it reads as a mortar. One vehicle, one sign, on both cards
CARD = 'FA_FOC_7560-Portrait'   # the big picture, rendered from our model in the style of the others (tools/cards; Virgil V856 B)
MODEL = 'KR K200 Mortar'
CARDS = {   # internal name: (card name, the unit it copies, spec, cards). Cards as the M1064A3's and the K55A1's: 3, Marines 2
    MODEL: ('K200 120mm Mortar', 'M1064A3', PU.ARMORED, 3), 'KR K200 Mortar Marines': ('K200 120mm Mortar (ROKMC)', 'M1064A3', PU.MARINES, 2),
}
KEEP = {n: {'Custom_Slot_Selfdefence_weapon': ('Custom_Option_Empty', 'Custom_Option_M2_HMG'), 'Custom_Slot_Armor': ('Custom_Option_Default',)} for n in CARDS}
STATIONS = {'HullTurret M1064A3 M2': 'UKP k200m_m2', 'Turret Empty M1064A3': 'UKP k200m_empty'}   # 'UKP <file>': native_hook.data_step gives the row its prefab


def apply(t, g, ok, rec, dev, heli):
    import osama_looks_1230
    if not dev: return 'dev builds only'
    if MODEL not in osama_looks_1230.native(): return 'waits for its native model'
    ok(all((Path(__file__).resolve().parents[2] / f'mod/source/runtime-qa/icons/{ICON}{x}.png').is_file() for x in ('', '_OUTLINE')) and (Path(__file__).resolve().parents[2] / f'mod/source/runtime-qa/icons/{CARD}.jpg').is_file(), 'its own icon and card picture')
    U, T = t['Units'], t['TurretsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    PU.KEEP.update(KEEP); made = PU.vehicles(t, g, ok, rec, dev, heli, CARDS); own = {}
    for name in CARDS:
        (u,) = [i for i, r in U.items() if r and r['Name'] == name]; links = [r for r in rows('TurretUnitsJson', UnitId=u) if T[r['TurretId']]['Name'].strip() in STATIONS]; ok(len(links) == 2, (name, 'two roof stations', [T[r['TurretId']]['Name'] for r in links]))
        for r in links:
            i = r['TurretId']
            if i not in own:
                own[i] = g.add('TurretsJson', T[i], {'Name': STATIONS[T[i]['Name'].strip()]})
                for w in rows('TurretWeaponsJson', TurretId=i): g.add('TurretWeaponsJson', w, {'TurretId': own[i]})
            g.put('TurretUnitsJson', r['Id'], {'TurretId': own[i]})
        g.put('Units', u, {'ThumbnailFileName': ICON, 'PortraitFileName': CARD})
        for m in rows('ModificationsJson', UnitId=u):
            for o in rows('OptionsJson', ModificationId=m['Id']):
                v = {k: own[o[k]] for k in PU.TURRETS if o.get(k) in own}
                if v: g.put('OptionsJson', o['Id'], v)
        roof = [(o['UIName'], o['Cost'], T[o['Turret1Id']]['Name']) for m in rows('ModificationsJson', UnitId=u, UIName='Custom_Slot_Selfdefence_weapon') for o in rows('OptionsJson', ModificationId=m['Id'])]
        ok(U[u]['Cost'] == 75 and sorted(roof) == [('Custom_Option_Empty', 0, 'UKP k200m_empty'), ('Custom_Option_M2_HMG', 10, 'UKP k200m_m2')], (name, '75 points, no gun or the M2 for 10', U[u]['Cost'], roof))
    rec['k200_mortar_0101'] = {'cards': made, 'stations': {T[i]['Name']: i for i in own.values()}}; return rec['k200_mortar_0101']
