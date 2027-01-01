# Destruction score in FA conquest

Code: `mod/source/conquest/Scoring.cs` (Ledger, host-tested in `mod/economy-tests`), `DestructionScore.cs` (game inputs), `ScoreStack.cs` (score box),
`MatchRecord.cs` (replays). Decided by Lateralus, 11 Dec 2026. Tested offline (Local Skirmish, Airbase, 5v5 AI) on 11 Dec; not yet tested online.

## Summary
- In the last 10 minutes, each 30 s scoring tick gives the team with the trade lead some extra points: average conquest score x (trade lead / average team income) x 0.10 (`DestructionRate`; 0.07 up to 1.0.0-dev.10, Lateralus 28 Dec 2026).
- Trade lead = enemy value lost - own value lost, over the whole match. Team income = the average of what the two teams were paid: start points + 200/min x combat minutes for each player and bot, with the team-size bonus, "Bot income" and DeepSeek's 1.5x.
- Full weight from the first tick at 10:00 left to the end. (The 20/40/60/80 % ramp was removed on 11 Dec 2026, Lateralus: "I don't think the ramp is necessary".)
- Kept in tenths. Shown and counted rounded half up. Total = conquest + rounded destruction; it counts toward 300 and the time-out margin.

## Tick order (every PC, one step)
1. Conquest tick. 2. Destruction tick (from the new conquest scores). 3. One score-limit check on the totals.
- Both teams at 300+ in one step: higher total wins; equal totals: higher conquest wins; still equal: no winner yet.

## Who ends the match online (read from code, 11 Dec 2026)
- `ModeControls.QueueScoreLimitEnding` runs on every PC that saw the whole match (a PC that joined late skips it). At 300, or 5 s before time-up, each one calls `NetworkRoomService.SendEndGame(winner)`, but that method returns at once on every PC that is not the scenario host (`NetworkScenarioStorage.IsScenarioSlave`, 0x6cf880, read 1 Jan 2027). Only the host's score decides the result; the others can at most show a slightly different number. The server keeps one result (memory `online-time-up-winner`: online 300 endings have always shown the right winner).
- Every PC still computes the same totals, so that the shown score is right and another PC can take over as host. Losses come from the server's per-player `ShortStatistic` (`LossesScore`), which reaches each PC at a slightly different moment. Each tick therefore uses the losses read at the previous tick (30 s old), and income uses a formula, not the per-PC money.
- Each PC logs `destruction_tick` (lead, income, award) so two players' logs can be compared after a match.

## Replays
- The live PC writes every window tick's award (tenths) into the match record; a replay with the record replays those awards. Without one it computes from the replay's own statistics.

## Score box
- Left = local team. Flag row (conquest, next tick in light team colour), skull row (destruction, next tick in white, 1 decimal), sum line, the native centre box (total) moved down two rows with the zone dots.
- Bar: team colour = conquest, solid gold = destruction; label "/300".

## Trade lead strip (C3)
- Lateralus 18 Dec 2026 picked C3: "it makes it clear is specifically about the destruction tick"; "keep the tiers, and use grey strip before round 3".
- A strip outside the skull row of the team ahead on traded value: the value lead ("+850", "+7.3k") and 3 chevron slots pointing outward, toward that team.
- Chevrons lit by the next tick's points, computed as if the window were open (`Ledger.TradeForecast`, same input as the tick: the previous tick's losses): 1 under +0.5, 2 from +0.5 to +1.5, 3 over +1.5 (`Ledger.TradeTier`).
- Grey before the destruction window (Rounds 1-2: it shows the lead, which does not score yet); team colour from 10:00 left. No lead or match over: no strip. A replay with a match record shows the chevrons only.
- Log: `trade_strip_first` once per score box.

## Score box layout (20 Dec 2026)
- Lateralus, thread Lateralus UI: proposal A (72 units per half, was 60), pending amounts light green (0.49, 0.95, 0.6) and one size bigger (0.52 x row height, was 0.46), "/300" bars as tall as the rows, one spacing between all bars and centre rectangles.
- Native layout (HUD Canvas prefab `War Goals`, 7 Nov export): Time 122 x 26, Phase 122 x 28 at y -28, Victory points 122 x 38 at y -60 (two 60-wide halves 2 apart, layout group); team portraits and goals bars 282 wide at x +-204; a goals bar holds a 230-wide progress bar and a 50-wide score box, both 16 high.
- `ScoreStack.WidenCentre`: every direct child of the panel that is centred on the score box and as wide as it gets 24 wider; every child wholly left or right of it moves 12 outward. Found by position, not by name.
- One spacing = the native gap between the two halves (2 units): between the halves, between the rows, between the skull row and the totals, between the round label and the flag row, between the "/300" box and the score box, between the "/300" box and its progress bar, and between the trade strip and the skull row.
- `ScoreStack.FitBar`: a conquest bar is as tall as a row (0.49 x box height, about 18.6), top on the flag row's top. The trade strip and the round banner keep their native-width sizes.
- All native pieces are put back by `RemoveStack` (`stackUndo`). Log: `score_stack_layout` lists `shaped` (what was widened, moved and fitted).

