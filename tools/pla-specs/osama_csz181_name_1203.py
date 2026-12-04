"""CSK-181 transport shown as CSZ-181 (Osama 3 Dec 2026 21:4x PST, thread 1572407822849810463: "For the love of God can we fix the csk-181
transport model please? ... It should be renamed CSZ181"). Unit 1230 'PLA CSK-181 Transport' (Rocket Force transport, model m_csk181): HUDName
'CTL-181' (qq_fixes_1125 / pla_light_brigade_tiger_1126) -> 'CSZ-181'. The internal Name and the hidden catalogue card 1058 are unchanged.
Runs after every other section that touches the HUDName."""
UNIT = 1230


def apply(t, g, ok, rec):
    U = t['Units']
    ok(U[UNIT]['Name'] == 'PLA CSK-181 Transport' and U[UNIT]['HUDName'] == 'CTL-181', ('CSK-181 transport 1230', U[UNIT]['HUDName']))
    g.put('Units', UNIT, {'HUDName': 'CSZ-181'})
    ok(U[UNIT]['HUDName'] == 'CSZ-181', 'CSZ-181 name')
    rec['osama_csz181_name_1203'] = {UNIT: 'CTL-181 -> CSZ-181'}
