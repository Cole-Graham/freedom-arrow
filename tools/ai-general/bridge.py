#!/usr/bin/env python3
"""The models behind the LLM chain of command (mod/source/runtime-qa/AiGeneral.cs). Listens on localhost only; no key ever goes into the mod.
  bridge.py [--port 8977] [--general MODEL] [--officer MODEL] [--log FILE]
MODEL: claude:<id>[@effort] = the Claude Code login of this machine; codex:<id>[@effort] = its ChatGPT login (Codex);
gpt:<id>[@effort] = OpenAI's API, paid per use, key in --gpt-key; openai:<id> = an OpenAI-style API (OpenCode: --url, key in --key-file).
POST /new {"match": "..."} starts fresh sessions; POST /general and /officer take the state and return the orders."""
import argparse, copy, hashlib, json, math, os, re, subprocess, tempfile, threading, time, urllib.error, urllib.request, uuid
from concurrent.futures import ThreadPoolExecutor
try: import limits   # beside this file: the unit limits for the public 1.0.0
except Exception as e: limits = None; print(f'UNIT LIMITS OFF, limits.py: {e!r}', flush=True)
try: import income   # the income by how the match stands
except Exception as e: income = None; print(f'DYNAMIC INCOME OFF, income.py: {e!r}', flush=True)
try: import sead   # SEAD planes in groups by match time, the public builds of sead.BUILDS only
except Exception as e: sead = None; print(f'SEAD GROUPS OFF, sead.py: {e!r}', flush=True)
try: import arty   # rocket launchers and howitzers: the least each bot has by match time, and shells before an attack (Osama 31 Dec 2026)
except Exception as e: arty = None; print(f'ARTILLERY OFF, arty.py not read: {e!r}', flush=True)
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

GAME = """This is Broken Arrow, a real-time tactics game (modern combined arms). Your team holds zones on a map; every zone you own gives its points all the time, so the
side that holds more zone points for longer wins. Each group is one player's battle group; "points" is the price of its living units, a measure of strength. Units bought
appear at our spawn and drive to the group's muster point first. known_enemy is only what we have spotted in the last 75 seconds: 0 can mean nobody looked. "km" is the
distance from each group to the zone; groups move about 1 km per minute. A group attacks as one wave. Two groups on one goal add up. Fights are decided by local strength: with twice the
points you destroy the enemy and lose little, with equal points both are ruined, with less you lose everything for nothing. Both teams get the same money, or we get our_income_factor
times his when the state has it; enemy_total_estimate counts that and is what he really has; whatever of it is not in known_enemy is somewhere unseen, most likely behind the zones he holds or moving up. In the first five
minutes nearly all of it is unseen: a zone that looks empty then is not weak. Living units are worth more than a zone: lose no wave for 2 points.
Take ground. The team that decides where the fight happens wins: when a group is stronger than what stands against it, it pushes: clears the enemy out of the zone and drives on
behind it. A group that sits on a zone gives the enemy time. Zones with an enemy inside give nobody points: such a zone must be cleared at once, with a second group when one is not
enough. A group with quiet_seconds over 20 gets a new, contested or enemy zone. After the opening some group should always be pushing.
Push with measure: only where we are stronger than what is known plus what may stand unseen behind it, with a scout ahead and AA near, one hop at a time. A group that has just
lost much holds and refills first. Do not push into something as strong or stronger: hold there and bring a second group. The guns of the team in range shell an enemy position by themselves before our squads go in, and one that is too strong until it is weak enough:
mortars from the start, bigger guns (buy factor Arty) after the first five minutes, worth it against an enemy who sits in a zone. Join two groups against a strong zone and wait until they are together. Never
empty a middle zone we hold: when one group moves on, another stays or comes there. The last group on a middle zone with the enemy near refuses to leave it; left_behind lists
zones where a group left one unit. Fight as a line of neighbouring zones, not as one mass. Only a zone the enemy really threatens deserves a group that waits. "our side" zones that nobody owns are taken by a single vehicle on its own: never send a group there, only when the enemy is inside or near one. The opening is a
race for the "middle" zones, which decide the match: send the groups straight there, spread over them. "enemy side" zones cost the most.
Stances: push = the normal stance for a group that is as strong as what it meets, or stronger: go in earlier, clear the enemy out of the zone, then move the line
forward past it. attack = the wave starts at 70 % of the enemy strength already instead of waiting for equal strength; only for a last chance or when speed decides. hold = take or keep the zone by the careful standard rules (for a group that
is weaker than what stands against it). gather = collect strength near the zone, do not go in. retreat = pull the wave back to the muster point.
An order lasts 90 seconds unless repeated. Groups you give no order decide for themselves, and they are decent at it. Changing a group's zone costs it a minute or more of
driving, and it goes in piecemeal, so do not change an order without a strong reason. After the deployment phase a group's opening zone
stays its zone unless the enemy forces a change. Never swing the whole team from one side of the map to the other: at every moment each half of the front keeps a group. A single
squad or vehicle that slips onto a zone on our side is the business of ONE group, the nearest that holds no contested zone; the others stay where they are."""
# since 23 Dec 2026 (state "v": 2; dev.4 and older send none and get SYSTEM['general']): up to four groups per bot, units by name, fire orders (Osama: "this is basically almost no control over
# the battlefield?", "he should be able to split armies into groups more than just 2 even", "he can request units to buy given the situation")
GAME2 = """This is Broken Arrow, a real-time tactics game (modern combined arms). You are the general of a team of bots in a battle. Your team holds zones on a map; every zone you own gives its points
all the time, so the side that holds more zone points for longer wins. Zones with an enemy inside give nobody points. "points" of a unit or group is its price, a measure of strength.

THE STATE. Every 15 seconds you get the battle as JSON. Places "pos" are [x, z] in km; ground units move about 1 km a minute. groups: the battle groups you command: "8A" is group A of bot 8; units = living
units by kind (Armor tanks, Ifv, Inf squads, AT anti-tank teams and vehicles, Recon), points, can_move = the part of its points that can be ordered now (the rest holds buildings, stands on watch or is in repair: only can_move attacks), in_wave = the part that is attacking, enemy_near / friends_near = points within 0.9 km of it, order = your stance or
"own decision", state = what it does now. bots: money, what it saves for, what became of your requests, support = its units that no group has (artillery, AA, aircraft, scouts: they work by themselves), deck = what
it can buy with prices (only in the first states). known_enemy and enemy_units are only what we have spotted in the last 75 seconds: 0 can mean nobody looked. looked_seconds_ago says when one of ours last had
a zone in sight, -1 never. Both teams get the same money, or we get our_income_factor times
his, or he earns enemy_income_factor times what you earn: then an even trade of points is a loss for you, so win by trading better and by holding more zones, not by matching his numbers. enemy_total_estimate counts that and is what he really has; what of it is not in known_enemy is somewhere unseen, most likely behind the zones he holds or moving up. In the first five minutes nearly all is unseen.

HOW FIGHTS GO. Local strength decides: with twice the points you destroy the enemy and lose little, with equal points both are ruined, with less you lose everything for nothing. Two groups on one zone add up.
Living units are worth more than a zone: lose no group for 2 points. Zones: "middle" zones decide the match, race for them in the opening; "our side" zones that nobody owns are taken by single vehicles on their
own; "enemy side" zones cost the most.

GROUPS. Each bot has one army; you may split it in up to four groups, A to D. A always exists and is everything you do not give to B, C or D; units you buy join A unless you say otherwise.
To make a group, name it with the units it gets: {"group": "8B", "units": {"Armor": 2, "Inf": 2, "AT": 1}, ...}. At least 3 units, better 5 to 8 with tanks or IFVs and infantry together, worth 500 points or more (less is too weak to
attack alone); leave at least as much in A.
A group is filled up to these numbers from A after losses. Leave "units" out to keep a group as it is; give new numbers to change it. A group you do not name joins A again.
Units in a fight change group only when it is over. The game pays for groups in two ways: more zones held at once, and attacks from two sides; it punishes them in one: small groups that meet a big one die.
- Split when: two zones next to each other can both be fought for; a strong zone can be attacked from the front and a side at the same time; the enemy threatens a second place and one group is enough there.
- No guards. A group that stands on a quiet zone (enemy_near 0, known_enemy 0) is lost for the battle: when a group moves on, one unit stays on a middle zone by itself (left_behind) and warns you, and the next
  group is a minute away. Give such a group the next zone or let it join again. Points that fight decide: most of your points should be in_wave or on the way to a fight they win.
- A group of more than about 10 units is a clump: its units block each other, one barrage hits them all, and one flank attack beats them. From about 10 units on, split it: give the new group its own zone next to the
  first, or the side of the same zone.
- Do not split: under about 800 points a bot, or when the enemy comes in one mass (known enemy at one place over 1.5 times your strongest group there).
- Merge or bring them together: when a group is outnumbered (enemy_near over 1.5 times its points plus friends_near) it retreats, or a second group reaches it within a minute; never let it fight alone. Leave a group
  out when it has done its job, or is down to 3 units.
- Two groups for one attack go to the same zone in the same answer, one "side": "front", one "left" or "right" (as seen by the attacker). Do not scatter the team: usually
  4 to 6 groups for the team, and after the opening two or three of them attack ONE zone together (the main effort) while the others keep the zones we hold. The same points on every zone is not a goal: an attack that is
  too small is lost for nothing, and what it loses is missing from every attack after it. Our code places the units of a group beside each other and brings them in as one wave.
- Changing a group's zone costs it a minute or more of driving and it arrives piecemeal: a group whose in_wave is 0 is still on the way or gathering, so keep its order, its zone AND its side, until it has fought, unless the zone is lost to
  something it cannot beat. COMMIT: one group, one job. It goes to its zone, fights until the zone is ours and quiet
for 30 seconds, and then goes FORWARD to a new one, never back to a zone it has just left. Only the groups in "free_to_move" can get another zone; the others are "committed" and keep theirs whatever you answer, so repeat them; plan with the others and with new units. "refused" = an order of yours the group did not do in the last 45 seconds, and why: do not give it again, plan with another group. "arrives_in" = seconds until a group on the road is at its zone: a zone is not lost or empty because nobody is there yet, wait for those who are coming. Swapping the zones of two
  groups is always wrong. Your first thought each time: which orders are still right? Repeat them word for word; change one or two groups at most. The main groups (A) hardly ever change. Do not chase every zone that flips. Never leave a middle zone with the enemy near it. Never swing
  the whole team from one side of the map to the other. One squad or vehicle that slips onto our side is the business of ONE group.

STANCES. Decide and push. For a zone that is not ours the order is push, and it stays push until the zone is ours or the group is beaten: a push gathers its whole wave in front of the zone by itself, so do not switch to
hold or gather to wait for somebody. hold and gather there count only against 1.5 times our strength, else our code makes them push. Do not move groups around between zones: every group on the road is points that do not fight.
push = the normal one for a group as strong as what it meets, or stronger: go in, clear the enemy out of the zone, then move the line past it. attack = go in at 70 % of the enemy's strength already; only when speed
decides. hold = take or keep the zone carefully (a guard, or a group that is weaker). gather = collect strength near the zone, do not go in. retreat = come back to the muster point. An order lasts 90 seconds unless
repeated. Take ground: the team that decides where the fight happens wins. A group with quiet_seconds over 20 needs a new zone. After the opening some group should always be pushing, with measure:
only where we are stronger than what is known plus what may stand unseen behind it. A group that has just lost much holds and refills first.

THE OPENING is your most important answer: phase "deployment", before the battle. Each bot has its "money" (1,500, or 2,250 against players) and then about 200 to 300 a minute. You write the whole opening purchase of every bot, in the order it is
to be bought (one purchase about every 3 seconds, so the first ones are at the front first), and the groups with their zones, so each unit drives straight to its group's zone from the start.
- First each bot buys by itself a long-range SAM, a helicopter with air-to-air missiles, a recon vehicle and a recon helicopter, as far as its deck has them ("bought first by itself" in the deck text has the prices). A minute later come an AA vehicle that guards the SAM, a supply truck and one short-range AA.
  Plan the rest of that money completely, and one or two units more for the money that comes in: up to 16 "buy" lines a bot.
- The race for the middle zones decides the opening: squads in rides marked "fast" first (wheels, up to twice as fast as tracks), tanks right behind them. No squad marked "slow rides only" and no slow ride for a middle zone far away. Count the price of the ride and of every squad.
- Tanks: at least two real ones (100 points or more) for each bot, among the first six lines; about a quarter of the points of the army should be tanks all through the battle.
- Each bot needs an army that can fight: tanks, IFVs, infantry, anti-tank teams, one short-range AA. Bots may differ: one heavy for the strongest zone, one fast.
- Squads and anti-tank teams ride vehicles with an autocannon ("cannon" in the ride list), they fight on after the squads are out; one with only a machine gun is replaced by one with a cannon when there is one.
- "ride": the vehicle for the squads, from "rides for squads"; it must have at least as many seats as the squad has men and fit the squad's own branch, else another one is taken; free seats are filled with the next squads of the same line (count 2 = two squads), else with other squads. IFVs that carry squads are asked for this way.
- Give the groups B, C, D their "units" already and say in each buy line which group it is for. Usually 2 groups a bot in the opening, for different zones next to each other; a group needs 3 units.
- No artillery but one mortar a bot, no planes. In the first answers after it "still_to_buy" shows what is left of the opening list; it goes on by itself, do not repeat it.

BUYING. What a bot must have it buys by itself, before your list: the long-range SAM and the AA vehicle that guards it, a supply truck when stock is low, scouts, one short-range AA, and tanks when they are under 22 % of the army. Your list gets the money that is left. The bots fill up a balanced army by themselves and sell machine-gun transports whose squad is dead. They also buy artillery, an attack helicopter or a bomber against a mass of enemies.
Ask for a unit when the situation needs it: anti-tank teams against tanks, tanks or IFVs against infantry, artillery against an
enemy who sits in a zone, AA against his helicopters. "buy": [{"bot": 8, "unit": "exact name from its deck", "ride": "vehicle, optional", "count": 1, "group": "B"}]: bought after what the bot must have, before the rest of the usual mix; at most 3 lines a
bot; for a group it already has. The list replaces the last one: name what you still want NOW, leave out what "requests" says was bought. Refused: big artillery in the first 5 minutes, bombers and
other planes with ground weapons in the first 3. An empty list is normal. "lean" (optional) shifts the usual mix: factors 0.25 to 3 for Armor, Ifv, Inf, AT, AA, Arty, Recon, Heli, Air, AirAssault.

ARTILLERY. The guns shell what stands in front of our attacks by themselves. "fires": [{"zone": "Bravo", "wait": true}] sends them to one zone first, at most 3, the most important first; with wait the groups that
attack it start when the shells have landed, 60 seconds at most. Worth it against a known enemy who sits in a zone, with artillery in "support"."""
# "free": true in the state (AiGeneral.Free; Osama 24 Dec 2026: "The llm should have more freedom to make choices and decision", "Is there a solution to our llm backtracking on itself so often making it not decesive?"): an order is a
# job that stands until something needs a decision, he answers for those groups only, and half of the income is his. The parts of GAME2 that say otherwise, and what they say then. When Osama has chosen one of the two ways, the other goes
FREE = [
("""order = your stance or
"own decision", state = what it does now.""", """order = the job
you gave it or "own decision", state = what it does now."""),
("""give new numbers to change it. A group you do not name joins A again.""", """give new numbers with a new job to change it. A group you do not name keeps its job; the task "join" ends a group, its units go back to A."""),
("""Give such a group the next zone or let it join again.""", """Such a group comes into "decide": give it the next zone or let it join."""),
("""Leave a group
  out when it has done its job, or is down to 3 units.""", """A group
  that has done its job or is down to 3 units joins A."""),
("""- Changing a group's zone costs it a minute or more of driving and it arrives piecemeal: a group whose in_wave is 0 is still on the way or gathering, so keep its order, its zone AND its side, until it has fought, unless the zone is lost to
  something it cannot beat. COMMIT: one group, one job. It goes to its zone, fights until the zone is ours and quiet
for 30 seconds, and then goes FORWARD to a new one, never back to a zone it has just left. Only the groups in "free_to_move" can get another zone; the others are "committed" and keep theirs whatever you answer, so repeat them; plan with the others and with new units. "refused" = an order of yours the group did not do in the last 45 seconds, and why: do not give it again, plan with another group. "arrives_in" = seconds until a group on the road is at its zone: a zone is not lost or empty because nobody is there yet, wait for those who are coming. Swapping the zones of two
  groups is always wrong. Your first thought each time: which orders are still right? Repeat them word for word; change one or two groups at most. The main groups (A) hardly ever change. Do not chase every zone that flips. Never leave a middle zone with the enemy near it. Never swing
  the whole team from one side of the map to the other. One squad or vehicle that slips onto our side is the business of ONE group.""", """- JOBS. An order is a job: a group, a zone, a task and a side. It stands by itself until something happens that needs you; you do not repeat it. Changing a zone costs a group a minute or more of driving, and it arrives piecemeal.
  "decide" lists the groups that need a decision now and what happened: no job yet, its zone is ours and quiet, it was beaten, its zone was lost, the enemy there is over twice as strong, it cannot gather enough, or a zone of ours calls for
  help and nobody goes there. Give each of them ONE job in "jobs". All other groups are at work: leave them out, an order for them in "jobs" is not read. "decide" is empty: "jobs" is empty, that is the normal answer.
  "override" changes the job of one group that is not in "decide", one an answer, with the reason in "because". It is for a real mistake or a real chance, not for second thoughts: most answers have none.
  A decision is meant to last: the group fights for it until the next decision point. When it was beaten, the same job again is often right (it gathers and refills by itself, new units come to it); change it when the zone cannot be won.
  When its zone is ours and quiet it goes FORWARD to a new one, not back to a zone it has just left. Our code may refuse a job once, with the reason in "decide" or an event; give the same job again when you mean it.
  "arrives_in" = seconds until a group on the road is at its zone: a zone is not lost or empty because nobody is there yet. Never leave a middle zone with the enemy near it. Never swing the whole team from one side of the map to the
  other. One squad or vehicle that slips onto our side is the business of ONE group."""),
("""STANCES. Decide and push. For a zone that is not ours the order is push, and it stays push until the zone is ours or the group is beaten: a push gathers its whole wave in front of the zone by itself, so do not switch to
hold or gather to wait for somebody. hold and gather there count only against 1.5 times our strength, else our code makes them push. Do not move groups around between zones: every group on the road is points that do not fight.
push = the normal one for a group as strong as what it meets, or stronger: go in, clear the enemy out of the zone, then move the line past it. attack = go in at 70 % of the enemy's strength already; only when speed
decides. hold = take or keep the zone carefully (a guard, or a group that is weaker). gather = collect strength near the zone, do not go in. retreat = come back to the muster point. An order lasts 90 seconds unless
repeated. Take ground: the team that decides where the fight happens wins. A group with quiet_seconds over 20 needs a new zone. After the opening some group should always be pushing, with measure:
only where we are stronger than what is known plus what may stand unseen behind it. A group that has just lost much holds and refills first.""", """TASKS. take = go for the zone and win it: the group gathers its wave in front of it, attacks when it is strong enough, refills after a loss and tries again, clears the enemy out and drives on behind the zone. The normal task. hold = keep a
zone of ours where the enemy is or comes; a group that is weaker than what it meets. fall_back = bring the wave back to its gathering point, only when it would be destroyed; you are asked again 30 seconds later. Take ground: the team that
decides where the fight happens wins, and after the opening some group should always be taking a zone, with measure: only where we are stronger than what is known plus what may stand unseen behind it."""),
("""What a bot must have it buys by itself, before your list: the long-range SAM and the AA vehicle that guards it, a supply truck when stock is low, scouts, one short-range AA, and tanks when they are under 22 % of the army. Your list gets the money that is left. The bots fill up a balanced army by themselves and sell machine-gun transports whose squad is dead. They also buy artillery, an attack helicopter or a bomber against a mass of enemies.""",
"""After the first minute half of what each bot earns is yours: "your_fund". Your "buy" lines are paid from it as soon as it covers them, and while your list is empty the mix you set with "lean". Only the long-range SAM and the AA vehicle that guards it come before you. Money you do not ask anything for goes back to the staff after 45 seconds.
The staff of each bot spends the rest: a quarter of the income on planes (bombers with their escort, a fighter), the other quarter on a supply truck when stock is low, scouts, one short-range AA, a mortar, squads and tanks when they are short, artillery or an attack helicopter against a mass of enemies. "staff_wants" is what it would buy next, with the price and the reason: buy it yourself when you agree and it is urgent, or put your money in something else."""),
("""bought after what the bot must have, before the rest of the usual mix; at most 3 lines a
bot; for a group it already has.""", """paid from your fund, the first line first; at most 3 lines a
bot; for a group it already has."""),
("""big artillery in the first 5 minutes, bombers and
other planes with ground weapons in the first 3. An empty list is normal.""", """big artillery in the first 5 minutes, and planes (the staff buys them). AA, artillery or a helicopter while under 65 % of the army are tanks, IFVs, squads and anti-tank teams is refused once: ask again when you mean it. Money that is not spent wins nothing: keep on the list what the situation needs."""),
]
def freed(t):
    for old, new in FREE:
        if t.count(old) != 1: raise SystemExit('FREE: a sentence is not in GAME2 any more: ' + old[:60])
        t = t.replace(old, new)
    return t
# the state with the memory of spotted enemies (AiPicture.cs, "memory": true; Osama 25 Dec 2026: "He should have a more accurate picture of what he's seen from the Enemy"; one with the last 75 seconds only gets the text above)
MEMORY = [
("""known_enemy and enemy_units are only what we have spotted in the last 75 seconds: 0 can mean nobody looked.""", """known_enemy = points of the enemies we have spotted at a zone and do not know to be destroyed: enemy_units are seen now, remembered were seen earlier at that place, the newest seconds_ago. 0 can mean nobody looked.
coming = points seen moving toward a zone from outside of it, and from which zone. enemy_army = all of his we have spotted, by class: [believed alive, destroyed by us, seconds since one was last seen]; buy against it; a plane leaves it a minute after it was last seen, planes_seen_5min counts his flights we saw in 5 minutes. killed_us_unseen = what killed units of ours in the last 3 minutes and was not seen."""),
("""enemy_total_estimate counts that and is what he really has; what of it is not in known_enemy is somewhere unseen""", """enemy_total_estimate counts that and is the most he can have; what of it is not in known_enemy_total is somewhere unseen"""),
]
def remembering(t):
    for old, new in MEMORY:
        if t.count(old) != 1: raise SystemExit('MEMORY: a sentence is not in GAME2 any more: ' + old[:60])
        t = t.replace(old, new)
    return t
