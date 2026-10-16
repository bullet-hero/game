# PERFORMANCE_RATING

How the client computes, stores and shows how heavy a level is to run on this device. The design and
the argument for it are `Docs/Plans/LEVEL_PERFORMANCE_RATING_SPEC_COMPLETED.md`; the SDK half (dimensions,
windows, the front, the formula, the stress levels) is the SDK's `Docs/PERFORMANCE_RATING.md`; the
measurements are `Docs/Issues/LEVEL_PERFORMANCE_HISTORY.md`.

## The pieces

| Type | Assembly | Does |
|---|---|---|
| `LevelDemandAnalyzer` | Services.Shared | SDK counts + sampled screen area, reduced to the Pareto front; in one go or a slice at a time (`DemandMeasurement`) |
| `ScreenAreaMath` | Services.Shared | a shape's clipped share of the camera rect, pure |
| `DeviceProfileService` | Services.Shared | reads `device_profile.json`, picks the profile a score uses, maps settings to `ScoreSettings` |
| `PerformanceText` | Services.Shared | the band and score words every screen shows |
| `LevelDemandMeasureService` | Services.GameEditor | measures the open level a slice per frame: after an explicit save (written), on open without a current demand (session only) |
| `DeviceBenchmarkService` | Services.Root | the stress test |
| `DevicePerformanceSection` | Services.Root (Settings) | the Graphics tab's button and result |
| `BenchmarkWindowView` | Services.Root (overlay) | the stress test's window: advice before, result after |
| `GaugeBars` | Services.Shared (Elements) | the five-bar gauge every surface shows a band with |

## The level's half

- **Measured after an explicit save, a slice per frame** (`EditorService.ExplicitlySaved`,
  `LevelDemandMeasureService`), never inside the save: in the freeze it added 4.9x to volcano's save
  (history, section 4). The counts are taken in one go (44 ms on volcano); the area samples run up to
  `SliceBudgetMs` a frame, at least one sample, so the editor keeps drawing. Autosave does not measure.
- **When it finishes** the demand goes into the LIVE meta, so autosave and `SaveMetaAs` carry it, and,
  if the level has no unsaved edits, the live meta (then what is on disk) is written to metadata.json
  under the busy slot. With unsaved edits it waits for the next save to write it. Logged as
  `Level demand measured in N ms over F frames (S samples), written`.
- **An edit made during the measurement is measured as it plays** - the demand is advisory, and
  restarting on every edit would never finish while an author works. A level that went away (another
  opened, deleted, its state disposed, its fps or length changed) abandons it, and so does leaving the
  editor: the file then keeps the last finished measurement. A new explicit save restarts it.
- **The opaque verdicts are `LevelState.ShapeInstances.Shaders`**, the same map the capacity hint
  reads, so `Auto` shapes count where they render.
- **Area is sampled, never integrated**: `PerformanceRules.AreaSamplesPerSecond` frames are built the
  way `AgentFrameProbe` builds them (a second `LevelFrameStateBuilder` beside the live player, sound
  because every build finishes on the main thread). A shape counts when it is live in its pool,
  visible (`ShapeVisibles`, so a Null mesh costs no area) and globally active; inframe objects never
  count. 1 is the camera rect of the device that saved, so a different screen aspect moves the area
  dimensions a little - accepted, the score is advisory.
- **A shape fully inside the camera costs its unit area times `|size.x * size.y|`**; only a shape
  crossing the edge is clipped triangle by triangle. A mesh with no triangles is the unit quad.
- **A level opened in the editor with no current demand is measured the same way** and kept for the
  session, never written: opening a level is not editing it. Only the editor's metadata view reads the
  session copy (`LevelDemandMeasureService.Resolve`); the browser and the menu's level page read the
  file's own demand, so nothing is measured outside the editor.

## The device's half

