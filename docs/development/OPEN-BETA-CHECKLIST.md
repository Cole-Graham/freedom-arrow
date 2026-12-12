# Open beta checklist (1.0.0)

**What this is:** everything we must develop and test before the open beta. Lateralus started it on 11 Dec 2026. Osama adds his items in the section for him.

**Reminder:** when the first 1.0.0 build (1.0.0-dev.1) goes to the dev launcher, the bot posts this list to Osama and Lateralus. The reminder lives in `data/reminders/on-version.json` on the deck and is sent by `bin/ba-dev-manifest add`.

**How to use it:** tick a box only when the change is in a build and tested. "Where it stands" notes are the state on 11 Dec 2026, not a plan.

Source request: <https://discord.com/channels/1566969627743879208/1566970567868031057/1581140333134094516>

---

## 🛠️ Develop

### 👤 Player profile
- [ ] **Replace the vanilla profile page and profile stats with our own design.**
  - Where it stands: the ranked system already reads per-player totals (kills, losses, matches) from match stats. A mod stats page was found feasible on 22 Nov but was never built.

### 🗺️ Maps and scenarios
- [ ] **One scenario for each game size (1v1, 2v2, 3v3 and 4v4) on every map.**
  - Where it stands (`maps/maps.json`, `codex/development` at `507bce7a`): 18 maps, 20 scenarios. Only Dead Center and Jelgavas Pils have two sizes. **52 scenarios are missing.**
  - Each new scenario needs its entry in `maps/maps.json` (size, ranked pool) and in PvE if that map has PvE.

### 🧰 Armory and decks
- [ ] **Clean up loadout options.** Remove options where there is only one choice and build that choice into the unit.
- [ ] **Find a better way to share units between specs.** When you filter the armory by spec, a unit shared from another spec shows under the other spec's header, which is confusing.

### 🚚 Supply
- [ ] **Bring back the larger IFV-style supply capacity without the teammate-disconnect bug.**
  - Where it stands: the x2 pools (500 / 800 / 1600, start at half) were switched off in 0.9.12-rc.1 (pools back to 250 / 400 / 800, start full) after games froze when a teammate disconnected. That it caused the freeze is not proven; building health x2 was switched off at the same time.

### 🎨 Lobby
- [ ] **Improve the look of the new lobby player cards.** They work better than before but are cluttered and too big.

---

## 🧪 Testing and review

### 🏁 Match results
- [ ] **Check that draws (ties) really work**, in Skirmish and online.
  - Where it stands: online, the FA mod sends no winner when the lead is under 10%. The native goals are set out of reach so the server should then call a draw. A draw has not been confirmed in a match.

### 🏆 Ranked
- [ ] **Go through the ranked system and look for bugs and edge cases we haven't thought of.**
  - Areas to cover: queues (1v1 solo; team 3v3 and 5v5, parties), deck checks, leave cooldowns and deserters, draws, rating changes, season data and leaderboards.

### ⚡ Performance
- [ ] **Fix the CPU performance issues found in the CPU-bottleneck thread.** <https://discord.com/channels/1566969627743879208/1580099046557880361/1580099882826604576>
  - Findings from that thread (9 Dec). Only the first was measured; the others are calculated or untested:
    1. Third-party mods (ArrowQueue, TeamVoice, FlatIncome, HudQuick, FAMusic): about 4–5 fps, worst 1% of frames from 19 to 30 ms (measured 28 Nov).
    2. Larger ground optics (Proposal W) mean more fog-of-war searching, worst in 5v5. Not measured.
    3. The unit-animation DLL runs 8 update loops each frame for every rigged unit. Never FPS-tested.
    4. Hooks on the busiest game code (missiles, shooting, hits, damage, infantry). Hooks added after 28 Nov have not been timed.
    5. Battle logs (`StateLog`, `GroundAaLog`) run for every player.
  - The test proposed there: 5v5 Skirmish on a dev build limited to about 4 CPU cores, with per-hook timing; 5 runs (vanilla, full FA, no third-party mods, no animation DLL, W optics vs vanilla optics).

---

## ➕ Osama's items

_(Osama adds his items here.)_

---

## Document change log

- 2026-12-11 19:05 PST (America/Los_Angeles) — Started the list from Lateralus's request: 6 develop items and 3 test items, grouped, with where each stands on 11 Dec. Added the 1.0.0-dev.1 reminder.