# the state with "one_group": true: a bot has one group until it is strong enough for two (AiGeneral.Splits, Virgil 25 Dec 2026); without it the text above stands
ONE_GROUP = [
("""with tanks or IFVs and infantry together, worth 500 points or more (less is too weak to
attack alone); leave at least as much in A.""", """with tanks or IFVs and infantry together. Our code makes a second group only in the battle and only when A has 1,000 points or more that can move: the new group needs 500 of them or more
and A keeps 500 or more (less is too weak to attack alone). A group with under 300 points left for a minute goes back to A."""),
("""- Do not split: under about 800 points a bot, or when""", """- Do not split: under 1,000 points of a bot that can move, or when"""),
("""usually
  4 to 6 groups for the team""", """usually
  3 to 5 groups for the team"""),
("""- Give the groups B, C, D their "units" already and say in each buy line which group it is for. Usually 2 groups a bot in the opening, for different zones next to each other; a group needs 3 units.""", """- In the opening each bot is one group, A, with everything it buys: send the groups of the bots to different middle zones next to each other. Buy lines need no group."""),
("""give one to A of every bot and to every group you want to make.""", """give one to A of every bot."""),
]
def one_group(t):
    for old, new in ONE_GROUP:
        if t.count(old) != 1: raise SystemExit('ONE_GROUP: a sentence is not in the text any more: ' + old[:60])
        t = t.replace(old, new)
    return t
ANSWER = "\n\nAnswer with one JSON object and nothing else:"
SYSTEM = {
 'general2': GAME2 + ANSWER + """
{"plan": "at most 30 words", "groups": [{"group": "8A", "zone": "Alpha", "stance": "push", "side": "front"}, {"group": "8B", "units": {"Armor": 1, "Inf": 2, "AT": 1}, "zone": "Bravo", "stance": "hold"}], "buy": [], "lean": {}, "fires": []}
"lessons_that_apply_now" in the state names the skills that fit this moment and where: answer each one with an order, a purchase or a word in the plan why not.
Name every group you want to exist, A of every bot included. side is optional. Use only zone names, bots and unit names from the state.""",
 'general': "You are the general of a team in a battle. " + GAME + """
You decide the plan: which zones matter, which group goes where, when to concentrate, and what to buy more of. Officers and soldiers below you do the rest.
Answer with one JSON object and nothing else:
{"plan": "at most 30 words", "orders": [{"group": 1, "zone": "Alpha", "stance": "hold"}], "buy": {"AT": 1.5}, "no_planes": false}
Give every group an order. buy: optional factors 0.25 to 3 on the usual share of Armor, Ifv, Inf, AT, AA, Arty, Recon, Heli, Air, AirAssault; leave a role out for the usual share.""",
 'officer': "You are the field officer of a team in a battle. The general made the plan; you carry it out. " + GAME + """
You may change a group's stance, and move a group to another zone marked "goal" or to a zone of ours in danger. You may not choose a new goal: tell the general in the report instead.
You are asked again as soon as you have answered, about once a minute, and your orders arrive 20-70 seconds after this state: do not react to the moment, find what the general
missed. Compare strengths: which group is about to lose a fight, stands idle, attacks alone where two should, or could take a weak zone next to it? Give an order only when it
clearly changes the outcome, with the reason in the report; otherwise return an empty list. Answer with one JSON object and nothing else:
{"orders": [{"group": 1, "zone": "Alpha", "stance": "retreat"}], "report": "at most 30 words for the general: what he missed and why, or empty"}"""}

SYSTEM['general2free'] = freed(GAME2) + ANSWER + """
{"plan": "at most 30 words", "jobs": [{"group": "8A", "zone": "Alpha", "task": "take", "side": "front"}, {"group": "8B", "units": {"Armor": 1, "Inf": 2, "AT": 1}, "zone": "Bravo", "task": "hold"}], "override": null, "buy": [], "lean": {}, "fires": []}
override, when you need it: {"group": "9A", "zone": "Echo", "task": "take", "because": "at most 12 words"}. In the deployment phase no group has a job: give one to A of every bot and to every group you want to make.
"lessons_that_apply_now" in the state names the skills that fit this moment and where: use them for the groups in "decide" and for what you buy. side is optional. Use only zone names, bots and unit names from the state."""

for _l in ('general2', 'general2free'): SYSTEM[_l + '+memory'] = remembering(SYSTEM[_l])
# a newer build without "memory" (CommanderSpotted.cs turned it off) still sends "one_group" and can_move: it gets the plain text, not this one (do_POST)
# builds up to 0.9.16-dev.8 send no "memory", no can_move and no enemy_income_factor: on the public bridge (--public) such a state gets the text of that time. Our own old-picture matches come to the other bridge and send can_move
DEV8 = [(", can_move = the part of its points that can be ordered now (the rest holds buildings, stands on watch or is in repair: only can_move attacks), in_wave", ", in_wave"),
        ("his, or he earns enemy_income_factor times what you earn: then an even trade of points is a loss for you, so win by trading better and by holding more zones, not by matching his numbers. enemy_total", "his; enemy_total")]
def dev8(t):
    for new, old in DEV8:
        if t.count(new) != 1: raise SystemExit('DEV8: a sentence is not in the text any more: ' + new[:60])
        t = t.replace(new, old)
    return t
for _l in ('general2', 'general2free'): SYSTEM[_l + '+dev8'] = dev8(SYSTEM[_l])
for _l in ('general2free', 'general2free+memory'): SYSTEM[_l + '+one'] = one_group(SYSTEM[_l])
# the state with "open_group" while tune.json has open_group above 0: in the first five minutes a bot has two groups, so that no middle zone in reach stays without one (Osama 27 Dec 2026, 23:54: "especially in the opener the AI
# isn't aggressive enough"; 22 matches: 52 of 147 middle zones had nobody of ours in the first minutes and were the enemy's at 5 min in 73 %, ours in 10 %; where a group came and the players had nobody we held 93 %). Without it the text above stands
OPEN = [
("""and A keeps 500 or more (less is too weak to attack alone). A group with under 300 points left for a minute goes back to A.""", """and A keeps 500 or more (less is too weak to attack alone). A group with under 300 points left for a minute goes back to A. Only the first five minutes are different: see THE OPENING."""),
("""- In the opening each bot is one group, A, with everything it buys: send the groups of the bots to different middle zones next to each other. Buy lines need no group.""", """- In the opening every middle zone the team can reach before the enemy gets a group of its own: a middle zone where nobody of ours came in the first minutes was the enemy's after five minutes in 3 of 4 earlier battles; where a
  group of ours came and he had nobody, it was ours in 9 of 10, also with under 300 points. Count the middle zones. As many as the team has bots, or fewer: each bot is one group, A. More: bots make a second group, B, until every
  middle zone has a group. Give B its job in this first answer, with "units" (3 at least: squads in fast rides with a cannon and one or two tanks or IFVs, about 500 points) and its zone, and say "group": "B" in the buy lines that
  are for it, among the first lines of the bot. A is everything else, the stronger one, and needs no "units": it gets the middle zone where the enemy will come first. A third group, C, only when a middle zone would still be without
  a group. A bot that is left over when every middle zone has a group stays one group and goes as the second group to the middle zone nearest to the enemy's spawn. No group gets an "our side" zone: single vehicles take those by
  themselves. The opening groups are there to arrive first, not to fight a mass: one that meets more than itself holds, or falls back to the zone of A. After five minutes a group with under 300 points goes back to A, and from then
  on the main effort counts."""),
("""give one to A of every bot.""", """give one to A of every bot and to every B you make."""),
]
def opened(t):
    for old, new in OPEN:
        if t.count(old) != 1: raise SystemExit('OPEN: a sentence is not in the text any more: ' + old[:60])
        t = t.replace(old, new)
    return t
for _l in ('general2free+one', 'general2free+memory+one'): SYSTEM[_l + '+open'] = opened(SYSTEM[_l])

# the officer of one battle group (CommanderOfficer.cs; Osama 24 Dec 2026: "muse can get more granular control right?"): goals for the squads on foot he is asked about. One question stands alone: the state holds the plan and the goals
# the state with "unknown": true: a zone nobody of ours has looked at reads "unknown" and not 0 (AiGeneral.Unknown, Virgil 25 Dec 2026); without it the text above stands
def unlooked(t):
    old = '0 can mean nobody looked.'
    if t.count(old) != 1: raise SystemExit('unlooked: the sentence is not in the text any more')
    return t.replace(old, '"unknown": nobody of ours has looked at it, so it is neither empty nor held; a group goes there whole, never a small one.')
for _l in [k for k in SYSTEM if k.startswith('general2free')]: SYSTEM[_l + '+unknown'] = unlooked(SYSTEM[_l])
# the state with "own_zones": true: what of ours stands in a zone of ours, and that no group has a job there (AiGeneral.OwnZones, Virgil 26 Dec 2026); without it the text above stands
OWN = ' For a zone of ours: our_points_here = the points of your groups\' units that stand in it now, and "no_group": true = no group has a job there, so a group goes there only when you give it that zone.'
def own(t):
    old = 'a zone in sight, -1 never.'
    if t.count(old) != 1: raise SystemExit('own: the sentence is not in the text any more')
    return t.replace(old, old + OWN)
for _l in [k for k in SYSTEM if k.startswith('general2free')]: SYSTEM[_l + '+own'] = own(SYSTEM[_l])
# the state with "air_share" for a bot (AiBuy.Locked, build 611 on): a fixed share of the income lies in a purse that only planes are paid from, and he may ask for planes by name (Osama 29 Dec 2026, 22:05: "he spends 25% of his income on planes,
# it's hard locked to planes"). Without it the text above stands: there the game refuses the strike planes and fighters he names
PURSE = [
("""After the first minute half of what each bot earns is yours: "your_fund".""", """A fixed share of what each bot earns ("air_share"), and all that planes pay back when they come home, goes into its purse for planes, "plane_fund". It can be spent on planes and on nothing else, for the whole match: no word of yours opens it, and
"no_planes" does not stop it. "money" is the ground money. After the first minute half of what comes in for the ground is yours: "your_fund"."""),
("""The staff of each bot spends the rest: a quarter of the income on planes (bombers with their escort, a fighter), the other quarter on a supply truck""", """The staff of each bot spends the rest: from the purse what you have not asked for in the last two minutes (three or more SEAD planes together when a long-range SAM is known, else a strike plane with its SEAD plane, a fighter), and the other half of the ground money on a supply truck"""),
("""big artillery in the first 5 minutes, and planes (the staff buys them).""", """big artillery in the first 5 minutes. PLANES are yours to ask for by name, in "buy" like any unit: a full purse wins nothing, so use it. SEAD goes in strength, three planes or more in one line ("count": 3), and a known long-range SAM is answered that way before any strike plane is sent; a strike plane together with its SEAD planes, on enemies packed at one place or one dear
target; a fighter when his planes hurt us. They are paid from the purse; for a plane you name the ground money pays what is missing. Refused: a strike plane in the first 3 minutes or while no enemy is known, and any plane right after planes were shot down."""),
]
def purse(t):
    for old, new in PURSE:
        if t.count(old) != 1: raise SystemExit('PURSE: a sentence is not in the text any more: ' + old[:60])
        t = t.replace(old, new)
    return t
for _l in [k for k in SYSTEM if k.startswith('general2free')]: SYSTEM[_l + '+air'] = purse(SYSTEM[_l])
# what stands in the state beside "unit_limits" (build 611 on, while its number unit_limits is on; Osama 29 Dec 2026, 21:57: "he can't bring above the unit limit"). The game counts and refuses at the purchase (CommanderLimits.cs). The server counts
# nothing: from the lines of the last 45 s it cannot tell one purchase from two, and it does not see what the staff buys (TARS #862)
# beside "sead_group" from the first step on, only where sead.py makes the groups (V432, V444, V472)
SEAD_RULE = 'SEAD planes start together, "sead_group" of them at this minute, and a strike plane goes in behind them. When you ask for a SEAD plane by name, you get the whole group as soon as the purses for planes cover it: ask for that many in one line ("count"). Only when you want a single one on purpose, add "alone": true to the line.'
LIMITS = 'A bot may bring of one unit only as many as a player\'s deck allows, for the whole match; what is destroyed is used up, what comes home is free again. "unit_limits" shows for each unit the bot has used how many of how many. Never ask for a unit with none left: it cannot be bought any more. Plan with other units of that bot\'s deck, or with another bot whose deck has it.'
SYSTEM['officer2'] = """You are the officer of ONE battle group in Broken Arrow, a real-time tactics game. The general gave the group its job, a zone. You give its squads on foot their goals: a place and a task. The tanks and IFVs are led by the staff.

THE STATE. Positions "pos" are [x, z] in metres from the middle of the zone; "enemy_is_towards" is a point in the direction of the enemy. places: the only places you may name; a name means the same place for the whole battle. room_left = men that
still fit in. height and view (percent of the ground towards the enemy that is seen from it) are there for each building. nearest_enemy = metres to the nearest known enemy. squads: health in percent, range against squads and against vehicles, "in"
= where it is, goal = what you told it before, "decide" = why you are asked about it now, "near" = places near it with the distance, "posts" = the best posts for this anti-tank team: name, metres to it, percent of the ground towards the enemy it sees, known enemies in its range that it sees from there (4 = 4 or more), "rule" = what the code made it do a moment ago. enemies: only what was spotted in the last 75 seconds.

WHAT THE CODE DOES BY ITSELF, every second, and you cannot change: a squad that takes fire outside runs into the nearest building; a squad in a building with an enemy in its range stays and fights; a squad in the open looks for cover; hurt squads
go back to heal. On its way to your place a squad goes from building to building, slowly.

YOUR ANSWER. One goal for each squad that has "decide", none for the others: they are at work. A goal stands for at least a minute and until something happens to the squad, so choose a place where it will still be right in two minutes.
Tasks: push = go forward to this place, the next building towards the enemy or into the zone, and fight from it; for riflemen and scouts in good health. hold = stay in this place. anchor = a post for a long time with a wide view, for
  anti-tank teams: one of its "posts", not in front of the riflemen. When you name a place that sees clearly less, the code sends the team to the best post instead. Two teams never get the same building; an anti-tank team never gets push. fall_back = leave a place that cannot be held.
- The zone is not ours: riflemen push into the buildings in it and on the side of the enemy, side by side, each squad its own building, not all in one. The zone is ours: push to the buildings 100 to 300 metres beyond its middle towards the enemy
  and hold there; nobody sits in the back.
- One step at a time: a place within about 300 metres of the squad that is nearer to the enemy than it is now, not one behind the enemy.
- A squad that fights well from its building stays: the same place again. A squad that cannot get to its place gets another one that it can reach through cover. A squad that was driven out of a place does not go straight back to it.
- Buildings before forest; a squad needs room_left for all its men.
Answer with one JSON object and nothing else:
{"plan": "at most 15 words", "goals": [{"squad": 231, "place": "B7", "task": "push"}]}"""

# What the general has been taught (Osama 23 Dec 2026: "maybe it should be learning things as skills as we teach it to play and as it learns?"): one short text file per lesson in skills/, all of
# them follow the rules above. They are read at the start of each match, so a new lesson needs no new build. lessons.py writes drafts after a match; a draft counts only once it is moved here.
# Every skill has a trigger (Osama 24 Dec 2026: "so every skill now must have a trigger from now on right"): 39 situations asked again gave the order the skill wants 20 times with the reminder that fits, 7 times with the text alone and
# 4 times with neither (skill_test.py). The head of the file says when it applies and what to tell him then; a file without one is not used. What a trigger can use: facts() below
class Skill:
    def __init__(self, path):
        head = re.match(r'---\n(.*?)\n---\n(.*)', open(path).read(), re.S); h = dict(l.split(': ', 1) for l in head[1].split('\n') if ': ' in l) if head else {}
        if not (h.get('when') and h.get('say') and h.get('each') in ('zone', 'group', 'match')): raise ValueError('no trigger: its head needs each (zone, group or match), when and say')
        self.text, self.each, self.say, self.rank = head[2].strip(), h['each'], h['say'], int(h.get('rank', 50)); self.standing = h.get('standing', 'yes').strip() != 'no';      # "standing: no": only its reminder is sent, its text never stands in the rulebook; a lesson whose trigger has a switch must have it, else the switch at 0 is not the live general (TARS #899)
        self.when = compile(h['when'], path, 'eval'); self.name = re.split(r'\. |, from ', self.text, maxsplit=1)[0]
# whole(): the state says "one_group" or "unknown" (AiGeneral.cs, switches that are off): a lesson that has a file of the same name in skills/whole/ is read from there. PROBE THE GAPS sent a small group of 3 or 4 units through a gap, which these
# rules refuse; Osama left the wording to Virgil (25 Dec 2026, 15:08: "You decide")
def whole(s): return bool(s.get('one_group') or s.get('unknown'))
# skills/arty/: the three lessons that speak of the field "artillery" (arty.py). Read in place of the files of the same name when arty_floors is above 0 at the first question of a match, for the whole match (Virgil V902 1)
def skills(folder=None, whole=False, arty=False):
    d = folder or os.path.join(os.path.dirname(os.path.abspath(__file__)), 'skills'); l = []
    for f in sorted(os.listdir(d)) if os.path.isdir(d) else []:
        if not f.endswith('.md'): continue
        try: l.append(Skill(p if arty and os.path.exists(p := os.path.join(d, 'arty', f)) else p if whole and os.path.exists(p := os.path.join(d, 'whole', f)) else os.path.join(d, f)))
        except (ValueError, SyntaxError) as e: print(f'SKILL NOT USED {f}: {e}', flush=True)
    return l
def system(level):
    text = SYSTEM[level.replace('+arty', '')]; l = [k for k in skills(whole='+one' in level or '+unknown' in level, arty='+arty' in level) if k.standing] if level.startswith('general2') else []; return text.replace(ANSWER, '\n\nSKILLS, learned in earlier battles; use the ones that fit the situation.\n' + '\n'.join(k.text for k in l) + ANSWER) if l else text

def rules_id(level, folder):
    """the rulebook of a level as it is sent, kept once under its hash beside the log: a record names the text its answer was given under (Osama 26 Dec 2026: "we need detailed replay and logging so that AI can learn")"""
    t = system(level); h = hashlib.sha256(t.encode()).hexdigest()[:12]; d = os.path.join(folder, 'rulebooks'); p = os.path.join(d, h + '.txt')
    if not os.path.exists(p): os.makedirs(d, exist_ok=True); own = f'{p}.{threading.get_ident()}.tmp'; open(own, 'w').write(t); os.replace(own, p)   # its own file for each request: two first questions at once took it from each other, one got an error (TARS #872)
    return h
# Numbers of the general that the game reads from the answer (AiTune.cs in the mod has the names, today's values and the limits). Osama 27 Dec 2026, 22:08: "I want to keep the general's AI as much on the server side as possible so its easy for
# us to change without modifications to the patches". tune.json beside this file, {"name": number}, is read at every question: no restart, the next answer has it. No file: no "tune" in the answer, and the game plays with its own numbers.
# "tank_share@9" is the number for bot 9 alone. The model has no part in it: a "tune" of its own is thrown away
def tune(path=None):
    try: t = json.load(open(path or os.path.join(os.path.dirname(os.path.abspath(__file__)), 'tune.json')))
    except FileNotFoundError: return {}
    except (OSError, ValueError) as e: print(f'TUNE NOT USED: {e}', flush=True); return {}
    return tuned(t)
def tuned(t):
    ok = lambda k, v: isinstance(k, str) and re.fullmatch(r'[a-z0-9_]{1,40}(@\d{1,9})?', k) and isinstance(v, (int, float)) and not isinstance(v, bool) and abs(v) < 1e6   # NaN is not below it
    return dict([(k, v) for k, v in t.items() if ok(k, v)][:200]) if isinstance(t, dict) else {}
PURSE = ('income_factor', 'start_factor', 'income_up', 'income_rise', 'income_top', 'income_dynamic', 'score_first', 'income_max', 'income_min', 'worth_sign', 'worth_share', 'worth_money', 'worth_low', 'worth_high', 'income_from', 'income_per_minute', 'tick_even', 'tick_destruction')      # his income: no mid_ number may touch it, whatever stands in tune.json (Virgil V851 B 6)
SERVER = ('tank_odds', 'keep_attacks', 'open_go', 'lessons_keep', 'by_time', 'empty_behind', 'weak_middle', 'probe_names', 'empty_go', 'income_up', 'income_rise', 'income_top', 'income_dynamic', 'score_first', 'income_max', 'income_min', 'worth_sign', 'worth_share', 'worth_money', 'worth_low', 'worth_high', 'income_from', 'income_per_minute', 'tick_even', 'tick_destruction')   # numbers for income.py: the game does not know them and would write a line about them with every answer
RECON_NOTE = 'When your "lean" names no Recon, the staff sets Recon %g. Name Recon in "lean" yourself to set another factor.'   # tune.json "recon_factor", 0 = off (Osama 30 Dec 2026, 02:22: "a bit more recon infantry in the frontline"; Virgil V458, V501)
CONTACT = 120      # so long after the last enemy known at a zone its tanks are not let loose again
LOOKED = 90      # so many seconds at most since one of ours saw the zone: an older look, or none, does not let tanks loose (Virgil V854, TARS #899)
def goes_in(q):
    """a zone a group goes into without stopping: 4 points or more, on his side or ours, never in the middle, and 0 known there, as a number. "unknown" is not 0 (Virgil V851 B 3, TARS #899)"""
    return type(q.get('points')) in (int, float) and q['points'] >= 4 and q.get('place') in ('enemy side', 'our side') and type(q.get('known_enemy')) in (int, float) and q['known_enemy'] == 0
def give(names, group, q):
    """this group is the one for zone q now: nobody else is, and what the group was named for before is over"""
    for k in [k for k, z in names.items() if z == q['zone'] or k == group]: del names[k]
    if goes_in(q): names[group] = q['zone']
