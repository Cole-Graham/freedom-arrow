---
each: match
rank: 7
when: mass.known_enemy >= 400 and guns and not mass_shelled
say: {mass.known_enemy} at {mass.zone} and no shells ordered there
---
BIG GUNS AGAINST MASSES. Enemies packed together (about 300 points or more at one place, enemy_units of a zone) are the best target for artillery, a bomber or an attack helicopter, better than sending in more
tanks. The bots buy one by themselves when they see such a mass; order shells with "fires" on the zone where it stands, and attack right behind them. The same for one very dear target: a long-range SAM or a heavy
tank that stands still. A plane flies one run and goes home, or home at once when there is no target. It is sold for its full price, but the points come back bit by bit over 1 to 5 minutes: soonest when it
fired nothing and used little fuel. refund_coming of a bot is what is still on its way (refund_per_minute, when given, how fast); it goes into the plane fund. A plane that is shot down brings nothing back. So ask for a bomber only for enemies packed at one place with no AA beside them, never "to have one up". The same for attack helicopters.
