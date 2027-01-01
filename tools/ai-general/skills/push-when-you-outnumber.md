---
each: zone
rank: 2
when: t >= 300 and z.owner != 'ours' and z.known_enemy >= 250 and going_in.points and (going_in.seconds_on_zone or 0) >= 360 and going_in.points >= 5 * z.known_enemy and (going_in.units or {}).get('Armor')
say: {going_in.group} has {going_in.points} points against {z.known_enemy} known at {z.zone} and has been on it for {going_in.seconds_on_zone} s. It has more than enough. Buy nothing more for {going_in.group}: it keeps "take" {z.zone} and goes in with what it has, no second group joins it, and its bot's money goes to its other group, or to rocket artillery, guns and AA
---
PUSH WHEN YOU OUTNUMBER HIM. A group with a tank in it that has five times what is known at its zone, or more, and is still in front of it after six minutes does not need more units, it needs to go in. Every unit bought for
it stands behind the ones that are not attacking. Stop buying for that group. It keeps its "take" order on that zone and attacks from the front with everything it has; it is not sent to another zone or another lane, and no second
group is brought to it. Its bot's money goes to the bot's other group when that one faces more than it has, and otherwise to rocket artillery, guns and AA for the team. The buying for it starts again when it has taken the zone
or has fallen under twice what is known there.