def go_in(M, st, ans, own):
    """empty_go 1 (Virgil V842, V843, V845 C, V851 B 3): a group that was named for an empty zone (goes_in) goes in and does not stop before it. 29 matches: of 25 such attacks with tanks 3 had the zone after five minutes, the tanks came to 600 to 1,000 m and stood. The game holds tanks at firing range until a squad of the
    wave is there ("they drive tanks into enemy infantry range and they die too often", Osama 22 Dec 2026), 150 s at most, but that clock starts again with every unit that joins. So: the job with "go": "now" until 150 are known there, and for its bot tanks_range_for 0 and squads_wait 0. These two end at the FIRST enemy known
    there and do not come back for CONTACT s: in 1,065 of 2,548 such zones somebody stood within 600 m. They wait for our own eyes too: with no look in the last LOOKED s the group gets "now" alone (of 1,434 go-ins where nobody had ever looked somebody stood within 600 m in 49 %, of 267 with a look in the last 300 s in 25 %). Not at a zone that has beaten us in the last 300 s while nothing fires at it (TARS #895). The two numbers are for a bot, so only while no other group of it with tanks attacks a zone where an enemy is known or was a short time ago, or that nobody has looked at in the last LOOKED s (TARS #899, later.py; Virgil V857 B).
    What counts is the order that is carried out: the last job for the group, and after it the last override (AiGeneral.cs); without one the order it has, while that is "take". All or nothing: ans and the names change at the end or not at all -> {group: zone, or "zone, job only"}"""
    st = by_order(st) if own.get('open_go', 0) > 0 else st; A = copy.deepcopy(ans); N = dict(getattr(M, 'named', None) or {}); Z = {z['zone']: z for z in st['zones']}; t = st['t']; number = lambda v: type(v) in (int, float); words = own.get('his_word_rules', 0) > 0; asked = {d.get('group') for d in st.get('decide') or [] if isinstance(d, dict)}; out = {}; bot = lambda g: re.match(r'\d+', g['group'])[0]
    seen = {**(getattr(M, 'contact', None) or {}), **{z['zone']: t for z in st['zones'] if number(z['known_enemy']) and z['known_enemy'] > 0}}; hot = lambda z: not number(z['known_enemy']) or z['known_enemy'] > 0 or 0 <= t - seen.get(z['zone'], -999) < CONTACT
    over = A.get('override'); over = [over] if isinstance(over, dict) else over if isinstance(over, list) and words else []; last = {}
    for j, free in [(j, words or 'decide' not in st) for j in A.get('jobs') or []] + [(j, True) for j in over]:      # without his_word_rules the game takes a job only for a group it has asked about
        if isinstance(j, dict) and j.get('task') and j.get('group') and (free or j['group'] in asked): last[j['group']] = j
    def attacks(g): j = last.get(g['group']); return (j.get('zone') if j['task'] == 'take' else None) if j else g.get('going_for') if str(g.get('order') or '').startswith('take') else None
    shot = {f.get('zone') for f in st.get('fires') or [] if isinstance(f, dict) and str(f.get('state')).startswith('firing now')}; bad = {z for z, at in (getattr(M, 'beaten', None) or {}).items() if 0 <= t - at <= BEATEN_FOR} - shot; groups = {g['group']: g for g in st.get('groups') or []}
    fresh = lambda z: number(z.get('looked_seconds_ago')) and 0 <= z['looked_seconds_ago'] <= LOOKED      # our own eyes are on it
    for name, n in list(N.items()):
        g, z = groups.get(name), Z.get(n)
        if g is None or z is None or z['owner'] == 'ours' or not number(z['known_enemy']) or z['known_enemy'] >= 150 or not goes_in({**z, 'known_enemy': 0}) or attacks(g) != n: del N[name]; continue
        if n in bad: continue
        if name in last: last[name].setdefault('go', 'now')
        tune_ = A.setdefault('tune', {}); tune_[f'go_now@{bot(g)}'] = 1; out[name] = n
        if not fresh(z) or hot(z) or any(o is not g and bot(o) == bot(g) and (o.get('units') or {}).get('Armor') and (a := Z.get(attacks(o))) and a['owner'] != 'ours' and (hot(a) or not fresh(a)) for o in groups.values()): out[name] = n + ', job only'
        else: tune_.update({f'tanks_range_for@{bot(g)}': 0, f'squads_wait@{bot(g)}': 0})
    ans.clear(); ans.update(A); M.named = N; return out
def price_off(ans, decks):
    """he writes the price behind the name now and then, "PLA QW-2 Team 55", as his deck text lists it, "PLA QW-2 Team 55 max 6", and the game refuses a unit it does not find (43 of 144,643 recorded lines; Virgil V934). Only when name and price stand so in the deck of that bot: a number that belongs to the name is followed by a price there, not by "max" -> the names as he wrote them"""
    out = []
    for q in ans.get('buy') or [] if isinstance(ans.get('buy'), list) else []:
        u = str(q.get('unit') or '').strip() if isinstance(q, dict) else ''; d = (decks or {}).get(q.get('bot')) if u else None
        if isinstance(d, str) and (m := re.fullmatch(r'(.*\S) \d+', u)) and re.search(r'(?:^|[=,|] ?)' + re.escape(u) + r' max \d', d): q['unit'] = m[1]; out.append(u)
    return out
def staff_recon(ans, k):
    """Recon = k in the general's "lean" when he sent one without Recon: True. His own Recon stands. No "lean" in the answer: nothing, the game keeps the factors of the answer before, the staff's Recon with them (each of 11,213 logged answers had one,
    2,666 of them {}). So nothing has to be remembered here, and a restart or the switch cannot bring old factors back (TARS #869)."""
    if k <= 0 or not isinstance(ans.get('lean'), dict) or 'Recon' in ans['lean']: return False
    ans['lean']['Recon'] = min(3.0, max(.25, k)); return True
SEAD_OWN = ('sead_two_at', 'sead_three_at', 'strike_gap_max', 'strike_behind', 'sead_per_bot', 'sead_wait', 'sead_one_at', 'sead_floor_waits')   # numbers for sead.py; the game reads the first two itself from build 616 on, but for the public hotfixes in sead.BUILDS
BEFORE = ('start_factor', 'income_factor', 'quick_mortar_deck')   # what the host's lobby asks for before the map loads (GET /numbers; StartNumbers.cs in the mod, Lateralus 28 Dec 2026): starting points and income of the general's side
# The last round, 2,100 to 2,700 s (Osama 31 Dec 2026, 17:44: "in round 3 deepseek needs to go all out aggression", "for round 3 he always goes full aggression and dynamic difficulty is dialed up one level from whatever it's supposed to be"). "round3" 1 in
# tune.json: he gets ROUND3 as an order from above with every question, and every number there that begins with round3_ takes the place of the one without it (round3_wave_push = wave_push), from the first answer of round 3 on. 0 or no score in the state: nothing
def last_round(st):
    r = st['score'].get('round') if isinstance(st, dict) and st.get('v') == 2 and isinstance(st.get('score'), dict) else None; return type(r) is int and r >= 3
def losing(zones, score=None):
    """the one test for "behind": he holds fewer zone points than the players, so they score; or as many, and he is behind in the score: then nobody scores and the clock runs for them (Osama 30 Dec 2026: "losing as in score"; Virgil V761). Behind in the score with more zone points: he is
    catching up, no. The numbers that begin with behind_ and the lesson ATTACK WHEN YOU ARE BEHIND both ask here (Virgil V747)"""
    p = lambda o: sum(z['points'] for z in zones if z['owner'] == o and type(z['points']) in (int, float)); us, he = p('ours'), p('enemy'); c = score if isinstance(score, dict) else {}; a, b = c.get('ours'), c.get('theirs')
    return us < he or us == he and type(a) in (int, float) and type(b) in (int, float) and a < b
# The attack of round 3 in the middle of the match (Osama 1 Jan 2027, 00:2x, on his match c62529d1: "That aggression is good. Can we see it mid game?"; Virgil V844 B). mid_allout_from: from this second of the match on until round 3 takes over; 0 or not there: nothing. Every number that begins with
# mid_ then takes the place of the one without it. NOT in it: the income step of round 3. Other than in round 3 there is a rest of the match to lose: he is not told that losses do not matter, falling back stays as it is, and no zone is called open because little is known there
def midway(own, st):
    f = own.get('mid_allout_from', 0); return f > 0 and isinstance(st, dict) and st.get('v') == 2 and st.get('phase') == 'battle' and type(st.get('t')) in (int, float) and st['t'] >= f and not (own.get('round3', 0) > 0 and last_round(st))
def by_round(own, st):
    """(the numbers for this state, is it an all-out round); no name with round3 or behind_ leaves this function. "behind" 1: from 300 s on, while he is losing(), every number that begins with behind_ takes the place of the one without it (Osama 31 Dec 2026, 17:36: he orders attacks and
    they come as drips; Virgil V747), but none of his income. The three do not mix: in the attack in the middle and in round 3 no number of behind_ counts (Virgil V885)"""
    on = own.get('round3', 0) > 0 and last_round(st); now = {k: v for k, v in own.items() if not k.startswith(('round3', 'mid_', 'behind'))}
    try: late = own.get('behind', 0) > 0 and st.get('v') == 2 and st.get('phase') == 'battle' and st['t'] >= 300 and losing(st['zones'], st.get('score'))
    except Exception as e: late = False; print(f'BEHIND NOT WORKED OUT: {e!r}', flush=True)
    if late and not on and not midway(own, st): now.update({k[7:]: v for k, v in own.items() if k.startswith('behind_') and k[7:].split('@')[0] not in PURSE})
    if midway(own, st): now.update({k[4:]: v for k, v in own.items() if k.startswith('mid_') and k != 'mid_allout_from' and k[4:].split('@')[0] not in PURSE})
    if on: now.update({k[7:]: v for k, v in own.items() if k.startswith('round3_')})
    return now, on
ROUND3 = """ROUND 3, THE LAST TEN MINUTES: ALL OUT ATTACK until the match ends, ahead or behind.
1. In this round a job counts for EVERY group, whether it stands in "decide" or not. Look at every group in every answer: one that holds, gathers or falls back gets a "take" job in this answer, all of them, not one. No group waits for a partner, for shells ("wait": false) or for more strength.
2. Zone points decide. BEST TARGETS below is worked out from zone points and what is known there, the open and weak zones first, the enemy's side of the map too: give these jobs, each group named there to its zone. Only then the strong zones: all other groups two together on the same zone.
3. A group that has taken its zone gets the next one that is not ours in the same answer and leaves one squad behind, nothing more. A zone that has BEATEN us is not attacked again bare: first rockets, howitzers ("fires") or a strike on it, and the group takes another zone in the meantime.
4. All ground money goes out in every answer: tanks with APS, IFVs with squads, assault infantry, each to a group that attacks. Every rocket launcher and howitzer fires at the zones that are attacked ("fires"). A bot without one buys one when a strong zone has beaten us; no more than that. No long-range SAM, one supply truck for a bot at most. Short-range AA only for a group with tanks that has none.
5. Planes keep their own money: SEAD first when a long-range SAM is known, then strikes on the zone that is attacked.
6. Losses do not matter now, zone points do. "hold" only on a zone of ours that the enemy is taking right now and where nobody else of ours is."""
WEAK_NEEDS = 1000      # points for a middle zone of his that is only weakly seen; 972 stood within 1,400 m in three of four (Virgil V845 D), more he does not wait for
BEATEN_FOR = 300      # so long a zone counts as one that has beaten us
# Who gets a weak zone in round 3 (Virgil V842 A; Osama's match c62529d1, 31 Dec 2026). Hotel, 6 points, nobody in it, was never reached in 500 s: it was given to 10 squads on foot 3.9 km away, then to 20 squads 3.5 km away, because they stood nearest. Metres a second towards the zone for units of a
# wave, stretches of a minute and more in round 3: tanks 21 in the middle (145 stretches, a quarter under 15), squads on foot 0.5 (69, a quarter over 4.6). Of the tanks of a group 65 % are in the wave, of the IFVs 24 %: they fetch squads and stand at the supply, so four IFVs count as one tank.
# round3_by_time 1: the group that is there FIRST by these speeds and before the end; one that has had such a zone for LATE_AFTER s and is not NEARER m nearer gives it to the next one. 0: the nearest, as before
FAST, FOOT, LATE_AFTER, NEARER, REST, METRES = 16, 3, 120, 300, 300, 2000      # METRES: 1.0 in a "pos" of the state
def quick(g): u = g.get('units') or {}; return u.get('Armor', 0) + u.get('Ifv', 0) / 4 >= 2
MID = """ATTACK IN THE MIDDLE OF THE MATCH. The side that stands in front of zones loses them.
1. A running attack is left alone. The groups under THESE GO ON keep their zone: no new job, no other zone and no "hold" for them.
2. TARGETS below names groups and zones. Each of them gets a "take" job for that zone in this answer. A target stays until the zone is ours or the group was beaten there: do not exchange targets between groups, and do not send a group past the front into a zone that is not on the list.
3. A group that is not named keeps what it does. "hold" only on a zone of ours that the enemy is at, or where the list says so.
4. Houses hide the enemy. So every attack on a known enemy gets its shells in the SAME answer ("fires", "wait": false) and goes in behind them. Nobody waits for more units.
5. A zone that has BEATEN us is not attacked again bare: first rockets, howitzers or a strike on it, and the group takes another zone in the meantime.
6. The match goes on after this. A group that is beaten comes back, is refilled and attacks again. A zone we have taken keeps its guard of squads. Ground money goes to the groups that attack: tanks, IFVs with squads, and the gun that opens the zone."""
SEEN = 300      # so long after a look a zone with 0 known counts as empty. 626 sends 0 for "nobody has looked": Alpha was first on the list for a whole match with looked_seconds_ago -1 (Virgil V912 3)
def seen0(q):
    """False for a zone of which nobody knows anything: "unknown", or 0 known without a look in the last SEEN seconds"""
    k, a = q.get('known_enemy'), q.get('looked_seconds_ago'); return type(k) in (int, float) and (k > 0 or type(a) in (int, float) and 0 <= a <= SEEN)
def will(g):
    """the zone this group is ordered to take: the one its order names, with a bare "take" the one it goes for; any other order or none: no zone. Order and going_for name two zones in 128 of 40,838 recorded rows, each time for one question: he has changed his mind and the game has not followed yet, so the order is the newer word (Virgil V945, TARS #909)"""
    o = str(g.get('order') or '').strip(); return None if o.split(' ')[0] != 'take' else o[4:].strip() or g.get('going_for')
def takes(g, n): return n is not None and will(g) == n
def by_order(s):
    """open_go: the state with every group where its order says: one that is ordered to another zone than it goes for is on its way there, with no wave at it. Every list and reminder reads the state through this, so none of them has to ask; the state he reads stays as it is"""
    G = s.get('groups') or []; off = lambda g: (w := will(g)) is not None and w != g.get('going_for')
    return {**s, 'groups': [{**g, 'going_for': will(g), 'in_wave': 0} if off(g) else g for g in G]} if any(map(off, G)) else s
def nobodys(q, G):
    """open_go 1 (Virgil V938): a zone that belongs to nobody, with nothing known there and nobody in it, ours or his. It is open, looked at or not: Hotel, 6 points, was nobody's through the whole match 5e2d866b and the list of round 3 said "no attack on it". A zone that is nobody's because both fight for it is not: of 6,991 such looks from 15:00 on the enemy was inside in 6,192. Only a group that has the order to TAKE it does not count, it is the one that takes it; one that holds it has it already (TARS #908 3)"""
    num = lambda v: v if type(v) in (int, float) else 0
    return bool(q.get('pos')) and q.get('owner') == 'nobody' and not num(q.get('known_enemy')) and not q.get('enemy_inside') and not q.get('taker') and not num(q.get('our_points_here')) and not any(num(g.get('points')) and g.get('pos') and not takes(g, q['zone']) and ((g['pos'][0] - q['pos'][0]) ** 2 + (g['pos'][1] - q['pos'][1]) ** 2) ** .5 < IN_IT for g in G)
LOOK_TO_LEAVE = 240
A_MINUTE = 60      # so long a group that was sent away from its attack keeps the new zone whatever the clock says. Changed again within a minute: 6 % won, in the middle none (Virgil V938)
def still_sent(q, known, hit, waves, n):
    """a group that was sent away from its attack keeps its new zone: not ours yet, under 300 known, no defeat there, no other wave of ours there. Not asked again: how old the look is and who owns it. A group that obeyed has left its attack, without the name it has no zone (335783f0, 10A, 2,448 s; Virgil V939). Too late is asked by the two lists"""
    return bool(q) and q['owner'] != 'ours' and known(q) < 300 and q['zone'] not in hit and not any(w == q['zone'] for o, w in waves.items() if o != n)
IN_IT = .3      # 600 m from the middle of a zone to the middle of a group
def worth_leaving(q, G, round3):
    """may a group leave a running attack for this zone: nobody's with under 300 known, and in round 3 one of his with under 300 known that somebody looked at in the last LOOK_TO_LEAVE seconds (a look that is about to run out is none; free groups go by SEEN). Asked once, when the group is sent (Virgil V939). 100 groups that left an attack in round 3 had the new zone within 5 min in 32 % and 29 %, with 300 and more in 7 %, at one not looked at in 6 % (Virgil V938)"""
    k, a = q.get('known_enemy'), q.get('looked_seconds_ago'); number = type(k) in (int, float); looked = type(a) in (int, float) and 0 <= a <= LOOK_TO_LEAVE
    if nobodys(q, G): return True
    if q.get('owner') == 'nobody' and not (number and k) and not q.get('enemy_inside'): return False      # empty and not open: ours stand in it or are on their way (V941)
    return number and k < 300 and seen0(q) and (q.get('owner') == 'nobody' or round3 and q.get('owner') == 'enemy' and looked)
def odds(g, q):
    """how the attack of group g on zone q stands: 2 its wave is 3 times and more what is known there on a look of 60 s or younger: ours within 5 min in 41 % (round 3) and 28 % (middle) when it goes on alone, a new zone gives about 30 %; 0 nobody has looked for 60 s (1 % and 4 %) or the wave is under 1.5 times the known (4 % and 8 %); 1 between (12 % and 11 %). 74 matches, counted for Virgil V941"""
    num = lambda v: v if type(v) in (int, float) else 0; a, w, k = q.get('looked_seconds_ago'), num(g.get('in_wave')), num(q.get('known_enemy'))
    return 0 if not (type(a) in (int, float) and 0 <= a <= 60) or w < 1.5 * k else 2 if w >= 3 * k else 1
def sent_away(m, s, hit, last=None):
    """the one place that looks at a group that was sent away from its attack, first thing in every question, for both lists. m['mark', group] = [from, to, when, has it had the order "to" since, when its wave was last at "to" or None]. What it is ordered to do (will) decides, by this table (Virgil V945; two marks without the order missed a case twice, TARS #908, #909):
      it is missing, or "to" is ours .................. ends
      neither "from" nor "to" ......................... ends, his word goes before the mark
      "from", it has never had the order "to" ......... stays, it has not obeyed yet; ends when its attack there is winning now (odds 2)
      "from", it has had the order "to" ............... ends, he has called it back (Virgil V946)
      "to", on its way ................................ stays
      "to", and its wave has been there ............... stays: it is not sent on once more and keeps the name when the wave gets small; ends after NO_WAVE without one, as every target (V946)
    and it stays only as long as still_sent says so and, until its wave has been there, as it is not too late: round 3 (last: seconds to the end) after A_MINUTE by the clock, in the middle after NO_WAVE. s: the state by_order. -> {group: to} for those whose wave is not there now"""
    num = lambda v: v if type(v) in (int, float) else 0; known = lambda q: num(q['known_enemy']); Z = {q['zone']: q for q in s['zones']}; G = {g['group']: g for g in s.get('groups') or []}; waves = {n: attacks_now(g, Z) for n, g in G.items()}; t = s['t']; held = {}
    for k in [k for k in m if isinstance(k, tuple) and k[0] == 'gone']:      # he orders it there himself, and that is a new word, not the order it still had when the mark ended
        mine = k[1] in G and will(G[k[1]]) == k[2]
        if mine and m[k][1]: del m[k]
        elif not mine: m[k] = [m[k][0], True]
    for k in [k for k in m if isinstance(k, tuple) and k[0] == 'mark']:
        n, (fr, to, at, had, wave) = k[1], m[k]; g, q = G.get(n), Z.get(to); had = had or g is not None and will(g) == to; wave = t if waves.get(n) == to else wave
        if g is None or q is None or q['owner'] == 'ours' or will(g) not in (fr, to): over = True
        else:
            over = not still_sent(q, known, hit, waves, n) or will(g) == fr and (had or waves[n] == fr and odds(g, Z[fr]) == 2)
            over = over or wave is not None and t - wave >= NO_WAVE or wave is None and t - at >= (NO_WAVE if last is None else A_MINUTE) and (last is None or ((g['pos'][0] - q['pos'][0]) ** 2 + (g['pos'][1] - q['pos'][1]) ** 2) ** .5 * METRES / (FAST if quick(g) else FOOT) > last - 30)
        if over: end_mark(m, n, t, g is not None and will(g) == to, bool(q) and q['owner'] == 'ours'); continue
        m[k] = [fr, to, at, had, wave]
        if waves[n] != to: held[n] = to
    return held
def end_mark(m, n, t, ordered, won=False):
    """the mark ends, and with it everything that could bring the name back: what the last list said and the target it had. Unless the zone was won the lists do not choose this zone for it within NO_WAVE, as any target that was given up, and after that only with all the conditions of a new choice; he can order it there himself at any time. ordered: it has that order now, so this one does not count as new"""
    to = m.pop(('mark', n))[1]
    if to in m and m[to][0] == n: del m[to]
    if n in m and m[n][0] == to: del m[n]
    if not won: m['gone', n, to] = [t, not ordered]
def may_again(m, n, zone, t): return t - m.get(('gone', n, zone), [-9999])[0] > NO_WAVE
def leaver(q, runs, can, secs, Z):
    """who leaves its running attack for zone q: of two or more at the same zone one, so that an attack stays there, else one whose zone is worth fewer points; the one that is there first. Never one whose attack is winning (odds 2); one whose attack is blind or hopeless (odds 0) before all others (Virgil V941). runs: {group: the zone it attacks}, can: the groups that are strong enough, in time and not named for their zone by this very rule"""
    at = lambda g: sum(w == runs[g['group']] for w in runs.values()); how = lambda g: odds(g, Z[runs[g['group']]]); c = [g for g in can if runs.get(g['group']) not in (None, q['zone']) and how(g) < 2]; few = lambda g: at(g) == 1
    return min((g for g in c if not few(g) or Z[runs[g['group']]]['points'] < q['points']), key=lambda g: (how(g) > 0, few(g), secs(g, q), g['group']), default=None)
def by_name(G): return sorted(G, key=lambda g: (len(str(g.get('group'))), str(g.get('group'))))      # the same answer whatever the order of the groups in the state (TARS #903)
def attacks_now(g, Z):
    """the zone this group is attacking: order "take", a fifth of its points or more in a wave, the zone not ours"""
    num = lambda v: v if type(v) in (int, float) else 0; n = g.get('going_for')
    return n if str(g.get('order') or '').startswith('take') and num(g.get('points')) > 0 and num(g.get('in_wave')) >= .2 * num(g['points']) and n in Z and Z[n]['owner'] != 'ours' else None
