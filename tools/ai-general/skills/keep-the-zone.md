---
each: group
rank: 4
when: g.in_wave == 0 and g.points >= 150 and gathers and 60 <= (g.seconds_on_zone or 0) <= 300 and t > 180 and z.owner != 'ours'
say: {g.group} is on its way to {z.zone} since {g.seconds_on_zone} s and has not attacked yet: it keeps {z.zone}
---
A GROUP KEEPS ITS ZONE UNTIL IT HAS ATTACKED. A new zone costs a group about two minutes on the road, and its squads on foot stay behind in houses, so its tanks arrive alone. In one battle 7 of 18 new zones went to groups
that had not attacked yet, most after 100 to 160 seconds, while they were still driving: one group got five zones in 15 minutes and never brought its strength to one of them. While a group's state says "gathers ..." and it
has had its zone for less than five minutes, it is on the road or waits for its whole strength: leave it there. An empty or weak zone elsewhere is no reason to turn it round: buy for that zone, or send a group that has just
taken its zone or was beaten at it. Give a group another zone only when its zone is ours and quiet, when it was beaten there, or when the known enemy there is more than it and its partners can bring.
