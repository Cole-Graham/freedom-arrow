"""English descriptions for 3 China specs, rewritten to match the localization team's new Chinese (Osama 4 Dec 2026 17:0x PST, thread
1578265945716293744: "can you rewrite the english" / "based on these changes"; Chinese from smallwd_spec_zh_1203.py). Only the English half of
UIDescription changes; the Chinese half stays. LangNames.cs shows the half for the game language. Runs after smallwd_spec_zh_1203."""
EN = {21: ("A medium combined arms brigade of the PLA Ground Force: a large infantry force maneuvers on modern wheeled vehicles and, backed by "
           "rocket artillery, hits the enemy hard."),
      70: ("A light combined arms brigade of the PLA Ground Force: many wheeled fire-support vehicles and field air-defense missiles, with "
           "integrated air and ground strikes. It also brings together the elite special operations forces of the whole PLA and the People's "
           "Armed Police, and there are a lot of them."),
      20: ("The PLA Navy Marine Corps and the Ground Force's amphibious combined arms brigades fight as one force, ready to storm the beaches, "
           "with naval aviation supporting them from the air.")}
import re
CJK = re.compile(r'[　-〿㐀-鿿＀-￯]')


def apply(t, g, ok, rec):
    S = t['SpecializationsJson']; out = {}
    for i, en in EN.items():
        d = S[i]['UIDescription']; m = CJK.search(d); zh = d[m.start():]
        ok(m and zh == rec['smallwd_spec_zh_1203'][i]['new_zh'], ('spec', i, 'Chinese half is the 3 Dec text'))
        g.put('SpecializationsJson', i, {'UIDescription': en + ' ' + zh})
        ok(S[i]['UIDescription'] == en + ' ' + zh and not CJK.search(en), ('spec', i, 'new English half'))
        out[i] = {'old_en': d[:m.start()].rstrip(), 'new_en': en}
    rec['osama_spec_en_1204'] = out
    print('OSAMA SPEC EN', {i: v['new_en'][:30] for i, v in out.items()})
