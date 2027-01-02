# Server addresses: how the game finds our lobby server

Some internet providers and routers put a security filter in front of the player (Xfinity Advanced Security, and by report Spectrum). The filter answers for `freedomarrow.app` in our place. A browser can still open the website, but the game gets no lobbies. .NET then reports "Cannot determine the frame size or a corrupted frame was received".

## The addresses

Fixed in `mod/source/runtime-qa/FaSite.cs`, in this order. A file, the server or the environment can't add one.

1. `https://freedomarrow.app` (Worker fa-site)
2. `https://fa-mirror.freedomarrow.workers.dev` (Worker fa-mirror, source in `tools/distribution/fa-mirror` on the launcher branch)
3. Empty. A third address waits for a decision. An empty place costs no time and writes no line.

Both end at the same server by the same line. They help against a filter on a name, not when our server or its line is down. The name of the machine behind them never goes into a file for players.

A bare IP number is not wanted there: nothing for players shows one (Osama, 1 January 2027), and .NET under Wine refuses its certificate.

A third address must pass `/hubs/*`, `/logs/upload`, `/replays/upload` and `/manifest/live.json`.

## What the game does (`FaRoute.cs`)

- Each game start tries the main address first. When it fails, the next one follows at once. ArrowQueue's waits (2, 5, 10, 30, 60 s) come only after all of them failed.
- The address that works stays until the game closes. ArrowQueue renews its connection on purpose after every 6,000 bytes; that isn't a failure.
- An address counts as good only when the server has accepted the player's hello over it. If the line breaks before that, the next try starts at the next address. A refusal by the server itself (the account is in use on another PC) changes nothing.
- After 3 s without an answer, the same address is also tried over IPv4. This helps on a line with broken IPv6. Neither try ends the other, so a slow IPv6 line that works keeps its 10 s.
- Our own requests (the general, uploads, the version notice) go .NET's own way, call for call, as long as IPv4 has not won the lobby connection. Once it has won, the IPv4 addresses come first and the others after them, each only when the one before gets no socket. No race and no order of ours before that: each one we tried failed a line that .NET alone had brought through.
- The certificate is always checked. A filter's own certificate is a failure like any other.
- Statistics, the player list, the general, log and replay uploads and the version notice use the same address. An upload that fails is skipped with a log line.
- `FREEDOM_ARROW_MIRROR=1` from the launcher means: start at the second address.

## Log lines

`FREEDOM_ARROW_SITE: <address>, left <address> because <error>` at each change, and `no address answers: ...` when all failed. ArrowQueue's own line right after a change (`Queue server: connected to ...`) still names the address it started with; the `FREEDOM_ARROW_SITE` line is the true one.

## Test

The lab uses the shipped ArrowQueue DLL on .NET 6 with faked filters. Cases T1 to T17 are the faults TARS found (#916, #919, #922, #924) and their neighbours. Every case runs .NET's own client beside ours, and a line "WRONG: OURS IS WORSE" is a fault. Its third address is a bare IP number with a certificate for that number. Scripts: `tools/server-route-tests` (Linux only, needs user namespaces and tc).