NO_WAVE = 300      # a target without a wave for so long is given up, and the group does not get it again for as long
def assign(s, beaten, aims, fixed=None, last=None, go=False, held=None):
    """who attacks what, for the attack in the middle and for those the list of round 3 leaves over (Virgil V912, V916 7): a running attack goes on; a target stays until the zone is ours, the group was beaten there, or NO_WAVE seconds went by without a wave; a zone nobody has looked at is none; who stands before a zone of his
    with less than half of what is known there goes to a weaker zone in reach of its squads, else in with the group next to it, else it keeps its cover; everybody else who is free gets the zone he reaches first. aims is written: {group: [zone, since when, when it last had a wave], ('no', group, zone): when it was given up}.
    fixed: {group: zone} that stand already. last: round 3, seconds to the end: no middle zone has to be ours first, and the weaker zone may be farther than squads walk as long as they get there. go: open_go, V938: a zone that is nobody's and empty is a target, looked at or not, and it or any of nobody's with under 300 known gets a group before all others: a free one, else one that leaves its attack (leaver), and gets a mark (sent_away). held: those who have their zone by it. -> attacks that run, targets that stay, new targets, groups too weak"""
    num = lambda v: v if type(v) in (int, float) else 0; G, t = by_name(s.get('groups') or []), s['t']; Z = {q['zone']: q for q in s['zones']}; known = lambda q: num(q['known_enemy']); can = lambda g: num(g.get('can_move')); beaten = beaten or {}; fixed = fixed or {}
    far = lambda p, q: ((p['pos'][0] - q['pos'][0]) ** 2 + (p['pos'][1] - q['pos'][1]) ** 2) ** .5; secs = lambda g, q: far(g, q) * METRES / (FAST if quick(g) else FOOT); hit = {n for n, at in beaten.items() if 0 <= t - at <= BEATEN_FOR}
    op = lambda q: go and nobodys(q, G); seen = lambda q: seen0(q) or op(q); behind = lambda q: not op(q) and last is None and q['place'] == 'enemy side' and (m := Z.get(q.get('lane'))) is not None and m is not q and m['owner'] == 'enemy'; fit = {n: q for n, q in Z.items() if q['owner'] != 'ours' and seen(q) and not behind(q) and n not in hit}
    ok = lambda g, q: q['zone'] in fit and t - aims.get(('no', g['group'], q['zone']), -9999) > NO_WAVE and may_again(aims, g['group'], q['zone'], t) and (last is None or secs(g, q) <= last - 30); guard = lambda g: (h := Z.get(g.get('going_for')) or {}).get('owner') == 'ours' and known(h) >= 150 and sum(o.get('going_for') == g.get('going_for') for o in G) == 1
    runs, keep, free = {}, {}, []
    for g in G:
        n, a = g['group'], aims.get(g['group'])
        if n in fixed: aims.pop(n, None); continue
        if n in (held or {}): keep[n] = held[n]; aims[n] = [held[n], t, -9999]; continue
        if (w := attacks_now(g, Z)): runs[n] = w; aims[n] = [w, a[1] if a and a[0] == w else t, t]; continue
        if a:
            q = Z.get(a[0])
            if q and q['owner'] != 'ours' and beaten.get(a[0], -9999) <= a[1] and t - max(a[1], a[2]) < NO_WAVE and seen(q) and ('gone', n, a[0]) not in aims: keep[n] = a[0]; continue
            aims.pop(n); aims['no', n, a[0]] = t
        if not guard(g) and can(g) >= 150: free.append(g)
    on = {}; weak = []; size = {g['group']: can(g) for g in G}
    for n, w in (*fixed.items(), *runs.items(), *keep.items()): on[w] = on.get(w, 0) + size.get(n, 0)
    new = {}
    def aim(g, q): aims.pop(('gone', g['group'], q['zone']), None); new[g['group']] = q['zone']; on[q['zone']] = on.get(q['zone'], 0) + can(g); aims[g['group']] = [q['zone'], t, -9999]
    if go and last is None:
        for q in sorted((q for q in fit.values() if worth_leaving(q, G, False)), key=lambda q: (-q['points'], q['zone'])):
            if on.get(q['zone']): continue
            fits = lambda g: ok(g, q) and can(g) >= max(300, 1.2 * known(q)) and (quick(g) or far(g, q) < WALK) and not guard(g)
            if (g := min((g for g in free if g['group'] not in new and fits(g)), key=lambda g: (g.get('going_for') != q['zone'], secs(g, q), g['group']), default=None)): aim(g, q)
            elif (g := leaver(q, runs, [g for g in G if g['group'] in runs and ('mark', g['group']) not in aims and fits(g)], secs, Z)): on[runs[g['group']]] -= can(g); aims['mark', g['group']] = [runs.pop(g['group']), q['zone'], t, False, None]; aim(g, q)
    for g in sorted(free, key=lambda g: (-can(g), g['group'])):
        if g['group'] in new: continue
        q = Z.get(g.get('going_for')); stands = q if q and q['owner'] != 'ours' else None; before = stands if stands and ok(g, stands) else None; l = [o for o in fit.values() if ok(g, o) and (quick(g) or far(g, o) < WALK)]
        if before and on.get(before['zone'], 0) + can(g) >= .5 * known(before): aim(g, before); continue
        if before or stands and last is not None:
            if (o := min((o for o in l if o is not stands and known(o) < can(g) and far(g, o) < WALK and o['zone'] not in on), key=lambda o: (far(g, o), o['zone']), default=None)) and last is None: aim(g, o)
            elif before and (m := min((m for m in free if m is not g and m['group'] not in new and far(m, before) < WALK and can(m) + can(g) >= known(before) and ok(m, before)), key=lambda m: (far(m, g), m['group']), default=None)): aim(g, before); aim(m, before)
            elif last is not None and (o := min((o for o in fit.values() if ok(g, o) and o is not stands and on.get(o['zone'], 0) + can(g) >= .5 * known(o)), key=lambda o: (known(o) >= can(g), far(g, o), o['zone']), default=None)): aim(g, o)
            elif before: weak.append((g['group'], before['zone']))
            continue
        l = [o for o in l if can(g) >= 300 and on.get(o['zone'], 0) + can(g) >= max(300, .5 * known(o)) and on.get(o['zone'], 0) < (1 if known(o) < 150 else 1.5 * known(o))]
        if l: aim(g, min(l, key=lambda o: (secs(g, o), -o['points'], o['zone'])))
    return runs, keep, new, [(n, w) for n, w in weak if n not in new]      # who was taken as a helper after that goes in and keeps no cover (TARS #903)
def together(where, n): return ' and '.join(where[n]) + (' take it together' if len(where[n]) > 1 else ' takes it')
def mid_targets(s, beaten=None, aims=None, names=None, table=None, go=False):
    """the list for the attack in the middle of the match (Virgil V912). The list of V844 broke off two running attacks at its first question, sent groups to a zone nobody had looked at and changed the zone of a group six times in ten minutes: 18 destroyed for 100 lost against 74 before (game-ab2a7093, 1 January 2027).
    Who goes where: assign(). table: {group: zone or COVER} is filled with it, for the reminders of the same question"""
    try:
        if go: s = by_order(s)
        aims_, named_ = aims, names; aims, names = dict(aims or {}), None if names is None else dict(names)      # copies, given back together at the end
        Z = {q['zone']: q for q in s['zones']}; us, he = (sum(q['points'] for q in s['zones'] if q['owner'] == o) for o in ('ours', 'enemy')); known = lambda q: q['known_enemy'] if type(q['known_enemy']) in (int, float) else 0
        held = sent_away(aims, s, {n for n, at in (beaten or {}).items() if 0 <= s['t'] - at <= BEATEN_FOR}) if go else {}
        runs, keep, new, weak = assign(s, beaten, aims, go=go, held=held); G_ = {g['group']: g for g in s.get('groups') or []}; away = {n: w for n in (*keep, *new) if go and ('mark', n) in aims and (w := attacks_now(G_[n], Z))}      # away: {group: the attack it leaves}
        if names is not None:
            one = set()      # one name for a zone, the first of those who attack it
            for n, w in {**new, **keep, **runs}.items(): names.pop(n, None)
            for n, w in (*runs.items(), *keep.items(), *new.items()):
                if w not in one: one.add(w); give(names, n, Z[w])
        where = {}
        for n, w in (*keep.items(), *new.items()): where.setdefault(w, []).append(n)
        say = lambda q: f"{q['zone']} ({q['points']} points, " + ('nobody holds it, nobody is known there' if go and nobodys(q, s.get('groups') or []) else 'nobody there' if not known(q) else f"{known(q)} known, houses hide more, shells first") + '): ' + together(where, q['zone']) + ''.join(f', {n} leaves {away[n]} for it' for n in where[q['zone']] if n in away)
        text = f'ZONE POINTS NOW: we {us}, he {he}.' + (' THESE GO ON, no new job: ' + ', '.join(f'{n} ({w})' for n, w in runs.items()) + '.' if runs else '') + (' TARGETS: ' + '; '.join(say(Z[w]) for w in sorted(where, key=lambda w: -Z[w]['points'])) + '.' if where else '') + (f" TOO WEAK where they stand, and nothing weaker in reach: {', '.join(f'{n} ({w})' for n, w in weak)}. They hold in cover there, their zone gets shells." if weak else '')
        for x, y in ((aims_, aims), (named_, names)):
            if x is not None: x.clear(); x.update(y)
        if table is not None: table.update({**dict.fromkeys((n for n, _ in weak), COVER), **new, **keep, **runs})
        return text if runs or where or weak else ''
    except Exception as e: print(f'MID TARGETS NOT WORKED OUT: {e!r}', flush=True); return ''
MID_LESSONS = ('MAIN EFFORT', 'TAKE WHAT IS OPEN', 'ATTACK WHEN', 'PROBE', 'HELP A STUCK', 'STAY IN YOUR LANE', 'A GROUP KEEPS ITS ZONE', 'PUSH WHEN')   # these speak of holding in front of a zone, of waiting for a second group, or name a zone and a group themselves: here only mid_targets does that
SQUADS = ('SQUADS ALONE', 'ONE TANK DOES NOT WIN IT')      # with tank_odds on both stay out of the attack in the middle, as of round 3: TARGETS names zone and group there (Virgil V907 1)
def alone_now(now):
    """{bot: its group} for which SQUADS ALONE came with this question: the one tank on its list goes before the gun (arty.py tank_first)"""
    return {int(m[1]): m[1] + m[2] for x in now or () if (m := re.match(r'SQUADS ALONE[^:]*: (\d+)(\w*) has been at ', x))}
def aa_named(now):
    """the bots TANKS NEED AA AND APS names in this question: their AA line never waits for a gun (Virgil V930)"""
    return {int(n) for x in now or () if x.startswith('TANKS NEED AA') for n in re.findall(r'Bot (\d+) asks now for', x)}
def weak_zones(s, beaten=None, late=None, names=None, keep=False, table=None, go=False):
    """the places for it, worked out: what we need to be ahead, the zones that are not ours with the most points and the least known, and the group for each. In Rara's match (cbaa5e89, 31 Dec) the order came at 2,272 s and every group went on into Charlie and Bravo, 2 points
    each with 1,000 to 2,600 known, while India (8 points, about 100 known) and Golf (4, nothing known) stood open: 98:96 became 98:174. In this round it says what TAKE WHAT IS OPEN says in the others, so that one is silent (ROUND3_LESSONS): one list, one group for a zone.
    Weak: somebody has looked and under 300 are known. A zone nobody has looked at comes after the weak ones, as "unknown", and gets no group by name (TARS #895). Who goes: the group that is on its way there; else the nearest one that can move 1.2 times what is known (300 at least), does not stand alone on a zone of ours with 150 enemies at it, and has no weak zone of its own. beaten: {zone: when}. go: open_go, V938, with keep and by_time only: a zone that is nobody's and empty is open, looked at or not, and a zone for which nobody is free gets a group that leaves its attack (leaver), and a mark (sent_away)"""
    try:
        if go: s = by_order(s)
        kept, named = late, names; late, names = (None if x is None else dict(x) for x in (late, names))      # copies, as in mid_targets
        z = s['zones']; num = lambda v: v if type(v) in (int, float) else 0; us, he = (sum(q['points'] for q in z if q['owner'] == o) for o in ('ours', 'enemy')); Z = {q['zone']: q for q in z}; known = lambda q: num(q['known_enemy']); go = go and keep and late is not None; op = lambda q: go and nobodys(q, s.get('groups') or []); dark = lambda q: not seen0(q) and not op(q) and q['zone'] not in held.values() if keep else type(q['known_enemy']) not in (int, float); hit = [n for n, t in (beaten or {}).items() if 0 <= s['t'] - t <= BEATEN_FOR and Z.get(n, {}).get('owner') not in (None, 'ours')]
        far = lambda g, q: ((g['pos'][0] - q['pos'][0]) ** 2 + (g['pos'][1] - q['pos'][1]) ** 2) ** .5
        by_time = late is not None; end = num((s.get('score') or {}).get('seconds_left')) or 600; secs = lambda g, q: far(g, q) * METRES / (FAST if quick(g) else FOOT); rank = secs if by_time else far; fits = lambda g, q: not by_time or secs(g, q) <= end - 30 and s['t'] - late.get((g['group'], q['zone']), -999) > REST and may_again(late, g['group'], q['zone'], s['t'])
        held = sent_away(late, s, hit, end) if go else {}      # {group: the zone it was sent to, away from its attack}
        back = lambda g, q: not go or ('gone', g['group'], q['zone']) not in late or num(g.get('can_move')) >= max(300, 1.2 * known(q)) and not guard(g) and fits(g, q)      # a name that ended does not come back from the last list or from his order (TARS #908 2)
        unseen = [q for q in z if q['owner'] != 'ours' and dark(q)] if keep else []      # keep: nobody is sent there from this list, by name or not, and they take no place of the four (TARS #903)
        l = sorted((q for q in z if q['owner'] != 'ours' and q not in unseen), key=lambda q: (2 if q['zone'] in hit or known(q) >= 300 else dark(q), -q['points'] if known(q) < 300 else known(q) / max(1, q['points'])))[:4]; G = s.get('groups') or []; G = by_name(G) if keep else G
        if not (l or unseen) or not G:
            if go: kept.clear(); kept.update(late)      # the marks that ended
            return ''
        if go: l += [q for q in z if q not in l + unseen and q['zone'] in held.values()]      # a zone a group was sent to stays on the list
        guard = lambda g: (h := Z.get(g.get('going_for')) or {}).get('owner') == 'ours' and known(h) >= 150 and sum(o.get('going_for') == g.get('going_for') for o in G) == 1
        open_ = [q for q in l if known(q) < 300 and q['zone'] not in hit]; weak = [q for q in open_ if not dark(q)]; run = {g['group']: w for g in G if (w := attacks_now(g, Z))} if keep else {}; goes = dict(run);      # keep: a running attack goes on (Virgil V912)
        torn = {}      # {group: the attack it is sent away from}
        for n, w in held.items():
            if n in run: torn[n] = run.pop(n)
            goes[n] = w
        if by_time: goes.update({late[q['zone']][0]: q['zone'] for q in weak if q['zone'] in late and q['zone'] not in held.values() and late[q['zone']][0] not in held and late[q['zone']][0] not in run and q['zone'] not in run.values() and any(g['group'] == late[q['zone']][0] and num(g.get('can_move')) >= max(300, 1.2 * known(q)) and back(g, q) for g in G)})      # a name stays: what this list said last time goes before where the group stands now
        for q in weak if keep else open_:      # keep: a group on its way to a zone nobody has looked at is not named for it either
            if q['zone'] not in goes.values() and (g := next((g for g in G if g.get('going_for') == q['zone'] and str(g.get('order') or '').startswith('take') and g['group'] not in goes and back(g, q)), None)): goes[g['group']] = q['zone']
        free = lambda q: [g for g in G if g['group'] not in goes and num(g.get('can_move')) >= max(300, 1.2 * known(q)) and not guard(g) and fits(g, q)]
        if by_time:      # those on their way: too slow, or not nearer after two minutes, and another one is there in less than half the time
            for q in weak:
                g = next((g for g in G if goes.get(g['group']) == q['zone']), None); k = q['zone']; was = late.get(k)
                if g is None: late.pop(k, None); continue
                if g['group'] in run: late[k] = (g['group'], s['t'], far(g, q)); continue
                if was is None or was[0] != g['group']: was = late[k] = (g['group'], s['t'], far(g, q))
                if (was[2] - far(g, q)) * METRES >= NEARER or far(g, q) * METRES < 1000: late[k] = (g['group'], s['t'], far(g, q)); continue
                tired = s['t'] - was[1] >= LATE_AFTER
                if (k not in held.values() or seen0(q) or op(q)) and (c := free(q)) and (tired and late.get(('mark', g['group']), [None] * 5)[4] is None or k not in held.values() and 2 * min(secs(o, q) for o in c) < secs(g, q)):      # a group that left its attack gives the zone up only when it has not come nearer in two minutes (V939)
                    del goes[g['group']]; late.pop(k)
                    if g['group'] in held: end_mark(late, g['group'], s['t'], will(g) == k)
                    if g['group'] in torn: run[g['group']] = goes[g['group']] = torn.pop(g['group'])
                    if tired: late[g['group'], k] = s['t']
        for q in weak:
            if q['zone'] not in goes.values() and (c := free(q)): goes[n := min(c, key=lambda g: rank(g, q))['group']] = q['zone']; late is not None and late.pop(('gone', n, q['zone']), None)
            elif go and q['zone'] not in goes.values() and worth_leaving(q, G, True) and (g := leaver(q, run, [g for g in G if g['group'] in run and ('mark', g['group']) not in late and num(g.get('can_move')) >= max(300, 1.2 * known(q)) and not guard(g) and fits(g, q)], secs, Z)): late.pop(('gone', g['group'], q['zone']), None); torn[g['group']] = run.pop(g['group']); goes[g['group']] = q['zone']; late['mark', g['group']] = [torn[g['group']], q['zone'], s['t'], False, None]
        if by_time:
            for g in G:
                if (k := goes.get(g['group'])) and late.get(k, [''])[0] != g['group']: late[k] = (g['group'], s['t'], far(g, Z[k]))
        [give(names, g, Z[n]) for g, n in goes.items()] if names is not None else None; who = {n: g for g, n in goes.items() if g not in run}; old = lambda q: f", nobody has looked for {int(num(q.get('looked_seconds_ago')) / 60)} min" if num(q.get('looked_seconds_ago')) >= 120 else ''
        say = lambda q: f"{q['zone']} ({q['points']} points, {'nobody holds it, nobody is known there' if op(q) else 'unknown' if dark(q) else f'{known(q)} known'}{'' if op(q) else old(q)})" + (f": {who[q['zone']]} takes it" + (f", it leaves {torn[who[q['zone']]]} for it" if who[q['zone']] in torn else '') if q['zone'] in who else ': attacked already' if q['zone'] in run.values() else ': beaten there, shells or a strike first' if q['zone'] in hit else ': two groups together' if known(q) >= 300 else ': the next group that is free')
        rest, where = '', {}
        if keep:      # everybody the list leaves over gets a name as well (Virgil V916 7): 682 groups stood before a zone not ours without one
            _, stay, new, _ = assign(s, beaten, aims := dict(late or {}), goes, end, go); late is not None and (late.clear(), late.update(aims))
            for g, n in (*stay.items(), *new.items()): where.setdefault(n, []).append(g)
            if where: rest = ' MORE TARGETS: ' + '; '.join(f"{n} ({Z[n]['points']} points, {known(Z[n])} known): {together(where, n)}" + (', shells first' if known(Z[n]) else '') for n in sorted(where, key=lambda n: -Z[n]['points'])) + '.'
        unseen = [q for q in unseen if q['zone'] not in run.values()]; more = [n for n in hit if n not in [q['zone'] for q in l + unseen]]
        text = f"ZONE POINTS NOW: we {us}, he {he}. {'We are ahead: what we take keeps him down.' if us > he else 'Only the side with more scores.'}" + ((' BEST TARGETS in this order: ' + '; '.join(map(say, l)) + '.') if l else '') + rest + (f" Beaten a short time ago: {', '.join(more)}: shells or a strike first." if more else '') + (f" THESE ATTACK ALREADY and go on, no new job: {', '.join(f'{g} ({w})' for g, w in run.items())}." if run else '') + (f" Nobody has looked at {', '.join(f'{q["zone"]} ({q["points"]} points)' for q in sorted(unseen, key=lambda q: -q['points']))} lately: no attack on {'it' if len(unseen) == 1 else 'them'} from this list." if unseen else '')
        for x, y in ((kept, late), (named, names)):
            if x is not None: x.clear(); x.update(y)
        if table is not None: table.update({**{g: n for n, l_ in where.items() for g in l_}, **goes})      # when the text stands: a fault before leaves nobody reserved (TARS #903)
        return text
    except Exception as e: print(f'WEAK ZONES NOT WORKED OUT: {e!r}', flush=True); return ''
ROUND3_LESSONS = ('TANKS NEED AA', 'ROCKETS AGAINST', 'BIG GUNS')   # the others speak of holding, lanes and waiting, or name a zone and a group themselves (TAKE WHAT IS OPEN, ATTACK WHEN YOU ARE BEHIND, PROBE THE GAPS): here only weak_zones does that. With the artillery on ROCKETS AGAINST is not among his lessons and BREAK THE POSITION stays out: it asks for more guns than the least and for a wait; in this round the money goes to the attack and nobody waits (Virgil V758)
FAR, WALK, FAR_FOR, FAR_AGAIN = 1.2, 1.2, 120, 240      # in the scale of "pos", 1.0 = 1,000 game units = 2,000 m: from the middle of a group to its zone; how far a squad on foot sets out (walk_most 1,200 units = 2,400 m; it stood here as 2.4, twice that: Virgil V911 1); how long; how long it is quiet about that group afterwards
def too_far(s, since, strict=False):
    """the group that has the order to take a zone and stands too far away to do it (Virgil V747: in 15 % of all five-minute stretches a group did not move while a third of it was "on the road"; 8B had "take India" for 13 minutes at Echo, 2.7 km away, and 35 of its 2,200 points fought).
    A squad on foot sets out only within 1,200 units of the zone (1.2 in his scale, 2,400 m, four minutes), so telling him "take" again changes nothing. What he can do is named, or nothing is said: a zone that is not ours and near enough for its squads first, or a group that stands near enough to the first one.
    Only a zone somebody of ours has looked at is named: nobody is sent where known_enemy is no number (Virgil V885). strict (lessons_keep): no group that attacks, and 0 known only with a look in the last SEEN seconds (Virgil V914).
    since: {group: (zone, when it began)} of the answers before -> (group, text) or None"""
    num = lambda v: v if type(v) in (int, float) else 0; Z = {z['zone']: z for z in s['zones']}; G = by_name(s['groups']) if strict else s['groups']; far = lambda g, z: ((g['pos'][0] - z['pos'][0]) ** 2 + (g['pos'][1] - z['pos'][1]) ** 2) ** .5; now = {}; out = []; seen = lambda q: f"{q['known_enemy']:.0f} known" if type(q['known_enemy']) in (int, float) else 'unknown, nobody has looked'
    for g in G:
        z = Z.get(g.get('going_for'))
        if not z or z['owner'] == 'ours' or not str(g.get('order') or '').startswith('take') or num(g.get('points')) < 300 or num(g.get('in_wave')) >= .2 * g['points'] or far(g, z) <= FAR: continue
        t = since[g['group']][1] if since.get(g['group'], (None,))[0] == z['zone'] else s['t']; now[g['group']] = (z['zone'], t)
        if s['t'] - t < FAR_FOR: continue
        near = min((q for q in Z.values() if q['owner'] != 'ours' and q is not z and (not strict or seen0(q)) and type(q['known_enemy']) in (int, float) and far(g, q) < WALK and q['known_enemy'] * 1.2 <= num(g.get('can_move')) and not any(o is not g and o.get('going_for') == q['zone'] for o in G)), key=lambda q: (far(g, q), -q['points']), default=None)
        mate = min((o for o in G if o is not g and not (strict and (attacks_now(o, Z) or not seen0(z))) and type(z['known_enemy']) in (int, float) and far(o, z) < WALK and num(o.get('can_move')) >= max(300, 1.2 * num(z['known_enemy'])) and o.get('going_for') != z['zone'] and not ((h := Z.get(o.get('going_for')) or {}).get('owner') == 'ours' and num(h.get('known_enemy')) >= 150)), key=lambda o: far(o, z), default=None)
        do = [f"{g['group']} takes {near['zone']} first ({near['points']} points, {seen(near)}, {far(g, near):.1f} km from it)"] if near else []; do += [f"{mate['group']} takes {z['zone']}, it stands {far(mate, z):.1f} km from it, and {g['group']} gets another zone"] if mate else []
        if do: out.append((g['points'], g['group'], f"TOO FAR TO ATTACK: {g['group']} has the order to take {z['zone']} for {(s['t'] - t) // 60} min and {num(g.get('in_wave')):.0f} of its {g['points']:.0f} points are in the attack. Its middle stands {far(g, z):.1f} km away, squads on foot that stand over {WALK} km away do not set out. The same order again changes nothing. {' Or '.join(do)}"))
    since.clear(); since.update(now); return max(out)[1:] if out else None
