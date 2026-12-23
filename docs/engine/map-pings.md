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
- The front zones are lined up across the front. Bots get a share by head count, in one piece at one end; at least one zone stays for the players.
- Each bot places one Attack ping on its zone. The host is the bot for the one `SendMarker` call. Pings of the other team's bots are sent but not shown on
  the host's PC.
- A player's ping (not Supply) counts for the nearest front zone within 800. Bots leave that zone; the others stay. 1.5 s after the last ping they replan.
- In battle each bot goes to its marked zone first: until it is taken, a wave was beaten there, or 4 minutes. Pings no longer count then.
- Checks: `dotnet run -- marks zones.json` in `tools/ai-sim` (every map, 308 deployments).
- Not tested yet: the pings in an online lobby, on another player's PC.

## Document change log

- 2026-12-22 16:15 PST (America/Los_Angeles) — Page created.
