"""Helicopter range and optics (Lateralus 21 Nov 2026, thread 1568104480459722894; proposal: Lateralus 0.9 Changelog, "Helicopter range" tab).
- Row 19: every radar ability row has RadarLowAltOpticsModifier = RadarLowAltWeaponRangeModifier. In 0.9.3 only row 59
  "Radar LongRange Static" differs (optics 1.0, range 2.0; Patriot, Buk, IRIS-T SLM, S-300/S-350/S-400, HQ-6A/9B/9C/11/12/16).
- Rows 16-17 and 20 (Option B): each radar row gets a helicopter range multiplier and a helicopter optics multiplier. They start at the
  row's own low-altitude multipliers, so nothing changes in game until a value is edited.
- Row 3/6: helicopter range per ammo id ("ammo": {id: range in game units, as LowAltRange}). Lateralus 21 Nov 11:37: start at the current
  low-altitude values, so every ammo that can target helicopters (TargetType flag 8) gets its LowAltRange (GroundRange if 0).
- Rows 12-14: helicopter optics per sensor ("sensors", matched by the observer's ground/low/high optics), starting at OpticsLowAltitude.
- Row 18: "heliUnits" = units with at least one weapon whose ammo can target helicopters (card lines are shown only for them).
The runtime (runtime-qa/HeliRange.cs) finds a unit's radar row by the values the game copies into RadarAbilityComponent, so rows with the
same values must have the same helicopter multipliers (checked here).
apply(t, g, ok) checks the old values first; contract(t) returns helicopter-range.json; check(merged) lists what is missing in a package."""
FIX={59:(1.0,2.0)}  # ability row: (old, new) RadarLowAltOpticsModifier
# Lateralus 21 Nov 2026 13:13 PST: "I want the low altitude optics changed back to vanilla value for long-range SAMs (4000m), but keep the 5,300m
# for high altitude." Long-range SAM sensors: OpticsLowAltitude 2650 -> 2000 raw (vanilla, 4000 m on the card), OpticsHighAltitude stays 2650
# (5300 m). Undoes the low half of 0.9.1-dev.2 (c3a0fd3b, 48f6d248). Sensor 8 (PAC-2/3/MSE, S-300PM/V4, S-350, S-400, Buk M2, IRIS-T SLM), 27
# (Buk M3) and the China copies (HQ-6A, HQ-11, HQ-12, HQ-16, HQ-9A, HQ-9B, HQ-9C). Each is used only by long-range SAMs. NASAMS (sensors 7 and 36)
# is already at vanilla low and is not changed.
LR_LOW=(2650.0,2000.0)
FILE='UserData/FreedomArrow/helicopter-range.json'
HELI_OPTICS={6:2000.0,9:2000.0,24:2000.0}  # sensor: optics against helicopters (raw) where it is not the low-altitude value: planes (plane_low_optics_0101.py)
AMMO={}  # ammo id: helicopter range (game units) that differs from its LowAltRange; others start at LowAltRange
# ability row: {'helicopterRangeMultiplier': x, 'helicopterOpticsMultiplier': y}; rows not listed start at today's low-altitude values.
# Lateralus 21 Nov 2026 13:2x PST: "set Helicopter Range multipliers on long range SAM's to 1.25". Long-range radar rows 59 "Radar LongRange Static"
# and 123 "Radar LongRange Static NonDefault" (one group): helicopter range x1.25 instead of the low-altitude x2.0. The range multiplier matters only for units with a
# helicopter-capable weapon: NASAMS (row 123; AMRAAM and AIM-9) and the Patriot PAC-2/PAC-3/PAC-3 MSE through their M2 and M240 machine guns (their missiles cannot target helicopters).
# Lateralus 21 Nov 2026 15:1x PST: radar against helicopters "should only be increased by 25% (1.25)" for optics too (was left at the low-altitude x2.0).
EDIT={59:{'helicopterRangeMultiplier':1.25,'helicopterOpticsMultiplier':1.25},123:{'helicopterRangeMultiplier':1.25,'helicopterOpticsMultiplier':1.25}}
# Lateralus 23 Nov 2026 16:3x PST: radar optics and range multipliers may differ; the card's radar tooltip shows both at every altitude
# (runtime-qa/HeliRangeCard.cs), so none is hidden. This replaces the optics = range build check of 16:2x (Lateralus: "In that case just make the
# tool tip show both so the differences aren't hidden anymore").
# Radar icon label on the card (Lateralus 24 Nov 2026, thread 1568104480459722894: "separate radar ability icons that have labels under them, e.g.
# 'IR SHORAD' 'SA SHORAD'"). Filled by shorad_radar_1124.py: ability row -> label; rows with the same values must have the same label.
LABEL={}
LABEL_ZH={}   # SA / IR / LR are shown as they are in every language (Lateralus 24 Nov 18:4x: short tags)
# Tooltip title per label (Lateralus 24 Nov 18:4x "change the tooltip title for each one as well"): (English, Chinese).
TITLE={'SA':('SA SHORAD Radar','半主动近程防空雷达'),'IR':('IR SHORAD Radar','红外近程防空雷达'),'LR':('Long-Range SAM Radar','远程防空雷达')}
def radar_rows(AB):return {i:a for i,a in AB.items() if a and a.get('IsRadar')}
def key(a):return (float(a['RadarLowAltOpticsModifier']),float(a['RadarHighAltOpticsModifier']),float(a['RadarLowAltWeaponRangeModifier']),
                   float(a['RadarHighAltWeaponRangeModifier']),float(a['RadarSwitchCooldown']),bool(a['IsRadarStatic']))
