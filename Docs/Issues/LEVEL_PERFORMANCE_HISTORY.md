# LEVEL_PERFORMANCE_HISTORY

> **Status:** closed, 2026-10-17, with the plan (`LEVEL_PERFORMANCE_RATING_PLAN_COMPLETED`). Two
> reference devices measured (a Redmi Note 12 Pro, an RTX 4060 Ti PC), two shipped as estimates; a new
> device run goes into the tables below as before.

The calibration and validation record of the level performance rating: every stress test run on a
reference device, every check of the spec's "Why it is right" list with its number and verdict. The
design is `Docs/Plans/LEVEL_PERFORMANCE_RATING_SPEC_COMPLETED.md`; what the code does is
`Docs/Architecture/PERFORMANCE_RATING.md`.

Every entry carries the device, the date and the build (`gv` plus the commit). A failing check stops
the plan (phase 4, step 5): record it here, name the check, and do not retune a constant until it
passes.

## 0. Editor smoke runs (not a reference device)

2026-10-15, gv 1.2.0 (uncommitted work), Unity Editor Play mode, unfocused, 1577x887, RTX 4060 Ti,
target 165 fps (budget 6.06 ms). Two full runs; the second after the fixes below. Scope: proves the
procedure runs end to end in the Editor; says nothing about any device's coefficients.

- **Run 1** hung the Editor in `PoolFor` (opaque batches: no pool reaches 512, the loop never ended) and
  asserted "Time can't be negative" (the analyzer built frames on time zero while the avatar's inframe
  effects carried the session clock). Both fixed.
- **Run 1** also cut `Colliders` and `TransparentShapes` to one point: their 8192-slot pool alone passed
  twice the budget. A sweep now keeps at least three points.
- **Run 2**: finished, wrote an untrusted profile. Linear with R² >= 0.98 on Instances (cpu 0.000878
  ms/object), Texts (0.0124 ms/text), Glyphs (0.000865 ms/glyph), OpaqueBatches, TransparentShapes (gpu)
  and PostPasses (gpu). Below 0.98 on every sweep whose whole rise was under about 1 ms: Keyframes (flat,
  R² 0.03), ParentLinks 0.87, Effects 0.87, Colliders 0.96, both areas about 0.90. Drift 0.41 (area
  gpu slope 0.085 up, 0.050 down, both under 1 ms of total rise).
- **Run 3** (2026-10-16, same machine, after the mixes were added): finished, untrusted again. The
  three mixes, each part clamped at its sweep's largest count (half a budget needs more than the sweeps
  reach here): area 32 + effects 64 predicted 6.18 ms measured 6.54 (error 0.054); area 32 + passes 12
  predicted 5.33 measured 5.94 (0.103); all three predicted 6.25 measured 6.77 (0.077); Jensen gap 0
  on all. All within `MaxAdditivityError`, but the CPU base (5.2 ms of Editor) is most of every number,
  so this says the procedure runs, not that this device is additive. Drift 1.75: the unfocused Editor's
  area sweeps moved by about 0.3 ms both ways, on a GPU side under 1.3 ms.
- **Decided 2026-10-16 (check 6):** a sweep rising less than `PerformanceRules.NoiseFloorMs` is flat
  and passes; so does a thermal check whose passes are both flat. Against run 3 that leaves one failure,
  `OpaqueBatches` (R² 0.96 over a 2 ms rise: flat to 64 batches, then climbing). The question as it was
  asked:
- **Open question for the spec (check 6):** a dimension that costs nearly nothing on a device has no
  slope to fit, so its R² is noise and `MinFitR2` fails it; the same holds for the drift check on a
  device where area is nearly free. Not changed: it decides what "trusted" means.

## 0a. Device runs that produced no profile

- **Redmi Note 12 Pro (2209116AG, sm6150), 2026-10-16**, gv 1.2.0 uncommitted, Debug, installed by
  Patch And Run, target 120 fps. The text sweeps flooded the log with UniText errors (the embedded
  NotoSans had no payload: a Patch build ships none, `Docs/TROUBLESHOOTING.md`, "Builds"), the error
  window came back after each, and the author left the app. The logcat buffer kept only the last 11
  seconds, no `[benchmark]` line among them. Scope: says nothing about the device; rerun from a full
  build. It also asked for an on-screen readout and a one-minute limit, both built the same day.
