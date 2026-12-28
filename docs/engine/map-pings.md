# Map pings (markers)

What the game does with a player's map ping, and how the FA Commander uses it for bots. Read from GameAssembly (BA 1.5.0, build 27387233) and seen in an
offline match (BA 1.5.0.2). Code: `mod/source/runtime-qa/BotMarks.cs`, rules in `AiMarks.cs`.

- **Types:** `MapMarkerType` 1 Attention, 2 Defense, 3 Attack, 4 Supply.
- **Placing one:** `HUDMapPingMarkerPanel` makes the marker when the button is clicked and keeps it on the cursor (`MapMarkerService.ActivePingMarker`, already
  in `MapPingMarkers`). The click on the ground calls `AssignPingMarkerForPlayer`, `NetworkMapPingMarkerService.SendMarker(marker, true)` and
  `CreateMinimapMarker`.
- **Network message:** marker id (long), owner UID (int), spawn or remove (bool), then position and type. `SendMarker` returns without sending when the owner
  is not the local player. `RemoteMarker` drops the message when the owner is not allied to the local player or is muted, so a host never sees the other
  team's pings.
- **Moving:** a message with a known id only sets the position. There is no new alert, and the icon on the minimap stays where it was.
- **Limits:** `AssignPingMarkerForPlayer` counts per owner: the oldest marker goes when there are too many, and too many in a short time give a time penalty.
- **Time:** a marker lives `MapPingMarkerDuration` seconds of game time. In a pause (deployment) the time stands still. The owner's PC also sends the removal.

## Bots in the deployment phase (Lateralus, 22 Dec 2026)

- Only the host's commander plans, 3 s after the players' screens are up, and only for a team that has players.
- Zones fall into home, middle and enemy side: way from our nearest ground spawn / (that + way from the enemy's nearest spawn), below 0.435, up to 0.565, above.
- The opening is about the middle zones (`AiMarks.cs`): *spread out* (one bot each, an extra bot beside the most valuable home zone) or, with three or more bots, one
  time in three, *push* (two bots on one valuable zone of the enemy's side, the others beside it). Home zones get one unit each on the way.
- With players on the team the bots keep to their share of the middle zones by head count, in one piece; at least one zone stays for the players.
- Each bot of a team with players places one Attack ping on its zone. A bot that changes its mind removes the ping and places a new one. The host is the bot for the one `SendMarker` call. Pings of the other team's bots are sent but not shown on
  the host's PC.
- A player's ping (not Supply) counts for the nearest zone within 800. Bots leave that zone; the others stay. 1.5 s after the last ping they replan.
- A bot that has to leave takes a free zone anywhere on the front line, also outside the bots' share. No free zone: it joins another bot, and both get a deeper zone as their next one (`AiMarks.Deeper`): on the
  enemy's side, not beside his spawn, worth at least as much, near. They go there when the front zone is ours and quiet for 20 s. This is not for groups that an LLM leads.
- In battle the marked zone is a strong preference: until it is taken, a wave was beaten there, or 5 1/2 minutes (8 for two bots with a deeper zone). Pings no longer count then.
- Checks: `dotnet run -- marks zones.json` in `tools/ai-sim` (every map, 2,640 openings, 13,672 player marks, 198 pushes to a deeper zone).
- Not tested yet: the pings in an online lobby, on another player's PC.

## The LLM's orders in battle (Osama, 24 Dec 2026)

- "I want the LLM to use pings to say what it wants to do, so commands are turned into pings". Code: `mod/source/runtime-qa/CommanderOrderPings.cs`. The model is not asked for anything more, so it costs no tokens.
- One ping per group on the zone of its order: Attack for push and attack, Defense for hold, Attention for gather, retreat and shells. It stays while the order stands (`MapPingMarker.TimeLeft` is refilled); a repeated order gives no new ping. At most one new ping a second.
- The text on the ping says what the group does now ("4A gathers for Charlie 385/595"). It replaces the player name on the marker (`_playerName`), on the host's PC only: the network message has no text field. On other PCs of the team the ping carries the bot's name and runs out by itself.
- Only the LLM's own team sees them. Nothing is sent when that team has no other player, so an online replay does not hold them; offline matches are not recorded.
- Not seen in a match yet.

## Document change log

- 2026-12-22 16:15 PST (America/Los_Angeles) — Page created.
- 2026-12-22 17:55 PST (America/Los_Angeles) — Home, middle and enemy-side zones; spread and push openings (Lateralus).
- 2026-12-24 02:23 PST (America/Los_Angeles) — Order pings of the LLM in battle (Osama).
- 2026-12-27 16:30 PST (America/Los_Angeles) — Free zone first, then two bots together and on to a deeper zone (Lateralus).
