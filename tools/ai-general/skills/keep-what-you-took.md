---
each: group
rank: 1
when: t >= 120 and z.owner == 'ours' and z.place == 'middle' and pts == g.points and (g.order or '')[:4] != 'hold'
say: {g.group} is the only group on {z.zone}, a middle zone of ours ({z.points} points). It does not drive on and leave {z.zone} empty: it gets "hold" on {z.zone}, or it leaves a guard there in the same answer (a new group of its bot, squads with an anti-tank team and a vehicle, "task": "hold") and only then goes on
---
KEEP WHAT YOU TOOK. The score is paid for the lead: every minute the side with more zone points gets about 2 points for each zone point it is ahead and the other side gets nothing; a zone with an enemy inside pays nobody. So a
middle zone of ours that falls counts twice, and a zone we attack pays nothing until it is ours. In 15 battles we took 29 middle zones after the opening and lost 30. Of 46 zones of ours that fell, 35 had no group of ours ordered to
them. 34 times the only group on a middle zone of ours was sent on, mostly when "decide" said the zone was "ours and quiet for 30 s": 13 of those zones fell within five minutes, some after 40 seconds. The one unit that stays
behind does not stop him. Four of those battles ended 300 to 0 while we held only our own side for twenty minutes and fought for one middle zone the whole time.
A middle zone of ours is not left empty, whatever else says "no guards". When a group is asked where it goes next from a middle zone of ours and no other group of ours is on that zone:
- the group has 1,000 points or more that can move (can_move): leave a guard and go on, both in the same answer: {"group": "8B", "units": {"Inf": 2, "AT": 1, "Ifv": 1}, "zone": "that zone", "task": "hold"} and the next zone for 8A. The guard is
about 500 points: squads, an anti-tank team, a vehicle with a cannon; the bot's next squads and its AA infantry are bought for it ("group": "B").
- it has less: the group itself gets "hold" on that zone, and it goes on when its bot has bought enough to leave the guard.
A guard stays on its zone: it does not join an attack. When it meets more than it can stop, the nearest group helps it before any new attack is started. Zones on our side behind the middle need no guard while the middle zones in front
of them are ours.
