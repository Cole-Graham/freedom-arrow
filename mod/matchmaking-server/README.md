# FAQueue — Freedom Arrow matchmaking hub

A small ASP.NET Core 8 SignalR hub that speaks the protocol of ArrowQueue 0.10.31 (ActualArrow's matchmaking mod, shipped unchanged in 0.6). It keeps the online list, the lobby directory and groups, and passes the host's native lobby invite to the players who join. It does not touch game data. Match statistics that ArrowQueue posts are kept in `match-stats.jsonl` beside the app.

Now (7 November 2026, Osama): runs on Sam's deck as the user service `faqueue` on 127.0.0.1:8651, published through Tailscale Funnel at `https://cyberdeck.tailf7ad82.ts.net/hubs/game`. Move it to a proper server when friends of friends play; then change the address in `source/runtime-qa/ThirdPartyGuard.cs`.

Players are not verified: anyone with the mod and the address can sign in with any Steam id.

## Run

```
dotnet publish hub -c Release -o app
FAQUEUE_URL=http://127.0.0.1:8651 dotnet app/FAQueue.dll
```

## Test (two fake ArrowQueue players)

```
dotnet run --project protocol-test -c Release -- ws://127.0.0.1:8651/hubs/game
```

Expect `ALL PASS` (21 checks).

## DeepSeek lobbies (24 Dec 2026, Osama)

`hub/DeepSeek.cs`, one call: `DeepSeekSync`. Every player in a DeepSeek lobby sends it once a second. The hub puts searching parties together until a team is full and gives the start time. What the player sees: `docs/engine/menus.md`.

Test: start a private hub (`FAQUEUE_URL=http://127.0.0.1:8653 FAQUEUE_PREFIX=/hubs/test/hubs`), then `python ranked-test/ds1.py`. Expect `ALL OK` (18 checks). `ds2.py`: team sizes 1 to 4 and LAUNCH, and older games beside them.

## Join an open DeepSeek lobby (31 Dec 2026, Lateralus)

`hub/DeepSeek.cs`: `DeepSeekOpen()` counts the public lobbies with a free slot, `DeepSeekJoin({at, list | with})` reserves a slot and returns the host's invite. Details: `docs/engine/menus.md`. Test: `python ranked-test/dj1.py`, expect `ALL OK` (26 checks; on a hub that was just started).

## Invite to a lobby (31 Dec 2026, Lateralus)

`hub/LobbyInvites.cs`, one call: `InviteToLobby(steamId, {kind, scenario, invite})`. The hub sends `LobbyInvite` to that player. Details: `docs/engine/menus.md`. Test on a private hub as above: `python ranked-test/li1.py`, expect `ALL OK` (9 checks).

## Versions in a lobby (1 Jan 2027, Lateralus)

`LobbyVersions(steamIds)`: `{steamId: {version, build}}` of those who are online here, 16 at most; version is empty without Freedom Arrow. Small on purpose: ArrowQueue reconnects after 6,000 received bytes. Details: `docs/engine/menus.md`. Test: `python ranked-test/lv1.py`, expect `ALL OK` (5 checks, 20 s).

## Numbers per kind of game (31 Dec 2026, Lateralus)

`hub/Modes.cs`: `ReportMode(kind, lobbyId)` from every client, `ModeStatus()` for the Mod server card. Test: `python ranked-test/ms1.py`, expect `ALL OK` (11 checks; on a hub that was just started).

## Private lobbies (31 Dec 2026, Lateralus)

`PrivateLobby({lobby, hidden, closed})` from the host, `PrivateLobby({lobby})` from the guests. Details: `docs/engine/menus.md`. Test: `python ranked-test/pl1.py`, expect `ALL OK` (8 checks, 45 s).

## Numbers of the DeepSeek general before the map loads (28 Dec 2026, Lateralus)

`GET <prefix>/ai/numbers` passes on `GET /numbers` of the AI server (`FAQUEUE_AI`, `tools/ai-general/bridge.py`): `{"tune": {"start_factor": 1.5, "income_factor": 1.5}}`, only the names that are set in its `tune.json`. The host's DeepSeek lobby asks every 30 s (`StartNumbers.cs`). No route, no answer or no number: the game uses 1.5 for both.

## Undo on the deck

```
systemctl --user disable --now faqueue && rm ~/.config/systemd/user/faqueue.service && systemctl --user daemon-reload
sudo tailscale funnel --https=443 --set-path /hubs off
```

## Income of the DeepSeek side

`GeneralPaid(match, tick, start, income)`: the host reports at each scoring tick, tick 0 only reads. Details: `docs/engine/destruction-score.md`. Test: `python ranked-test/gp1.py`, expect `ALL OK` (8 checks).

## DLC maps in ranked

`SetDlc(owned)`: each game tells which DLCs its player has; `Ranked.Draw` makes a player with the map's DLC the host. The DLC of each map is in `maps.json`, so the hub needs the `maps.json` of the same build. Details: `docs/engine/menus.md`. Test: `RT_MAPS=<the hub's FAQUEUE_MAPS, a copy> python ranked-test/rt18.py`, expect `ALL OK` (7 checks, about 2 minutes).