- **The same phone, a full build, 2026-10-16** (Vulkan, 2400x1080, target 120 fps, budget 8.33 ms):
  finished in 46.2 s, untrusted. Three faults of the PROCEDURE, not of the device, fixed the same day, so
  the run is no reference profile:
  - **The CPU side read 0 at every GPU-bound point**: the median of `cpuMainThreadFrameTime` minus
    `cpuMainThreadPresentWaitTime`, clamped at zero, and real only where the CPU dominated (Glyphs
    15-31 ms, Texts at 512). Which `FrameTiming` field holds the main thread's work here is open; every
    point now logs a `[benchmark] raw` line with all of them, and the next run decides.
  - **Colliders measured nothing**: its 16384-slot pool overflowed this device's frame maximum (16384
    instances) at the first point, and an overflowed point ended the sweep. Instances lost its fourth
    point the same way (64206 required). A sweep now halves its range until it fits.
  - **Every sweep stopped at three points**: the GPU base, 13.7 ms, was already past the absolute "twice
    the budget" stop, so the rises were 1-3 ms against a GPU that wobbles 12-19 ms on flat dimensions
    (Keyframes 13.9 / 17.4 / 13.6 / 17.3). The stop is now relative to the sweep's first point.
  - The rest, for the record: drift 1.764; mixes 0.049 / 0.33 / 0.05; area factors
    [1, 0.27, 1.10, 0.35, 1.48]. A GPU wobbling 3 ms on a flat sweep may fail check 6 on any phone:
    open until a run with the fixes says otherwise.
- **The same phone, with those fixes, 2026-10-17**: finished in 51.7 s, untrusted, and the raw lines
  answered both open questions. Two more faults of the procedure, fixed the same day:
  - **The whole run played at 30 fps**: the frame interval was 33.3 ms at every point that fit in it.
    The neutral ground wrote `targetFrameRate = -1`, which a phone reads as its own 30
    (`FramerateReadout.MobileDefault`), not as "no cap". A GPU idle two thirds of the time is clocked
    down, which fits the 10.7-13.7 ms empty-level GPU and the 3 ms wobble. A phone now runs the stress
    test at the display's fastest rate (`FramerateTarget.ScreenHz`).
  - **The present wait is NOT inside `cpuMainThreadFrameTime` here**: main + wait matched
    `cpuFrameTime` at every point (empty level 13.30 + 20.30 vs 33.15; Colliders 684 24.97 + 7.86 vs
    33.28), so subtracting it zeroed or halved the CPU side. `FrameTimingWork.CpuMs` decides per frame
    by which of main or main + wait matches `cpuFrameTime`.
  - **Two levels overflowed the frame** before the fallback halved the range (Instances 64000 needed
    64206 instances, Colliders 16000 needed 16590, the phone's maximum is 16384), each logging a
    capacity error. A sweep's range is now cut to the device's maximum before it starts, and a level
    that cannot fit is never loaded.
  - For the record: the empty level's main thread took 13.3 ms at 30 fps, over the 8.33 ms budget by
    itself; drift 1.743; mixes 0.33 / 0.29 / 0.39, all FAIL. None of it is a reference: every number
    was taken on a down-clocked GPU.
- The next run of the same phone, with those fixes, measured cleanly: tables 1 and 2, "mid Android".

## 1. Reference profiles (check 6, linearity, and the drift check)

One row per reference device, copied from the `[benchmark]` lines of its log. The coefficients go into
`ReferenceDeviceProfiles` in the SDK; this table keeps the R² of every sweep and the drift.

| Device | Date | Build | GPU timing | Lowest R² (sweep) | Drift | Trusted |
|---|---|---|---|---|---|---|
| weak Android | - | - | - | not measured: the shipped profile is an estimate scaled from the Redmi below | - | - |
| mid Android: Redmi Note 12 Pro (2209116AG, Adreno 618, 2400x1080, 120 Hz) | 2026-10-17 | gv 1.2.0 uncommitted, Debug, Vulkan | yes | **0.876 (OpaqueArea), 0.968 (Instances): FAIL** | 0.026 | no |
| the same, repeated 5 minutes later | 2026-10-17 | the same build | yes | **0.9585 (Effects), 0.9586 (Instances): FAIL** | 0.028 | no |
| PC: RTX 4060 Ti, B650 EAGLE, 1920x1080 | 2026-10-17 | gv 1.3.0 TEST, Debug, D3D12 | yes | 0.9906 (TransparentShapes, CPU); every GPU sweep flat | 1.607, flat both ways: pass | yes |
| the same PC, repeated | 2026-10-17 | the same build | yes | 0.9908 (TransparentShapes, CPU); flat: Keyframes, ParentLinks, Effects, OpaqueBatches, both areas, PostPasses | 0.259, flat both ways: pass | yes |
| laptop iGPU | - | - | - | not measured: the shipped profile is an estimate scaled from the PC above | - | - |

Shipped as `ReferenceDeviceProfiles` on 2026-10-17: `MidAndroid` from the Redmi's repeat (its sweep
slopes and fits as logged, `Trusted` false), `Pc` from the PC's last trusted profile on disk (measured
2026-10-16 21:17 UTC, drift 0.105, area factors [1, 1.59, 1.59, 2.41, 1.65]). The two estimates and their
factors: the SDK's `Docs/PERFORMANCE_RATING.md`, "Reference devices".

