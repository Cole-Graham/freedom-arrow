"""Light CAB description (Osama 29 Nov 2026 03:5x PST, thread 1572407822849810463: "we gotta fix the description of the light CAB, it should be light
cab with SF and PAP"). The PLAGF Light Combined Arms Brigade spec was made as a copy of the Medium CAB (pla_light_brigade_units_1126.py), so it
still showed the Medium CAB's bilingual description ("A medium combined arms brigade ... fast wheeled vehicles ..."). It now describes a light
combined arms brigade with special operations forces (SF) and the People's Armed Police (PAP), English then Chinese as the other China specs
(LangNames.cs shows the half for the game language). Runs after the plb scope, which creates the spec."""
EN = ("A light combined arms brigade of the PLA Ground Force, joined by special operations forces and the People's Armed Police: light, fast "
      "vehicles carry elite infantry, commandos and armed police that strike quickly and keep moving.")
ZH = '解放军陆军轻型合成旅，与特种作战部队和武警部队合编：轻型快速车辆搭载精锐步兵、特战队员和武警，快速打击并保持机动。'


def apply(t, g, ok, rec):
    S = t['SpecializationsJson']
    (light,) = [i for i, s in S.items() if s and str(s.get('UIName', '')).startswith('PLAGF Light Combined Arms Brigade')]
    (medium,) = [i for i, s in S.items() if s and str(s.get('UIName', '')).startswith('PLAGF Medium Combined Arms Brigade')]
    before = S[light]['UIDescription']
    ok(before == S[medium]['UIDescription'] and before.startswith('A medium combined arms brigade'), ('Light CAB still has the Medium text', before[:60]))
    g.put('SpecializationsJson', light, {'UIDescription': EN + ' ' + ZH})
    ok(S[light]['UIDescription'] == EN + ' ' + ZH and S[medium]['UIDescription'] == before, 'Light CAB text set; Medium unchanged')
    rec['osama_light_cab_desc_1129'] = {'spec': light, 'before': before, 'after': S[light]['UIDescription']}
    print('LIGHT CAB DESCRIPTION', light, S[light]['UIDescription'])
