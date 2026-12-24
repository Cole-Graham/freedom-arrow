---
each: zone
rank: 5
when: z.known_enemy >= 300 and z.owner == 'enemy' and pts < 2.5 * z.known_enemy and beaten
say: beaten at {z.zone}, {z.known_enemy} known there, 2.5 times is {need}: hold in front of it or build that up?
---
NO BOTTOMLESS ZONE. When a group was beaten at an enemy zone, or known_enemy there grows again after your attacks and shells, stop feeding it wave after wave. Either hold in front of it with little and use the rest somewhere
better, or first build up 2.5 times what is known there, shell it, and then go in with everything at once. Nothing in between.