The Redmi run, 2026-10-17 (47.1 s, target 120 fps, budget 8.33 ms; no capacity error, frame interval
8.3-16.7 ms): empty level CPU 12.62 / GPU 8.91 ms. Every sweep's dominant side, R² and rise in ms:
Instances CPU 0.968 / 6.38, Keyframes CPU 0.984 / 1.98, ParentLinks CPU 1.000 / 0.61, Colliders CPU
1.000 / 27.0 (capped at 8000), Texts CPU 0.999 / 10.6, Glyphs CPU 0.981 / 83.3, Effects GPU 0.994 / 8.83,
TransparentShapes GPU 0.993 / 25.0, OpaqueBatches GPU 1.000 / 0.52, TransparentArea GPU 0.990 / 6.04,
OpaqueArea GPU 0.876 / 1.17, PostPasses GPU 0.992 / 12.7. Area factors [1, 1.74, 3.00, 3.05, 1.36]
(8x MSAA costing what 4x does fits an Adreno 618 without 8x).

- **Instances fails on shape, not noise**: CPU 12.65 / 12.27 / 13.29 / 18.61 ms at 514 / 1601 / 5054 /
  16014 objects, three times the per-object cost in the upper half. A phone clocking its CPU to the
  load would bend it this way; one run cannot tell that from a real cost curve.
- **OpaqueArea fails by 0.17 ms over the noise floor**: GPU 8.71 / 8.87 / 9.49 / 9.94 ms, monotonic but
  bent, the whole sweep 1.17 ms against `PerformanceRules.NoiseFloorMs`.
- Scope: one phone, one run. Says nothing yet of a PC, and nothing of whether a repeat run passes.

**The repeat, 5 minutes later, same build** (49.0 s, no capacity error; empty level CPU 11.66 / GPU
8.01 ms; area factors [1, 1.58, 3.16, 3.15, 1.09]):

- **Instances failed again**, 0.9586, with a different shape: CPU 12.26 / 14.39 / 15.71 / 20.42 ms, the
  bend now at the bottom, not the top. Two runs, two bends: the per-object cost wobbles about 1-2 ms
  on a 12 ms main thread, more than the 6-8 ms the sweep rises can average out over four points.
- **The other failure moved**: OpaqueArea passed (0.997) and Effects failed (0.9585, GPU 10.32 /
  10.14 / 10.85 / 17.82 ms, 0.994 the run before). Both runs pass every other sweep. A four-point R²
  sits that close to `PerformanceRules.MinFitR2` here.
- **The slopes repeat better than the R²**: within 3% for TransparentShapes, TransparentArea,
  PostPasses and Keyframes; 10-17% for Instances, Colliders, Texts, Effects; 45-49% for OpaqueArea
  (a 1-2 ms sweep) and Glyphs (capped at 56212 the first run, 38530 the second, the first bending
  upwards to 105 ms).
- Where the GPU passes the frame interval, the main thread's time rises with it (the area-factor
  points: main 15.0 / 17.1 / 18.3 / 21.7 ms as the GPU went 13.0 / 16.1 / 18.0 / 24.2): there the
  CPU side carries the GPU's back-pressure. The gate reads the dominant side, so no sweep fit here
  was decided by it.
- Scope: this phone, two runs of one build. Check 6 fails on Instances both times; whether it is
  this phone or every phone needs another device.

## 2. Additivity (check 7) and the Jensen gap (check 8)

Three mixed stress levels per device (`StressLevelGenerator.CreateMix`), measured by the stress test
itself after its sweeps: one `[benchmark] mix` line each, predicted against measured, relative error
against `PerformanceRules.MaxAdditivityError`, and the Jensen gap over the sampled frames.

