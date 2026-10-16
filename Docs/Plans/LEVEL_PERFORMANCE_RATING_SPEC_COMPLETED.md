# Level performance rating

**Goal**: before a level is played, the game says how heavy it is to RUN on this device, as one
dimensionless score where 100 means "exactly the frame budget at the target frame rate". It is computed
from two parameter sets that never meet on disk: what the level demands, and what the device can do.

The executable sequence is `LEVEL_PERFORMANCE_RATING_PLAN_COMPLETED.md`. This file is the design it executes and
the argument for why the design is right; the plan does not restate it.

## Decisions taken with the author (2026-10-13)

| Question | Decision |
|---|---|
| Who consumes it | all three: the author in the editor, the player before a run, a future server/moderation |
| Output | a dimensionless score built from per-entity coefficients against a frame budget |
| Time aggregation | the PEAK over a sliding window, not the mean: one second of freeze breaks a rhythm run, a mean hides it |
| Stored or computed | the SCORE is never stored; only its two inputs are |
| Where the level's half lives | a new model inside `LevelMeta`, computed analytically at save |
| Where the device's half lives | a new model of the client's own, written by a device stress test |
| When the stress test runs | by hand, from the graphics settings; until then a shipped reference profile stands in |
| Graphics settings | enter analytically (multipliers and switches), so one stress test answers every preset |

## The model

```
LevelDemand (in LevelMeta)      DeviceProfile (client, own file)      graphics settings
  x_k(w): what window w asks      c_k: ms per unit of k                 s_k: multipliers / switches
              \                           |                                   /
               +-------------------- score on open ------------------------+
```

### Demand dimensions `x_k`

Each is a MEAN over the window (seconds), in a physical unit. A mean, not a max, because the score
predicts the mean frame time of a window and a mean of a linear function is the function of the means
(exact, see "Why it is right", 2).

| Dimension | Unit | Source | Why it costs |
|---|---|---|---|
| `Instances` | alive objects | spans | `BuildIdsJob`, `BuildInstancesJob` per alive object |
| `Keyframes` | keyframes in alive objects' tracks | spans + slice sizes | `FindBoundIndexes` scans linearly |
| `ParentLinks` | sum of chain depth over alive objects | spans + parents | `BuildInstancesParentingJob` walks each chain |
| `Colliders` | alive collider shapes, on frames with player collision only | spans | `OverlapDetectionProvider` broadphase + triangles |
| `Texts` | alive texts | spans | `TextComposeJob`, one `UniTextWorld` each |
| `Glyphs` | visible glyphs | text content | glyph quads |
| `Effects` | alive effect instances | spans | per-instance VFX dispatch over `EffectRules.ParticleCount_Max` (`EFFECTS_PLAYBACK.md`) |
| `TransparentShapes` | alive transparent shapes | spans + `ShapeShaderResolver` | one draw call each, depth-sorted |
| `OpaqueBatches` | distinct (material, mesh) among alive opaque shapes | spans + resolver | one draw call per batch |
| `TransparentArea` | sum of on-screen area of transparent shapes, 1 = full screen | sampled frames | overdraw; the phone GPU is fragment-bound (`SHADER_HISTORY.md`, `CAMERA_LETTERBOX_HISTORY.md`) |
| `OpaqueArea` | the same for opaque shapes | sampled frames | early-Z bounds it near 1, still fill |
| `PostPasses` | active full-screen post-processing passes | post-processing track | each is a full-screen pass |

Every dimension carries BOTH a CPU and a GPU coefficient in the device profile; the stress test fits
both and most of one side come out near zero. That is a measurement, not an assumption.

**The count dimensions are exact and SDK-only**: the mean of "alive" over a window is
`sum over objects of |span ∩ window| / |window|`, computed from spans with no simulation. An object that
lives two frames is counted exactly, which sampling would miss - this is a bullet hell. The SDK uses the
authored span (`FrameSpanFitMath` lives in Core), which can only be wider than the resolved one, so a
server's recount is an upper bound of the client's, never lower.

