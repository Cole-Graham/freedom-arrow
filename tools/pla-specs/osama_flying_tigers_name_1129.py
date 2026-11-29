"""Flying Tigers Chinese name (Osama 29 Nov 2026 00:0x PST, thread 1567745029781454889: "flying tigers are missing their chinese name").
The 26 Nov rename (pla_light_brigade_names_1126) set the card name to English only, 'Flying Tigers'. Now the bilingual form every China card uses,
'Flying Tigers 飞虎队' (飞虎队 = the Hong Kong SDU's Chinese name, simplified like the other China cards): LangNames.cs shows the English half in
other languages and the Chinese half in a Chinese game. Unit 1187; its row Name 'PLA Beijing Swords 蓝剑' stays (tools find the unit by it), and the
voice map is by unit id. Runs at the end, after every section that checks the card name 'Flying Tigers'."""
FT, OLD, NEW = 1187, 'Flying Tigers', 'Flying Tigers 飞虎队'


def apply(t, g, ok, rec):
    U = t['Units']
    ok(U[FT]['HUDName'] == OLD and U[FT]['Name'] == 'PLA Beijing Swords 蓝剑' and not any(u and u.get('HUDName') == NEW for u in U.values()), ('Flying Tigers 1187', U[FT].get('HUDName')))
    g.put('Units', FT, {'HUDName': NEW})
    rec['osama_flying_tigers_name_1129'] = {FT: [OLD, NEW]}
    print('FLYING TIGERS NAME', rec['osama_flying_tigers_name_1129'])
