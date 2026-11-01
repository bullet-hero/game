# AGENTS.md - Assets/Code/Services/Shared/Statistics

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Statistics (the pure half)

**Full reference: `Docs/Issues/STATISTICS_HISTORY.md`.** A record is filed under a `RunProfile`
(lives, speed, checkpoints, bot) - `BestRun` carries none of those four numbers, the key does.

The store writes through `SaveAtomic` (temp file plus `File.Replace`) on its own token and
deliberately **not** through `FileLoaderService.DebounceSave`, which holds one process-wide
`CancellationTokenSource` and cancels it before writing, reaching the token a different caller is
already writing under. Time enters the model every second, the disk every thirty, plus immediately at
the end of a run, on a screen swap and on `Application.quitting`.

Both statistics and backups outlive the level they belong to, which is why a level is removed through
`Services.Root`'s `LevelDeleteService` with two toggles, both **off** by default: taking the
statistics and taking the backups are second decisions, not consequences. What is left behind is
swept by Settings > Other, whose four buttons are `LevelCacheCleanupService`. An orphan sweep REFUSES
on a scan that found no levels at all, since that is what a folder not yet mounted also looks like.

`Statistics/` holds everything about a run that can be decided without Unity: `RunAccumulator`
(one run, accumulated), `RunSnapshot` (what it amounted to), `RunOutcome`, `StatisticsMath` (the
arithmetic and the merge rules), plus `LevelProgressBadge`/`ILevelProgressSource` for the browser.

- **It is here rather than in the SDK for one reason**: `StatisticsMath.ProfileOf` reads a
  `LevelPlayerInfo`, which belongs to `GamePlayer`. Everything else would have been at home there.
- **It is here rather than in `Services.Game` for a better one**: that assembly's only test project
  is the PlayMode bot corpus, where every case is `5_extreme`. Anything left in the collector is
  effectively untested; anything moved here runs in the ordinary EditMode lane
  (`Tests/RunAccumulatorTests`, `Tests/StatisticsMathTests`).
- **The accumulator owns no clock and no engine call.** Time, frames and the avatar's running
  counters are all handed in, which is what makes the three lifecycle traps it is built around
  reproducible in a test - a rewind that must not lower progress, a death that does not end the run,
  a restart that must not become a clear.
- **`ILevelProgressSource` is how the browser gets progress without looking upwards.** The level
  browser lives in this assembly and the statistics service lives in `Services.Root`, above it; one
  read-only interface implemented up there and handed down inverts that with no asmdef change - the
  same shape `ISearchLimits` already uses for one number. The menu hands it over and the editor does
  not, which is the whole of "the editor lists levels without loading anything about them".