**The area dimensions are sampled in the client**: they need transforms, parents and the camera, which
live in GamePlayer (`FrameMath`, `LevelFrameStateBuilder`) and Core (`CameraMath`). They are sampled at
`PerformanceRules.AreaSamplesPerSecond` and averaged per window.

### Windows and their compression

Windows are `PerformanceRules.WindowSeconds` long, advanced by `PerformanceRules.WindowHopSeconds`.
`LevelDemand` does not store every window: it stores the **Pareto front** - the windows no other window
dominates in every dimension - capped at `PerformanceRules.MaxDemandWindows` by a conservative merge
(two windows replaced by their component-wise maximum). It carries `Exact = false` when a merge happened,
and `AnalyzerVersion` so a change to what a dimension means turns stale demands into "unknown".

### The score

```
T_cpu(w) = c0_cpu + sum_k c_cpu_k * s_k * x_k(w)
T_gpu(w) = c0_gpu + sum_k c_gpu_k * s_k * x_k(w)
T(w)     = max(T_cpu(w), T_gpu(w))                    CPU and GPU pipeline: max, not sum
Score    = 100 * max_w T(w) / (1000 / targetFps)
```

Bands, owned by `PerformanceRules`: below `PerformanceRules.ScoreWarning` it holds, up to
`PerformanceRules.ScoreLimit` (100) it is tight, above it does not hold.

Settings multipliers `s_k`:
- render scale `r`: every area dimension and `PostPasses` times `r²` (cost is per pixel);
- anti-aliasing: the area dimensions take the profile's measured factor for that mode;
- effects off: `Effects` times 0; effects at a fixed rate `e`: times `e / targetFps`;
- post-processing off: `PostPasses` times 0, plus one pass if FXAA forces the pass back on;
- target frame rate: the budget, `1000 / targetFps` ms.

### `DeviceProfile`

A new domain in its own file in the player's data, so no bump (Rule 11, "a wholly new model"). It holds
`BenchmarkVersion`, the device identity it was measured on (model + GPU name), the native resolution, `c0`
and `c_k` for both sides, one area factor per anti-aliasing mode, and each fit's R² and the drift check.
A profile whose identity does not match the running device is ignored - **it is excluded from profile
transfer** (`DocsPublic/en/docs/1_game/14_profile-transfer.md`), a phone's numbers mean nothing on a PC.

Until a stress test has run, the platform's **reference profile** stands in: constants in the SDK,
measured by the author on the reference devices (weak Android, mid Android, PC, laptop iGPU). The server
uses the same constants.

### The stress test

Run from the graphics settings. Builds synthetic levels in memory (an SDK generator, so tests and the
benchmark share them), plays each through the real `LevelPlayer`, and for each dimension:

1. holds every other dimension at a fixed baseline;
2. raises `n` geometrically from a small start until the measured time passes twice the budget or the
   capacity profile's ceiling, at most `PerformanceRules.BenchmarkMaxPoints` points;
3. at each point warms, then takes the median CPU-main and GPU frame time from `FrameTimingManager`
   (not fps: vsync quantizes fps, it does not quantize work);
4. fits `T = c0 + c * n` by least squares, separately for CPU and GPU.