- **`device_profile.json` beside `settings.json`**, its own domain (`ModelDomains.DeviceProfile`), so no
  bump. **The Unity Editor keeps its own file** (`DeviceProfileService.FileName`,
  `device_profile_editor.json`): it shares the persistent folder and the device with a desktop build and
  measures many times slower (an RTX 4060 Ti: CPU base 7.83 ms in the Editor, 1.81 ms in a build; three
  levels scored 411 / 176 / 180 on its profile, 55 / 35 / 35 on the build's), so its measurement in the
  build's file would make every level read too heavy there. The result window says when it ran there. `ProfileLayout`'s whitelist never names it, so profile transfer and cloud sync leave it behind
  by construction (`BenchmarkMathTests.DeviceProfile_IsNoPartOfAProfileTransfer`).
- **A profile is used when it is current and taken on this device** (`DeviceProfileService.Choose`:
  model and GPU name), trusted or not: an untrusted measurement is still the device's own and closer
  than any reference, so `Trusted` is advice to measure again, shown in the result window and the
  settings line. Otherwise the platform's reference stands in: mid Android on mobile, PC elsewhere.
  Both are measured; the weak Android and the laptop references are estimates scaled from them
  (`ReferenceDeviceProfiles.IsEstimate`), shown only in the editor's metadata. A null profile (a
  stale benchmark version) scores unknown - never a guess.

## The stress test

- **It needs the one level slot.** `IsRunning` makes the menu background yield
  (`MenuBackgroundService.Selected` reads `None`); any other open level (editor, game, sandbox) makes
  the run refuse with `LevelOpen`. It holds the busy slot for the whole run.
- **It asks first and answers after**: `BenchmarkWindowView` says what helps (close other apps, a
  charger, hands off) and starts only on Start; after the run the same window shows the result: the
  demo level's gauge on this device, what limits the device, the suggested preset, the player's levels
  counted per band, and the untrusted advice. Measure Again runs once more.
- **The world has to be seen**: the settings screen is `covers-world`, so `DevicePerformanceSection`
  hides it for the run and `WorldCoverService` turns the camera back on by itself.
- **What it does is on screen** (`DeviceBenchmarkService.Status`, `RunningChanged`): `StatsOverlayView`
  shows every block in the top-left corner whatever the settings say, and `BenchmarkOverlayView` the
  stage, the stress level playing, its load time, the last medians, the time against the limit and a
  line per finished check, top right and right-aligned, with a Stop button (`Cancel`). The status is
  structured (`BenchmarkStatus`: enums and `BenchmarkResultLine`), so the overlay words it from the table
  (`enum_benchmark-*`, `enum_demand-dimension_*`, `settings_graphics-benchmark_*`). Both cost frame time like any UI,
  inside every point alike, so it lands in the base rather than in a slope.
- **One minute at most** (`DeviceBenchmarkService.MaxRunSeconds`). The run paces itself to
  `TargetSeconds`: each stress level gets the time left over the levels left (`BenchmarkStatus.Steps`),
  warms up and samples until it is spent, but never fewer than `MinWarmupFrames` and `MinSampleFrames`.
  Past the limit it stops with `TimedOut` and, like a cancel, writes nothing; the previous profile stays.
- **Neutral ground**: native render scale, every pass on, effects every frame, vsync off, no frame cap
  (on a phone the display's fastest rate: `targetFrameRate = -1` means 30 there, and a GPU idle most of
  the frame is clocked down), anti-aliasing off - written into the live settings, never saved, restored with `Pull` and
  `SettingsChanged` at the end.
