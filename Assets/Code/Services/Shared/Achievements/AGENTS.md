# AGENTS.md - `Assets/Code/Services/Shared/Achievements`

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the layer map and conventions. This file
is folder-local. The subsystem in full - decisions, the fair-run rule, when it evaluates, platforms,
the store kit - is `Docs/Architecture/ACHIEVEMENTS.md`.

## Invariants

- **A shipped `AchievementDefinition.Id` is never renamed or removed.** It is the Steam API name, the
  key Play maps from, and what players' `stats/achievements.json` holds. Thresholds, points and new
  entries are ordinary changes, never a generation bump.
- **An achievement is derived, never stored.** Nothing here may treat the record as the authority on
  WHETHER something is unlocked - only on WHEN. The evaluator never removes an unlock; only
  `AchievementReconcile` (the platform's record) drops one.
- **A new metric needs a member, a case in `AchievementMetrics.Evaluate` and a test.** The switch has no
  default branch on purpose: an unhandled member throws, and `AchievementCatalogTests` catches it.
- **A metric reads `LevelFacts`, never a `LevelStatistics`.** The launch scan reads every file in
  `stats/` and must not pin them; a metric needing a new per-level fact adds it to `LevelFacts.From`.
- **The fairness rule lives in `LevelFacts` alone** (`IsFair`, `IsFairZen`) - a second copy in a
  metric would drift from the public page that states it.
- **A metric needing a counter the statistics do not have yet is a `GameStatistics` bump** (Rule 11),
  outside this folder.

## Traps

- **`AchievementCatalog.cs` is skipped by both localization key scans.** Ids such as `editor_hours_10`
  or `level_marathon` look like keys to them. A real key literal never goes in that file; keys are
  derived by `AchievementKeys`.
- **A threshold of zero never unlocks** (`AchievementEvaluator.IsMet`) - it marks a value not set yet,
  and `AchievementCatalogTests.EveryThreshold_IsSet` fails on it.
- **A `GooglePlayId` is all Play needs per entry**; the project id lives in `GooglePlay.androidlib`'s
  `games-ids.xml`, and an empty one keeps Play Games out of the build.
- **No ASCII comma in an achievement's name or description**, in any language: Play's import has no
  quoting and drops it.
- **`AchievementIconSet` is filled by `Tools/Achievements/Fill Icon Set`**, never by hand; a new entry
  needs its line in `Helpers/Achievements/icons.py`, a rerun, and Fill Icon Set, or
  `AchievementIconSetTests` fails.
