# Profiling

Choose the process before analyzing a capture. A Memory Profiler snapshot from the Unity Editor
does not answer why a shipped player uses memory: IMGUI types, editor font atlases and the
`ExecutableAndDlls` root expose the mismatch. Capture the running player for a player-memory
question. Editor before/after deltas can still isolate level-owned native allocations and managed
models; retain that scope explicitly. The dated example is
`Docs/Issues/LOADING_HISTORY.md`, "Editor level-memory measurement, 2026-09-22".

Measure an optimization in the real workload, before and after, across at least three passes. Report
the range as well as the center; a change inside the run-to-run spread has no demonstrated win.
Microbenchmarks through reflection or outside the surrounding serializer pass can predict a cost
that the real fast path never pays. The rejected serializer experiments and their measurements are
in `Docs/Issues/LOADING_HISTORY.md`, section 7. Before reverting a deliberate optimization, find the
measurements in the relevant issue histories and state the cost under those conditions. A mode
selected by the consumer may fit a conditional tradeoff better than a global flag.

The project measures itself. Every marker sits in one `ProfilerCategory` - **`"Bullet Hero"`** - so
the whole set is selectable as a group in the Profiler window and readable in one `get_counters` call
over MCP, without being picked out of the engine's thousands by name.

**A release build carries none of it.** That is the requirement this whole design answers, and it is
enforced by a test rather than by a promise.

## The gate

The compile condition is **`#if UNITY_EDITOR || BH_PROFILING`**, and `BH_PROFILING` is **never added
to Player Settings**. Debug build profiles define it (`BuildProfileGenerator.Defines`, the mirror
image of the Release-only `BH_USE_BURST`/`BH_NO_CHECKS`); the Editor satisfies the left half on its
own. A release build has neither.

Not putting the symbol in Player Settings is deliberate: `BuildProfileGeneratorScriptable`'s own
comment records that it is unknown "whether or not Unity appends profile defines to the project-wide
ones", so a project-wide symbol might or might not reach a release binary. There is none to leak.

Release pays nothing, in three layers:

1. **Whole types are absent.** `PanelCensusService` is `#if`-ed out entirely and `RootScope` never
   registers it. Nothing is created, ticked or allocated.
2. **`[Conditional]` on every void helper** - the compiler does not emit the call site. Two
   attributes, because `[Conditional]` is OR-ed: `[Conditional("BH_PROFILING"),
   Conditional("UNITY_EDITOR")]`.
3. **`ProfileScope` is an empty struct** where a scope is needed anyway. `using` cannot be removed by
   an attribute (it returns a value), so what remains in release is a constructor and a `Dispose`
   with no bodies on a `readonly struct` - inlined away.

**`Profile.Available` is a `const`**, so a caller's `if (Profile.Available)` folds away with
everything inside it. That is what keeps the overlay's profiling block out of a release build.

**`BuildProfileAuditTests.DebugShipsProfiling_AndReleaseDoesNot` is the enforcement.** If the symbol
ever lands in a Release profile, that test fails - rather than every player paying for markers
nobody reads.

## Two forms, and when to use which

| Form | Use where |
|---|---|
| `using var _ = Profile.Simulate();` | flow has early returns or throws - the balance cannot be broken |
| `Profile.BeginCensus()` / `EndCensus()` | flow is linear - the call site is not emitted at all in release |

`LevelPlayer.Simulate` is full of conditional work, which is why the core uses scopes. A forgotten
`End` corrupts the profiler's marker stack for the rest of the session; a scope cannot forget.

## What is instrumented

**Core** (`GamePlayer`) - the pipeline stage by stage, following the numbered comments already in
`LevelPlayer.Simulate`: `BuildFrame`, `Regrow` (the overflow rebuild, its own marker so a
double-cost frame reads as an event rather than a mystery spike), `ApplyEffects`, `ApplyTexts`,
`ApplyPostProcessing`, `ApplyAudio`, `Collision`. Plus the synchronous waits - `EffectsProvider`,
`TextsProvider`, `OverlapDetectionProvider` - because a `Complete()` is where the main thread
actually stalls.

