# Level load and playback driver

`PlayerService` (`Services.Root`, `Services/PlayerService.cs`) is the frame-simulation driver,
`ITickable`. This file holds its
surface and the reasons behind the order of its steps, which are all invariants a reader editing one
of them can break silently. `Assets/Code/Services/Root/Services/AGENTS.md` keeps a summary.

## The surface

- **Two lifecycles layered on top of each other**: **game** (`InitGame`/`DisposeGame`, once per app
  session - registers/unregisters game-defined resources, creates/disposes `GameData.LevelState`) and
  **level** (`InitLevel`/`DisposeLevel`, once per level load - loads level resources, adds/removes the
  level into `LevelState`, resets `PlayData` loop-range fields).
- **The level playback state machine**: `Restart`/`Resume`/`Pause`/`Exit`/`Stop`, plus
  `RestartFrom(frame)`/`SeekFrame(frame)` - the two ways back to a checkpoint, and which one a caller
  wants is decided by whether the run ENDED: `RestartFrom` goes through `Stop`/`Resume` so everything
  rebuilt per run is rebuilt, `SeekFrame` moves the playhead of a run that is still going and fires
  nothing. Exposed as UniRx `Subject`s (`LevelInitialized`/`LevelDisposed`/`LevelStarted`/
  `LevelStopped`/`LevelSimulated`/`LevelTimeSimulated`) that `BaseLevelInframeService` and
  screen-level code subscribe to instead of polling `IsInitialized`/`IsStarted`.
- **`Tick()` always simulates the player every frame** (even before a level is loaded, with an empty
  `FrameData`) so time-driven UI (menu background, etc.) keeps animating - within the limits under
  "Ticking and the editor round trip". Loop-range wrapping/pausing (`ApplyLoop`) only applies once
  `_data.loopRangeActive` is set - only `GameEditor.EditorPanelsService` sets it ("Time conversions").
- **Per-frame buffers**: `InitLevel` preallocates them for the level being loaded
  (`LevelCapacityUtils.GetPeakUsage` + the level's own advisory `LevelHints.Limits` hint + an inframe
  reserve -> `LevelPlayer.EnsureCapacity`), and `DisposeLevel` drops them back (`ResetCapacity`) - see
  `GamePlayer`'s AGENTS.md "Frame capacities". This service is also what surfaces
  `LevelPlayer.CapacityLimitReached` to the player through `UserLogger`, since `GamePlayer` sits below
  it and cannot reach that.