class Unknown(int):
    """known_enemy of a zone nobody has looked at: 0 for the triggers, as before, but a reminder says "unknown" and not 0"""
    def __format__(self, f): return 'unknown'
class Row(dict):
    __getattr__ = dict.get
def left(b, deck, kind):
    """the units of one class that bot b can still get: what its deck lists ("recon infantry = Scouts 50 max 4 (6 men), .."), without what "unit_limits" calls used up"""
    gone = {k for k, v in (b.get('unit_limits') or {}).items() if 'NONE LEFT' in str(v)}   # a class stands once for each role in the deck text, "recon vehicle" under Recon and under Transport: all of them count (TARS #872)
    return list(dict.fromkeys(n for part in re.findall(kind + r' = (.*?)(?= \| |; |$)', deck or '') for n, most in re.findall(r'(\S.*?) \d+(?: max (\d+))?(?: \([^)]*\))?(?:, |$)', part) if n not in gone and most != '0'))
# How far the missiles of our short-range AA reach a helicopter, by unit name (game units, 1 = 2 m; 0 = it does not go with a group: guns only, or a radar that works only when it stands). Osama 31 Dec 2026, 16:56: "deepseek needs to bring more
# shorad to the frontline, his tanks get sniped by guardian helos all the time" (Virgil V719). An AH-64E fires from 1,000. The deck text does not tell the reach. Made from the packages by shorad-1231/mk.py; a unit that is not in it counts as unknown and is not named
REACH = 1000; AA_AGAIN = 240      # from here on it counts as cover; what reaches farther is named first
try: aa_reach = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'aa-reach.json')))
except Exception as e: aa_reach = {}; print(f'AA REACH NOT KNOWN, aa-reach.json: {e!r}', flush=True)
def reach_of(build):
    """aa-reach.json for this build of the game (arty.of_build)"""
    return arty.of_build(aa_reach, build) if arty else {k: v for k, v in aa_reach.items() if k[:1] != '@'}
def helicopters(s, G, decks, asked=None):
    """attack helicopters that are believed alive or were seen in the last 5 minutes, and the bot whose groups with tanks have the fewest AA that reaches them. The state counts a group's AA but not which it is, so reaching = its AA times the share of
    what reaches 2,000 m (REACH) in what the bot has bought of AA that goes with a group, used up or not. Named for buying: what reaches farther and is still there, else what reaches just 2,000 m. asked = {bot: (when, facts)} of the asks before: the
    same bot is asked again when its bought AA, its groups with tanks or the AA with them changed, else after AA_AGAIN s, because bought AA that died still counts in the share (TARS #890, Virgil V725)"""
    alive, _, seen = (list((s.get('enemy_army') or {}).get('attack helicopter') or []) + [0, 0, -1])[:3]; h = Row(alive=alive if alive > 0 or 0 <= seen <= 300 else 0, on=alive > 0 or 0 <= seen <= 300, short=0, names='', now={}, done=[])   # done: the bots that have enough or were asked already, for them the old words (facts(), bare) stay away too
    aa_reach = s.get('aa_reach') if isinstance(s.get('aa_reach'), dict) else reach_of(None)
    if not h.on or not aa_reach: return h
    for b in s['bots']:
        mine = [g for g in G if g.units.get('Armor') and re.match(r'\d+', str(g.group))[0] == str(b['bot'])]; bought = {n: int(str(v).split()[0]) for n, v in (b.get('unit_limits') or {}).items() if aa_reach.get(n)}; all_ = sum(bought.values())
        deck = (decks or {}).get(b['bot']); can = sorted((n for k in ('short-range SAM', 'AA infantry') for n in left(b, deck, k) if aa_reach.get(n, 0) >= REACH), key=lambda n: -aa_reach[n]); names = ([n for n in can if aa_reach[n] > REACH] or can)[:3]; aa = sum(g.aa or 0 for g in mine)
        reach = aa * (sum(k for n, k in bought.items() if aa_reach[n] >= REACH) / all_ if all_ else 0); short = len(mine) - int(reach + .5); now = h.now[b['bot']] = (sorted(bought.items()), len(mine), aa); t, was = (asked or {}).get(b['bot'], (-999, None))
        if short <= 0 or was == now and 0 <= s['t'] - t < AA_AGAIN: h.done.append(b['bot']); continue
        if short > h.short and names: h.update(bot=b['bot'], groups=', '.join(g.group for g in mine), reach=int(reach + .5), short=min(short, 2), names=' or '.join(f'{n} (reaches {2*aa_reach[n]:,} m)' for n in names))
    return h
def facts(s, decks=None, asked=None, own=None, taken=None, kept=None):
    """what a trigger can use. match: t, ours and his (points of the two armies; his is the estimate), zp_ours and zp_his (zone points held), bare (the bot with too little AA for its groups with tanks: bot, names, groups, aa, short), no_eyes (the bot with fewer than 2 recon units whose biggest group has none: bot, group, units, recon, short, what it can still get; decks: {bot: its deck as text}), even, contested (how many), lo and hi (the contested zones with the fewest and most points of ours), mass (the zone with most known enemies), mass_shelled, guns, recon, blind (a group goes to a
    zone nobody has seen for 90 s), gap (a zone of 4 or more points without known enemy or a group of ours), foot (the zone with most known enemy squads) and
    foot_n (how many). zone, for each zone a group goes to: z, pts, vehicles, squads, need (1.5 times the known enemy), beaten, gathering (the
    biggest group that gathers for it), going_in (the biggest that attacks). group: g, gathers, asked (it is in "decide" now), ahead (the next zone of the lane it stands in that is not ours, or None), behind (the name of the zone of ours in that lane
    nearest to the front, or "our spawn") and what its zone has"""
    Z = {z['zone']: Row(z, known_enemy=Unknown(0)) if z['known_enemy'] == 'unknown' else Row(z) for z in s['zones']}; num_on = by_round(tune() if own is None else own, s)[0]; G = [Row(g) for g in (by_name(s['groups']) if any(num_on.get(k, 0) > 0 for k in ('tank_odds', 'lessons_keep')) else s['groups'])]; going = {}
    for g in G: going.setdefault(g.going_for, []).append(g)
    c = [z for z in Z.values() if z.contested]; one = lambda f, l, k: f(l, key=k) if l else Row(); state = lambda g: str(g.state or ''); has = lambda k: any((b.get('support') or {}).get(k) for b in s['bots']); mass = one(max, list(Z.values()), lambda z: z.known_enemy)
    # lessons_keep 1 (Virgil V914, the two rules of V912 for every lesson that names a group): a group that attacks is not named for another zone, and 0 known is open only with a look in the last SEEN seconds. Before that 108 of 205 names tore a group out of a running attack and 82 went to a zone nobody had looked at
    strict = num_on.get('lessons_keep', 0) > 0; fixed = {**({g.group: w for g in G if (w := attacks_now(g, Z))} if strict else {}), **(taken or {})}; busy = set(fixed); open_to = (lambda z: seen0(z) or num_on.get('open_go', 0) > 0 and nobodys(z, G)) if strict else (lambda z: True)
    # taken: {group: its zone or COVER} from the texts that stand already (one zone for a group in one question, Virgil V916 1); sent = the zones somebody was sent to by them
    sent = {w for g in G if (w := (taken or {}).get(g.group)) and w != COVER and g.going_for != w}
    gaps = [z for z in Z.values() if z.points >= 4 and z.owner != 'ours' and z.place != 'our side' and z.known_enemy < 100 and not going.get(z.zone) and open_to(z) and z.zone not in sent]
    squads_at = lambda z: sum(n for d in (z.enemy_units, (z.remembered or {}).get('units')) for k, n in (d or {}).items() if k.endswith('infantry') or k == 'anti-tank team'); foot = one(max, list(Z.values()), squads_at)
    seen_ = (lambda z: not isinstance(z.known_enemy, Unknown)) if (tune() if own is None else own).get('behind', 0) > 0 else (lambda z: True)      # with "behind" on, a zone nobody has looked at is neither open nor the weakest one (TARS #895); 0: as today
    zp_behind = losing(s['zones'], s.get('score')); zp = lambda o: sum(z.points for z in Z.values() if z.owner == o)   # pushed back (Osama 26 Dec 2026: "If it's getting steam rolled, it should buy more infantry and tanks and ifvs"): ours, his (the estimate, else what is known), zp_ours, zp_his
    # groups with tanks and the AA that can go with them (Osama 26 Dec 2026: "tanks need Shorad support with them every time they go to the frontline"): bare = the bot that has the fewest for its groups. The state counts all AA of a bot; the
    # long-range SAMs and the gun that guards each (one at first, the second pair stands at about 16 min, the third at 21) are not for the front
    bare = Row(short=0); heli = helicopters(s, G, decks, asked)
    for b in s['bots']:
        if b['bot'] in heli.done: continue
        with_tanks = [g.group for g in G if g.units.get('Armor') and re.match(r'\d+', str(g.group))[0] == str(b['bot'])]; aa = max(0, (b.get('support') or {}).get('AA', 0) - 2 * (1 if s['t'] < 1000 else 2 if s['t'] < 1260 else 3))
        if len(with_tanks) - aa > bare.short: bare = Row(bot=b['bot'], names=', '.join(with_tanks), groups=len(with_tanks), aa=aa, short=len(with_tanks) - aa)
    # recon squads for the big groups (Osama 30 Dec 2026, 02:22: "a bit more recon infantry in the frontline"; Virgil V503, V506): no_eyes = the bot whose biggest group has 6 units or more and no Recon in it, while the bot has fewer than 2 recon
    # units altogether. All of them count: in 615 a squad that was asked for can go to a watch post, the group would stay at 0 and he would buy without end. More than one such bot: the one with the fewest, then the one with the bigger group.
    # what = what it can still get, by name: a recon squad, else a recon vehicle. A bot that can get neither, or whose deck is not known (the bridge started in the middle of a match), is left out
    no_eyes = Row(short=0, units=0)
    for b in s['bots']:
        mine = [g for g in G if re.match(r'\d+', str(g.group))[0] == str(b['bot'])]; size = lambda g: sum(g.units.values()); big = max(mine, key=size, default=None); n = sum(g.units.get('Recon', 0) for g in mine) + (b.get('support') or {}).get('Recon', 0)
        if big is None or size(big) < 6 or big.units.get('Recon') or n >= 2 or (2 - n, size(big)) <= (no_eyes.short, no_eyes.units): continue
        for kind, word in (('recon infantry', 'recon squad'), ('recon vehicle', 'recon vehicle')):
            if l := left(b, (decks or {}).get(b['bot']), kind): no_eyes = Row(bot=b['bot'], group=big.group, units=size(big), recon=n, short=2 - n, what=f"{word} ({' or '.join(l[:6])})"); break
    # Optional estimates can be absent or malformed. A failed estimate must not break the reminders.
    def points(key):
        value = s.get(key)
        return value if type(value) in (int, float) and value >= 0 else 0
    # when he is behind (Osama 31 Dec 2026, 16:29: "when deepseek is losing, he doesn't really aggresively push back, he has the income he should be more aggressive when he's losing ground to retake ground", "the AI should push B there's almost
    # nothing there"; Virgil V714). holders = the groups that stand in front of a zone that is not ours. open_zone = a zone that is not ours, not on his home side, with under 150 known and no group of ours on the way, the one with the most
    # points, then the nearest; taker = who goes: first a group that holds in front of a zone where it has less than what is known, then any other that holds in front of one, then one that attacks; they can move 600 and is not the only one on a zone of ours with enemies at it; leaves = the zone it
    # comes from (MAIN EFFORT does not tell it to hold there in the same answer). softest = the weakest zone he holds outside his home side that two groups of the same or the next lane can attack with 1.2 times what is known; pair = those two
    holders, open_zone, softest, weak_seen, gap1 = [], Row(), Row(), Row(), None
    try:
        far = lambda g, z: ((g.pos[0] - z.pos[0]) ** 2 + (g.pos[1] - z.pos[1]) ** 2) ** .5; holds = lambda g: str(g.order or '').startswith('hold'); there = lambda g: Z.get(g.going_for) or Row()
        holders = [g for g in G if holds(g) and there(g).owner and there(g).owner != 'ours']; stuck = [g for g in holders if g.group not in busy and (g.can_move or 0) >= 300 and (g.can_move or 0) < there(g).known_enemy]
        spare = [g for g in G if g.group not in busy and (g.can_move or 0) >= 600 and not (there(g).owner == 'ours' and there(g).known_enemy >= 150 and len(going.get(g.going_for, [])) == 1)]
        side = lambda p: (p[0] - s['our_spawn'][0]) * (s['enemy_spawn'][1] - s['our_spawn'][1]) - (p[1] - s['our_spawn'][1]) * (s['enemy_spawn'][0] - s['our_spawn'][0]); order = sorted({z.lane for z in Z.values() if z.lane}, key=lambda n: side(next((z.pos for z in Z.values() if z.zone == n), s['our_spawn'])))
        near = lambda g, z: g.lane in order and z.lane in order and abs(order.index(g.lane) - order.index(z.lane)) <= 1
        for z in sorted((z for z in Z.values() if z.owner != 'ours' and z.place != 'enemy side' and seen_(z) and open_to(z) and z.zone not in sent and z.known_enemy < 150 and not going.get(z.zone)), key=lambda z: -z.points):
            if (l := ([g for g in stuck if near(g, z)] or [g for g in spare if near(g, z) and g in holders] or [g for g in spare if near(g, z)] or stuck or spare)) and (open_zone.zone is None or z.points == open_zone.points and min(far(g, z) for g in l) < open_zone.far): g = min(l, key=lambda g: far(g, z)); open_zone = Row(zone=z.zone, points=z.points, known_enemy=z.known_enemy, taker=g.group, leaves=g.going_for, far=far(g, z), looked=z.looked_seconds_ago)
        for z in sorted((z for z in Z.values() if z.owner == 'enemy' and z.place != 'enemy side' and seen_(z) and open_to(z) and z.zone not in sent and z.zone != open_zone.zone and not any('beaten at ' + z.zone in e for e in s['events'])), key=lambda z: z.known_enemy):
            l = sorted((g for g in G if fixed.get(g.group, z.zone) == z.zone and (g.can_move or 0) >= 300 and g.group != open_zone.taker and near(g, z) and (g in holders or there(g).zone == z.zone or g in spare)), key=lambda g: (there(g).zone != z.zone, far(g, z)))[:2]
            if len(l) == 2 and sum(g.can_move for g in l) >= 1.2 * z.known_enemy: softest = Row(zone=z.zone, known_enemy=z.known_enemy, groups=[g.group for g in l], pair=f'{l[0].group} and {l[1].group}', points=z.points, going_for=[g.going_for for g in l]); break
        # An open zone that is really open, and a name for the gap (Virgil V843). 29 matches, he behind or level, one look a minute: in a zone of the enemy's side with 0 known nobody stood within 600 m in 57 % (958 looks; three quarters under 120 points), and no more often when
        # somebody had looked a short time ago (61 %, 54 looks): nobody waits for a look, but of two zones with the same points the one looked at goes first (within 1,400 m a quarter over 410 there, over 785 without a look; Virgil V845 A). In a MIDDLE zone HE holds with 1 to 149 known 175 points stood within 600 m and 685 within 1,400 m in the middle, a quarter over 972 (289 looks; Virgil V845 D). So empty_behind 1: only the first kind is called open, from 4 points on, and the group with tanks that is
        # there first takes it; weak_middle 1: the second kind is "weakly seen", it gets shells and 1,000 points; probe_names 1: PROBE THE GAPS names such a group or is silent. All 0: as before
        num_ = lambda v: v if type(v) in (int, float) else -1; numb = by_round(tune() if own is None else own, s)[0]; secs = lambda g, z: far(g, z) * METRES / FAST; able = [g for g in spare if quick(g)]; gap1 = None; fresh = lambda z: 0 <= num_(z.looked_seconds_ago) <= 90
        if numb.get('empty_behind', 0) > 0:
            open_zone = Row()
            for z in sorted((z for z in Z.values() if z.owner != 'ours' and open_to(z) and z.zone not in sent and not going.get(z.zone) and (z.points >= 4 and z.known_enemy == 0 if z.place == 'enemy side' else z.place == 'our side' and not isinstance(z.known_enemy, Unknown) and z.known_enemy < 150) and not 0 <= s['t'] - (s.get('beaten_at') or {}).get(z.zone, -999) <= BEATEN_FOR), key=lambda z: (-z.points, not fresh(z))):
                if able and (open_zone.zone is None or (z.points, fresh(z)) == (open_zone.points, open_zone.fresh) and min(secs(g, z) for g in able) < open_zone.far): g = min(able, key=lambda g: secs(g, z)); open_zone = Row(zone=z.zone, points=z.points, known_enemy=z.known_enemy, taker=g.group, leaves=g.going_for or 'its place', fresh=fresh(z), far=secs(g, z), looked=z.looked_seconds_ago)
        if numb.get('weak_middle', 0) > 0:
            if open_zone.zone and Z[open_zone.zone].place == 'middle': open_zone = Row()
            for z in sorted((z for z in Z.values() if z.owner == 'enemy' and z.place == 'middle' and not isinstance(z.known_enemy, Unknown) and open_to(z) and z.zone not in sent and z.known_enemy < 150 and not going.get(z.zone) and not any('beaten at ' + z.zone in e for e in s['events'])), key=lambda z: (-z.points, z.known_enemy)):
                l = sorted((g for g in spare if near(g, z) and g.group != open_zone.taker), key=lambda g: far(g, z)); one_ = next((g for g in l if g.can_move >= WEAK_NEEDS), None)
                if one_ or len(l) > 1 and sum(g.can_move for g in l[:2]) >= WEAK_NEEDS: weak_seen = Row(groups=[one_.group] if one_ else [l[0].group, l[1].group], zone=z.zone, points=z.points, known_enemy=z.known_enemy, who=f'{one_.group} takes' if one_ else f'{l[0].group} and {l[1].group} take'); break
        if numb.get('probe_names', 0) > 0:
            gaps = [z for z in gaps if z.zone != open_zone.zone] if able else []; gap1 = lambda z: min(able, key=lambda g: secs(g, z)).group
    except Exception as e: holders, open_zone, softest, weak_seen, gap1 = [], Row(), Row(), Row(), None; print(f'OPEN ZONE NOT WORKED OUT: {e!r}', flush=True)   # a fault here must not take the other reminders away
    # where the army is (Osama 31 Dec 2026, 16:38 and 16:45: "make him more aggressive when he's behind", "the AI is too defensive when he's behind"; Virgil V716). Over 30 and 31 Dec the groups were half of his army whether he led or not; the rest is AA,
    # artillery, aircraft and what is being repaired, and of the AA and the guns he had asked for a good part himself. groups = points in groups, out = all the others, aa and arty = how many of these stand
    sup = lambda k: sum(n for b in s['bots'] for n in [(b.get('support') or {}).get(k, 0)] if type(n) is int); in_groups = int(sum(g.points or 0 for g in G)); outside = Row(groups=in_groups, out=max(0, int(points('our_points')) - in_groups), aa=sup('AA'), arty=sup('Arty'), bots=len(s['bots']))
    aa_ask = f"{heli.alive or 'an'} enemy attack helicopter{'s' if heli.alive > 1 else ''} about, they fire at tanks from 2,000 m. Groups with tanks: {heli.groups}; AA with them that reaches that far: about {heli.reach}. Bot {heli.bot} asks now for {heli.short} of {heli.names}, before the next tank. A gun vehicle does not reach them" if heli.short else \
        f"groups with tanks: {bare.names}; short-range AA that can go with them: about {bare.aa}. Bot {bare.bot} asks now for {bare.short} more (MANPADS team or AA vehicle with missiles), before the next tank; and the next tank is one with APS" if bare.short else ''
    support_ask = ('No long-range SAM, no gun AA and no AA for the rear on the list; the only AA is one that reaches helicopters at 2,000 m, for a group with tanks that has none' if heli.on else 'No AA on the list, and "lean" AA 0.25') if s.get('artillery') else 'No artillery, no long-range SAM, no gun AA and no AA for the rear on the list, "lean" Arty 0.25; the only AA is one that reaches helicopters at 2,000 m, for a group with tanks that has none' if heli.on else 'No AA and no artillery on the list, and "lean" AA 0.25 and Arty 0.25'
    art = s.get('artillery') if isinstance(s.get('artillery'), dict) else None
    if art:
        due = '; '.join('bot {} gets {} first'.format(k, v['due']) for k, v in art.items() if v.get('due')); alive = '; '.join('bot {} {}'.format(k, v['alive']) for k, v in art.items()); wait = by_round(tune() if own is None else own, s)[0].get('arty_wait', 1) > 0
        more = 'One more than the least is wanted too' if due else 'More than that is wanted here: name one more launcher or howitzer for the bot with the most money'; art = Row(say=f"Alive: {alive}. {due + '. ' if due else ''}{more}", wait='true' if wait else 'false')
    m = dict(arty=art, heli=heli, aa_ask=aa_ask, support_ask=support_ask, outside=outside, holders=len(holders), open_zone=open_zone, softest=softest, bare=bare, no_eyes=no_eyes, ours=int(points('our_points')), his=int(points('enemy_total_estimate') or points('known_enemy_total')), zp_ours=zp('ours'), zp_his=zp('enemy'), zp_behind=zp_behind, behind_how=f"{zp('ours')}:{zp('enemy')} zone points" + (f" and {s['score']['ours']}:{s['score']['theirs']} in the score: nobody scores now and the clock runs for him" if zp_behind and zp('ours') == zp('enemy') else ''), foot=foot, foot_n=squads_at(foot), t=s['t'], even=s.get('even_share', 0), contested=len(c), lo=one(min, c, lambda z: z.our_points_going), hi=one(max, c, lambda z: z.our_points_going), mass=mass, mass_shelled=any(f['zone'] == mass.zone for f in s.get('fires') or []), guns=has('Arty'), recon=has('Recon'),
             blind=any(not 0 <= (z.looked_seconds_ago or 0) <= 90 and going.get(z.zone) for z in Z.values()), weak_seen=weak_seen, gap=(lambda z: z and Row(z, taker=gap1(z) if gap1 else None, who=f". {gap1(z)} takes it now, its tanks in front" if gap1 else ''))(one(min, gaps, lambda z: min((abs(z.pos[0] - g.pos[0]) + abs(z.pos[1] - g.pos[1]) for g in G), default=0))))
    zones, groups = [], []; odds = by_round(tune() if own is None else own, s)[0].get('tank_odds', 0) > 0; hit_ = {n for n, at in (s.get('beaten_at') or {}).items() if 0 <= s['t'] - at <= BEATEN_FOR}
    lane_ok = lambda g, a: a is None or open_to(a) and fixed.get(g.group, a.zone) == a.zone
    def weak(g, z):
        try: return no_win(g, z, G, Z, hit_, fixed, sent, open_to, (kept or {}).get(g.group)) if odds else None
        except Exception as e: print(f'NO WIN NOT WORKED OUT: {e!r}', flush=True); return UNDECIDED
    for name, gs in going.items():
        if not (z := Z.get(name)): continue
        n = lambda ks: sum(g.units.get(k, 0) for g in gs for k in ks)
        f = dict(m, z=z, pts=sum(g.points for g in gs), vehicles=n(('Armor', 'Ifv')), squads=n(('Inf', 'AT')), need=int(1.5 * z.known_enemy), beaten=any('beaten at ' + name in e for e in s['events']),
                 gathering=one(max, [g for g in gs if state(g).startswith('gathers') and g.points >= 150], lambda g: g.points), going_in=one(max, [g for g in gs if g.in_wave and state(g).startswith(('wave', 'fights'))], lambda g: g.points)); zones.append(f)
        lane = lambda g: sorted((x for x in Z.values() if g.lane and x.lane == g.lane), key=lambda x: x.lane_order or 0)   # "ahead": the next zone of the lane the group stands in that is not ours; "behind": the zone of ours in that lane nearest to the front (STAY IN YOUR LANE)
        groups += [dict(f, ahead=(a if lane_ok(g, a := next((x for x in lane(g) if x.owner != 'ours'), None)) else None), behind=next((x.zone for x in reversed(lane(g)) if x.owner == 'ours'), 'our spawn'), g=g, no_win=weak(g, z), gathers=state(g).startswith('gathers'), asked='decide' not in s or any(isinstance(d, dict) and d.get('group') == g.group for d in s.get('decide') or [])) for g in gs]   # asked: the group is in "decide" now (BA Codex 28 Dec 2026: 202 of 248 times KEEP WHAT YOU TOOK fired, nobody was asked about the group, and a job for it is not read)
    return {'match': [m], 'zone': zones, 'group': groups}
