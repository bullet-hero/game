# Level performance rating - plan

> **Closed by the author, 2026-10-17, as completed - with what phase 4 did not measure named here.**
> The author asked the executor to finish the rest without further device runs and to choose the
> missing data. What landed, and on what footing:
> - `ReferenceDeviceProfiles` is filled. `Pc` is the author's RTX 4060 Ti desktop (its own trusted
>   profile, measured 2026-10-16 21:17 UTC); `MidAndroid` is the Redmi Note 12 Pro's second clean run,
>   shipped with `Trusted` false: Instances missed check 6 twice (R² 0.968, 0.959 against 0.98), and the
>   executor, on the author's delegation, ships it as measured rather than retuning `MinFitR2`.
> - `WeakAndroid` and `LaptopIGpu` were **never measured**: they are estimates scaled from those two
>   (`ReferenceDeviceProfiles.IsEstimate`; the factors are the SDK's `Docs/PERFORMANCE_RATING.md`,
>   "Reference devices"). Measuring such a device and pasting its profile over the estimate is the
>   whole of replacing one.
> - Check 7 (mixes) and check 9 (real levels) gained the noise floor (`PassesAdditivity`, `IsFlat`),
>   both the author's decisions. Check 9 ran on `new-zero-demo` on the PC only; the bot corpus and
>   every phone were not run through it.
> - Out of this plan, handed to the release: the CHANGELOG lines (written at release time, from the
>   diff, by the `changelog` skill).
>
> **Progress, 2026-10-15** (kept as the record): phases 1, 2, 3 and 5 and phase 4 step 1 are built and tested. Still open:
> phase 2 step 4's save-time measurement (needs Play mode, the log line is in place), phase 4 steps 2-5
> (the author's device runs, recorded in `Docs/Issues/LEVEL_PERFORMANCE_HISTORY.md`), then
> `ReferenceDeviceProfiles` filled from them. The plan stays active until phase 4 passes.
>
> Deviations, each the executor's call, to be reviewed:
> - `LevelMeta` joined the unshipped `V3_ImproveAppearance` (the author's answer to phase 2 step 1).
> - `LevelDemand.Windows` is `List<DemandWindow>` (`start` seconds + `values`), not a list of float
>   arrays: the model generator cannot encode `List<float[]>`, and phase 5 step 3 needs a window's time.
> - `DemandWindows` converts frames with the SDK's own `(f - FrameRules.MinFrame) / fps`; `FrameUtils`
>   is in `BH.Shared`, out of the SDK's reach.
> - Profile transfer needed no change: `ProfileLayout`'s whitelist never names `device_profile.json`
>   (pinned by `BenchmarkMathTests.DeviceProfile_IsNoPartOfAProfileTransfer`).
> - "The cheapest preset at which new-zero-demo scores below ScoreWarning" read as the RICHEST preset
>   that still holds (walking Max down to Minimum); taken literally the answer is Minimum on any device.
> - The stress test runs from the main menu only (the menu background yields the level slot; any other
>   open level refuses), with the settings screen hidden so the world renders.
> - The public page went into every docs language, not `en`/`ru` only (DocsPublic rule 4).
>
> **Progress, 2026-10-16:** phase 4's tooling is built, so the author only runs it. Two Editor smoke
> runs found and fixed a hang (`StressLevelGenerator.PoolFor`, capped by `MaxPool`), a clock mismatch in
> the analyzer, one-point sweeps (`MinSweepPoints`) and an error logged on every boot without a profile
> (history, section 0). Deviations, to be reviewed:
> - Step 3 (additivity) is measured INSIDE the stress test, not by playing generated levels with
>   `--frame-stats-windows`: three `StressLevelGenerator.CreateMix` levels after the sweeps, measured and
>   predicted exactly as the sweeps are, one `[benchmark] mix` line each. Same check, no level files to
>   copy to a phone, and it isolates additivity from the difference between the two measuring paths.
> - Step 4 (corpus) is computed ON the device: with `--frame-stats-windows` a `FrameStatsWindowCheck`
>   predicts every window of the played level and logs `[frame-stats-check]` (Spearman, peak error, both
>   bands, false hold, Jensen gap) when the level closes. The arithmetic is the SDK's
>   `PerformanceValidation`.
> - The hop lines of step 1 now sample as the stress test does (`FrameTimingWork.CpuMs`).
> - Check 6 gained `PerformanceRules.NoiseFloorMs` (a flat sweep, and a thermal check flat both ways,
>   pass), decided by the executor on the author's delegation; the spec records it.
>
> **Phase 2 step 4 failed, then resolved, 2026-10-16.** Inside the save the demand measurement added
> 4.9x to volcano's save and 13x to maze's (history, section 4); halving the sample rate could not reach
> 20%. The author chose to measure AFTER the save, a slice per frame (`LevelDemandMeasureService`, which
> also replaces the on-open `LevelDemandSessionService` and runs in the editor only): the save is back
> to its own cost. Every level that needs a demand was re-saved.
>
> **The first phone run, 2026-10-16** (Redmi Note 12 Pro, a Patch And Run build): every text sweep threw
> UniText font errors, since a Patch build ships no font payload (`Docs/TROUBLESHOOTING.md`, "Builds"),
> and the author stopped it. No profile. The author's asks from it, built the same day:
> - The stress test shows what it does: the full stats overlay top left, `BenchmarkOverlayView` top
>   right (stage, level, load time, medians, time, a line per check) with a Stop button, worded from
>   the string table in every language.
> - One minute at most (`DeviceBenchmarkService.MaxRunSeconds`): four points per sweep spread
>   geometrically, each point paced to the time left, a heavy count cut by extrapolation above the
>   sweep's first point, a run past
>   the limit writes nothing. `BenchmarkVersion` raised, so an older profile is ignored.
>
> **The second phone run, a full build, the same day**, finished in 46 s and found three faults of the
> procedure (history, section 0a): a CPU side reading 0, a sweep whose pool overflowed the phone's frame,
> and a stop rule that ended every sweep at three points. The last two are fixed; the first logs raw
> timings for the next run to settle. Phase 4 has no reference profile yet.
>
> **The third phone run, 2026-10-17**, settled the CPU side and found the run capped at 30 fps
> (history, section 0a): the CPU side reads `FrameTimingWork.CpuMs`, a phone runs the stress test at the
> display's fastest rate, and a sweep is cut to the device's frame before it starts, so no level
> overflows. Still no reference profile.
>
> **The fourth phone run, 2026-10-17, is the first clean one** (history, tables 1-2): drift 0.026 and
> all three mixes pass (check 7), but **check 6 fails** on two sweeps: Instances R² 0.968 and
> OpaqueArea R² 0.876 against `PerformanceRules.MinFitR2`. Per step 5 the plan stops here and goes
> back to the author; no constant was retuned. The author chose to repeat before deciding: the
> repeat failed Instances again (0.9586) and Effects instead of OpaqueArea (0.9585), drift 0.028, mixes
> pass. Instances fails reproducibly on this phone; the next device decides whether it is the phone.
>
> **The PC run, 2026-10-17** (RTX 4060 Ti, 10.3 s): check 6 passes (lowest 0.9906, every GPU sweep
> flat), trusted. Check 7 fails twice (0.205, 0.239) on a CPU base measured 0.4 ms high at the run's
> start, under `PerformanceRules.NoiseFloorMs` in absolute terms (history, table 2). Both failures go
> back to the author. **Decided 2026-10-17: a mix passes under `PerformanceRules.NoiseFloorMs` in
> milliseconds too** (`PerformanceValidation.PassesAdditivity`, spec check 7); the PC's mixes all pass.
>
> **The PC's demo, 2026-10-17** (check 9, history table 3): the peak landed (3.04 ms predicted, 2.94
> measured), no false hold, but Spearman 0.594 on a level that moved the frame under 1 ms. **Decided the
> same day: a flat level skips the rank gate** (`WindowComparison.IsFlat`, spec check 9); the demo passes
> under it. Still owed: check 9 on the bot corpus, and every check on a phone that moves the frame.

**Goal**: a level's `metadata.json` carries what it demands (`LevelDemand`), the client carries what
the device can do (`DeviceProfile`, from a stress test or a reference), and every place that shows a
level shows the score the two produce, with the design proven by headless tests and by a measured
validation on the reference devices.

## Context

- **Read `LEVEL_PERFORMANCE_RATING_SPEC_COMPLETED.md` first.** It is the design and the argument for it (the
  dimensions, the formula, the Pareto compression, the nine checks). This plan is the order of work and
  does not restate it.
- Existing pieces this builds on, all read before writing code:
  - `Assets/Plugins/BH.SDK/Utils/LevelCapacityUtils.cs` - `GetPeakUsage` already sweeps spans per family;
    the count dimensions are the same walk, integrated over windows instead of peaked.
  - `Assets/Plugins/BH.SDK/Utils/LevelStatsUtils.cs` - keyframe counting per object.
  - `Assets/Code/Services/GameEditor/Agent/AgentFrameProbe.cs` and `SchematicRenderer.Measure` - building
    a frame state outside the live player and measuring coverage; the template for area sampling.
  - `Assets/Code/Services/Root/Services/FrameStatsReporter.cs` + `Assets/Code/Shared/Utils/FrameTimeSummary.cs`
    - the release-build measurement path (`--frame-stats`), extended in phase 4.
  - `Assets/Code/Services/GameEditor/Services/EditorService.cs` ~L804 - where `LevelDuration` is
    denormalized into `LevelMeta` at save; `LevelDemand` lands beside it.
- **Format change after 1.0.0** (Rule 11): `LevelMeta` gains a member, so it bumps. `DeviceProfile` is a
  new domain and does not. Authority: `Docs/VERSION-BUMP.md`, "After release: the full procedure" and
  "What does NOT need a bump".
- **`LEVEL_DIFFICULTY_PLAN_COMPLETED.md` already bumped `LevelMeta`**: it joined the unshipped
  `V3_ImproveAppearance` (snapshot `Versions/V2/LevelMetaV2`, migrator `LevelMetaV2ToV3`). This plan
  builds on that generation; see phase 2, step 1.
- Must not break: reading every existing `metadata.json`; the browser's one-line type slot
  (`Docs/Architecture/LEVEL_BROWSER.md`); save time on large levels (`LOADING_HISTORY.md` has the
  baseline); profile transfer.

## Constants

All in a new `Assets/Plugins/BH.SDK/Rules/PerformanceRules.cs`, the one owner. The values are
starting points the spec's checks may move; docs name the constant, never the value.

| Constant | Value | Meaning |
|---|---|---|
| `WindowSeconds` | `0.5f` | window length |
| `WindowHopSeconds` | `0.25f` | window advance |
| `AreaSamplesPerSecond` | `8` | client sampling rate of the area dimensions |
| `MaxDemandWindows` | `32` | Pareto front cap before the conservative merge |
| `AnalyzerVersion` | `1` | raised when a dimension's meaning changes; older demands read as unknown |
| `BenchmarkVersion` | `2` | the same for device profiles (raised 2026-10-16: four points, one minute) |
| `ScoreWarning` | `70` | below: holds |
| `ScoreLimit` | `100` | above: does not hold |
| `BenchmarkMaxPoints` | `4` | points per sweep, spread geometrically (was `6` doubling; 2026-10-16) |
| `MinFitR2` | `0.98` | linearity gate per sweep |
| `MaxDriftError` | `0.10f` | up vs down slope of the thermal check |
| `NoiseFloorMs` | `1f` | a sweep rising less is flat: R² and drift not read (added 2026-10-16) |
| `MaxAdditivityError` | `0.15f` | mixed-level prediction error |
| `MinRankCorrelation` | `0.8f` | corpus windows, Spearman |
| `MaxPeakError` | `0.25f` | corpus peak, relative |

## Files

Created:
- `Assets/Plugins/BH.SDK/Rules/PerformanceRules.cs`
- `Assets/Plugins/BH.SDK/Models/Meta/LevelDemand.cs` - `AnalyzerVersion`, `Exact`, `Windows` (list of
  float arrays in `DemandDimension` order)
- `Assets/Plugins/BH.SDK/Models/Enums/Meta/DemandDimension.cs` - the twelve dimensions of the spec, in
  the spec's order
- `Assets/Plugins/BH.SDK/Models/Device/DeviceProfile.cs` - the new domain
- `Assets/Plugins/BH.SDK/Utils/Performance/DemandWindows.cs` - window grid, exact span integration
- `Assets/Plugins/BH.SDK/Utils/Performance/ParetoFront.cs` - front + conservative merge
- `Assets/Plugins/BH.SDK/Utils/Performance/LevelDemandCounter.cs` - the count dimensions, SDK only
- `Assets/Plugins/BH.SDK/Utils/Performance/PerformanceScore.cs` - the formula, settings multipliers
- `Assets/Plugins/BH.SDK/Utils/Performance/ReferenceDeviceProfiles.cs` - constants, filled in phase 4
- `Assets/Plugins/BH.SDK/Generators/Performance/StressLevelGenerator.cs` - one synthetic level per
  (dimension, n)
- `Assets/Plugins/BH.SDK/Versions/V<old>/LevelMetaV<old>.cs` + `Migrations/LevelMetaV<old>ToV<new>.cs`
- `Assets/Code/Services/Shared/Performance/LevelDemandAnalyzer.cs` - counts from the SDK + area sampling
- `Assets/Code/Services/Shared/Performance/DeviceProfileService.cs` - load, identity check, fallback
- `Assets/Code/Services/Root/Services/DeviceBenchmarkService.cs` - the stress test
- tests beside each (SDK: `Assets/Plugins/BH.SDK/Tests/`; client: the `Tests/` of the layer)
- `Docs/Issues/LEVEL_PERFORMANCE_HISTORY.md` - calibration and validation measurements
- `DocsPublic/en/docs/1_game/<n>_performance-rating.md` and the `ru` twin

Modified:
- `Assets/Plugins/BH.SDK/Models/LevelMeta.cs`, `Models/Names.cs`, `Versions/ModelGenerations.cs`,
  `Versions/ModelDomains.cs`
- `Assets/Code/Services/GameEditor/Services/EditorService.cs`
- `Assets/Code/Services/Root/Services/ProfileTransfer/ProfileTransferService.cs`
- `Assets/Code/Services/Root/Services/FrameStatsReporter.cs`, `Assets/Code/Services/Shared/Launch/LaunchArgs.cs`
- `Assets/Code/Services/Root/Views/SettingsView.cs`, `Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml`
- `Assets/Code/Services/Shared/Levels/LevelFacts.cs`, `LevelBrowserView.cs`, the menu's `LevelView`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/LevelMetadataView.cs`
- `DocsPublic/values.yaml`, the string YAMLs (`Assets/Addressables/CLAUDE.md` governs them)

## Steps

### Phase 1 - the SDK math (headless, no Unity)

Every step here is verified by `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj` with a
filter on the new classes. Every test carries the three attributes (`.claude/rules/tests.md`).

1. **`PerformanceRules`, `DemandDimension`.** Constants from the table above; the enum in the spec's
   order. Verify: builds.
2. **`DemandWindows`.** `Count(durationSeconds)`, `Bounds(i)` in seconds, and
   `Accumulate(FrameSpan span, int fps, float weight, float[] perWindow)` adding
   `weight * |span ∩ window| / WindowSeconds` to each window the span touches (convert with
   `FrameUtils.ToTime`, the timeline counts from one). Tests: a span covering one window exactly adds 1;
   a two-frame span adds `2/fps/WindowSeconds`; a span over a hop boundary splits by overlap; the sum
   over windows of a long span equals `length / WindowHopSeconds` within float tolerance.
3. **`ParetoFront`.** `Reduce(IReadOnlyList<float[]> windows, int cap, out bool exact)`: drop dominated
   vectors (ties kept once); while above `cap`, merge the pair with the smallest L1 distance into its
   component-wise max. Tests (spec checks 1 and 2): for 1000 random window sets and 100 random
   non-negative `c` each, `max c·x` over the full set equals it over the reduced set when `exact`, and is
   `<=` it when not; the same with `max(c1·x, c2·x)`; output never longer than `cap`; deterministic for
   equal input.
4. **`LevelDemandCounter`.** `Count(Level level, Func<ShapeObject, bool> isOpaque)` returns per-window
   vectors for `Instances`, `Keyframes`, `ParentLinks`, `Colliders`, `Texts`, `Glyphs`, `Effects`,
   `TransparentShapes`, `OpaqueBatches`, `PostPasses`; area dimensions left zero. Walk the objects as
   `GetPeakUsage` does, with authored spans and the same `isOpaque == null` reading (Auto counts
   transparent). `Colliders` only over spans of frames where player collision is on (find how
   `OverlapDetectionProvider` decides that, and read the same level field). `OpaqueBatches` counts
   distinct (material, mesh) per window. Tests: hand-built levels (`MockData`) with known answers per
   dimension; a prefab placement and its materialized copy count the same (spec check 4); adding any
   object never lowers any window (check 3).
5. **`PerformanceScore`.** `Evaluate(LevelDemand demand, DeviceProfile profile, ScoreSettings settings)`
   returning the score, the CPU/GPU-bound flag and the hottest window index; `ScoreSettings` carries
   target fps, render scale, AA mode, effects on/rate, post-processing on, FXAA. Multipliers exactly as
   the spec's list. `null` or stale `AnalyzerVersion` demand returns "unknown", never 0. Tests:
   monotonic in every `x_k` and every `c_k` (check 3); render scale `r` scales pixel terms by `r²`
   exactly (check 4); a demand of all zeros scores `100 * max(c0) / budget`; the bands.
6. **`StressLevelGenerator`.** `Create(DemandDimension k, int n, Baseline baseline)`: a level of length
   `2 * WindowSeconds` whose only varying content is `n` units of `k`, every other dimension held at the
   baseline (a fixed small set of shapes). Shapes for area use a catalog square sized so `n` units cover
   `n * unitArea` of the screen with no camera motion. Test (spec check 5, the SDK half): for every `k`,
   `LevelDemandCounter` over `Create(k, n)` for three `n` changes only dimension `k`.

### Phase 2 - the level's half

1. **Generation.** Read `ModelGenerations.cs`, `CHANGELOG.md` and the git tags. If `LEVEL_DIFFICULTY_PLAN_COMPLETED`
   has already moved `LevelMeta` to a generation that has NOT shipped, this plan may join it
   (`VERSION-BUMP.md`, "An unshipped generation may take another domain") - **stop and ask the author**
   which; do not decide it. Otherwise take `Current + 1` by the full procedure.
2. **`LevelDemand` in `LevelMeta`**, appended last, nullable, key from `Docs/NAMING.md` (SINGLE class:
   `demand`; inside it `analyzer_version`, `exact`, `windows`). Snapshot, migrator (old files get `null`),
   migration test beside the `LevelMetaV1ToV2` one. Then the roslyn-rebuild skill if the generator output
   is stale. Verify: `VERSION-BUMP.md` "Verify" section, as written.
3. **`LevelDemandAnalyzer`** (Services.Shared). `Analyze(Level, GameData, ...)` = SDK counts with the
   real `ShapeShaderResolver` + area dimensions: build frames the way `AgentFrameProbe` does at
   `AreaSamplesPerSecond`, sum the projected area of each alive shape by family (clip to the screen;
   1 = full screen), average per window, then `ParetoFront.Reduce`. **If `AgentFrameProbe`'s
   dependencies cannot be constructed outside the editor scope, stop and report** - moving it is a design
   decision. Test (EditMode): a stress level from phase 1 gives `TransparentArea = n * unitArea` within
   5%; the area dimensions of `Create(k, n)` for a count dimension `k` stay constant (check 5, the client
   half).
4. **Save.** In `EditorService` beside `LevelDuration`: `meta.LevelDemand = analyzer.Analyze(...)`.
   Measure save time on `volcano` and `maze` before and after (the stats overlay or a stopwatch log).
   If the increase is above 20%, halve `AreaSamplesPerSecond` once and re-measure; if still above, stop
   and report the numbers. Verify: save a level, `metadata.json` has `demand` with
   `analyzer_version = 1`.
5. **Unknown on open.** When the game opens a level whose demand is null or stale, compute it in memory
   after the load it already does and keep it for the session; never write it back.

### Phase 3 - the device's half

1. **`DeviceProfile` domain**: `ModelDomains` constant, `[ModelGeneration]` at the constant `Current`
   points at that day (`VERSION-BUMP.md`, "What does NOT need a bump"). Its own file beside
   `settings.json`, written through the same file service. Fields as the spec lists.
2. **`DeviceProfileService`**: load; ignore on identity mismatch or stale `BenchmarkVersion`; fall back to
   `ReferenceDeviceProfiles.For(platform)`. Exclude the file in `ProfileTransferService`. Test: a profile
   with another identity is ignored; transfer export does not contain it.
3. **`DeviceBenchmarkService`**: the stress test exactly as the spec's procedure; takes the busy slot
   (`BusyGateService.TryEnter`) while it writes. Every sweep's raw points and R² go to the log
   (`BHLogger`) so the author can copy them. A sweep below `MinFitR2` or a drift above `MaxDriftError`
   marks the profile untrusted, and an untrusted profile is not used (the reference stands in).
4. **Settings UI**: a "measure this device" button and the result (CPU/GPU-bound, the suggested preset:
   the cheapest `QuickSetupPresets` preset at which `new-zero-demo` scores below `ScoreWarning`). Strings
   through the localization-sync skill, every shipped language.

### Phase 4 - calibration and validation (the author, on devices)

The executor prepares; the author runs. Every number lands in `Docs/Issues/LEVEL_PERFORMANCE_HISTORY.md`
with the device, date and build.

1. **Per-window frame stats.** Extend `--frame-stats` with `--frame-stats-windows`: per
   `WindowHopSeconds`, log the level frame, median CPU-main and GPU time. Test in `LaunchArgsParserTests`.
2. **Reference profiles.** Author runs the stress test on weak Android, mid Android, PC, laptop iGPU
   (Debug build). The executor transcribes the logged coefficients into `ReferenceDeviceProfiles` and
   records every sweep's R² (check 6) and drift.
3. **Additivity** (check 7): three mixed stress levels (transparent + effects; transparent + passes;
   all), generated by `StressLevelGenerator`, run on each device with `--frame-stats-windows`.
   Predicted vs measured within `MaxAdditivityError`; record the Jensen gap of check 8.
4. **Corpus** (check 9): `TestLevels/BotCorpus` + `new-zero-demo` on each device. Compute Spearman per
   level, peak error, and the hold/not-hold confusion matrix. Pass: `MinRankCorrelation`,
   `MaxPeakError`, zero false "holds".
5. **A failing check stops the plan.** Record the measurement, name the failed check, mark the plan
   `_FAILED` or hand back to the author; do not retune constants until it passes.

### Phase 5 - showing it

1. `LevelFacts`: a performance band fact, filterable; unknown is its own value.
2. `LevelBrowserView` and the menu's `LevelView`: a band indicator; the type slot stays one line
   (`LEVEL_BROWSER.md`), so the indicator goes in the badge row, `.uxml`/`.uss` by
   `.claude/rules/ui-toolkit.md`.
3. `LevelMetadataView`: the score on the current device and the reference ones, and the three hottest
   windows as timestamps.
4. DocsPublic: a page in `en` and `ru` (what the score means, the bands, the stress test, why a transfer
   drops the profile); thresholds through `values.yaml`, not typed.

> **Phase 5 amended by the author, 2026-10-17**, after the phone runs:
> - Five bands instead of three, shown as a five-bar gauge on every surface (`GaugeBars`): five bars
>   are "runs smoothly" (`PerformanceRules.ScoreWarning`), and `ScoreHeavy` and `ScoreSevere` split the
>   old heaviest band in three. A band is never stored, so the enum was renumbered with no bump. (A
>   first cut put five bars under 40 and read 4 of 5 for a smooth level on a fast PC; history, table 2.)
> - The stress test asks first in a window (close other apps, a charger, hands off) and shows its
>   result in the same window: the demo level's gauge, what limits the device, the preset, the
>   player's levels per band, Measure Again.
> - An untrusted profile is used anyway (`DeviceProfile.IsUsable` no longer reads `Trusted`); the
>   flag only advises measuring again. Check 6 and the drift check still decide `Trusted`.

## Verification

- Phase 1: `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj --filter "FullyQualifiedName~Performance|FullyQualifiedName~ParetoFront|FullyQualifiedName~DemandWindows|FullyQualifiedName~StressLevel"`
  - all green, new test count reported.
- Phase 2: `VERSION-BUMP.md` "Verify" in full; Pinpoint run of the analyzer tests (`Docs/TESTING.md`);
  an old-generation `metadata.json` still opens.
- Phase 3: Pinpoint assemblies for Services.Shared and Services.Root.
- Phase 4: the history file has every device, every check's number and its verdict.
- By hand (the author): run the stress test on a phone; open the level browser and see bands; open a
  heavy corpus level in the editor and see the hot windows match where the overlay's frame time spikes.

## Out of scope

As the spec's "Out of scope". Also: no change to `FrameCapacities` or the capacity profiles; the score
is advisory and never blocks opening or publishing a level.