def apply(t,g,ok):
    AB=t['AbilitiesJson']
    for i,(old,new) in FIX.items():
        a=AB[i];ok(a['IsRadar'] and a['RadarLowAltOpticsModifier']==old and a['RadarLowAltWeaponRangeModifier']==new,(i,'radar low optics',a['RadarLowAltOpticsModifier']))
        g.put('AbilitiesJson',i,{'RadarLowAltOpticsModifier':new})
    lr={r['UnitId'] for r in t['UnitAbilitiesJson'].values() if r and (a:=AB.get(r['AbilityId'])) and a.get('IsRadar') and a.get('IsRadarStatic')
        and a.get('RadarLowAltWeaponRangeModifier')==2.0 and r['UnitId'] in t['Units']}
    SU,S=t['SensorUnitsJson'],t['SensorsJson']
    sens={r['SensorId'] for r in SU.values() if r and r['UnitId'] in lr and S[r['SensorId']]['OpticsLowAltitude']==LR_LOW[0]}
    ok(len(sens)==9 and {8,27}<=sens,('long-range SAM sensors at 2650 low',sorted(sens)))
    for sid in sorted(sens):
        users={r['UnitId'] for r in SU.values() if r and r['SensorId']==sid}
        ok(users<=lr and S[sid]['OpticsHighAltitude']==2650.0,(sid,'long-range SAM sensor used only by long-range SAMs, high 2650',sorted(users-lr)))
        g.put('SensorsJson',sid,{'OpticsLowAltitude':LR_LOW[1]})
    ok(all(S[r['SensorId']]['OpticsLowAltitude']<=LR_LOW[1] for r in SU.values() if r and r['UnitId'] in lr),'every long-range SAM sensor low <= 2000 raw')
    rows=radar_rows(AB)
    ok(all(a['RadarLowAltOpticsModifier']==a['RadarLowAltWeaponRangeModifier'] for a in rows.values()),'every radar row: low optics = low range multiplier')
    A=t['AmmunitionsJson']
    for i,r in AMMO.items():ok(i in A and int(A[i].get('TargetType') or 0)&8 and r>0,(i,'helicopter range ammo can target helicopters'))
