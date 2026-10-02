# Profiling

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

**UI** - every view, from one place. `View.Initialize/Show/Hide/Dispose` open a `StageScope`, so all
190+ views appear by name without a line in any of them.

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

Why it exists at all: `Docs/Plans/UI_PANEL_COST_PLAN.md`. Measured by hand before this was built, the
editor screen held 18 318 elements with 18 211 in closed windows, worth 4.6 ms of main thread.

## The overlay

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

**Editor Play mode numbers are systematically inflated** - the Profiler window itself is drawn
through UI Toolkit and lands in the same markers. During the session that prompted this work it
accounted for about 4.5 ms of apparent UI cost. Honest numbers come from a Debug build on the device;
in the Editor, trust DIFFERENCES between two states rather than absolutes.
