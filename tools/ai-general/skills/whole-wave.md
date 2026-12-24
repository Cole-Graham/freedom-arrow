---
each: zone
rank: 2
when: t > 180 and z.owner != 'ours' and z.known_enemy >= 150 and gathering and going_in and going_in.points < 1.5 * z.known_enemy
say: {going_in.group} goes in at {z.zone} alone against {z.known_enemy} while {gathering.group} still gathers: hold {going_in.group} until both go together
---
WAIT FOR THE WHOLE WAVE. Before an attack on a zone the enemy holds or is known at, hold until the relief or partner group is gathered too: judge it by its in_wave and state, not by friends_near. A partner that still
gathers or holds does not help. Going in one after the other lost 540 points for 330 at one zone and a whole group at another; whole waves of two groups traded 3 to 1.
NOT in the opening: motorized forces (squads in fast wheeled vehicles) use their speed, are aggressive, take the open middle zones at once and do not wait for tanks and other tracked units to catch up.
