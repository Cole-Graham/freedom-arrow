"""Chinese descriptions for 3 China specs (SmallWD, Simplified Chinese localization team, 3 Dec 2026 20:3x PST, thread 1578265945716293744, file
0.9.9c.txt section 2: "参照我给出的修改后的中文内容，帮我更改中文下的简介"). Only the Chinese half of UIDescription changes; the English half stays
(the file's English is marked reference only, needing a native speaker). LangNames.cs shows the half for the game language.
- 21 Medium CAB: HQ-17 and similar moved to the Light CAB; the Medium CAB keeps HQ-9B and PGL-625, so the text follows the content.
- 70 Light CAB: cleaner wording; it now holds the special forces.
- 20 Amphibious CAB: the special forces moved to the Light CAB, so the text describes Marines + amphibious brigade with naval aviation."""
ZH = {21: '解放军陆军的中型合成旅的步兵会在新锐轮式车辆和火箭炮兵的支持下机动对抗敌人，猛烈打击敌人。',
      70: '轻合专精有众多轮式火力平台和野战防空导弹，同时空地一体打击也不在话下。该专精有全军的特种部队精英（甚至是老武），真 的 很 多（甚至不是老武）。',
      20: '海军陆战队和两栖合成旅合兵一处，为冲滩作好准备。天上有海航的机队提供支援。'}
NAMES = {21: 'PLAGF Medium Combined Arms Brigade', 70: 'PLAGF Light Combined Arms Brigade', 20: 'PLAN & PLAGF Amphibious CAB'}
import re
CJK = re.compile(r'[　-〿㐀-鿿＀-￯]')


def apply(t, g, ok, rec):
    S = t['SpecializationsJson']; out = {}
    for i, zh in ZH.items():
        s = S[i]; d = s['UIDescription']; m = CJK.search(d)
        ok(str(s['UIName']).startswith(NAMES[i]) and m, ('spec', i, 'name/bilingual description before', s['UIName']))
        en = d[:m.start()].rstrip()
        g.put('SpecializationsJson', i, {'UIDescription': en + ' ' + zh})
        ok(S[i]['UIDescription'] == en + ' ' + zh, ('spec', i, 'new Chinese description'))
        out[i] = {'name': s['UIName'], 'old_zh': d[m.start():], 'new_zh': zh}
    rec['smallwd_spec_zh_1203'] = out
    print('SMALLWD SPEC ZH', {i: v['new_zh'][:12] for i, v in out.items()})