## Next tick under the totals (Lateralus, 28 December 2026)
**Under each total stands what the team gets at the next tick: conquest + destruction, in the light green of the rows.**
- `+6` when only conquest scores, `+7.3` (one decimal) when destruction is part of it. Empty when the team gets nothing. `Settings.TotalTickLabel`.
- The totals show whole points, so a `+1.3` can raise a total by 1 or 2: the tenths are kept (`Ledger.RoundTenths`).
- The numbers are those of the two rows (`Ledger.Forecast`, `PendingDestruction`). No hook, no change to the scoring. The native total moves up 14.5 % of the box height and is put back by `RemoveStack`.
- The tooltip on the total shows the next points in brackets behind each part. Not seen in a game.

## Round 3
- The phase bar reads "ROUND 3: DESTRUCTION" for the destruction window; a strip announces "ROUND 3: DESTRUCTION + CONQUEST" for 8 s when it starts. Round texts (Lateralus 12 Dec): bar / banner = "ROUND 1: FIRST CONTACT" / same, "ROUND 2: CONQUEST" / same, "ROUND 3: DESTRUCTION" / "ROUND 3: DESTRUCTION + CONQUEST" (`Settings.RoundBar`, `Settings.RoundAnnouncement` in Scoring.cs). Round texts are a HUD strip under the zone dots (game font, dark band fading at both ends); the deployment countdown keeps the old banner.

## Offline test, 11 Dec 2026 (Airbase_Skirmish, 30 min match, 9 AI)
- 21 destruction ticks from 20:00. First tick (with the old 20 % ramp): lead 7,340, income 5 x (1,500 + 200 x 20) = 27,500, average score 83 -> 0.31 -> 3 tenths (matches the formula by hand). Second: 6 tenths.
- (Rate 0.07.) Time-up: Bravo 248 conquest + 37.7 destruction (rounded 38) = 286; result Bravo.
- Layout found the native "Victory points" box and "Zones" and moved them 42 px; the first DLL's pale rows and all-gold bar were fixed in the second and third.

## Score box tooltips (27 Dec 2026)

Lateralus, thread Lateralus UI: "We need more tooltips on the UI elements for our new conquest/destruction design", then "I want B" (the rule + live numbers) and "the destruction trade lead tooltip should show the full math". Preview: work/hud-tooltips-1227 (BA Codex work).

**Short answer:** each part of the score box has a short tooltip (at most three lines), in English or Chinese. Only the trade lead strip shows math: the destruction formula, one step on each line.

- **Shorter since 28 Dec 2026** (Lateralus: "show too much math and the linebreaks are bad. I only wanted the math breakdown for the destruction tooltip"). The game breaks a line after about 31 letters, so a line has at most 30 (a Chinese sign counts 2); the host tests stop on a longer one, and on math outside the trade lead.