- **`ResumeExistingLevel(LevelPlayerInfo)` is the Editor -> Game round-trip fast path** - skips
  `InitLevel`'s disk/registry reload when the level is already loaded, ties into
  `GameData.IsEditorRoundTrip` (`Services.Game`'s `GameEntryPoint` is the caller).
- **Both paths resolve the random seed**, and it is the one thing the fast path cannot skip:
  `InitLevel` passes `PlayerInfo.Seed` into `LevelStateBuilder.AddLevel` as the highest-priority
  override, `ResumeExistingLevel` re-resolves `LevelState.Settings.Seed` through
  `SettingsGroup.ResolveSeed` (the editor session already resolved a different one). See
  `Core/Models/AGENTS.md` "Determinism" for the three tiers. `CurrentSeed`/`RegenerateSeed` expose
  that resolved value to UI (the editor's Core tab shows it read-only): `RegenerateSeed` ignores
  **both** authored tiers on purpose - it is "roll another one", which would do nothing on a seeded
  level otherwise - writes only `LevelState`, and is not undoable, since a runtime seed is playback
  state rather than level content.
- **`Utils/PlayerUtils.cs`** - two `CreateData` overloads building a `FrameData` from `PlayData` +
  `TimeData` (+ optional `ref LevelState` for level-scoped framerate/settings lookup). Both clamp
  `playData.timeLevel` to `>= 0`. This is the only place `FrameData` gets constructed from
  `PlayData` - `PlayerService.Tick()` is the main caller.

## Loading

- **The two stages are reported from inside the load, not by the callers.** `Resources` covers waiting
  on the level's audio and images, `Building` covers the main-thread `LevelState` build, and
  `Building` is the stage the spinner stops moving in, so it has to be up WHILE the build runs.
  Reported after the call returned, the whole build ran under `Resources`. Two stages also make the
  halves separately measurable on a heavy level.
- **Cancelling during resources leaves `LevelState` untouched** (nothing is added yet, so nothing is
  taken out, `IsInitialized` stays false). What is undone is the images and audio that arrived before
  the press: the registry is app-wide and would carry a cancelled level's resources into the next one.
- **The build is stepped one object at a time and the driver lives here.** `LevelStateBuilder.StepAddLevel`
  takes `ref LevelState`, and a `ref` local cannot cross an `await`, so the loop sits where the state
  does and yields a frame between batches (same shape as `OperationHistoryJumpService`).
- **A cancelled build is finished before it is undone.** Half a level is not a state anything can tear
  down: `RemoveLevel` walks what was ADDED, which would lack its interval tree, audio and composite
  shapes. Running the rest with no budget costs at most what was left of a stage (measured 0.6 s on
  the heaviest level in the corpus) and keeps the unwind the ordinary one.
- **`levelInitialized` is raised BEFORE the event that announces it.** Surfaces guarding on
  `PlayData.levelInitialized` (`FrameHierarchyView.UpdateFrame` among them) otherwise returned early
  from inside the notification meant to rebuild them; it showed only when a level was opened from
  INSIDE the editor (switching levels left the object list drawing the previous one). Restart comes
  AFTER, so `LevelInitialized` precedes the `LevelStarted` its Stop/Resume raises.
- **Seed:** both paths resolve it; see `Assets/Code/Core/Models/AGENTS.md` "Determinism".

## Memory: who trims, and when

- **The trim decision lives in `InitLevel`, before the build**, the one place that knows both numbers
  (what is reserved, what the level wants; `Core`'s `LevelStateShrinkPolicy`). A trim compacts and
  renumbers native collections, so it is safe only while nothing has been added. `DisposeLevel` never
  trims: a level change is close-then-open and the same collections would grow straight back by
  doubling, one reallocation per doubling. A close with nothing following keeps its buffers until the
  next load or a low-memory warning.
- **No platform branch and no setting decides the trim.** A setting fails the test `HistoryObjects` passes: "should native buffers be trimmed when a level closes" has one correct answer and a player does not know it. A mobile-only path would run on the one device the author cannot step through, and never in the Editor. It can be unconditional because it is cheap: the 55k-object level's whole native footprint measured 17.6 MB, a copy of a few megabytes behind a loading screen that already runs over a second (`LoadingScreenService` logs ~1200 ms for a heavy level). The threshold in `LevelStateShrinkPolicy` only skips the pointless case, and the next level is part of the question (zero means "nothing follows"): trim-then-regrow between two heavy levels is pure waste.
- **Trimming does not contradict "allocate once, never free"** (a project-wide habit for native buffers): that rule is about
  `GamePlayer`'s per-tick buffers, which have no lifetime boundary to give memory back at. `LevelState.Shrink` is
  called at one, with the level already removed (`TrimExcess` compacts and renumbers, which invalidates live
  enumerators). The level-global groups (Camera, Player, Themes, PostProcessing, Audio, CompositeShapes, Settings)
  are left out: bounded by `LevelRules`/`ValueRules`, not by object count, so trimming them costs a rehash for kilobytes.
- **`LevelCapacityEstimate` measures a level before the first object is added.** The build appends one object at a time, so every collection would grow by doubling (about eight reallocations and copies on the heaviest corpus level, plus a rehash of every object-keyed map per step). The model is in memory and enumerable, so one pass gives EXACT sums (`NativeFlattenedList` reserves max(count, `ElementCapacity`) per sub-list). It is not a limit and not a contract: a short estimate only restores the old growth and the groups never shrink to it, which is why nothing validates it against `LevelRules`. The interval indices (`Frame2Id`/`Audio2Id`) are absent because the vendored `NativeIntervalIndex` exposes no capacity; they still grow the old way.
- **Colour keyframes stay one wide type (`Color4X4KeyState`, 160 B) instead of a split into a 64 B
  `Color4KeyState` for `Value`/`ThemeRef` tracks.** Measured on the 55k-object level: 93 626 colour keyframes,
  ALL of them the uniform variant, 14.3 MB against 5.7 MB. The win is real but small against the level's whole
  native footprint of 17.6 MB: ~5 MB for a branch in `BuildInstancesJob` and a second path through every
  colour writer. If it is ever taken, split by `ColorType` and never by "the four values look equal":
  `CornerStride` gives one random colour four independent rolls.
- **The low-memory trigger is the second, and cannot be the first.** A warning arrives mid-level, and a
  trim under the jobs reading the collections is unsafe, so it goes through the `DisposeLevel`-safe
  moment. It catches the session sitting in a menu with the heaviest level still reserved.
- **Per-frame capacity is measured with the renderer's own verdicts.** `LevelState` is populated by
  `AddLevel` before the measurement, so every shape carries its resolved opaque/transparent decision;
  without the resolver every Auto object counts as transparent and the opaque pool is under-sized,
  dropping the overflow on the heaviest frame. The level's stored hint is only a lower bound (stale or
  written by a tool that measured something else), so the peak is always measured too.
- **The whole inframe reserve goes to the TRANSPARENT pool.** Every inframe object is an editor overlay
  (handles, selection borders, marching ants) drawn on alpha above content, so it takes `AddInframe`'s
  transparent default; opaque slots would be a pool nothing can enter. Effects and texts take their own
  far smaller numbers (a slot there is an instantiated GameObject): `ResourceSettings`.

## Ticking and the editor round trip

- **Nothing is simulated before `InitGame` or while the level is being built.** `LevelState`'s native
  collections are allocated in `InitGame`, ticking starts when the container is built, and
  `RootEntryPoint` reaches `InitGame` after two awaits (settings file, statistics file): a window of at
  least one frame, which reopens after a Play-mode domain reload. Both `Tick` branches call `Simulate`,
  so the else branch is no safe path; the symptom was "Frame2Id.Intervals has not been assigned" out of
  `BuildIdsJob`. While `Building` the state holds half a level whose per-frame buffers are not grown
  yet (`EnsureLevelCapacity` runs after the build), and the clock must not advance: the level is being
  assembled, not played.
- **A stopped clock reports a zero delta.** `PlayerTime` is the inframe clock's SNAPSHOT; left
  unwritten while `playInframe` is false it kept a stale delta with frozen Time. Written every frame
  (a snapshot, not an event), so whoever reads it next frame sees the state it is in. The avatar showed
  it: `AvatarMovement.Step` takes its own direction for knockback and dash, so `AvatarInput.None` did
  not stop either, and a hit shoved the avatar for as long as the pause menu was open.
- **The return leg of the round trip.** `ResumeExistingLevel` hands a level the editor still holds to a
  RUN; `ResumeEditingExistingLevel` hands it back to an EDITOR SESSION. `PlayData` and the lifecycle flags are root
  state that survives the scope swap, while what re-establishes them lives in `InitLevel`, which the
  round trip skips. Without it the editor returned with `playInframe` cleared by the game screen's own
  `Stop()`: `MarchingLinesPool` stops expanding dashes (camera rect, selection outline and gizmo
  handles go quiet) and the inframe clock reports a zero delta forever. The invariant: `playInframe` is
  true in every scope that is not mid-teardown; Pause alone clears it, and `Exit()` restores it where
  `Stop()` does not.
- **`LevelContentChanged`** fires when the playhead's CONTENT changed while its number stood still
  (edit, undo, history-jump step, reseed). Every editor path that mutates a level already routes
  through `ForceUpdate`, so one observable covers all of them without `Services.Root` knowing GameEditor.

## Time conversions

- **Duration is a COUNT**: `FrameDuration` N lasts N/framerate seconds, through the count conversion,
  not `ToTime` (a position, minus the origin - one frame short). Progress measures from the first frame
  over the span to the LAST frame, so the end reads 1 and not (N-1)/N; both halves live in
  `FrameRules`.
- **The loop range is populated externally** (`PlayData.loopRangeActive`; `GameEditor`'s
  `EditorPanelsService` is the only writer: the whole level, or the selected object's span while the
  Local timeline tab is focused). Wrapping parks on the last FRAME (`loopEndFrame - 1`): the end is an
  exclusive boundary and converts back to a frame one past the timeline's last cell.
- **The simulated frame is clamped to the last cell** at the one place time becomes a frame number:
  `PlayData.timeLevel` is free-running and legally runs past the end boundary, and every consumer
  downstream (interval-tree query, timeline cursor, frame label) would otherwise get a frame with no cell.
