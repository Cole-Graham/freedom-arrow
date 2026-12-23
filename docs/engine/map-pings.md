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
- In battle the marked zone is a strong preference: until it is taken, a wave was beaten there, or 5 1/2 minutes. Pings no longer count then.
- Checks: `dotnet run -- marks zones.json` in `tools/ai-sim` (every map, 2,640 openings).
- Not tested yet: the pings in an online lobby, on another player's PC.

## Document change log

- 2026-12-22 16:15 PST (America/Los_Angeles) — Page created.
- 2026-12-22 17:55 PST (America/Los_Angeles) — Home, middle and enemy-side zones; spread and push openings (Lateralus).