| Device | Level | Predicted ms | Measured ms | Error | Jensen gap |
|---|---|---|---|---|---|
| Redmi Note 12 Pro | TransparentArea 21 + Effects 29 | 17.255 | 17.000 | 0.015 | 0 |
| Redmi Note 12 Pro | TransparentArea 21 + PostPasses 4 | 17.721 | 19.128 | 0.074 | 0 |
| Redmi Note 12 Pro | TransparentArea 21 + Effects 29 + PostPasses 4 | 21.860 | 23.526 | 0.071 | 0 |
| the same, repeated | TransparentArea 22 + Effects 33 | 16.499 | 17.858 | 0.076 | 0 |
| the same, repeated | TransparentArea 22 + PostPasses 4 | 16.871 | 19.588 | 0.139 | 1.12 |
| the same, repeated | TransparentArea 22 + Effects 33 + PostPasses 4 | 21.101 | 24.438 | 0.137 | 1.19 |
| PC (RTX 4060 Ti) | TransparentArea 32 + Effects 64 | 2.056 | 1.706 | **0.205** | 0 |
| PC (RTX 4060 Ti) | TransparentArea 32 + PostPasses 12 | 1.907 | 1.539 | **0.239** | 0 |
| PC (RTX 4060 Ti) | TransparentArea 32 + Effects 64 + PostPasses 12 | 2.142 | 1.899 | 0.128 | 0 |
| PC, repeated | TransparentArea 32 + Effects 64 | 1.624 | 1.424 | 0.14 | 0 |
| PC, repeated | TransparentArea 32 + PostPasses 12 | 1.720 | 1.365 | **0.26** | 0 |
| PC, repeated | TransparentArea 32 + Effects 64 + PostPasses 12 | 1.725 | 1.653 | 0.044 | 0 |

**The PC's two mix failures are its CPU base, not additivity.** All three mixed dimensions were flat on
the PC (the GPU rose 0.08-0.25 ms over whole sweeps), so each mix took its sweeps' largest counts and
predicted almost nothing above the base: 0.25 ms. The base itself was the first point measured, 1.81 ms
over 21 frames at a 2.0 ms interval; every empty level later in the run read 1.40-1.44 ms. The misses,
0.35 and 0.37 ms, are that drift, under `PerformanceRules.NoiseFloorMs`, and a relative error over a
2 ms total makes them 20%. Scope: one PC run, 10.3 s, no capacity error.

The repeat failed one mix the same way (0.26 relative, 0.355 ms). **The author's decision, 2026-10-17:
a mix passes when it misses by less than `PerformanceRules.NoiseFloorMs`** as well as within
`MaxAdditivityError` (`PerformanceValidation.PassesAdditivity`), the floor check 6 already reads. All
six PC mixes pass under it; the Redmi's six passed the relative test alone.

**Why the demo level reads 4 of 5 on this PC**, asked by the author after the repeat: at its heaviest
window (163 s) the profile predicts 3.14 ms of CPU, 1.61 of it the empty frame and 1.20 the 704 colliders
alive there, against a 6.06 ms budget at 165 fps: score 51.9, `Holds`. Five bars then needed under 40
of the score (2.42 ms at 165 fps), which a level with that many colliders cannot reach on any CPU whose
empty frame is 1.6 ms; Dashcore and the tutorial read 31 (five bars). **The author moved the scale the
same day**: five bars are "runs smoothly" (under `PerformanceRules.ScoreWarning`), and the heavy end
splits at `ScoreHeavy` and `ScoreSevere`; the demo reads five bars on this PC since. The author saw drops
to 120 fps (8.3 ms) while the prediction says 318 fps at the peak: unmeasured, and the reason check 9
(`--frame-stats-windows`) exists.

## 3. Real levels (check 9)

`TestLevels/BotCorpus` and `new-zero-demo` on every reference device, through `--frame-stats-windows`:
one `[frame-stats-check]` line per level when it closes. Spearman per level against
`PerformanceRules.MinRankCorrelation`, peak error against
`PerformanceRules.MaxPeakError`, and the hold/not-hold confusion matrix - a false "holds" fails the
check outright.

| Device | Level | Spearman | Peak error | Predicted band | Measured band |
|---|---|---|---|---|---|
| PC: RTX 4060 Ti, 165 Hz, own trusted profile, 2026-10-17 | `new-zero-demo` | 0.594, flat (spread under the floor): pass since the flat rule | 0.033 | Holds | Holds |

**The PC's demo run** (gv 1.3.0 TEST Debug, `--level new-zero-demo --game --frame-stats-windows`, 222 s,
742 windows compared): the peak lands, 3.04 ms predicted at 174.5 s against 2.94 ms measured at 142 s, no
false hold, Jensen gap 0. The frame held the 165 fps cap the whole run (average 6.1 ms, p99 6.1, worst
frame 15.3 ms, none over 20 ms), so the drops to 120 fps the author saw on this PC earlier were not this
level. Spearman fails on a flat level: the measured CPU median moved between 2.1 and 2.6 ms over the whole
level (10-second medians; every hop between 1.82 and 3.10), less than `PerformanceRules.NoiseFloorMs`, so
the ranks of 742 windows are mostly the ranks of noise - the shape check 6 meets on a flat sweep. The
author decided the same day that a flat level skips the rank gate (spec check 9).

