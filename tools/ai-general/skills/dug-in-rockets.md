---
each: zone
rank: 6
when: t >= 300 and z.owner != 'ours' and z.known_enemy >= 800 and beaten
say: {z.zone}: {z.known_enemy} known there and a group of ours was just beaten at it. The enemy is dug in, waves alone do not dig him out. Each bot whose deck has rocket artillery puts ONE launcher first on its buy list, before line units, unless it has one alive, and "fires" stays on {z.zone} with "wait": false. The attack does not stop to wait for the rockets, and no group changes its lane for it
---
ROCKETS AGAINST A DUG-IN ENEMY. An enemy who sits in a zone with 800 points or more known there, often heavy tanks and squads in buildings and forest, and who has beaten a wave of ours, is dug in. More waves of the
same kind lose more than they destroy. Rocket artillery (MLRS: Smerch, Uragan, Tornado, Kama, Grad, TOS-1A, HIMARS, M270, PHL and PCL rockets) covers the whole zone at once and breaks squads in the open and in forest. Each bot whose
deck has one buys ONE launcher first, before line units, until two stand in the team; a bot without rockets buys its heaviest gun instead. Order "fires" on that zone with "wait": false and keep it there. The groups that
attack the zone stay in their own lanes and go on pressing; nobody waits for the rockets and no group is brought across the front for it.
