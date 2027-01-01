"""Leopard 2A8 of the public version (503, the Baltic spec): its armour package gives an active protection system (Trophy, two charges, since 26 Nov) for 5 points and does not say so. Osama 1 Jan 2027 15:44, thread 1567745029781454889: "It needs to be +60 like all aps
upgrades", "That goes into next rc". The package costs 60 instead of 5 and has the name and picture of the German one (osama_armour_1229.py). The German Leopard keeps its +70 (Osama 29 Dec: "+70 like the Abrams"); the Abrams, T-90M and the other tanks with Trophy or Arena stay at +70."""
LEO, PSO = 503, 2116


def apply(t, g, ok, rec):
    U, O, AB = t['Units'], t['OptionsJson'], t['AbilitiesJson']
    o = O[PSO]; ok(U[LEO]['HUDName'] == 'Leopard 2A8' and (o['Name'], o['UIName'], o['Cost']) == ('Armor Leopard2A8 PSO', 'Custom_Option_Uparmored', 5) and AB[o['Ability2Id']]['IsAPS'] and AB[o['Ability2Id']]['APSQuantity'] == 2, ('Leopard 2A8 package before', o['UIName'], o['Cost']))
    g.put('OptionsJson', PSO, {'UIName': 'Uparmored + Trophy APS', 'Cost': 60, 'OptionPicture': O[414]['OptionPicture']})
    return {'option': PSO, 'name': O[PSO]['UIName'], 'cost': O[PSO]['Cost'], 'picture': O[PSO]['OptionPicture']}
