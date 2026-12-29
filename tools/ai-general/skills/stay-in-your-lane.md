---
each: group
rank: 0
when: asked and t >= 300 and ahead and (g.units.get('Armor') or g.units.get('Ifv'))
say: {g.group} is asked where it goes next and stands in lane {g.lane}. Forward in its lane is {ahead.zone} ({ahead.owner}, {ahead.known_enemy} known there), behind it {behind}. PUSH FIRST: it takes {ahead.zone} when it, with what joins it there, has 1.5 times what is known; if not, it holds in front of {ahead.zone}, keeps the enemy there busy, and its bot buys into it. It falls back to {behind} only when it is beaten. A zone of another lane only as the last resort (a zone of ours beside it is being lost and nothing bought gets there in time), and then the plan says so
---
STAY IN YOUR LANE, from 5 minutes on. Every zone in the state has a "lane" and its "lane_order" in it (1 is the zone nearest to our spawn), and every group has the "lane" it stands in. A lane is the row of zones that lie behind each other
on the way from our spawn to the enemy's. A group fights ALONG its lane, and forward comes first: it pushes to the next zone of its lane as soon as it has 1.5 times what is known there, holds in front of it and keeps the pressure up while it has not, and falls back to the zone of its lane behind it only when it is beaten. Staying in the lane is no reason to stand still. It is not sent across the front to a zone of another lane. In 105
earlier battles a group that was sent across drove 2 km and fought nowhere on the way, its tanks were hit in the side or rear about twice as often as tanks that drove forward, and the zone it came from stood open. In the one battle
played under this order we destroyed 76 points for every 100 lost before it and 103 after it, and went from 24:24 zone points to 32:10.
Strength moves to another lane by BUYING, not by driving: new units are bought for the group that stands in that lane ("group" in the buy line) and come up from our spawn behind our own zones.
This stands above MAIN EFFORT where the two differ. The second group of a main effort is one that already stands in that lane or in the lane right beside it, never one from further away, and it goes over once and then belongs to that
lane: it is not sent back and forth. When no such group is there, the first group holds in front of the zone and the bots buy into it until it has 1.5 times what is known. Two groups side by side that each push their own lane also
press the enemy in two places, and neither shows its side.
Sideways is the LAST RESORT, not forbidden. It is right only when a zone of ours in the lane beside the group is being lost or was just lost, nothing bought can be there in time, and the group's own zone keeps a guard or another group.
Then ONE group goes, behind our own zones and not along the front, and the plan says it in a word ("9A crosses to India: last resort"). Afterwards it stays in its new lane. A lane without a group of ours is not a reason to send one
across: a zone of ours there gets a bought guard, and what is bought for that lane makes its group.