# The lanes of the map for games that do not send them (Virgil, 28 Dec 2026). The game sends "lane" from the build after 1.0.0-dev.10 (lanes_told); the public game and dev.10 send none, and Osama's order is for all of them (15:42: "he should
# focus more vertically (push or hold or fall back) not sending units across", 15:45: "There can be horizontal rotations but that's really a last resort"). Same rule as AiOps.Lanes in the mod: every middle zone is a lane, named after it; two
# that are under 0.3 (600 m) apart seen across the way from our spawn to the enemy's are one; every other zone belongs to the lane nearest to it across that way; lane_order 1 is the zone of the lane nearest to our spawn. A group has the lane
# it stands in. A state that has a "lane" already is left alone; whatever goes wrong here, the state goes on without lanes
def lanes(s):
    try:
        if s.get('v') != 2: return
        zs, gs = s['zones'], s['groups']
        if any(x.get(k) is not None for x in zs + gs for k in ('lane', 'lane_order')) or any(len({x[k] for x in l}) < len(l) for l, k in ((zs, 'zone'), (gs, 'group'))): return   # two of one name: nobody can say which one is meant (TARS #860)
        a, b = s['our_spawn'], s['enemy_spawn']; dx, dz = b[0] - a[0], b[1] - a[1]; n = (dx * dx + dz * dz) ** .5
        if n < 0.5: return
        on = lambda p: ((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / n; across = lambda p: (-(p[0] - a[0]) * dz + (p[1] - a[1]) * dx) / n; names = []
        for x, name in sorted((across(z['pos']), z['zone']) for z in zs if z['place'] == 'middle'):
            if not names or x - names[-1][0] >= 0.3: names.append((x, name))
        if not names: return
        at = lambda p: min(names, key=lambda q: abs(q[0] - across(p)))[1]; by = {}
        for z in zs: by.setdefault(at(z['pos']), []).append(z)
        new = {z['zone']: (l, i) for l, q in by.items() for i, z in enumerate(sorted(q, key=lambda z: on(z['pos'])), 1)}; here = {z['zone']: z['pos'] for z in zs}; near = lambda g: (h := here.get(g.get('going_for'))) and ((h[0] - g['pos'][0]) ** 2 + (h[1] - g['pos'][1]) ** 2) ** .5 < 0.6   # a group that has reached its zone (within 600 m) stands in that zone's lane
        where = [(new[g['going_for']][0] if near(g) else at(g['pos'])) if g.get('points') else None for g in gs]
        # everything is worked out: only now is the state touched
        for z in zs: z['lane'], z['lane_order'] = new[z['zone']]
        for g, l in zip(gs, where):
            if l: g['lane'] = l
    except Exception as e: print(f'LANES NOT WORKED OUT: {e!r}', flush=True)
def true_clock(s):
    """no group is at its zone for longer than the match has run. The games up to 1.0.1-dev.10 send the running time of the program after a group gave its zone up once: "has been at Bravo for 8917 s" at 763 s (Virgil V907 3; put right in the game with 203ab863a)"""
    if s.get('v') == 2 and type(s.get('t')) in (int, float):
        for g in s.get('groups') or []:
            if isinstance(g, dict) and type(g.get('seconds_on_zone')) in (int, float) and g['seconds_on_zone'] > max(0, s['t']): g['seconds_on_zone'] = max(0, s['t'])
TANK = 250      # what one more tank adds: the middle of the 190 to 330 points SQUADS ALONE asks for
UNDECIDED = object()      # no_win could not be worked out: then neither SQUADS ALONE nor ONE TANK is said for that group, not known is not strong enough (TARS #903)
COVER = 'cover'      # in place of a zone: the group keeps its cover
class Said(str):
    """a sentence with what it orders: [(group, zone or COVER)]"""
    orders = ()
def said(text, *orders): x = Said(text); x.orders = orders; return x
def no_win(g, z, G, Z, hit, fixed={}, sent=(), open_to=lambda z: True, kept=None):
    """tank_odds 1 (Virgil V907 1, V916): squads alone before a zone, and with a tank more they are still weaker than what is known there. Over 29 matches such a group had the zone within 300 s in 5 of 100 cases, a group at least as strong in 79 of 353. So no tank for it, but, in this order: an attack that runs goes on; the
    nearest zone that is not ours with less known than it has (kept: the one it was named for before, as long as that is so and nobody else has it, 1.2 or not); the group next to it, the two together behind shells; shells on the zone, the group stays in cover until what is known has come down to what it and one tank
    can beat, and the tank is for the group of that bot that wins with one. Nobody gathers first and nobody waits (Osama 31 Dec 2026). fixed: {group: its zone} from attacks that run and texts that stand, sent: zones somebody was sent to -> Said, or None"""
    num = lambda v: v if type(v) in (int, float) else 0; can = lambda o: o.can_move if type(o.can_move) in (int, float) else num(o.points); known = lambda q: num(q.known_enemy); far = lambda p, q: ((p.pos[0] - q.pos[0]) ** 2 + (p.pos[1] - q.pos[1]) ** 2) ** .5; free = lambda o, q: fixed.get(o.group, q.zone) == q.zone
    if can(g) + TANK >= known(z): return None
    say = f"{g.group} can move {can(g):.0f} points, {known(z):.0f} are known at {z.zone}: one more tank does not win it there. In this answer no tank on the list for {g.group}, and "; to = lambda o: o.going_for if str(o.order or '').startswith('take') else None
    if attacks_now(g, Z) == z.zone: return said(say + f'its attack goes on: "take" {z.zone}, {z.zone} stays in "fires". Nobody waits', (g.group, z.zone))
    fits = lambda q: q.owner != 'ours' and q is not z and free(g, q) and q.zone not in sent and not isinstance(q.known_enemy, Unknown) and open_to(q) and known(q) < can(g) and q.zone not in hit and not any(to(o) == q.zone for o in G if o is not g)
    other = Z[kept] if kept in Z and fits(Z[kept]) else min((q for q in Z.values() if far(g, q) < WALK and fits(q)), key=lambda q: (far(g, q), -q.points, q.zone), default=None)
    if other: return said(say + f'{g.group} gets "take" {other.zone} ({other.points} points, {known(other):.0f} known); {z.zone} stays in "fires". Nobody gathers first and nobody waits', (g.group, other.zone))
    guard = lambda o: (h := Z.get(o.going_for)) and h.owner == 'ours' and known(h) >= 150 and sum(x.going_for == o.going_for for x in G) == 1
    mate = min((o for o in G if o is not g and free(g, z) and free(o, z) and (attacks_now(o, Z) or z.zone) == z.zone and can(o) >= 150 and (o.units is None or any(num(v) > 0 for v in o.units.values())) and far(o, z) < WALK and not guard(o) and can(o) + can(g) >= known(z)), key=lambda o: (far(o, g), str(o.group)), default=None)
    if mate: return said(say + f'{g.group} and {mate.group} ({can(mate):.0f} points) both get "take" {z.zone} now, {z.zone} in "fires": the two go in together behind the shells. Nobody gathers first and nobody waits', (g.group, z.zone), (mate.group, z.zone))
    bot = re.match(r'\d+', str(g.group))[0]; win = max((o for o in G if o is not g and re.match(r'\d+', str(o.group))[0] == bot and not (o.units or {}).get('Armor') and (h := Z.get(to(o))) and free(o, h) and h.owner != 'ours' and (seen0(h) or attacks_now(o, Z) == h.zone) and can(o) > 0 and can(o) + TANK >= known(h)), key=lambda o: (can(o) + TANK - known(Z[o.going_for]), str(o.group)), default=None)
    return said(say + f'{z.zone} stays in "fires". {g.group} keeps its cover and its fire and does not go in; in the answer in which no more than {can(g) + TANK:.0f} are known at {z.zone} it gets "take" {z.zone} and goes in at once' + (f'. The tank is for {win.group} at {win.going_for}, which wins with it' if win else ''), (g.group, COVER), *([(win.group, win.going_for)] if win else []))      # the one case where a group does not press (Virgil V911 2)
# What a reminder orders, group by group, for the table of one question (Virgil V916 1). The others name no group with a zone
ORDERS = {'TAKE WHAT IS OPEN': lambda f: [(f['open_zone'].taker, f['open_zone'].zone)], 'PROBE THE GAPS': lambda f: [(f['gap'].taker, f['gap'].zone)] if f['gap'].taker else [], 'ATTACK WHEN': lambda f: [(g, f['softest'].zone) for g in f['softest'].groups], 'WEAKLY SEEN': lambda f: [(g, f['weak_seen'].zone) for g in f['weak_seen'].groups],
    'ONE TANK': lambda f: f['no_win'].orders, 'STAY IN': lambda f: [(f['g'].group, f['ahead'].zone)], **{k: lambda f: [(f['g'].group, f['z'].zone)] for k in ('SQUADS ALONE', 'KEEP WHAT', 'A GROUP KEEPS', 'HELP A STUCK')}, **{k: lambda f: [(f['going_in'].group, f['z'].zone)] for k in ('PUSH WHEN', 'HOUSES HIDE')}}
def one_zone_each(s, known, decks, asked, own, table, kept, due, wanted):
    """the reminders by rank, and what each of them orders goes into the table {group: zone or COVER} when it is said; the table begins with the attacks that run and the list of round 3 or of the middle. A reminder that wants a group for something else gets the facts again with that group taken, so it names another one, or
    it is not said. due: what stands before them (TOO FAR TO ATTACK), wanted: is this reminder due at all -> the reminders, the first two of them are said, and KEPT as a third"""
    F = facts(s, decks, asked, own, table, kept); strict = by_round(tune() if own is None else own, s)[0].get('lessons_keep', 0) > 0; m = F['match'][0]
    if asked is not None: asked[None] = (m['heli'].bot if m['heli'].short else m['bare'].bot, m['heli'].now)
    for k in sorted(known, key=lambda k: k.rank):
        if strict and k.name.startswith('WAIT FOR THE WHOLE WAVE'): continue      # it stops an attack that runs, and nobody waits (Virgil V916 6)
        rule = next((f for n, f in ORDERS.items() if k.name.startswith(n)), None)
        for i in range(len(F[k.each])):
            try:
                f = F[k.each][i]
                if f.get('no_win') is UNDECIDED and k.name.startswith(SQUADS): continue
                if not wanted(k.name) or not eval(k.when, {'__builtins__': {}}, f): continue
                if strict and k.name.startswith('HELP A STUCK') and not seen0(f['z']): continue      # no second group where nobody has looked (Virgil V917)
                o = list(rule(f)) if rule else []
                if any(table.get(g, w) != w for g, w in o) or k.name.startswith('LOOK FIRST') and table.get(f['gathering'].group, f['z'].zone) != f['z'].zone: continue      # LOOK FIRST orders nothing, but it is not said of a group that goes elsewhere
                x = f'{k.name}: ' + k.say.format(**f); due.append(x)
                if len(due) <= 2 or x.startswith(KEPT) and x in [y for y in due if not y.startswith(BEHIND)][:2]:
                    table.update(o)
                    if k.name.startswith('ONE TANK') and len(o) == 1 and o[0][1] not in (COVER, f['z'].zone): kept[o[0][0]] = o[0][1]
                    if o: F = facts(s, decks, asked, own, table, kept)
            except Exception as e: print(f'SKILL {k.name}: its trigger failed: {e!r}', flush=True)
    return due
def reminders(s, known=None, decks=None, asked=None, own=None):
    """the lessons that fit this moment, by name, with the place (Osama 23 Dec 2026: "is the AI actually actively using its lessons or skills?"). Match g32: of 6 warnings that the points were uneven one changed his
    orders; a rule in the long text at the top is easily passed over"""
    if s.get('v') != 2 or s.get('phase') == 'deployment': return []
    F, r = facts(s, decks, asked, own), []
    if asked is not None: m = F['match'][0]; asked[None] = (m['heli'].bot if m['heli'].short else m['bare'].bot, m['heli'].now)
    for k in sorted(skills(whole=whole(s)) if known is None else known, key=lambda k: k.rank):
        try: r += [f'{k.name}: ' + k.say.format(**f) for f in F[k.each] if eval(k.when, {'__builtins__': {}}, f)]
        except Exception as e: print(f'SKILL {k.name}: its trigger failed: {e!r}', flush=True)
    return r

# the three lessons for a match he is behind in may push the others out of the two places, but not these two: they come as a third (Virgil V719)
BEHIND = ('TAKE WHAT IS OPEN', 'ATTACK WHEN YOU ARE BEHIND', 'GROUND MONEY ATTACKS'); KEPT = ('KEEP WHAT YOU TOOK', 'TANKS NEED AA')
class Remind:
    arty = False; remind = True; told = None; aa_asked = None; now = (); known = None; decks = None; deck_texts = None
    def lessons(self, st):
        """puts the reminders into the state: two at most, each one once a minute: what is there every time is not read"""
        part = 'round 3' if self.round3 else 'middle' if self.mid else ''
        if part != self.part: self.part = part; self.slow, self.named = ({}, {}) if part else (self.slow, self.named)      # each of the two attacks starts clean, once: no names and no "not nearer" marks of the one before. A group on its way keeps its zone, the lists look at its order (TARS's boundary899, Virgil V852)
        self.deck_texts = {**(self.deck_texts or {}), **(self.decks or {}), **{b['bot']: b['deck'] for b in st.get('bots') or [] if isinstance(b, dict) and isinstance(b.get('deck'), str)}} if st.get('v') == 2 else {}   # the decks come only in the first questions of a match
        true_clock(st); lanes(st); self.known = skills(whole=whole(st), arty=self.arty) if self.known is None else self.known; st['aa_reach'] = reach_of(st.pop('build', None)); st.pop('words', None); st.pop('free', None); st.pop('unknown', None); st.pop('own_zones', None); st.pop('memory', None); st.pop('one_group', None); st.pop('open_group', None); st.pop('even_share', None); st.update({'events': [e for e in st['events'] if not str(e).startswith('uneven:')]} if isinstance(st.get('events'), list) else {}); self.told = self.told or {}; self.aa_asked = self.aa_asked or {}; self.beaten = {**(self.beaten or {}), **{z: st['t'] for e in st.get('events') or [] for z in re.findall(r'beaten at (\w+)', str(e))}}; st['beaten_at'] = self.beaten; due = self.due(st); st.pop('aa_reach', None); st.pop('beaten_at', None); self.now = due[:2] + [x for x in [x for x in due if not x.startswith(BEHIND)][:2] if x.startswith(KEPT) and x not in due[:2]]
        for x in self.now: self.told[x.split(':')[0]] = st['t']
        self.named = dict(self.named or {}); at = {z['zone']: z for z in st['zones']} if st.get('v') == 2 and isinstance(st.get('zones'), list) else {}; self.contact = {**(self.contact or {}), **{n: st['t'] for n, z in at.items() if type(z.get('known_enemy')) in (int, float) and z['known_enemy'] > 0}}
        for g, z in [(g, z) for x in self.now for g, z in re.findall(r'^TAKE WHAT IS OPEN.*?\. (\w+) leaves .*? and takes (\w+) NOW', x)] + [(m[2], m[1]) for x in self.now if (m := re.match(r'PROBE THE GAPS.*?: (\w+) .*?\. (\w+) takes it now', x))]:
            if z in at: give(self.named, g, at[z])
        bot, now = self.aa_asked.pop(None, (None, {}))
        if bot in now and any(x.startswith(KEPT[1]) for x in self.now): self.aa_asked[bot] = (st['t'], now[bot])
        if self.now: st['lessons_that_apply_now'] = self.now
        self.command(st)
    def due(self, st):
        """the reminders that are due, the first ones are said. With tank_odds or lessons_keep on: one zone for a group in one question (one_zone_each), else as before"""
        if not self.remind or st.get('v') != 2: st.pop('beaten_at', None); return self.far(st)
        own = tune() if self.own is None else self.own; odds, keep = (own.get(k, 0) > 0 for k in ('tank_odds', 'lessons_keep')); st = by_order(st) if by_round(own, st)[0].get('open_go', 0) > 0 else st; fits = lambda x: (not self.round3 or x.startswith(ROUND3_LESSONS)) and not (self.mid and x.startswith(MID_LESSONS + (SQUADS if odds else ()))) and st['t'] - self.told.get(x.split(':')[0], -999) >= 60
        if not (odds or keep) or st.get('phase') == 'deployment': due = [x for x in reminders(st, self.known, self.deck_texts, self.aa_asked, self.own) if fits(x)]; st.pop('beaten_at', None); return self.far(st) + due
        try:
            Z = {z['zone']: z for z in st['zones']}; table = {g['group']: w for g in st['groups'] if (w := attacks_now(g, Z))}; self.kept = {g: w for g, w in (self.kept or {}).items() if Z.get(w, {}).get('owner') not in (None, 'ours')}
            self.attack_list(st, dict(self.slow or {}), dict(self.named or {}), table)      # on copies: the same list is written at the end
            far = self.far(st); table.update({g: w for x in far for g, w in re.findall(r'(\w+) takes (\w+)(?: first|, it stands)', x)}); return one_zone_each(st, self.known, self.deck_texts, self.aa_asked, self.own, table, self.kept, far, fits)
        except Exception as e: print(f'REMINDERS NOT WORKED OUT: {e!r}', flush=True); return []
    kept = None      # {group: the zone ONE TANK DOES NOT WIN IT has named for it}: it stays (Virgil V916 4)
    def written(self):
        """the order of this match written by hand, or nothing"""
        try: return open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'command', self.match + '.txt')).read().strip()[:3000] if re.fullmatch(r'[\w.-]{1,80}', self.match or '') else ''
        except OSError: return ''
    def attack_list(self, st, slow, named, table=None):
        """the list of round 3 or of the attack in the middle; table: {group: zone} is filled with what it orders"""
        if not (self.mid or self.round3) or self.written(): return ''
        n = by_round(tune() if self.own is None else self.own, st)[0]; go = n.get('open_go', 0) > 0
        if self.mid: return mid_targets(st, self.beaten, slow, named, table, go)
        return weak_zones(st, self.beaten, slow if n.get('by_time', 0) > 0 else None, named, n.get('keep_attacks', 0) > 0, table, go)
    # An order from above (Osama 27 Dec 2026, in his own match: "I also want you to be able to hook in and give defining commands over the generals", "if you can control the AI and get him to push
    # aggressively, he can steamroll us but he's being indecisive"). A text file command/<match id>.txt beside this file is read at every question of that match and goes into the state as its last
    # entry; no file, nothing changes. Written and taken away by hand (Virgil, on Osama's word); no restart, the next question has it. The record of each answer carries it as "command"
    match = ''; order = ''; round3 = False; mid = False; beaten = None; slow = None; named = None; contact = None; part = ''; own = None; stands = None      # part: which of the two attacks was on at the last question; own: tune.json as it was read for this question; contact: {zone: when an enemy was last known there}
    def far(self, st):
        """TOO FAR TO ATTACK, once for a group in FAR_AGAIN seconds; not in round 3 and not in the attack in the middle, there the order names the groups"""
        if not self.remind or self.round3 or self.mid or st.get('v') != 2 or st.get('phase') != 'battle' or st['t'] < 300 or (tune() if self.own is None else self.own).get('behind', 0) <= 0: return []
        if self.stands is None or not losing(st['zones'], st.get('score')): self.stands = {}      # only while he is behind, as the numbers of behind_ (TARS: at 10:2 and 20:18 for him it came too); the two minutes begin again when he falls behind
        if not losing(st['zones'], st.get('score')): return []
        try: r = too_far(st, self.stands, by_round(tune() if self.own is None else self.own, st)[0].get('lessons_keep', 0) > 0)
        except Exception as e: print(f'TOO FAR NOT WORKED OUT: {e!r}', flush=True); return []
        k = r and 'TOO FAR ' + r[0]; out = [r[1]] if r and st['t'] - self.told.get(k, -999) >= FAR_AGAIN else []
        if out: self.told[k] = st['t']
        return out
    def command(self, st):
        self.order = ''; self.slow = {} if self.slow is None else self.slow; self.named = self.named or {}
        if st.get('v') != 2: return
        self.order = self.written()
        if (self.mid or self.round3) and not self.order: st['order_from_high_command'] = 'BINDING, above the rulebook, the skills and lessons_that_apply_now. ' + (MID if self.mid else ROUND3) + '\n' + self.attack_list(st, self.slow, self.named)      # a written order of this match goes before it
        if self.order: st['order_from_high_command'] = 'BINDING, above the rulebook, the skills and lessons_that_apply_now, until it is no longer here. ' + self.order

