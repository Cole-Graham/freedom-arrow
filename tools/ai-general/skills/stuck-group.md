---
each: group
rank: 3
when: g.in_wave == 0 and g.points >= 150 and gathers and (g.seconds_on_zone or 0) > 90 and t > 200 and z.owner != 'ours' and z.known_enemy < pts
say: {g.group} gathers for {z.zone} since {g.seconds_on_zone} s against {z.known_enemy}: who helps, or who takes the zone instead?
---
HELP A STUCK GROUP. When a group's state stays "gathers ..." for a minute or more in front of a weak defender (or its in_wave stays 0), the same order once more changes nothing: send a second group to the same zone, or give
the zone to another group. Take one that stands on a quiet zone first. One zone stayed open for 157 seconds this way.
