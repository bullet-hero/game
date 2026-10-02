# CLAUDE.md - Assets/Code/GamePlayer/Bots

Read `Assets/Code/GamePlayer/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Bots/

`Reflex/` (the lookahead, its five jobs, its tunables and the pure math they share)
  and `Warm/` (the whole-level route bake: `WarmBake`'s five sliced phases, `PropagateWarmLayerJob`,
  its tunables and its own math). Nothing in the simulation core references either (see the sections
  below). The two share the clearance field verbatim - `Warm` schedules `RasterizeClearanceGridJob`
  and reads `ReflexMath` rather than restating any of it, because two bots planning against two
  subtly different fields is how one of them ends up wrong in a way nobody can reproduce in the
  other.
  - **`BuildGeometry` takes `withPlayer`, and a whole-level bake must pass it.** The method skips
    `BuildPlayerJob` by default, which is right for the reflex bot - it reads the avatar off the LIVE
    frame, since it plans for the tick it is in - and silently wrong for the warm bake, which plans
    frames it will never live through. The failure is invisible rather than loud: `LevelFrameState`
    CONSTRUCTS `FramePlayerData` as `PlayerFrameData.Default`, so a bake that skips the job does not
    read as missing data; it reads as a level where the avatar is always visible, always steering and
    always size 1. Every `WarmSlot` of every bake carried those defaults until this was found.
  - **A slot's grid is a SWEPT minimum, not a snapshot.** `RasterizeClearanceGridJob` writes an
    atomic minimum, so several frames of one slot rasterized into the same `SlotBase` without
    clearing between them give the lowest clearance any of them had - which is how a plan whose slots
    are several frames long sees a bullet that crosses a cell inside one (`WarmBotSettings
    .SweepSubSamples`). Every sub-sample must use the SLOT'S OWN camera: a grid is addressed in
    exactly one camera, since the plan turns its cells back into world points through it.
  - **A PLANNING SLOT MUST BE LONG ENOUGH TO CROSS A GRID CELL, and getting that wrong froze the bot
    completely.** The warm bot's layer transition may only step to a cell the avatar could reach
    inside one slot; below one cell of walking the only reachable cell is the one it stands in, so
    the plan is correct, produces a route of identical waypoints, and reads on screen as the bot
    standing still rather than as a bug. Cameras here are tens of world units across - weathergirl's
    is 107, so a 64-cell grid has cells of 1.67 while a two-frame slot covers 0.33. The stride is
    therefore RESOLVED from the level's own camera (`WarmMath.StrideForCell`, fed by `WarmBake`'s
    calibration phase), never authored; `WarmBotSettings.PreferredStride` is a floor.

## The reflex bot's lookahead (`Bots/Reflex/`)

`Docs/Bots/README.md` (what is true of every bot) and `Docs/Bots/REFLEX_BOT.md` (this one's shipped
tuning, its measured negatives, its corpus results) are **the record** - none of that is restated
here. What matters inside *this* assembly:

- **It is a passenger, not a stage of the pipeline.** `LevelPlayer.Simulate` has not gained a line
  for it, and that is a requirement rather than tidiness: the editor simulates while paused, so
  anything folded into `Simulate` is paid for on the one screen where the bot is off by default. The
  host - `Services.Root`'s `ReflexBotDriver` - owns a `ReflexLookahead` and ticks it itself.
- **A ring of GRIDS, not of frame states.** A `LevelFrameState` is every per-frame buffer at the
  level's own capacity, so K of them is K times the whole simulation's working set; K clearance grids
  is a few hundred kilobytes. One scratch `LevelFrameState` is unavoidable - a Build has to write
  somewhere - and K is not. That is why `ReflexLookahead` takes `EnsureCapacity(FrameCapacities)`
  like everything else here: its scratch is sized off the same six numbers.
- **Two `LevelFrameStateBuilder`s run over one `LevelState`** (the live one and the lookahead's),
  which is sound because the two never overlap: each `Build` schedules and `Complete()`s its jobs on
  the main thread before returning. It is NOT because the index is read-only - `NativeIntervalIndex.Query`
  calls `Build()` (sorts in place) on the first query after an `Add`, and `BuildIdsJob` holds
  `Frame2Id`/`Audio2Id` with write access for exactly that reason, so a future change that lets the
  two builders' jobs run concurrently trips the job safety system rather than racing silently. If bot
  playback ever produces frames the live simulation disagrees with, that is still the first place to
  look.
- **The jobs are gated on `BH_USE_BURST` like every other job here.** Exempting them was tried and
  rejected: the define is a debugging switch, and a job that ignores it cannot be stepped into. The
  gap is why it keeps coming up - `RasterizeClearanceGridJob` costs **22 ms managed against 0.6 ms
  compiled** on the same tick, so a budget argued from the debugging configuration is worthless.
- **Wall-clock milliseconds cannot judge a change to the rasterizer.** An unfocused Unity is
  throttled, so a per-tick maximum measures the OS scheduler - a change that could only ever skip
  work tripled it while the mean stayed flat. `RasterizeClearanceGridJob.Work` (cells entered,
  closest-point solves, one `Interlocked.Add` per shape) is the deterministic instrument that
  replaced it: a function of the level, the seed and the tick alone.
- **Memory is taken lazily and never given back** - `Invalidate()` marks the ring stale and the ring
  refills at `MaxBuildsPerTick` per tick, `Dispose()` is the only release. Same rule as every other
  native buffer in this assembly.
