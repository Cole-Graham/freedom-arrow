---
each: group
rank: 3
when: g.in_wave == 0 and g.points >= 150 and gathers and (g.seconds_on_zone or 0) > 300 and t > 200 and z.owner != 'ours' and z.known_enemy < pts and not (z.known_enemy >= 250 and pts >= 5 * z.known_enemy)
say: {g.group} gathers for {z.zone} since {g.seconds_on_zone} s against {z.known_enemy}: which second group goes to {z.zone} too? {g.group} itself stays on it
---
HELP A STUCK GROUP. A group needs about two minutes on the road to a new zone and up to two more to gather its strength: until then "gathers ..." is normal and it is not stuck. When its state still says "gathers ..."
after five minutes in front of a weak defender, the same order once more changes nothing: send a second group to the same zone. Take one that stands on a quiet zone first. Do not send the stuck group to another zone: there
the same wait starts again. One zone stayed open for 157 seconds this way.