class Claude(Remind):
    """one Claude Code session per battle: it remembers its earlier states and orders"""
    def __init__(self, model, system, reset=0):
        self.reset, self.n = reset, 0; self.model, _, self.effort = model.partition('@'); self.system = system; self.p = None; self.lock = threading.Lock(); self.start()
    def start(self):
        self.n = 0
        self.p = subprocess.Popen(['claude', '-p', '--model', self.model, *(['--effort', self.effort] if self.effort else []), '--tools', '', '--strict-mcp-config', '--setting-sources', '', '--no-session-persistence',
            '--system-prompt', self.system, '--input-format', 'stream-json', '--output-format', 'stream-json', '--verbose'], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, cwd=tempfile.gettempdir())
    def ask(self, text):
        with self.lock:
            if self.reset and self.n >= self.reset: self.close()   # an officer asked every 6 s: its session would grow for ever; the state holds the plan
            if self.p.poll() is not None or self.n >= self.reset > 0: self.start()
            self.n += 1; st = json.loads(text); self.lessons(st); text = json.dumps(st, ensure_ascii=False)
            self.p.stdin.write(json.dumps({'type': 'user', 'message': {'role': 'user', 'content': text}}) + '\n'); self.p.stdin.flush()
            for line in self.p.stdout:
                d = json.loads(line)
                if d.get('type') == 'result':
                    if d.get('is_error'): raise RuntimeError(str(d.get('result'))[:300])
                    u = d.get('usage', {}); return d['result'], {'in': sum(u.get(k, 0) for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens')), 'out': u.get('output_tokens', 0), 'session_usd': d.get('total_cost_usd')}
            raise RuntimeError('session ended')
    def close(self):
        if self.p and self.p.poll() is None: self.p.stdin.close(); self.p.terminate()

class Codex:
    """one ChatGPT session per battle through the Codex login (Osama 23 Dec 2026: "can we hook this up to chatgpt? medium?"). codex app-server speaks JSON lines; no tools, nothing written"""
    def __init__(self, model, system): self.model, _, self.effort = model.partition('@'); self.effort = self.effort or 'medium'; self.system = system; self.p = None; self.n = 0; self.lock = threading.Lock(); self.start()
    def send(self, method, params, wait=True):
        self.n += 1; m = {'method': method, 'params': params}
        if wait: m['id'] = self.n
        self.p.stdin.write(json.dumps(m) + '\n'); self.p.stdin.flush(); return self.n
    def lines(self):
        for line in self.p.stdout:
            d = json.loads(line)
            if 'id' in d and 'method' in d: self.p.stdin.write(json.dumps({'id': d['id'], 'error': {'code': -32601, 'message': 'no tools here'}}) + '\n'); self.p.stdin.flush(); continue
            yield d
        raise RuntimeError('codex ended')
    def call(self, method, params):
        i = self.send(method, params)
        for d in self.lines():
            if d.get('id') == i:
                if 'error' in d: raise RuntimeError(str(d['error'])[:300])
                return d['result']
    def start(self):
        self.p = subprocess.Popen(['codex', 'app-server'], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, cwd=tempfile.gettempdir())
        self.call('initialize', {'clientInfo': {'name': 'freedom-arrow-ai-general', 'title': 'Freedom Arrow', 'version': '1.0'}}); self.send('initialized', {}, False)
        r = self.call('thread/start', {'model': self.model, 'baseInstructions': self.system, 'ephemeral': True, 'sandbox': 'read-only', 'approvalPolicy': 'never', 'cwd': tempfile.mkdtemp(prefix='fa-general-'),
            'config': {'web_search': 'disabled', 'features': {'shell_tool': False, 'plugins': False, 'apps': False, 'multi_agent': False, 'memories': False}, 'project_doc_max_bytes': 0}}); self.thread = r['thread']['id']; self.real = r.get('model')
    def ask(self, text):
        with self.lock:
            if ((getattr(self, 'limits', None) or {}).get('primary') or 0) >= 90: raise RuntimeError('ChatGPT weekly limit 90 % used')   # shared with other work
            if self.p.poll() is not None: self.start()
            self.send('turn/start', {'threadId': self.thread, 'effort': self.effort, 'summary': 'none', 'input': [{'type': 'text', 'text': text}]}); out, use = '', {}
            for d in self.lines():
                m, q = d.get('method'), d.get('params', {})
                if 'error' in d: raise RuntimeError(str(d['error'])[:300])
                if m == 'item/completed' and q['item'].get('type') == 'agentMessage': out = q['item']['text']
                elif m == 'thread/tokenUsage/updated': u = q['tokenUsage']['last']; use = {'in': u.get('inputTokens', 0), 'cached': u.get('cachedInputTokens', 0), 'out': u.get('outputTokens', 0), 'thought': u.get('reasoningOutputTokens', 0)}
                elif m == 'account/rateLimits/updated': r = q.get('rateLimits') or {}; self.limits = {k: (r.get(k) or {}).get('usedPercent') for k in ('primary', 'secondary')}
                elif m == 'turn/completed':
                    if q['turn'].get('status') != 'completed': raise RuntimeError(str(q['turn'].get('error'))[:300])
                    return out, {**use, 'model': self.real, 'limits': getattr(self, 'limits', None)}
    def close(self):
        if self.p and self.p.poll() is None: self.p.stdin.close(); self.p.terminate()

class Decks(Remind):
    """for models without a session: the decks come only in the first state of a match, they are kept and sent as an own message that stays the same (cached)"""
    decks = None
    def messages(self, text):
        self.decks = self.decks or {}; st = json.loads(text)
        for g in (st.get('bots') if st.get('v') == 2 else st.get('groups')) or []:
            if g.get('deck'): self.decks[g.get('bot', g.get('group'))] = g.pop('deck')
        self.lessons(st)
        return st, [{'role': 'system', 'content': self.system}] + ([{'role': 'system', 'content': 'What each can buy, with prices: ' + json.dumps(self.decks, ensure_ascii=False)}] if self.decks else []) + [{'role': 'user', 'content': json.dumps(st, ensure_ascii=False)}]

class Gpt(Decks):
    """OpenAI's API for matches of any host (Osama 23 Dec 2026: "I want anyone who plays the map to be able to use chatgpt", "No limits it's fine. Maybe the AI lives sever side?"). No
    session: every question stands alone (the state holds the plan and the orders), which costs about a third of a growing one; the decks come only in the first state, so they are kept here"""
    PRICE = (8.0, 0.4, 40.0)   # USD per million tokens: input, cached input, output (gpt-6.3-astra, Dec 2026, third-party price lists)
    def __init__(self, model, system, key): self.model, _, self.effort = model.partition('@'); self.effort = self.effort or 'medium'; self.system, self.key, self.usd = system, key, 0.0; self.tried = False
    def ask(self, text):
        st, m = self.messages(text)
        # the opening purchase and moves are the most important answer (Osama 23 Dec 2026): it may think longer; the game waits 60 s for it, a second try goes at the usual effort
        first = st.get('v') == 2 and st.get('phase') == 'deployment' and not self.tried; self.tried = True
        q = urllib.request.Request('https://api.openai.com/v1/chat/completions', json.dumps({'model': self.model, 'messages': m, 'reasoning_effort': 'high' if first else self.effort, 'max_completion_tokens': 16000 if st.get('phase') == 'deployment' else 4000, 'response_format': {'type': 'json_object'}}).encode(),
            {'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.key})
        try: d = json.load(urllib.request.urlopen(q, timeout=55 if st.get('phase') == 'deployment' else 45))
        except urllib.error.HTTPError as e: raise RuntimeError(f'OpenAI {e.code}: ' + e.read().decode(errors='replace')[:200])
        u = d['usage']; c = (u.get('prompt_tokens_details') or {}).get('cached_tokens', 0); usd = ((u['prompt_tokens'] - c) * self.PRICE[0] + c * self.PRICE[1] + u['completion_tokens'] * self.PRICE[2]) / 1e6; self.usd += usd
        return d['choices'][0]['message']['content'], {'in': u['prompt_tokens'], 'cached': c, 'out': u['completion_tokens'], 'model': d.get('model'), 'usd': round(usd, 5), 'match_usd': round(self.usd, 4)}
    def close(self): pass

class Gate:
    """what a stranger's game may ask (--public): a real battle state, 14 questions a minute for a match, two hours at most. Not a budget (Osama: "No limits"): it keeps others from using the key for
    something else. The file STOP beside the log switches it off."""
    TOP = {'t', 'phase', 'events', 'plan', 'report', 'zones', 'groups', 'our_points', 'our_income_factor', 'known_enemy_total', 'we_lost', 'we_destroyed', 'enemy_total_estimate', 'known_enemy_away_from_zones'}
    ZONE = {'zone', 'points', 'owner', 'place', 'enemy_inside', 'known_enemy', 'goal', 'km'}; GROUP = {'group', 'points', 'in_wave', 'left_behind', 'quiet_seconds', 'going_for', 'state', 'order', 'money', 'army', 'deck'}
    def __init__(self, stop, day_usd): self.stop, self.day_usd, self.seen, self.day, self.spent = stop, day_usd, {}, '', 0.0
    def paid(self, usd):
        d = time.strftime('%F')
        if d != self.day: self.day, self.spent = d, 0.0
        self.spent += usd
    def check(self, match, text):
        if os.path.exists(self.stop): raise PermissionError('switched off')
        if self.day == time.strftime('%F') and self.spent >= self.day_usd: raise PermissionError('emergency stop: unusual use today')
        if not re.fullmatch(r'game-[0-9a-f-]{20,60}', match): raise PermissionError('match id')
        if len(text) > 40000: raise PermissionError('too long')
        s = json.loads(text); word = lambda v, n: isinstance(v, str) and len(v) <= n
        ok = isinstance(s, dict) and self.state2(s, word) if isinstance(s, dict) and s.get('v') == 2 else (isinstance(s, dict) and set(s) <= self.TOP and isinstance(s.get('t'), int) and 1 <= len(s['zones']) <= 20 and 1 <= len(s['groups']) <= 5 and len(s['events']) <= 40 and all(word(e, 80) for e in s['events']) and word(s['plan'], 400) and word(s.get('report') or '', 400)
              and all(isinstance(z, dict) and set(z) <= self.ZONE and word(z['zone'], 24) and z['owner'] in ('ours', 'nobody', 'enemy') and z['place'] in ('our side', 'enemy side', 'middle') for z in s['zones'])
              and all(isinstance(g, dict) and set(g) <= self.GROUP and isinstance(g['group'], int) and word(g.get('state') or '', 160) and word(g.get('army') or '', 400) and word(g.get('deck') or '', 3000) and word(g.get('going_for') or '', 24) for g in s['groups']))
        if not ok or not self.numbers(s): raise PermissionError('not a battle state')
        now = time.time(); self.seen = {k: v for k, v in self.seen.items() if now - v[1][-1] < 7200}; first, asked = self.seen.get(match, (now, [])); asked = [t for t in asked if now - t < 60]
        # the general decides: he is asked at once when something happens, 3 s after the last question at times, 9 a minute at most in 25 test matches
        if asked and now - asked[-1] < (1.5 if s.get('free') else 8) or len(asked) >= 14: raise PermissionError('too soon')
        if now - first > 7200: raise PermissionError('match too long')
        self.seen[match] = (first, asked + [now]); return s
    TYPES = 60   # most unit types in one list. It was 24, the game has 30 (AiClass): from the 25th type the enemy showed, every question of that match was refused and the general was silent to its end (27 Dec 2026: 91 questions, 3 matches)
    TOP2 = {'v', 'worth_ratio', 'build', 'words', 'rules_off', 'score', 'open_group', 'long_range_sams', 'unknown', 'own_zones', 'free', 'memory', 'one_group', 'enemy_army', 'planes_seen_5min', 'killed_us_unseen', 't', 'phase', 'events', 'plan', 'our_spawn', 'enemy_spawn', 'zones', 'groups', 'bots', 'fires', 'free_to_move', 'decide', 'enemies_elsewhere', 'even_share', 'our_points', 'our_income_factor', 'enemy_income_factor', 'known_enemy_total', 'we_lost', 'we_destroyed', 'enemy_total_estimate'}
    ZONE2 = {'zone', 'taker', 'lane', 'lane_order', 'points', 'owner', 'place', 'pos', 'forest', 'buildings', 'looked_seconds_ago', 'contested', 'our_points_going', 'our_points_here', 'no_group', 'enemy_inside', 'known_enemy', 'enemy_units', 'remembered', 'coming'}; BOT2 = {'unit_limits', 'air_share', 'bot', 'deck_name', 'specs', 'plane_fund', 'refund_coming', 'refund_per_minute', 'air', 'sead_planes', 'money', 'saving_for', 'requests', 'support', 'deck', 'still_to_buy', 'your_fund', 'staff_wants'}
    GROUP2 = {'group', 'lane', 'aa', 'ready', 'on_the_road', 'units', 'points', 'can_move', 'in_wave', 'pos', 'enemy_near', 'friends_near', 'left_behind', 'quiet_seconds', 'going_for', 'side', 'state', 'order', 'seconds_on_zone', 'committed', 'arrives_in', 'refused'}
    KINDS = ('Armor', 'Ifv', 'Inf', 'AT', 'Recon'); ROLES = ('Armor', 'Ifv', 'Inf', 'AT', 'AA', 'Arty', 'Recon', 'Heli', 'Air', 'AirAssault'); STANCES = ('push', 'attack', 'hold', 'gather', 'retreat')
    TEXT = {'deck_name', 'name', 'coming', 'free_to_move', 'phase', 'plan', 'report', 'zone', 'owner', 'place', 'group', 'going_for', 'side', 'state', 'order', 'saving_for', 'deck', 'army', 'events', 'left_behind', 'requests', 'still_to_buy', 'refused', 'staff_wants', 'what', 'taker', 'lane', 'words', 'rule', 'whom'}; TASKS = ('take', 'hold', 'fall_back', 'join')
    @classmethod
    def numbers(cls, v, key='', path=()):
        """text only where the format has text: no long text in a number field, and no NaN or Infinity (the game never sent one in 7,000 states)"""
        if key == 'unit_limits' and isinstance(v, dict):
            return path == ('bots', None, 'unit_limits') and all(isinstance(x, str) for x in v.values())      # unit name -> "2 of 2 used, NONE LEFT" (build 611)
        if isinstance(v, dict): return all(cls.numbers(x, k, path + (k,)) for k, x in v.items())
        if isinstance(v, list): return all(cls.numbers(x, key, path + (None,)) for x in v)
        if isinstance(v, float) and not math.isfinite(v): return False
        return key in cls.TEXT or not isinstance(v, str) or key == 'known_enemy' and v == 'unknown'
    @classmethod
    def score(cls, s, num):
        """score (score_told), NOTE196 of 28 Dec 2026; not there while its number is 0"""
        c = s.get('score'); return c is None or isinstance(c, dict) and set(c) <= {'ours', 'theirs', 'wins_at', 'round', 'next_payout_in', 'payout_every', 'our_zone_points', 'their_zone_points', 'only_the_lead_pays', 'seconds_left'} and all(v is None or (v is True if k == 'only_the_lead_pays' else num(v)) for k, v in c.items())
    @classmethod
    def state2(cls, s, word):
        """the state of the four-group version; every text in it is short"""
        num = lambda v: isinstance(v, (int, float)) and not isinstance(v, bool); pos = lambda v: isinstance(v, list) and len(v) == 2 and all(map(num, v)); count = lambda v: v is None or isinstance(v, dict) and len(v) <= cls.TYPES and all(word(k, 24) and num(n) for k, n in v.items())
        rows = lambda v, n, keys: isinstance(v, list) and len(v) <= n and all(isinstance(x, dict) and set(x) <= keys for x in v); there = lambda v, n: v is None or word(v, n)
        # CommanderWorth rounds 25 vs 6000 to zero. The host can omit build if pla-build.json is unreadable.
        ratio = s.get('worth_ratio')
        if ratio is not None and not (num(ratio) and 0 <= ratio < 1000): return False
        return (set(s) <= cls.TOP2 and cls.score(s, num) and isinstance(s.get('t'), int) and word(s['phase'], 12) and word(s['plan'], 400) and isinstance(s['events'], list) and len(s['events']) <= 60 and all(word(e, 180) for e in s['events']) and pos(s['our_spawn']) and pos(s['enemy_spawn'])
            and rows(s['zones'], 20, cls.ZONE2) and s['zones'] and all(word(z['zone'], 24) and z['owner'] in ('ours', 'nobody', 'enemy') and z['place'] in ('our side', 'enemy side', 'middle') and pos(z['pos']) and count(z.get('enemy_units')) and word(z.get('coming') or '', 40) and z.get('no_group') in (None, True) and there(z.get('taker'), 60) and there(z.get('lane'), 24) and (z.get('lane_order') is None or type(z['lane_order']) is int and 1 <= z['lane_order'] <= 20) and (z.get('our_points_here') is None or num(z['our_points_here'])) and (z.get('remembered') is None or isinstance(z['remembered'], dict) and set(z['remembered']) <= {'points', 'seconds_ago', 'units'} and count(z['remembered'].get('units'))) for z in s['zones'])
            and s.get('memory') in (None, True) and s.get('one_group') in (None, True) and (s.get('open_group') is None or num(s['open_group'])) and count(s.get('killed_us_unseen')) and count(s.get('planes_seen_5min')) and (s.get('enemy_army') is None or isinstance(s['enemy_army'], dict) and len(s['enemy_army']) <= cls.TYPES and all(word(k, 24) and isinstance(v, list) and len(v) == 3 and all(map(num, v)) for k, v in s['enemy_army'].items()))
            and rows(s['groups'], 20, cls.GROUP2) and s['groups'] and all(isinstance(g['group'], str) and re.fullmatch(r'\d{1,9}[A-D]', g['group']) and count(g['units']) and all(g.get(k) is None or num(g[k]) for k in ('aa', 'ready', 'on_the_road')) and pos(g['pos']) and word(g.get('state') or '', 160) and word(g.get('going_for') or '', 24) and word(g.get('order') or '', 20) and word(g.get('side') or '', 8) and word(g.get('refused') or '', 140) and there(g.get('lane'), 24) and all(word(x, 24) for x in g.get('left_behind') or []) for g in s['groups'])
            and rows(s['bots'], 5, cls.BOT2) and s['bots'] and all(isinstance(b['bot'], int) and word(b.get('deck_name') or '', 120) and isinstance(b.get('specs') or [], list) and len(b.get('specs') or []) <= 4 and all(map(num, b.get('specs') or [])) and all(b.get(k) is None or num(b[k]) for k in ('plane_fund', 'air_share', 'refund_coming', 'refund_per_minute')) and count(b.get('air')) and (b.get('unit_limits') is None or isinstance(b['unit_limits'], dict) and len(b['unit_limits']) <= 120 and all(word(k, 80) and word(v, 40) for k, v in b['unit_limits'].items())) and rows(b.get('sead_planes') or [], 12, {'name', 'price', 'missiles'}) and all(word(p.get('name'), 60) and num(p.get('price')) and num(p.get('missiles')) for p in b.get('sead_planes') or []) and word(b.get('saving_for') or '', 80) and word(b.get('staff_wants') or '', 200) and count(b.get('support')) and word(b.get('deck') or '', 6000) and len(b.get('still_to_buy') or []) <= 20 and all(word(x, 160) for x in b.get('still_to_buy') or []) and len(b.get('requests') or []) <= 40 and all(word(x, 160) for x in b.get('requests') or []) for b in s['bots'])
            and (s.get('build') is None or type(s['build']) is int and 0 < s['build'] < 1000000) and (s.get('words') is None or isinstance(s['words'], list) and len(s['words']) <= 12 and all(word(x, 16) for x in s['words'])) and (s.get('rules_off') is None or rows(s['rules_off'], 40, {'rule', 'whom', 'seconds'}) and all(word(x.get('rule'), 32) and there(x.get('whom'), 40) and num(x.get('seconds')) for x in s['rules_off']))   # build 604 (BA Codex C253 to C255, 29 Dec 2026): its number in every state; the words of the general this game carries out and the staff rules he has set aside, both only while their numbers are on
            and s.get('free') in (None, True) and s.get('unknown') in (None, True) and s.get('own_zones') in (None, True) and rows(s.get('decide') or [], 20, {'group', 'what'}) and all(word(x['group'], 12) and word(x['what'], 400) for x in s.get('decide') or [])
            and all(word(g, 12) for g in s.get('free_to_move') or []) and len(s.get('free_to_move') or []) <= 20 and rows(s.get('fires') or [], 3, {'zone', 'state'}) and all(word(x['zone'], 24) and word(x['state'], 60) for x in s.get('fires') or []) and rows(s.get('long_range_sams') or [], 12, {'zone', 'x', 'z', 'seconds_ago'}) and all(word(x.get('zone') or '', 24) and all(num(x.get(k)) for k in ('x', 'z', 'seconds_ago')) for x in s.get('long_range_sams') or []) and rows(s['enemies_elsewhere'], 6, {'pos', 'points', 'units'}) and all(pos(x['pos']) and count(x.get('units')) for x in s['enemies_elsewhere']))
    @classmethod
    def clean2(cls, s, a):
        zs, bs = {z['zone'] for z in s['zones']}, {b['bot'] for b in s['bots']}; rows = lambda k: [x for x in a.get(k) or [] if isinstance(x, dict)] if isinstance(a.get(k) or [], list) else []; num = lambda v: isinstance(v, (int, float)) and not isinstance(v, bool)
        out = {'plan': str(a.get('plan', ''))[:300], 'groups': [], 'buy': [], 'fires': [{'zone': f['zone'], 'wait': f.get('wait') is True} for f in rows('fires') if f.get('zone') in zs][:3], 'no_planes': a.get('no_planes') is True}
        if t := tuned(a.get('tune')): out['tune'] = t
        if isinstance(a.get('lean'), dict): out['lean'] = {k: v for k, v in a['lean'].items() if k in cls.ROLES and num(v)}
        for g in rows('groups')[:20]:
            m = re.fullmatch(r'(\d{1,9})([A-Da-d])', str(g.get('group', '')))
            if not m or int(m[1]) not in bs or g.get('zone') not in zs or g.get('stance') not in cls.STANCES: continue
            o = {'group': m[0].upper(), 'zone': g['zone'], 'stance': g['stance']}
            if g.get('side') in ('front', 'left', 'right'): o['side'] = g['side']
            if isinstance(g.get('units'), dict): o['units'] = {k: int(v) for k, v in g['units'].items() if k in cls.KINDS and num(v)}
            out['groups'].append(o)
        # the general decides (state "free"): one job for each group that asks, and one override with its reason
        new = type(s.get('build')) is int and s['build'] >= 604   # "go" and "loadout" leave only for a game that knows them (build 604 on); an older game gets its answer as before
        def job(g, tasks):
            m = re.fullmatch(r'(\d{1,9})([A-Da-d])', str(g.get('group', '')))
            if not m or int(m[1]) not in bs or g.get('zone') not in zs or g.get('task') not in tasks: return None
            o = {'group': m[0].upper(), 'zone': g['zone'], 'task': g['task']}
            if g.get('side') in ('front', 'left', 'right'): o['side'] = g['side']
            if isinstance(g.get('units'), dict): o['units'] = {k: int(v) for k, v in g['units'].items() if k in cls.KINDS and num(v)}
            if new and (g.get('go') in ('now', 'gather') or num(g.get('go')) and 0 <= g['go'] <= 600): o['go'] = g['go']   # his word for a "take" job (go_now): now, gather until he says now, or seconds to gather
            return o
        if s.get('free'):
            out['jobs'] = [o for o in (job(g, cls.TASKS) for g in rows('jobs')[:20]) if o]; ov = a.get('override'); ov = ov if isinstance(ov, dict) else {}; o = job(ov, cls.TASKS); out['override'] = {**o, 'because': str(ov.get('because') or '')[:200]} if o else None
        for b in rows('buy')[:60 if s['phase'] == 'deployment' else 15]:
            if b.get('bot') in bs and isinstance(b.get('unit'), str): out['buy'].append({'bot': b['bot'], 'unit': b['unit'][:60], 'ride': str(b.get('ride') or '')[:60], **({'loadout': b['loadout'][:60]} if new and isinstance(b.get('loadout'), str) and b['loadout'] else {}), 'count': int(b['count']) if num(b.get('count')) else 1, 'group': str(b.get('group', 'A'))[-1:].upper() or 'A'})
        return out
    @staticmethod
    def clean(s, a):
        """only orders leave: known groups, zones and stances, factors, a short plan"""
        if s.get('v') == 2: return Gate.clean2(s, a)
        zs, gs = {z['zone'] for z in s['zones']}, {g['group'] for g in s['groups']}
        return {'plan': str(a.get('plan', ''))[:300], 'orders': [{'group': o['group'], 'zone': o['zone'], 'stance': o['stance']} for o in a.get('orders', []) if isinstance(o, dict) and o.get('group') in gs and o.get('zone') in zs and o.get('stance') in ('push', 'attack', 'hold', 'gather', 'retreat')][:5],
                'buy': {k: v for k, v in (a.get('buy') or {}).items() if k in ('Armor', 'Ifv', 'Inf', 'AT', 'AA', 'Arty', 'Recon', 'Heli', 'Air', 'AirAssault') and isinstance(v, (int, float))}, 'no_planes': a.get('no_planes') is True}

UA = 'freedom-arrow-ai-general/1.0'
class OpenAI(Decks):
    """OpenAI-style chat API, no memory: the state holds the plan. OpenCode Go (Osama 23 Dec 2026: "just use the subscription"): it wants a client's own name and one
    session id per conversation, here one per battle. The plan is shared with other work; --stop-at N asks nothing any more once a limit of it is N % used. The default is no stop (Osama 26 Dec 2026: "take off all limits")."""
    stop = 0   # 0: no stop of our own (Osama 26 Dec 2026: "take off all limits"); the provider itself refuses once the plan is used up
    alone = False   # True: every question stands alone (the officers)
    def __init__(self, model, system, url, key): self.model, _, self.effort = model.partition('@'); self.effort = self.effort or 'high'; self.system, self.url, self.key, self.session, self.checked, self.full = system, url, key, str(uuid.uuid4()), 0, ''; self.talk, self.lock = [], threading.Lock()
    def limit(self):
        if not self.stop or 'opencode.ai/inference/go' not in self.url or time.time() - self.checked < 300: return
        self.checked = time.time(); q = urllib.request.Request('https://opencode.ai/inference/go/v1/usage', headers={'Authorization': 'Bearer ' + self.key, 'User-Agent': UA})
        used = json.load(urllib.request.urlopen(q, timeout=10))['usage']; self.full = ', '.join(f'{k} {v["percent"]} %' for k, v in used.items() if v['percent'] >= self.stop or v['status'] != 'ok')
    def ask(self, text):
        self.limit()
        if self.full: raise RuntimeError('OpenCode plan nearly used up: ' + self.full)
        if self.model.startswith('gpt-'): return self.responses(self.messages(text)[1], text)
        # One conversation per match (Osama 23 Dec 2026: "deepseek should absolutely have a speed advantage, I think we're doing something wrong here?"). With a new conversation for every order it worked out the rules
        # and the situation from nothing each time: eight orders in a row took 14.3 s and 7,000 tokens each at low effort; in one conversation that holds its own thinking 3.2 s and 1,700. The old part is
        # cached and nearly free. After about 500,000 letters the older half goes
        with self.lock:
            m = self.messages(text)[1]; head, user = m[:-1], m[-1]; talk = ([] if self.alone else self.talk) + [user]
            body = {'model': self.model, 'messages': head + talk, 'max_tokens': 60000, 'reasoning_effort': self.level(text), 'response_format': {'type': 'json_object'}}
            q = urllib.request.Request(self.url.rstrip('/') + '/chat/completions', json.dumps(body).encode(), {'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.key, 'User-Agent': UA, 'x-opencode-session': self.session})
            d = json.load(urllib.request.urlopen(q, timeout=110 if '"deployment"' in text else 57)); u = d.get('usage', {}); x = d['choices'][0]['message']
            if not x.get('content'): raise RuntimeError('no answer, ' + str(d['choices'][0].get('finish_reason')))
            self.talk = talk + [{'role': 'assistant', 'content': x['content'], **({'reasoning_content': x['reasoning_content']} if x.get('reasoning_content') else {})}]
            if sum(len(y['content']) + len(y.get('reasoning_content', '')) for y in self.talk) > 500000: self.talk = self.talk[len(self.talk) // 4 * 2:]
        return x['content'], {'in': u.get('prompt_tokens', 0), 'cached': (u.get('prompt_tokens_details') or {}).get('cached_tokens', 0), 'out': u.get('completion_tokens', 0), 'model': d.get('model')}
    # MODEL@low,none: the effort of the opening, then of the battle. DeepSeek V4.1 Flash Fast on the same three battle states (23 Dec 2026): none 0.8-6.5 s and 250 tokens, low 1-14 s and 2,500, high 4-28 s and
    # 7,400; medium and no setting at all behave as high (DeepSeek's own default)
    def level(self, text): first, _, then = self.effort.partition(','); return then if then and '"deployment"' not in text else first
    def responses(self, m, text):
        """OpenCode serves the GPT models (gpt-6-luna: 4-7 s an answer at low or medium effort, opening 11 s at low, 45 s at medium) through OpenAI's Responses API"""
        body = {'model': self.model, 'instructions': m[0]['content'], 'input': [{'role': 'developer', 'content': x['content']} for x in m[1:-1]] + [{'role': 'user', 'content': 'Answer with JSON. ' + m[-1]['content']}], 'max_output_tokens': 60000, 'reasoning': {'effort': self.level(text)}, 'text': {'format': {'type': 'json_object'}}, 'store': False}
        q = urllib.request.Request(self.url.rstrip('/') + '/responses', json.dumps(body).encode(), {'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.key, 'User-Agent': UA, 'x-opencode-session': self.session})
        d = json.load(urllib.request.urlopen(q, timeout=110 if '"deployment"' in text else 57)); u = d.get('usage', {})
        return ''.join(c.get('text', '') for o in d['output'] if o['type'] == 'message' for c in o['content']), {'in': u.get('input_tokens', 0), 'cached': (u.get('input_tokens_details') or {}).get('cached_tokens', 0), 'out': u.get('output_tokens', 0), 'model': d.get('model')}
    def close(self): pass

ONE = """You are the officer of ONE battle group in a real-time tactics game (points = strength). Decide quickly, in a few sentences of thought. push = attack now, only with about 1.2 times
the enemy at the goal or more. hold = defend or take it carefully. gather = wait for strength. retreat = leave a lost fight, when the enemy there is over 1.5 times you. Friends going to the
same zone add up. order_age is how many seconds ago the general gave the order; a fresh one stands unless it is clearly wrong. Change the order only for a clear reason.
Answer with JSON only: {"change": true or false, "stance": "push|hold|gather|retreat", "why": "at most 12 words"}"""
class PerGroup:
    """the officer: one short question for each group, all at once. Match g17: the whole team in one question took Flash 65-126 s in battle at high effort and every order came
    too late; one group takes 3-5 s, still at high effort"""
    def __init__(self, m): self.m = m; m.system = ONE; self.since = {}
    def ask(self, text):
        st = json.loads(text); gs = [g for g in st['groups'] if g.get('going_for') and g.get('points', 0) >= 100]; now = st['t']
        for g in gs:
            key = (g['going_for'], g.get('order'))
            if self.since.get(g['group'], (None,))[0] != key: self.since[g['group']] = (key, now)
        self.m.limit()
        def one(g):
            zone = next((z for z in st['zones'] if z['zone'] == g['going_for']), None); friends = sum(h.get('points', 0) for h in gs if h is not g and h['going_for'] == g['going_for'])
            try: raw, u = self.m.ask(json.dumps({'t': now, 'plan': st.get('plan'), 'group': g, 'goal': zone, 'friends_going_there': friends, 'order_age': now - self.since[g['group']][1]})); return g, json.loads(re.search(r'\{.*\}', raw, re.S).group(0)), u
            except Exception as e: return g, None, {'in': 0, 'out': 0, 'error': str(e)[:100]}
        with ThreadPoolExecutor(4) as p: res = list(p.map(one, gs))
        if res and all(a is None for _, a, _ in res): raise RuntimeError(res[0][2]['error'])
        orders, why = [], []
        for g, a, _ in res:
            if a and a.get('change') and a.get('stance') in ('push', 'hold', 'gather', 'retreat') and a['stance'] != g.get('order'):
                orders.append({'group': g['group'], 'zone': g['going_for'], 'stance': a['stance']}); why.append(f"{g['group']} {a['stance']} {g['going_for']}: {a.get('why', '')}")
        return json.dumps({'orders': orders, 'report': '; '.join(why)}), {'in': sum(u['in'] for *_, u in res), 'out': sum(u['out'] for *_, u in res)}
    def close(self): pass

def make(spec, level, a):
    kind, _, model = spec.partition(':')
    if kind == 'claude': return Claude(model, system(level), 12 if level == 'officer' else 0)
    if kind == 'codex': return Codex(model, system(level))
    if kind == 'gpt': return Gpt(model, system(level), open(os.path.expanduser(a.gpt_key)).read().strip())
    if kind == 'openai':
        m = OpenAI(model, system(level), a.url, open(os.path.expanduser(a.key_file)).read().strip()); m.alone = level == 'officer2'; return PerGroup(m) if level == 'officer' else m
    raise SystemExit('unknown model ' + spec)

def main():
    p = argparse.ArgumentParser(); p.add_argument('--port', type=int, default=8977); p.add_argument('--general', default='claude:claude-opus-5-6@medium'); p.add_argument('--officer', default='claude:claude-sonnet-5-5@low')
    p.add_argument('--url', default='https://opencode.ai/inference/go/openai/v1'); p.add_argument('--key-file', default='~/.config/ba-codex/opencode.key'); p.add_argument('--log', default='/tmp/ai-general.jsonl');
    p.add_argument('--gpt-key', default='~/.config/ba-codex/openai.key'); p.add_argument('--public', action='store_true', help='questions come from any host: Gate'); p.add_argument('--day-usd', type=float, default=150.0, help='emergency stop for abuse, not a budget'); p.add_argument('--stop-at', type=int, default=0, choices=[0, *range(50, 96)], metavar='0 or 50-95', help='0, the default: never stop (Osama 26 Dec 2026: "take off all limits"). 50-95: ask nothing once a limit of the OpenCode plan is this many %% used; other work runs on that plan'); a = p.parse_args(); OpenAI.stop = a.stop_at
    live, lock = {}, threading.Lock(); gate = Gate(os.path.join(os.path.dirname(os.path.abspath(a.log)), 'STOP'), a.day_usd) if a.public else None
    began = set(); books = {}; purses = {}; flights = {}; guns = {}; armed = {}
    def with_arty(match, st, own):
        """(does this match play with the artillery rules, can it have a mortar for each bot): decided at its first question, so that rulebook, reminders and numbers stay together. The decks come in the first 20 s only: a match this process sees for the first time later and without them, after a restart, plays
        without both (Virgil V909 B 4)"""
        with lock:
            if match not in armed:
                for k in list(armed)[:-60]: armed.pop(k)
                armed[match] = bool(arty and own.get('arty_floors', 0) > 0), not (type(st.get('t')) in (int, float) and st['t'] > 20 and not any(isinstance(x.get('deck'), str) and x['deck'] for x in st.get('bots') or [] if isinstance(x, dict)))
            return armed[match][0] and armed[match][1], armed[match][1]
    def guns_of(match):
        with lock:
            if match not in guns:
                for k in list(guns)[:-40]: guns.pop(k)
                guns[match] = arty.Arty()
            return guns[match]
    planes = {n for t in (limits.table(609), ) for n, v in (t or {}).items() if v.get('plane')} if limits else set()      # his plane lines are paid from the planes' own money: never held back for a gun
    def flights_of(match):
        with lock:
            if match not in flights:
                for k in list(flights)[:-40]: flights.pop(k)
                flights[match] = sead.Groups()
            return flights[match]
    def purse_of(match):
        with lock:
            if match not in purses:
                for k in list(purses)[:-40]: purses.pop(k)
                purses[match] = income.Income()
            return purses[match]
    def book(match):
        with lock:
            if match not in books:
                for k in list(books)[:-40]: books.pop(k)      # old matches that were never ended
                books[match] = limits.Limits()
            return books[match]
    def opening(match, st, own):
        if 'open_group' in st and own.get('open_group', 0) > 0:
            with lock: began.add(match)
        return match in began
    def model(match, level, group=''):
        with lock:
            k = match, level + group   # each group has an officer of its own, so they answer side by side
            if k not in live: live[k] = make(a.general if level == 'officer2' else getattr(a, level.split('2')[0]), level, a); live[k].match = match
            return live[k]
    class H(BaseHTTPRequestHandler):
        def log_message(self, *x): pass
        def do_GET(self):
            code, out = (200, json.dumps({'tune': {k: v for k, v in tune().items() if k in BEFORE}})) if self.path.strip('/') == 'numbers' else (404, '{}')
            b = out.encode(); self.send_response(code); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(b))); self.end_headers(); self.wfile.write(b)
        def do_POST(self):
            path, _, match = self.path.strip('/').partition('/'); text = self.rfile.read(int(self.headers.get('Content-Length', 0))).decode(); t = time.time(); rec = dict(time=round(t, 1), match=match, level=path); code, out = 200, '{}'; air = None
            try:
                if gate and path != 'general': raise PermissionError('only general')
                if path == 'end':
                    with lock:
                        for k in [k for k in live if k[0] == match]: live.pop(k).close()
                        began.discard(match); armed.pop(match, None); books.pop(match, None); purses.pop(match, None); g = flights.pop(match, None)
                    if g and (g.sum['groups'] or g.sum['strikes_before']): rec['sead_summary'] = g.sum      # [second, planes, bots] of every group, strike planes before and after the first step, the longest time without one
                else:
                    if gate:
                        with lock: gs = gate.check(match, text)
                        with lock:
                            for k in [k for k in live if k[0] not in gate.seen]: live.pop(k).close()
                            began.intersection_update(gate.seen)
                    st = json.loads(text); ratio = None; now_ = tune()      # read once for the whole answer: the order, the reminders and the numbers must not come from two files (TARS #899, 5)
                    if isinstance(st, dict) and 'worth_ratio' in st: ratio = rec['worth_ratio'] = st.pop('worth_ratio'); text = json.dumps(st, ensure_ascii=False, separators=(',', ':'))      # what both sides really have (build 611 on, CommanderWorth.cs): for the income only, he must never see it (Osama 28 Dec 2026: "No don't let Deepseek see the whole army")
                    if sead and path == 'general' and sead.over(st, now_) and flights_of(match).ready(st, now_):      # build 632 on (V1047): his first question comes before the first answer, there the game's purse is still locked
                        for b in st['bots']:
                            if (b.pop('air_share', None) or 0) > 0 and 'money' in b: b['money'] += b.get('plane_fund') or 0      # a locked game tells its money without the purse (AiGeneral.cs); also once after 180 s without an answer (Tune.Drop)
                        text = json.dumps(st, ensure_ascii=False, separators=(',', ':'))
                    level = ('general2free' if st.get('free') else 'general2') + ('+memory' if st.get('memory') else '' if st.get('one_group') and st.get('free') else '+dev8' if gate else '') + ('+one' if st.get('one_group') and st.get('free') else '') + ('+open' if st.get('one_group') and st.get('free') and opening(match, st, now_) else '') + ('+unknown' if st.get('unknown') and st.get('free') else '') + ('+own' if st.get('own_zones') and st.get('free') else '') + ('+air' if st.get('free') and any(0 < (b.get('air_share') or 0) <= 1 for b in st['bots']) else '') if path == 'general' and st.get('v') == 2 else path; big_guns, decks_ = with_arty(match, st, now_) if path == 'general' and st.get('v') == 2 else (False, False); level += '+arty' if big_guns else ''
                    if path == 'general' and st.get('v') == 2 and any(b.get('unit_limits') for b in st['bots']): text = json.dumps({**st, 'unit_limits_rule': LIMITS}, ensure_ascii=False)
                    own, last = by_round(now_, st if path == 'general' else {}); mid = path == 'general' and midway(now_, st); rec.update({'mid': True} if mid else {}); numbers = dict(own, arty_floors=own.get('arty_floors', 0) if big_guns else 0, mortar_always=own.get('mortar_always', 0) if decks_ else 0); air = flights_of(match) if sead and path == 'general' and numbers.get('sead_two_at', 0) > 0 and sead.leads(st, numbers) else None; air = air if air and air.ready(st, numbers) else None      # one check for the text and for the groups
                    lim = book(match) if own.pop('unit_limits_server', 0) > 0 and limits and path == 'general' and st.get('v') == 2 else None      # the public 1.0.0 does not count itself (limits.py; its own switch, never sent to the game)
                    if income and own.get('income_dynamic', 0) > 0 and path == 'general' and st.get('v') == 2: own['income_factor'], rec['income'] = purse_of(match).step(st, own, ratio)      # income.py: one number for each match
                    own = {k: v for k, v in own.items() if k.split('@')[0] not in (*SERVER, 'recon_factor', 'worth_ratio', *(arty.NAMES if arty else ()), *(('gun_every',) if own.get('arty_floors', 0) > 0 and not big_guns else ()), *(SEAD_OWN if (st.get('build') or 0) < 616 or sead and (st.get('build') in sead.BUILDS or air and sead.over(st, numbers)) else SEAD_OWN[2:]))}
                    if air and sead.over(st, numbers): own.update(sead.OVER)      # only while the groups are made here: after a fault or a restart the game makes its own again
                    if lim: text = text if (seen := lim.see(st)) is st else json.dumps(seen, ensure_ascii=False)
                    if air and (k := air.told(st, numbers)): text = json.dumps({**json.loads(text), 'sead_group': k, **({'sead_group_rule': SEAD_RULE} if k > 1 else {})}, ensure_ascii=False)
                    big = guns_of(match) if arty and path == 'general' and (numbers.get('arty_floors', 0) > 0 or numbers.get('mortar_always', 0) > 0) else None
                    if big and (k := big.told(st, numbers)): text = json.dumps({**json.loads(text), 'artillery': k}, ensure_ascii=False)
                    recon = numbers.get('recon_factor', 0) if path == 'general' and st.get('v') == 2 else 0
                    if recon > 0: text = json.dumps({**json.loads(text), 'staff_note': RECON_NOTE % min(3.0, max(.25, recon))}, ensure_ascii=False)
                    if lim and not lim.off: lim.lines_most = max(1, int(own.get('buys_per_answer', 3))); own['buys_per_answer'] = lim.lines_most + 1      # one more, for the stamp
                    M = model(match, level, st.get('group', '') if level == 'officer2' else ''); M.round3 = last; M.mid = mid; M.own = now_; M.arty = big_guns; raw, use = M.ask(text); m = re.search(r'\{.*\}', raw, re.S); ans = json.loads(m.group(0)); ans.pop('tune', None); ans.update({'tune': own} if own else {})
                    if path == 'general' and st.get('v') == 2 and (w := price_off(ans, getattr(M, 'deck_texts', None))): rec['price_off'] = w      # before everybody who reads his lines, "alone" too (TARS #914)
                    said = {(q.get('bot'), sead.plain(q.get('unit', ''))) for q in ans.get('buy') or [] if isinstance(q, dict) and q.get('alone') is True} if air and isinstance(ans.get('buy') or [], list) else ()
                    ans = Gate.clean(gs, ans) if gate else ans
                    if (last or mid) and own.get('go_now', 0) > 0:      # round 3: nothing is waited for (go_now and his_word_rules of the game, build 626 has both)
                        shot = {f.get('zone') for f in st['fires'] if isinstance(f, dict) and str(f.get('state')).startswith('firing now')} if isinstance(st.get('fires'), list) else set(); bad = {z for z, at in (getattr(M, 'beaten', None) or {}).items() if 0 <= st['t'] - at <= BEATEN_FOR} - shot
                        for j in [*(ans.get('jobs') or []), ans.get('override')]:
                            if isinstance(j, dict) and j.get('task') == 'take' and j.get('zone') not in bad: j['go'] = 'now'      # not at a zone that has just beaten us, before shells really fall there: asked for, out of range or reloading is not enough (TARS #895). A "go" he writes himself stays
                    if numbers.get('empty_go', 0) > 0 and path == 'general':
                        try: rec.update({'go_in': w} if (w := go_in(M, st, ans, numbers)) else {})
                        except Exception as e: print(f'GO IN NOT WORKED OUT: {e!r}', flush=True)
                    if staff_recon(ans, recon): rec['staff_recon'] = ans['lean']['Recon']
                    if big and (r := big.step(st, ans, numbers, planes, alone_now(getattr(M, 'now', ())), reach_of(st.get('build')), aa_named(getattr(M, 'now', ())))): rec['arty'] = r      # before the SEAD flights and the unit limits, they put their own lines in front
                    if air and (r := air.step(st, ans, numbers, said)): rec['sead'] = r
                    if lim and rec.get('sead', {}).get('start'): lim.lines_most += max(2, rec['sead'].get('lines', 2))
                    over = lim.cut(st, ans) if lim else []; rec.update(({'limits': lim.record()} if lim else {}) | ({'over_limit': over} if over else {})); out = json.dumps(ans)
                    if gate:
                        with lock: gate.paid(use.get('usd', 0))
                    rec.update(rulebook=level, rules=rules_id(level, os.path.dirname(os.path.abspath(a.log))) if level.replace('+arty', '') in SYSTEM else None, state=st, answer=json.loads(out), reminders=list(getattr(model(match, level), 'now', ())) if st.get('v') == 2 else [], **({'round3': True} if last else {}), **({'command': c} if (c := getattr(model(match, level), 'order', '')) else {}), **use)
            except PermissionError as e: code, out = 403, json.dumps({'error': str(e)}); rec['refused'] = str(e); rec['size'] = len(text)
            except Exception as e: code, out = 502, json.dumps({'error': str(e)[:300]}); rec['error'] = str(e)[:300]
            if air: air.hold('start' in rec.get('sead', {}))
            rec['seconds'] = round(time.time() - t, 2)
            with lock, open(a.log, 'a') as f: f.write(json.dumps(rec) + '\n')
            b = out.encode(); self.send_response(code); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(b))); self.end_headers(); self.wfile.write(b)
    print(f'general {a.general}, officer {a.officer}, http://127.0.0.1:{a.port}', flush=True); ThreadingHTTPServer(('127.0.0.1', a.port), H).serve_forever()
if __name__ == '__main__': main()