The bot corpus (`BotCorpusTests`, PlayMode) after the format change, 2026-10-17, in the author's
unfocused Editor: 5 of 35 cases ran before the run stopped with the Editor out of Play mode - maze@1234
Reflex 18 hits, ReflexNoPredict 42, Warm 1; maze@8675309 Reflex 14, ReflexNoPredict 35, each over the
full 18996 ticks. The levels load and play to the end under the new metadata; the hit counts sit in the
range `Docs/Bots/REFLEX_BOT.md` records. Scope: maze only; the other four levels were not reached. Scope:
one level on one fast PC; says nothing of a level that moves the frame by more than the floor.

## 4. Save time (plan phase 2, step 4)

The gate is 20% of the save time on `volcano` and `maze`; above it `PerformanceRules.AreaSamplesPerSecond`
is halved once. The first table is the measurement INSIDE the save, as the plan built it; the gate failed
and the author chose to move it after the save (the last part of this section).

| Level | Save before (ms) | Demand measurement (ms) | Increase | Verdict |
|---|---|---|---|---|
| volcano | 1482 / 1864 / 1513 | 6908 / 7519 / 7416 | about 4.9x | **fails** |
| maze | 346 / 214 / 363 | 4529 / 3991 / 4008 | about 13x | **fails** |

2026-10-16, gv 1.2.0 (uncommitted work), Unity Editor Play mode, the in-game editor, three explicit
saves each, warm. "Save before" is the whole `EditorService.Save` (stopwatch around the call) minus the
logged demand measurement, which runs inside the main-thread freeze, so the freeze grows by all of it.

Where the time goes, one `Analyze` against `LevelDemandCounter.Count` alone on the open level:

| Level | Length | Objects | Area samples | Count (SDK) | Analyze |
|---|---|---|---|---|---|
| volcano | 237 s | 16058 | 1892 | 44 ms | 6917 ms |
| maze | 317 s | 5786 | 2533 | 13 ms | 4041 ms |
| dashcore | 76 s | 1972 | 611 | 5 ms | 833 ms |

The counts cost nothing; the area sampling is 1.4-3.7 ms per built frame, linear in the samples. Halving
`PerformanceRules.AreaSamplesPerSecond` (the plan's one allowed retry) halves only that: volcano would
still add about 3.5 s to a 1.5 s save, maze about 2 s to 0.3 s. Not tried, since the measurement says it
fails; the plan stopped here (phase 2, step 4) for the author's decision.

The same session re-saved every level that needs a demand on disk: the five of `TestLevels/BotCorpus`
(level.json changed only in `hints` and float spelling) and the three built-in levels (`new-zero-demo`,
`tutorial`, `dashcore`; their level.blob byte-identical). Other saves: party 2427 ms total (2207 demand),
quaternions 2444 (2081), weathergirl 4942 (4422), new-zero-demo 3828 (2866), tutorial 910 (815),
dashcore 1082 (844).

**After the save, a slice per frame (the author's choice, the same day).** `LevelDemandMeasureService`,
`SliceBudgetMs` a frame, written to metadata.json when done. volcano, the same Editor session shape,
three saves:

| Save | Save (ms) | Measured over | Wall time | Worst frame meanwhile |
|---|---|---|---|---|
| 1 | 1425 | 1326 frames | 33.2 s | 793 ms (first use: the second builder's buffers) |
| 2 | 1294 | 1314 frames | 26.8 s | 143 ms |
| 3 | 1581 | 1609 frames | 46.0 s | 788 ms |

The save is back to its own cost (1.3-1.6 s against 8.4-9.4 s). The 790 ms frames of saves 1 and 3 fell
on the moments the measuring script called `execute_code`, which compiles C# on the Editor's main thread;
save 2 had no such call. The wall time is an unfocused Editor's, which runs about 30 frames a second.
The demand written equals a one-go `Analyze` of the same state exactly (0 of 384 values differ), and
`Step_ASampleAtATime_EqualsMeasuringInOneGo` pins it. Between two sessions the area values move a
little (opaque area 5.699 against 5.702 in one window): a level with no seed of its own plays a fresh
seed per load, and its random positions with it. A level opened with no demand was measured for the
session only, and its file was not touched.