- **Per point**: the stress level is loaded like the menu arena's (own meta, `MenuBackground` launch
  source, no bot, `noCollision`), warmed, then the median CPU and GPU time over the sampled frames
  (the CPU side is `FrameTimingWork.CpuMs`: the main thread's time, less the present wait only where
  that time holds it, which a phone's does not); the x value is the analyzer's own reading of that level, so the slope is in
  the units the demand is measured in. A point that overflowed the frame buffers ends its sweep.
- **A sweep is `PerformanceRules.BenchmarkMaxPoints` counts spread geometrically from its start to its
  largest** (`BenchmarkMath.SweepCounts`). From the third point on, a count is cut to what the last two
  points extrapolate to `PointCapBudgets` budgets ABOVE THE FIRST POINT (above it, not in total: where the
  base alone passes the budget, a total cap leaves no room at all), so a weak device never plays a level
  ten times over its budget. When the cut leaves no room for the third point the fit needs, it is taken
  between the first two (their geometric mean).
- **A sweep stops once it has risen twice the budget above its first point, but never before three
  points**: a sweep's pool alone (8192 slots for colliders) can pass the budget at a high target frame
  rate, and so can a phone's empty frame; one point fits nothing.
- **A range the device's frame cannot hold is halved before the sweep starts** (`FittingMax`): every
  stress object plays the whole level, so its object count is the frame's instance demand, checked
  against `LevelPlayerSettings.Maximum`; a level over it is never loaded. Another channel overflowing
  is the fallback (`SweepFitting`): known after the first frame, not sampled, and the sweep runs again
  over half its range.
- **Every point logs `[benchmark] raw`**: the medians of every `FrameTiming` field the CPU side could be
  read from, so a new platform's reading can be checked against `FrameTimingWork` (history, section 0a).
- **The pool is the smallest power of two that holds the sweep's largest count**
  (`StressLevelGenerator.PoolFor`), capped at `StressLevelGenerator.MaxPool`; a count no pool can hold is
  dropped (the opaque batches stop at the catalog's size).
- **The R² gate reads the side that rose**: the other side's slope is near zero and its R² is noise.
  **A flat sweep passes it** (`LinearFit.PassesLinearity`): its fitted rise across the range is under
  `PerformanceRules.NoiseFloorMs`, so there is no slope to judge; the coefficient is kept as fitted. The
  thermal check passes the same way when both passes are flat (`BenchmarkMath.PassesDrift`). Every fit's
  rise is in its log line.
- **Thermal check**: the transparent-area sweep's own counts again, downwards, on the same pool, after
  everything else ran.
- **Area factors**: the area slope at 0 and `AreaFactorUnits` under each anti-aliasing mode, divided by
  the slope with none.
- **No GPU timing** (some GLES devices): every cost is fitted from the frame interval into the CPU
  side and `GpuTiming` is false.
- **Mixes (spec check 7)**, after the thermal check, still without anti-aliasing: transparent area +
  effects, transparent area + passes, all three (`StressLevelGenerator.CreateMix`). Each part is sized
  by its fitted slope to cost `MixShare` of the budget, a free part takes its sweep's largest count.
  Each logs `[benchmark] mix ...`: predicted and measured, both sides, the error and its verdict
  (`PerformanceValidation.PassesAdditivity`: within `PerformanceRules.MaxAdditivityError`, or under
  `PerformanceRules.NoiseFloorMs` in milliseconds) and the Jensen gap over the sampled frames. Logged only: a
  failing mix stops the calibration plan, it does not untrust the device.

## Checking a device

`--frame-stats-windows` adds `FrameStatsWindowCheck` to every screen's `FrameStatsReporter` (spec
check 9 on the device itself):

- **On `LevelInitialized`** it measures every window of the level (`AnalyzeWindows`, unreduced; the
  menu background is skipped) and picks the profile: the device's own measurement even when untrusted,
  as long as it is this device's and of the current `BenchmarkVersion`; otherwise the active one.
- **Every frame** goes into every window its level frame lies in, sampled as the stress test samples
  (`FrameTimingWork.CpuMs` and GPU time; the frame interval with no GPU timing). A window with
  fewer than `MinWindowFrames` frames is not compared.
- **On `LevelDisposed`** one `[frame-stats-check]` line: windows compared, Spearman, the measured
  spread (`(flat)` under `PerformanceRules.NoiseFloorMs`, which skips the rank gate), both peaks and
  where they are, peak error, both bands, false hold, the Jensen gap (mean and max over windows), pass
  or FAIL, and the three hottest windows each way. A restart that re-initializes the level reports
  what it had, so a measuring run plays without deaths (`--lives 0`).

## Where a score is shown

- **Five bands, one gauge**: `PerformanceBand` splits a score at `PerformanceRules.ScoreWarning`,
  `ScoreLimit`, `ScoreHeavy` and `ScoreSevere`; a `GaugeBars` lights five bars for a level that holds
  with room to spare down to one for one that does not run, green, yellow or red (`PerformanceText.Lit`,
  `GaugeClass`; colours in `Style.uss`, "gauge-bars"). Five bars mean "runs smoothly", not "nearly
  empty": a gauge that a smooth level could not fill read as a weak device on a fast PC. The count
  carries the band without the colour.
- Level browser: the gauge (`SearchCell.SetMarker`) and the `Performance` filter group
  (`LevelPerformanceFilter`, one bit per band, Unknown its own).
- Menu level page: the gauge and the band's line, hidden while unknown.
- Editor metadata: this device, every measured reference, and the three heaviest windows by their
  stored start time.
- Settings: what limits the device and the richest Quick Setup preset at which `new-zero-demo` scores
  below `PerformanceRules.ScoreWarning`; none until that level carries a demand (re-save it).