The whole test is bounded to `DeviceBenchmarkService.MaxRunSeconds` (the author's limit, 2026-10-16):
each point gets the time left over the points left, never fewer than a minimum of frames, and a run
past the limit writes nothing.

`TransparentArea` is swept down again afterwards; the two slopes are the thermal drift check. Where
`FrameTimingManager` reports unsupported (some GLES devices), the test falls back to the frame interval
with vsync off and fits the CPU side only into one combined coefficient; the profile records which.

## Why it is right

The first four are provable and are pinned by headless SDK tests. The rest are experiments whose pass
criteria are fixed in advance.

1. **The compression is exact.** For any non-decreasing function `f`, `max over all windows f(x)` is
   attained on the Pareto front: if `w` is dominated by `v`, then `f(w) <= f(v)`. `T(w)` is
   non-decreasing in `x` for every profile with `c >= 0`, including the `max(T_cpu, T_gpu)` form - and
   for any future nonlinear model that stays monotone. So storing the front loses nothing for ANY device.
2. **The merge is conservative.** A merged window dominates both originals, so the max over the reduced
   set is `>=` the true max: an over-estimate, never an under-estimate. `Exact` says which happened.
3. **Monotonicity.** Adding an object, a keyframe, an effect or a pass never lowers the score; raising
   any `c_k` never lowers it. Both follow from `c >= 0`, `s >= 0` and (1).
4. **Invariants.** A prefab placement scores as its materialized objects; the same level at another fps
   with the same length scores the same (windows are in seconds); render scale `r` multiplies the pixel
   terms by exactly `r²`; the analyzer is deterministic.
5. **Identifiability.** The benchmark design is one-factor-at-a-time, so its design matrix is diagonal
   and no coefficient can absorb another's cost. This is checked, not assumed: the analyzer run over each
   generated stress level must show every off-axis dimension constant.
6. **Linearity.** R² at or above `PerformanceRules.MinFitR2` on every sweep and residuals without a
   trend. A sweep that fails it means that dimension is not linear, and the model is wrong for it - a stop,
   not a refit. **A flat sweep is exempt**: one whose fitted line rises less than
   `PerformanceRules.NoiseFloorMs` across its whole range costs nearly nothing on the device, its R² is the
   noise of the medians, and an error of under that floor at the sweep's largest load is what the
   coefficient can carry. The thermal check is exempt the same way when both of its passes are flat
   (decided 2026-10-16, delegated by the author, after the Editor runs of the history's section 0).
7. **Additivity.** Mixed stress levels (transparent + effects + passes): measured within
   `PerformanceRules.MaxAdditivityError` of predicted, or missing it by less than
   `PerformanceRules.NoiseFloorMs` (`PerformanceValidation.PassesAdditivity`). Otherwise an interaction
   term is needed. The floor is the author's decision of 2026-10-17: on a fast PC the whole mix is a
   1.5 ms frame, where a 0.4 ms drift of the base alone is 26%.
8. **The known under-estimate.** `max(mean CPU, mean GPU) <= mean(max(CPU, GPU))` (Jensen): when the
   bound side flips inside a window, the model under-reads. Measured in (7) and (9); small when one side
   dominates, which the measurements to date say the GPU does on phones.
9. **Real levels.** The bot corpus and `new-zero-demo` on every reference device, through a per-window
   `--frame-stats` log: Spearman rank correlation of predicted vs measured windows at or above
   `PerformanceRules.MinRankCorrelation`, peak error within `PerformanceRules.MaxPeakError`, and **no
   level predicted to hold that does not** - a false "it runs" costs a player a run, a false "heavy"
   costs a glance. A level whose measured windows spread less than `PerformanceRules.NoiseFloorMs`
   (90th percentile less 10th, `WindowComparison.IsFlat`) skips the rank gate: its order is the order
   of noise, and the peak and the bands still decide (the author's decision of 2026-10-17, after the
   PC's demo, history table 3).

## Out of scope

- Memory and load time. A different axis; `TEXTURES_HISTORY.md` declines a memory budget on purpose.
- Lowering quality automatically. The score can say "Economy would hold"; it does not switch.
- Server recomputation of the area dimensions. The SDK recounts the count dimensions (an upper bound);
  porting transform evaluation to the SDK is its own plan.
- A per-frame cost curve on the editor's timeline. The first version lists the hottest windows.
- iOS reference profiles. Added when a device is available; the platform uses the mid Android one until
  then.
- Fitting coefficients from players' real runs.
