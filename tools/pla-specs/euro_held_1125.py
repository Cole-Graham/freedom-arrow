"""Five Euro preview cards hidden, their models held back (Osama 25 Nov 2026 11:4x PST, thread 1567745029781454889: "For next live build, let's hide
the flakpanzer gepard, k41 lynx, kf51 panther, and MAN, and VAB I don't want people to have to download these models. So for now make sure the models
aren't loaded on to the live build"; 11:5x "and hide the EBRC Jaguar"). Each card's one availability row leaves its preview spec (Germany 25, France 24) and the unit is hidden in the
Armory. No transport links. Unit, weapon and ammunition rows stay, so the cards come back by deleting this section. The model files: banned-models.txt
(package.py) and EU_HELD in work/model-rework-096/stage.py."""
CARDS = {1428: ('FR VAB', 24), 1300: ('FR EBRC Jaguar', 24)}
# Osama 4 Dec 2026 06:1x PST (thread 1573418243715113213): "bring back the KF51, KF41, flakpanzer and MAN HX77 for the dev build next time".
# Dev builds keep these four cards (and package.py stages their models); releases and RCs still hide them, and package.py keeps their model files
# out of a release/RC (release-banned-models.txt), so the 25 Nov rule "I don't want people to have to download these models" holds for live.
DEV_ONLY = {1421: ('DE KF51 Panther', 25), 1422: ('DE KF41 Lynx', 25), 1426: ('DE Flakpanzer Gepard', 25), 1427: ('DE MAN HX77', 25)}


def apply(t, g, ok, rec, version=None):
    import roc_hook, release_content_1128
    # Lateralus 20 Dec 2026: one list says which units are dev only (tools/pla-specs/dev-only-units.json). These four must be on it; this
    # script only adds what is special to them (the card leaves its spec and the unit is hidden in a release Armory).
    ok(all(release_content_1128.is_dev_only(n) for n, _ in DEV_ONLY.values()), ('the four dev-only German units are in dev-only-units.json', sorted(n for n, _ in DEV_ONLY.values())))
    U, SA, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    out = {}
    dev = bool(version) and roc_hook.dev_version(version)
    held = dict(CARDS) if dev else {**CARDS, **DEV_ONLY}
    if dev:
        for uid, (name, spec) in DEV_ONLY.items():
            ok(U[uid]['Name'] == name and U[uid].get('DisplayInArmory', True) is not False and
               any(r and r['UnitId'] == uid and r['SpecializationId'] == spec for r in SA.values()), (name, 'dev build: card shown in its preview spec'))
        rec['euro_dev_only_1204'] = sorted(n for n, _ in DEV_ONLY.values())
        print('EURO DEV-ONLY cards kept (dev build):', [n for n, _ in DEV_ONLY.values()])
    for uid, (name, spec) in held.items():
        rows = [r for r in SA.values() if r and r['UnitId'] == uid]
        ok(U[uid]['Name'] == name and len(rows) == 1 and rows[0]['SpecializationId'] == spec and not any(r and r['UnitId'] == uid for r in TA.values()),
           (name, 'one preview card, no transport links', [(r['Id'], r['SpecializationId']) for r in rows]))
        g.remove('SpecializationAvailabilitiesJson', rows[0]['Id'])
        g.put('Units', uid, {'DisplayInArmory': False})
        ok(not any(r and r['UnitId'] == uid for r in SA.values()) and U[uid]['DisplayInArmory'] is False, name + ' hidden')
        out[name] = rows[0]['Id']
    for spec in (24, 25):
        ok(any(r and r['SpecializationId'] == spec for r in SA.values()), ('preview spec keeps other cards', spec))
    rec['euro_held_1125'] = out
    print('EURO HELD', out)