- **Parts:** clock, round bar, flag rows, skull rows, trade lead strip, total, /300 bars, zone dots (12 plates; the strip only on the side that is ahead).
- **Texts:** `ScoreTips.cs`, without Unity. `cd mod/economy-tests && dotnet run -- tips` prints them all (rounds 1 to 3, Bravo's view, observer, Chinese, replay record). An observer or replay viewer reads "Blue team" and "Red team".
- **Trade lead math:** the numbers of `Ledger.TradeForecast`: what each team lost (read at the previous tick), the average conquest score after the next tick, the team income: `lead / income x average x rate`. A replay with a match record has only the recorded points.
- **On the HUD:** `ScoreTipsUi.cs`. A transparent plate with the game's own tooltip (a copy of the native "Zones (tooltip)" object) lies over each part, so the game's texts for the vanilla rules do not show there. The native zones tooltip stays at the dots' old place, so it is off while the score box is up; `RemoveTips` puts it back.
- **Live:** places and texts once a match second. The game writes a tooltip only when it opens, so the open one (`TooltipService._hoverOwner`) is rewritten too.
- **Mouse:** a plate catches the mouse, so a map click through the rows, the strip or the dots does not work any more. The +N zone values on the map have no tooltip for that reason.
- **Logs:** `score_tips_made` (places and titles), `score_tips_live`, `FREEDOM_ARROW_SCORE_TIPS` at the first error; then the tooltips are off for the session and the score box stays.
- **Basis:** texts checked by the host tests; the tooltips were seen in a match on 28 Dec 2026 (Lateralus's screenshots), the shorter texts not yet.

## Bot income and the average team income (Lateralus, 28 December 2026)
**Player vs. AI lobbies have a "Bot income" slider in the left column of the lobby: 100 to 200 %, step 25. It sets the flat income and the starting points, and counts for every bot on both teams and for no player. The score divides a trade lead by the real average income of the two teams.**
- The slider is an option of the "vs AI" maps (`make_scenario.py bot_income`), in place of the game's Income slider, which our flat income overrides. The game sends it to every PC and keeps it in the match. `BotIncome.cs` reads it by its name.
- Starting points grow by the same percent (`UnevenStart.cs ApplyBotStart`; 1,500 to 3,000 at 200 %). K/D income stays. When a teammate leaves, his share is a share of the normal income, so a bot's extra part does not grow.
- Example, 3 players against 3 bots at 200 %, 25 minutes of combat: average income 29,250, not 19,500. A lead of 7,500 at an average conquest score of 100 pays 2.6 a tick, not 3.8.
- "vs AI DeepSeek" maps ("vs AI ChatGPT" until 1.0.0-dev.11): the score counts 1.5 x starting points and income for the general's side. Since 31 Dec 2026 it uses what that side was really paid (next section).
- Rule: `TeamIncomeRule.cs`, tested in `mod/economy-tests`. Log: `FREEDOM_ARROW_BOT_INCOME`, `FREEDOM_ARROW_BOT_START`, `destruction_inputs` (teams, botIncome). Not seen in a match yet.

## DeepSeek's real income in the score (Lateralus, 31 December 2026)
**The server moves the income of DeepSeek's side during the match (1.1 to 2.0). The destruction score now divides by what that side was really paid, not by a fixed 1.5.**
- Why: in 31 logged matches that reached round 3 the real average was 1.18 to 1.92. With the fixed 1.5 a payout was up to 15 % too large or 11 % too small (calculated from the logs).
- Only the host's PC knows the factor, and every PC must compute the same score. So the host reports the average since the battle start, and the starting factor, at each scoring tick to our server (hub `GeneralPaid`). The first player who reports owns the match; a report never changes.
- Every PC reads the reports every 10 s and takes the newest one that is at least one tick (30 s) old. No report (an old hub, no connection): 1.5, as before. A PC that cannot reach the hub while the others can would count slightly differently.
- Starting points: a smaller side of bots now gets start x factor x team-size bonus, as its income does. Before, the two were added: 1 DeepSeek bot against 3 players got 5,250, now 6,750. Equal teams: no change. The same holds for "Bot income".
- Code: `PaidIncome.cs`, `TeamIncomeRule.cs` (`PaidFactor`, `Pick`), `UnevenStart.cs`; hub `Program.cs GeneralPaid`. Tests: `mod/economy-tests`, `ranked-test/gp1.py`. Log: `FREEDOM_ARROW_PAID_INCOME`. Not built into a package, not seen in a match.

## Document change log
- 2026-12-11 18:1x PST (America/Los_Angeles) — New page: destruction score rule, tick order, online ending, replays, score box.
- 2026-12-11 19:5x PST (America/Los_Angeles) — Added Round 3 and the offline test results.
- 2026-12-18 13:1x PST (America/Los_Angeles) — Added the C3 trade lead strip.
- 2026-12-20 14:0x PST (America/Los_Angeles) — Added the wider score box layout (proposal A), green pending amounts and the single spacing.
- 2026-12-27 16:46 PST (America/Los_Angeles) — Added the score box tooltips.
- 2026-12-28 15:53 PST (America/Los_Angeles) — Added the next tick under the totals (Lateralus).
- 2026-12-28 19:43 PST (America/Los_Angeles) — Shorter score box tooltips, math only in the trade lead (Lateralus).
- 2026-12-28 19:48 PST (America/Los_Angeles) — Destruction rate 0.07 -> 0.15 (Lateralus).
- 2026-12-28 20:16 PST (America/Los_Angeles) — Destruction rate 0.10 instead of 0.15 (Lateralus).
- 2026-12-28 21:19 PST (America/Los_Angeles) — Bot income and the real average team income.
- 2026-12-28 22:3x PST (America/Los_Angeles) — Bot income sets the starting points too; the slider is in the lobby itself (Lateralus).
- 2026-12-31 18:5x PST (America/Los_Angeles) — DeepSeek's real income in the score; starting points of a smaller bot side multiplied (Lateralus).
- 2027-01-01 12:58 PST (America/Los_Angeles) — Corrected: only the host's score decides the result of an online match.