def contract(t):
    AB,U,UA=t['AbilitiesJson'],t['Units'],t['UnitAbilitiesJson']
    users={}
    for r in UA.values():
        if r:users.setdefault(r['AbilityId'],set()).add(r['UnitId'])
    groups={}
    for i,a in sorted(radar_rows(AB).items()):
        k=key(a);v=EDIT.get(i,{})
        m=(float(v.get('helicopterRangeMultiplier',a['RadarLowAltWeaponRangeModifier'])),float(v.get('helicopterOpticsMultiplier',a['RadarLowAltOpticsModifier'])))
        assert m[0]>0 and m[1]>0,(i,m)
        gr=groups.setdefault(k,{'abilities':[],'names':[],'multipliers':m,'label':LABEL.get(i)})
        assert gr['multipliers']==m,(i,'radar rows with the same values need the same helicopter multipliers',gr['abilities'])
        if LABEL.get(i):
            assert gr['label'] in (None,LABEL[i]),(i,'radar rows with the same values need the same icon label',gr['abilities'],gr['label'])
            gr['label']=LABEL[i]
        gr['abilities'].append(i);gr['names'].append(a.get('Name'))
    radar=[{'abilities':gr['abilities'],'names':gr['names'],'lowAltOptics':k[0],'highAltOptics':k[1],'lowAltRange':k[2],'highAltRange':k[3],
            'switchCooldown':k[4],'static':k[5],'helicopterRangeMultiplier':gr['multipliers'][0],'helicopterOpticsMultiplier':gr['multipliers'][1],
            **({'label':gr['label'],'labelZh':LABEL_ZH.get(gr['label'],gr['label']),
                **({'title':TITLE[gr['label']][0],'titleZh':TITLE[gr['label']][1]} if gr['label'] in TITLE else {})} if gr['label'] else {})}
           for k,gr in groups.items()]
    A,WA,S=t['AmmunitionsJson'],t['WeaponAmmunitionsJson'],t['SensorsJson']
    used={r['AmmunitionId'] for r in WA.values() if r}
    heli_ammo={i for i in used if i in A and int(A[i].get('TargetType') or 0)&8}
    ammo={str(i):float(AMMO.get(i,A[i]['LowAltRange'] if A[i].get('LowAltRange') else A[i]['GroundRange'])) for i in sorted(heli_ammo)}
    heli_units=sorted({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] in heli_ammo})
    trip={}
    for i,r in sorted(S.items()):
        if not r:continue
        k=(float(r['OpticsGround']),float(r['OpticsLowAltitude']),float(r['OpticsHighAltitude']))
        trip.setdefault(k,[]).append(i)
    for k,ids in trip.items():assert len({HELI_OPTICS.get(i,k[1]) for i in ids})==1,(ids,'sensors with the same values need the same helicopter optics')
    sensors=[{'sensors':ids,'ground':k[0],'low':k[1],'high':k[2],'helicopterOptics':HELI_OPTICS.get(ids[0],k[1])} for k,ids in trip.items()]
    return {'note':'Helicopter range and optics (Lateralus 21 Nov 2026). Radar entries are matched by the values in RadarAbilityComponent. '
                   'Multipliers replace the low-altitude ones only when the target is a helicopter at Low altitude and the radar is on.',
            'ammo':ammo,'radar':radar,'sensors':sensors,'heliUnits':heli_units,'perfLogSeconds':60}
def check(get):
    AB=get('AbilitiesJson');miss=[]
    S=get('SensorsJson')
    if S.get(8,{}).get('OpticsLowAltitude')!=LR_LOW[1]:miss.append(f'sensor 8 OpticsLowAltitude {LR_LOW[1]}')
    for i,(old,new) in FIX.items():
        if AB.get(i,{}).get('RadarLowAltOpticsModifier')!=new:miss.append(f'ability {i} RadarLowAltOpticsModifier {new}')
    return miss
