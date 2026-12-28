---
each: zone
rank: 8
when: t >= 300 and z.owner != 'ours' and z.place != 'our side' and gathering and not going_in and not 0 <= (-1 if z.looked_seconds_ago is None else z.looked_seconds_ago) <= 30
say: {gathering.group} gathers for {z.zone}, last looked at {z.looked_seconds_ago} s ago (-1 = never): what is known there is old. Ask for a recon vehicle when no scout is near it, and the next group that needs a zone takes one that is looked at now
---
LOOK FIRST. An attack on a zone that one of ours has looked at in the last 30 seconds loses half as much as an attack on a zone nobody looked at: 7 against 15 of every 100 points of the wave each minute, in 20 earlier battles, for big
waves as for small ones. A zone with looked_seconds_ago over 30, or -1, is unknown: neither empty nor held, and known_enemy 0 there does not make it the weakest zone. So when a group needs a new zone, choose among the zones that
are looked at now; a zone nobody has looked at gets a group only in the opening race or when no other zone is open. Never wait for a look and never delay an order for it: another zone, not a later start, and a group that is on
its way keeps its zone. The scouts drive ahead of the groups by themselves; ask for a recon vehicle or recon helicopter when "support" shows no Recon. Into unknown ground a group goes whole (in_wave near its points), not in
pieces, most of all into forest, where groups were ambushed; react to what is then seen.
