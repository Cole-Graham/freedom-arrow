---
each: group
rank: 2
standing: no
when: t >= 240 and z.owner != 'ours' and not gathers and (g.seconds_on_zone or 0) >= 150 and not g.units.get('Armor') and g.units.get('Inf', 0) + g.units.get('AT', 0) >= 4 and (z.known_enemy >= 150 or z.enemy_inside or beaten) and no_win
say: {no_win}
---
ONE TANK DOES NOT WIN IT. A group of squads before a zone where more is known than the group and one tank together gets no tank for that zone: it goes where it is the stronger one, or in with the group next to it, or the shells work there first, the group goes in when they have brought the enemy down to its own strength and a tank, and the tank goes where it wins now.
