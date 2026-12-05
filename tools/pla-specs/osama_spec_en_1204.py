"""English descriptions for 3 China specs, rewritten to match the localization team's new Chinese (Osama 4 Dec 2026 17:0x PST, thread
1578265945716293744: "can you rewrite the english" / "based on these changes"; Chinese from smallwd_spec_zh_1203.py). Only the English half of
UIDescription changes; the Chinese half stays. LangNames.cs shows the half for the game language. Runs after smallwd_spec_zh_1203."""
EN = {21: ("A combined arms brigade (CAB) is the main fighting unit of China's army: tanks, infantry, artillery and air defense in one brigade. "
           "The medium CAB fights on wheels: a large infantry force maneuvers on modern wheeled vehicles and, backed by rocket artillery, hits "
           "the enemy hard."),
      70: ("A combined arms brigade (CAB) is the main fighting unit of China's army, with all arms in one brigade. The light CAB brings wheeled fire-support vehicles, field air-defense missiles and air-ground strikes, plus elite special forces from across the PLA and the armed police."),
      20: ("Two landing forces in one: the Chinese Navy's Marine Corps and the army's amphibious combined arms brigades, which are army "
           "brigades trained and equipped to attack from the sea. Together they are ready to storm the beaches, with naval aviation supporting "
           "them from the air.")}
# Osama 4 Dec 17:1x: "Might need an extra sentence to explain what each cab is? to people who arent familiar with chinese military structure".
# Osama 4 Dec 17:1x "and heavy?": the Heavy CAB (spec 18) gets the same explanation; its Chinese half is the 24 Nov text (china_spec_zh_1124).
HEAVY_OLD = ("A heavy combined arms brigade of the PLA Ground Force: China's heaviest tanks and tracked infantry fighting vehicles, backed by "
             "self-propelled artillery and mobile air defense. This firepower comes at the cost of having no fixed-wing aircraft.")
HEAVY = "A combined arms brigade (CAB) is the main fighting unit of China's army, with all arms in one brigade. The heavy CAB fights on tracks: China's heaviest tanks and infantry fighting vehicles, with self-propelled artillery and mobile air defense, but no fixed-wing aircraft."
# Osama 4 Dec 17:2x "is it the same length as other descriptions so it doesnt run off?": Light and Heavy shortened to the longest live
# description (Rocket Force, 275 characters).
LONGEST_LIVE = 275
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
    d = S[18]['UIDescription']; m = CJK.search(d)
    ok(str(S[18]['UIName']).startswith('PLAGF Heavy Combined Arms Brigade') and m and d[:m.start()].rstrip() == HEAVY_OLD, ('Heavy CAB English before', d[:60]))
    g.put('SpecializationsJson', 18, {'UIDescription': HEAVY + ' ' + d[m.start():]})
    ok(S[18]['UIDescription'] == HEAVY + ' ' + d[m.start():], 'Heavy CAB new English half')
    out[18] = {'old_en': HEAVY_OLD, 'new_en': HEAVY}
    ok(all(len(v['new_en']) <= LONGEST_LIVE + 5 for v in out.values()), ('English length within the longest live description', {i: len(v['new_en']) for i, v in out.items()}))
    rec['osama_spec_en_1204'] = out
    print('OSAMA SPEC EN', {i: v['new_en'][:30] for i, v in out.items()})
