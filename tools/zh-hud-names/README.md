# Chinese HUD names by id (zh-hud-names.csv)

SmallWD, 9 December 2026. `FreedomArrow.Runtime` (`LangNames.cs`) reads
`<Broken Arrow>/UserData/FreedomArrow/zh-hud-names.csv` at start. When the game language is
Chinese, each unit, weapon or ammunition named in the file shows the Chinese name. Other
languages are not changed.

- Columns, found by header name: `real_id` (or `id`), `category` (`unit`, `weapon` or `ammo`;
  empty = `unit`), `hud_Chi_Local` (or `hud_zh`). Optional: `hud`, the English HUDName, used
  only for an id that Freedom Arrow data does not rename (a vanilla unit). Other columns are ignored.
- A row with an empty Chinese name is skipped. To add a unit, add a row with its id and name.
- UTF-8 or GBK (Chinese Excel "CSV") both work.
- The file is not in the package, so it is not checked by the payload check and does not change
  the ArrowQueue build code. A new package install does not need it and does not remove it.
- Log lines: `FREEDOM_ARROW_ZH_NAMES ...` in `MelonLoader/Latest.log` give the count of names
  applied, rows skipped and ids that were not found.

`zh-hud-names.csv` here is SmallWD's sheet `2.csv` (9 Dec, 789 rows, 68 names filled), saved as UTF-8.

## Document change log

- 2026-12-09 04:40 PST (America/Los_Angeles) — Created for SmallWD's id-based Chinese HUD name file.