**Not instrumented: `RenderInstancesSystem`.** It is a `[BurstCompile]` `ISystem`, and managed code
cannot run inside a Burst-compiled method. Unity already names the job by its type.

**UI** - every view, from one place. `View.Initialize/Show/Hide/Dispose` open a `StageScope`, so every
view appears by name without a line in any of them.

**The plugin reaches UP rather than being called down into.** `SimpleUITK.asmdef` (assembly `BulletHeroUI`) references
nothing, and a vendored UI plugin has no business depending on a game layer - so `SimpleUITK`
declares `ViewProfiling.Began/Ended` and `Services.Shared`'s `ViewProfilingBridge` fills them in, the
same inversion `SteamWorkshopSourceProvider` and `NativeStorageProvider` make for `Specifics`. In
release the hooks stay null and the cost is one null check per show.

**Hand-marked heavy views**: `BaseTimelineView.Redraw` (covers all six timelines),
`FrameHierarchyView.UpdateFrame`, `InspectorView.Rebind`.

## The panel census

**A timer cannot produce this number.** UI Toolkit's per-frame `UpdatePanels` walk visits every
element in the panel, hidden subtrees included, and it runs INSIDE the engine - no marker this
project can place wraps it. What explains that cost is the SIZE of the tree, and counting is the only
way to get it.

`Services.Shared`'s `PanelCensus` is the pure half (counts elements, and how many sit in
`display: none` subtrees); `Services.Root`'s `PanelCensusService` drives it. It publishes
`BH.UI.Elements`, `BH.UI.HiddenElements` and `BH.UI.DetachedViews` as profiler counters - so the
numbers survive into a `.raw` capture from a phone and come back through `get_counters`.

**The flag gates the walk, not the label**: the census is O(elements) over a tree that holds
eighteen thousand of them on the editor screen, so it runs at a slow cadence and only while the
overlay's profiling block is on.

Why it exists at all: `Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md`. Measured by hand before this was built, the
editor screen held 18 318 elements with 18 211 in closed windows, and detaching those took the main
thread from 8.08 ms to 3.51 ms; the menu's own numbers were 2 329 and 2 293. `PanelCensus.Collect`
returns one entry per registered view and subtrees NEST (a screen's entry contains everything inside
it), so the entries answer "what does this view hold" and must not be summed. The census is a pure
half separate from its service because the service's scope has no test assembly.

## The overlay

`Services.Root`'s `ViewsUnmanaged/StatsOverlayView.cs` is the diagnostics readout (frame timings
always, then per-frame buffer usage, level size and process memory each behind their own
`UserSettings.Interface` switch) drawn over *every* screen. Registered **once, in `RootScope`** against
`Root.uxml`'s `overlay-host` (`RegisterViewUnmanaged`, so it belongs to no navigation stack and a Back
press can never reach it) - a diagnostics readout missing from the one screen being diagnosed is the
worst place for it to be missing, and one panel means it cannot be. It is driven purely by
`UserSettings.Interface` (`StatsActive` + the alignment pair) through `GameData.OnSettingsChanged`;
`Core`'s `UIMath.AlignmentToUIAnchor` is what turns the level-space alignment into UI Toolkit's own
Y-down space, and `Shared`'s `FrameTimeSampler` owns the rolling window. **Three cadences on
purpose**: sample every tick, rebuild the text at 10 Hz, walk the level
(`BH.SDK.Utils.LevelStatsUtils`) once a second - a per-frame text rebuild makes the overlay show up in
the numbers it is measuring, and the level walk is O(objects). While the stress test runs it shows every
block in the top-left corner whatever the settings say, beside `BenchmarkOverlayView` on the right
(`Docs/Architecture/PERFORMANCE_RATING.md`, "The stress test").

`UserSettings.Interface.StatsProfiling` (default off) adds a fourth block to `StatsOverlayView`,
beside frame objects, level and memory. On a phone this is the only comfortable readout - the
Profiler window attaches over the network and distorts what it measures.

