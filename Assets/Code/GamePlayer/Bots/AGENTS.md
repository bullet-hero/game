# AGENTS.md - `Assets/Code/GamePlayer/Bots`

Read `Assets/Code/GamePlayer/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

## Folder index

- `Reflex/` - the lookahead, its five jobs, its tunables and the pure math they share.
- `Warm/` - the whole-level route bake: `WarmBake`'s five sliced phases, `PropagateWarmLayerJob`, its
  tunables and its own math.

Nothing in the simulation core references either. **The two share the clearance field verbatim** -
`Warm` schedules `RasterizeClearanceGridJob` and reads `ReflexMath` rather than restating any of it;
two bots planning against two subtly different fields is how one ends up wrong unreproducibly.

## Invariants and traps

- **A passenger, not a pipeline stage.** `LevelPlayer.Simulate` gains no line for a bot: the editor
  simulates while paused. The host (`Services.Root`'s `ReflexBotDriver`) owns and ticks
  `ReflexLookahead`. `REFLEX_BOT.md` §1.
- **A ring of GRIDS, not of frame states**; one scratch `LevelFrameState`, sized through
  `EnsureCapacity(FrameCapacities)` like everything else here. `REFLEX_BOT.md` §2.
- **Two `LevelFrameStateBuilder`s over one `LevelState` are sound only because they never overlap** -
  NOT because the index is read-only (`NativeIntervalIndex.Query` sorts in place; `BuildIdsJob`
  holds `Frame2Id`/`Audio2Id` with write access). First place to look if bot frames disagree with
  live ones. `REFLEX_BOT.md` §6.
- **The jobs are gated on `BH_USE_BURST` like every other job.** Exempting them was rejected;
  `RasterizeClearanceGridJob` costs **22 ms managed against 0.6 ms compiled**, so a budget argued
  from the debugging configuration is worthless. `REFLEX_BOT.md` §5.
- **Wall-clock milliseconds cannot judge a rasterizer change** (an unfocused Unity is throttled);
  `RasterizeClearanceGridJob.Work` is the deterministic instrument. `REFLEX_BOT.md` §5.
- **Memory is taken lazily and never given back** - `Invalidate()` marks the ring stale, it refills
  at `MaxBuildsPerTick` per tick, `Dispose()` is the only release. `REFLEX_BOT.md` §2.
- **`BuildGeometry` takes `withPlayer`, and a whole-level bake must pass it.** Skipping
  `BuildPlayerJob` is right for the reflex bot (it reads the LIVE frame) and silently wrong for the
  bake: `LevelFrameState` CONSTRUCTS `FramePlayerData` as `PlayerFrameData.Default`, so every
  `WarmSlot` reads as always visible, always steering, always size 1. `WARM_BOT.md` §3, "Sweep".
- **A slot's grid is a SWEPT minimum, not a snapshot** - `RasterizeClearanceGridJob` writes an atomic
  minimum, so `WarmBotSettings.SweepSubSamples` frames rasterized into one `SlotBase` without clearing
  give the lowest clearance any had; every sub-sample in the SLOT'S OWN camera.
  `WARM_BOT.md` §3, "Sweep".
- **A PLANNING SLOT MUST BE LONG ENOUGH TO CROSS A GRID CELL**, or the plan is a route of identical
  waypoints and the bot stands still (weathergirl's camera is 107 across: cells of 1.67 against 0.33
  per two-frame slot). The stride is RESOLVED (`WarmMath.StrideForCell`, fed by `WarmBake`'s
  calibration phase), never authored; `WarmBotSettings.PreferredStride` is a floor.
  `WARM_BOT.md` §3, "Calibrate".

## Docs

- `Docs/Bots/README.md` - what is true of every bot: kinds, gates, drivers, the corpus.
- `Docs/Bots/REFLEX_BOT.md` - the reflex bot's tick, shipped tuning, measured negatives, corpus.
- `Docs/Bots/WARM_BOT.md` - the warm bake's phases, playback, configuration and limits.
