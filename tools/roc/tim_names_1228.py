"""Chinese names on the ROC infantry cards (Tim Gery's list of 28 Dec 2026 02:10 PST; Osama 02:54, blue dragons thread 1573418243715113213: "apply these names to the ROC units").
The bilingual form every China card uses, English first: LangNames.cs shows the English half in other languages and the Chinese half in a Chinese game. HUDName only; the internal Name stays.
Runs after every other ROC section (several of them check the English card names). Not on Tim's list, so unchanged: ROC Marines AT, ROC Riflemen T112, Reserve Marine, Reserver Kestrel,
ASSC Stand-off, Spike LR Team, Kestrel ATGM Team, Frogmen Fire Support, SF Section LR."""
# unit Name: (card name before, card name now)
NAMES = {
    'ROC ASSC': ('ASSC', 'ASSC 涼山特勤隊'),
    'ROC FGM-148 Team': ('FGM-148 Team', 'FGM148 反裝甲組'),
    'ROC TOW-2A Team': ('Mobile AT Task Force', 'Mobile AT Task Force 機動反甲特遣隊'),
    'ROC DMS Team': ('ROC AA Team', 'ROC AA Team 防空組'),
    'ROC Marine': ('ROC Marines', 'ROC Marines 海軍陸戰隊'),
    'ROC Reserver': ('ROC Reserver', 'ROC Reserver 預備役步兵'),
    'ROC Mech. Riflemen': ('ROC Riflemen', 'ROC Riflemen 機械化步兵'),
    'ROC SF Section': ('SF Section', 'SF Section 特戰小組'),
    'ROC SMAW Team': ('SMAW Team', 'SMAW Team 火力支援組'),
    'ROC Marine Frogmen CQC': ('Marine Frogmen CQC', 'Marine Frogmen CQC 兩棲偵蒐大隊'),
    'ROC Marine Frogmen': ('Marine Frogmen LR', 'Marine Frogmen LR 兩棲偵蒐大隊'),
    'ROC SF Scout': ('Reserve Scout', 'Reserve Scout 預備役偵察組'),
    'ROC SF Snipers': ('SF Snipers', 'SF Snipers 特戰狙擊小組'),
    'ROC SF Snipers M107': ('SF Snipers M107', 'SF Snipers M107 特戰狙擊小組'),
}


def apply(t, g, ok):
    U = t['Units']; by = {}
    for i, u in U.items():
        if u and 5000 <= i <= 5999: by.setdefault(u['Name'], []).append(i)
    if not by: return 'no ROC in this build'
    taken = {u.get('HUDName') for u in U.values() if u}; out = {}
    for name, (old, new) in NAMES.items():
        ok(len(by.get(name, ())) == 1, (name, 'one ROC unit', by.get(name))); i = by[name][0]
        ok(U[i]['HUDName'].strip() == old and new not in taken and new.startswith(('FGM148 ', old + ' ')), (name, 'card name before', U[i]['HUDName']))
        g.put('Units', i, {'HUDName': new}); out[i] = new
    return out
