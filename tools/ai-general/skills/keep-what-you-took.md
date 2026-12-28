---
each: group
rank: 1
when: asked and t >= 120 and z.owner == 'ours' and z.place == 'middle' and pts == g.points
say: {g.group} is asked where it goes next and is the only group on {z.zone}, a middle zone of ours ({z.points} points). It does not leave {z.zone} empty. A group with tanks leaves its infantry there as a guard in the same answer, anti-tank teams first, then squads, no tank and no IFV (a new group of its bot, "task": "hold", 500 points or more, so it needs about 1,050 that can move), and its vehicles go on. When the numbers do not reach, or when it has no tanks and is the guard itself, it gets "hold" on {z.zone}. A guard is on foot and slow: it is never sent to another zone, at most it creeps up to the ONE nearest zone that is not on our side, with "hold", while another group of ours stays on {z.zone}. Every other zone and every "take" is wrong for a guard, also when another group holds {z.zone}: then it stays as well
---
KEEP WHAT YOU TOOK. The score is paid for the lead: every minute the side with more zone points gets about 2 points for each zone point it is ahead and the other side gets nothing; a zone with an enemy inside pays nobody. So a
middle zone of ours that falls counts twice, and a zone we attack pays nothing until it is ours. In 15 battles we took 29 middle zones after the opening and lost 30. Of 46 zones of ours that fell, 35 had no group of ours ordered to
them. 34 times the only group on a middle zone of ours was sent on, mostly when "decide" said the zone was "ours and quiet for 30 s": 13 of those zones fell within five minutes, some after 40 seconds. The one unit that stays
behind does not stop him. Four of those battles ended 300 to 0 while we held only our own side for twenty minutes and fought for one middle zone the whole time.
A middle zone of ours is not left empty, whatever else says "no guards". INFANTRY HOLDS IT, VEHICLES GO ON. Infantry is the best defender in this game and the cheapest: squads in the buildings and woods of the zone, and anti-tank teams
on posts with a view, stop vehicles that cost many times their price, and he must come in on foot to get them out. A tank that stands on a quiet zone is wasted there, and an attack does not need the anti-tank teams: the tanks do
that work.
When "decide" asks where a group goes next from a middle zone of ours and no other group of ours is on that zone, it leaves a guard in the same answer and goes on with its tanks and IFVs. The guard is a new group of its bot with
"task": "hold" on that zone, made of infantry only: all the group's anti-tank teams up to 4, then squads until it is worth 500 points or more. Count it: an anti-tank team is about 100, a squad about 55. Like {"group": "8B", "units":
{"AT": 3, "Inf": 4}, "zone": "that zone", "task": "hold"}, with the next zone for 8A beside it. No "Armor" and no "Ifv" in the guard. The game refuses a guard under 500 points without a word, and the group must keep 500 itself: so
it needs about 1,050 points that can move (can_move). A guard of {"AT": 1, "Inf": 2} is 210 points: refused, the group drives on and the zone is empty.
When the numbers do not reach (too few anti-tank teams and squads, or under about 1,050 that can move), the group itself gets "hold" on that zone, and "hold" again every time it is asked, and its bot buys anti-tank teams and squads
first ("buy" lines for that bot) until the guard can be made. Then the guard stays and the vehicles go on.
A GUARD IS ON FOOT, AND INFANTRY ON FOOT IS SLOW IN THIS GAME. So a guard is never rotated: it is not sent to a zone across the map, not called back to our side and not called to help a fight somewhere else. It would walk for
minutes, fight nowhere, and its own zone would be empty. It does not join the main effort, and it answers "hold" on its zone when asked. One move is allowed: it may creep UP to the NEXT zone, the nearest one to its own that is not on our side (a "middle" or "enemy side" zone, compare "pos"; never back to a zone on our side),
with "task": "hold", and only while another group of ours stays on its own zone, so that the zone is not left empty. Every other zone is too far for it, and a guard never gets "take": it does not probe a gap and is not the second group of a main effort, also when another group stands on its zone. A zone that is taken later gets its own guard from the group that took it, or
from squads and anti-tank teams bought for it: bought squads come by ride, a guard walks.
Squads and anti-tank teams bought later fill a guard up after losses ("group": "B" in the buy line), and one AA team belongs to it. When it meets more than it can stop, the nearest group with vehicles comes to it before any new
attack is started; the guard does not go to them. A group that is not in "decide" was not asked and goes nowhere: leave it.
Guards are only for middle zones, the ones both sides fight for. Zones on our own side get no guard and no infantry is left on them: single vehicles take those, and they are safe while we hold the middle.