**It reads the same markers the Profiler window does**, through `Profile.TrySampleReadout`. A readout
with its own private clock would be a second answer, free to disagree with the window and with a
capture from the same session.

**Switching the block on switches the profiler on** (`Profile.EnsureRunning`). A `ProfilerRecorder`
collects nothing while the profiler is off, and off is the ordinary state in a player; a diagnostics
readout showing zeroes on the device it was built for would be worse than the cost. The setting is
off by default and its tooltip says so.

## Reading the numbers

- **In the Editor**: Profiler window → CPU → category **Bullet Hero**.
- **Over MCP**: `manage_profiler` with `action: "get_counters"`. A marker can also be read by exact
  name even when it is not in the category listing.
- **On a device**: the overlay, or a `.raw` capture from a Debug build.
- **The boot on Android**: `atrace`, not the Profiler. A Debug player writes every Unity profiler
  marker (ours included) into the system trace, from `UnityInitApplication` on:
  `Helpers/Profiling/boot_trace.py` captures it and rebuilds the `Unity Main Thread`'s begin/end
  stack from the `tracing_mark_write` lines (its README has the commands). Tracing slows the boot by
  about a quarter; compare stages, not absolutes. Two routes that do NOT capture the boot: `-profiler-log-file` (the
  player autoconnects to the Editor in a Debug build and the file stops after frame 0), and the
  Editor's Profiler window (it does not switch to the phone's fresh connection and records itself).
  Numbers: `Docs/Issues/BOOT_TIME_HISTORY.md`.

**Editor Play mode numbers are systematically inflated** - the Profiler window itself is drawn
through UI Toolkit and lands in the same markers. During the session that prompted this work it
accounted for about 4.5 ms of apparent UI cost. Honest numbers come from a Debug build on the device;
in the Editor, trust DIFFERENCES between two states rather than absolutes.

## Marker design facts (`Profile`)

- **Markers are `static readonly`, created once at static init.** Constructing a `ProfilerMarker` takes
  a string and registers it; doing that per call is the one genuinely expensive use of the API. A
  caller never names a marker, it picks one. View markers (one per view and stage, ~190 views) are
  built on demand into a dictionary and kept for the session: the lookup runs on Initialize/Show/Hide,
  never per frame.
- **`Profile` has two whole bodies** (enabled and empty) rather than an `#if` inside each method: the
  signatures are duplicated, and the disabled build reads at a glance as "every one of these does
  nothing". The paired helpers carry TWO `[Conditional]` attributes because `[Conditional]` is OR-ed.
- **The paired form exists for the view bridge and for nothing else.** `SimpleUITK` cannot see this
  assembly, so it exposes two callbacks; a callback cannot hand a `using` back without boxing the scope
  into an `IDisposable` on every show, so the bridge pairs Begin/End in a `try/finally`.
- **Counters, not markers, for sizes.** The panel element counts are a SIZE, and the size explains the
  engine-side `UpdatePanels` walk that no marker of ours can wrap. As counters they appear beside the
  frame charts, land in a `.raw` capture from a phone and come back through `get_counters`.
  `Shared.asmdef` references `Unity.Profiling.Core` for these three alone.
- **The letterbox reports through zero-length samples.** `CameraRectGrow/Shrink` open and close in the
  same breath; the duration is meaningless, the presence of the sample (`framesPresent` over a capture
  counts exactly the frames that changed) says WHICH frame the rect moved
  in and which way (`camera.rect` leaves no sample of its own). The rect counter is written EVERY frame,
  including frames nothing moved, because a counter holds its last value until reassigned; its delta
  resets to zero. It is an AREA, since the bars may sit on either axis.
- **The aspect counter is keyed on the authored aspect**, not the pixel rect, so the question "is the
  level animating its aspect" stays askable whatever implements the letterbox. It is aspect x 10000,
  because `ProfilerCounterValue` is an integer channel here.
- **The readout opens its recorders once and keeps them**: creating one resolves a marker by name.
