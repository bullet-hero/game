# LEVEL_PERFORMANCE_HISTORY

> **Status:** open, 2026-10-15. The rating is built (`LEVEL_PERFORMANCE_RATING_PLAN`, phases 1-3 and 5);
> no device has been measured yet, so every section below waits for its numbers.

The calibration and validation record of the level performance rating: every stress test run on a
reference device, every check of the spec's "Why it is right" list with its number and verdict. The
design is `Docs/Plans/LEVEL_PERFORMANCE_RATING_SPEC.md`; what the code does is
`Docs/Architecture/PERFORMANCE_RATING.md`.

Every entry carries the device, the date and the build (`gv` plus the commit). A failing check stops
the plan (phase 4, step 5): record it here, name the check, and do not retune a constant until it
passes.

## 1. Reference profiles (check 6, linearity, and the drift check)

One row per reference device, copied from the `[benchmark]` lines of its log. The coefficients go into
`ReferenceDeviceProfiles` in the SDK; this table keeps the R² of every sweep and the drift.

| Device | Date | Build | GPU timing | Lowest R² (sweep) | Drift | Trusted |
|---|---|---|---|---|---|---|
| weak Android | | | | | | |
| mid Android | | | | | | |
| PC | | | | | | |
| laptop iGPU | | | | | | |

## 2. Additivity (check 7) and the Jensen gap (check 8)

Three mixed stress levels per device, played with `--frame-stats-windows`: predicted against measured
peak, relative error against `PerformanceRules.MaxAdditivityError`.

| Device | Level | Predicted ms | Measured ms | Error | Jensen gap |
|---|---|---|---|---|---|

## 3. Real levels (check 9)

`TestLevels/BotCorpus` and `new-zero-demo` on every reference device, through `--frame-stats-windows`.
Spearman per level against `PerformanceRules.MinRankCorrelation`, peak error against
`PerformanceRules.MaxPeakError`, and the hold/not-hold confusion matrix - a false "holds" fails the
check outright.

| Device | Level | Spearman | Peak error | Predicted band | Measured band |
|---|---|---|---|---|---|

## 4. Save time (plan phase 2, step 4)

`EditorService` logs `Level demand measured in N ms` on every explicit save. The gate is 20% of the
save time on `volcano` and `maze`; above it `PerformanceRules.AreaSamplesPerSecond` is halved once.

| Level | Save before (ms) | Demand measurement (ms) | Increase | Verdict |
|---|---|---|---|---|
| volcano | | | | |
| maze | | | | |
