---
each: match
rank: 1
when: t >= 300 and contested > 1 and even and lo.our_points_going < 0.6 * even and hi.our_points_going > 1.3 * even and lo.known_enemy < 2 * even
say: {hi.zone} gets {hi.our_points_going}, {lo.zone} {lo.our_points_going}, even is {even}: which group or units go from {hi.zone} to {lo.zone}?
---
EVEN INVESTMENT, from 5 minutes on. In the opening spread the groups over the middle zones once, then stay with it: moving to a zone and arriving there is worth more than an even share. After 5 minutes every contested zone gets about
the same points. Zones with "contested" show in "our_points_going" what your groups bring there; "even_share" is what each of them should have. Keep every contested
zone between 0.7 and 1.4 times that. In earlier battles one zone had 2,900 points and its neighbour 0: one mass beats a defender it was stronger than anyway, while the enemy takes the rest.
How to even it out, in this order: buy for the weakest zone (name its group in the buy line); move units with a new "units" count from a group on the richest zone to another group of the same bot that goes to the weakest;
send a whole group that has just won its zone. Do not swap zones and do not turn a group round that is in a fight. A zone where even two shares are not enough against known_enemy: leave it out for now, say so in the plan,
and spread its share over the others; come back when they are ours.
