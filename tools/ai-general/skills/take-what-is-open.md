---
each: match
rank: -1
when: t >= 240 and zp_ours <= zp_his and open_zone.zone
say: we are behind or level, {zp_ours}:{zp_his} zone points, and only the side that is ahead scores. {open_zone.zone} ({open_zone.points} points) is not ours, {open_zone.known_enemy} known there, and no group of ours goes there. {open_zone.taker} leaves {open_zone.leaves} and takes {open_zone.zone} NOW, whole: "take", not "hold" and not a small group
---
TAKE WHAT IS OPEN WHEN YOU ARE BEHIND. The scoreboard pays only the side that holds more zone points, every round for each point of lead. Level zone points stop his scoring and one point ahead starts yours. So when you are behind, the cheapest
zone on the map is worth more than the strongest one: a middle zone of 2 points that he holds with nothing turns 22:24 into 24:22. A group that holds in front of a zone it cannot take wins nothing by standing there. It takes the open zone
instead, with everything that can move, and it goes now, not after it is refilled. This goes before staying in the lane and before holding in front of a zone for the main effort: the zone beside its lane is near enough. A guard of infantry stays where the
rule for guards says so; tanks and IFVs go. Holding in front of a strong zone is right only when no weaker zone is left.
