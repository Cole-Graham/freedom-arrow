---
each: zone
rank: 4
when: t >= 300 and z.owner != 'ours' and z.known_enemy > 0 and going_in.points and (going_in.seconds_on_zone or 0) >= 180 and z.known_enemy < 500 and going_in.points >= 2 * z.known_enemy
say: {z.zone}: {z.known_enemy} known is only what was seen lately. {going_in.group} has been there for {going_in.seconds_on_zone} s and has not taken it, so more sit in the houses and trees: reckon with about twice as much, keep shells on it until it is ours
---
HOUSES HIDE HIM. "known_enemy" is what somebody of ours has seen in the last minute or so, and not what is there. Squads in houses and trees are seen only from close by, and a squad that is not seen for a while drops out of the number. Counted over 2,938 attacks there was about twice as much in the
zone as was known. So a low number at a zone that we attack and do not take does not say that it is weak. Reckon with twice the number there, keep the shells on it, and send the attack in behind them. It is no reason to wait and no reason to stay away from a zone.
