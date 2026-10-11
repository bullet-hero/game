# CLAUDE.md - `Assets/Code/Shared/Utils`

Read `Assets/Code/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local. Every helper here in full, with its reasons:
`Docs/Architecture/SHARED_LAYER.md`, "`Utils/`".

## Invariants

- **`FrameUtils` is TWO pairs, not interchangeable.** `ToFrame`/`ToTime` take a frame POSITION and
  carry the `FrameRules.MinFrame` origin; `ToFrameCount`/`ToSecondsCount` take a COUNT and carry
  none - `ToFrame` on a duration silently adds a frame. `ToFrame` and `LerpFrame` floor, `LerpTime`
  does not; a local frame is a FRAME (a span's first is local `MinFrame`, never zero).
  `ToTimeText`/`ToSpeedText` share one `StringBuilder` - UI-thread-only.
- **`TimeTextFormatter`: a timecode is a measurement, every field counts from zero**, the frame field
  included (`.00`-`.59` at 60 fps, first frame `0:00.00`), while the frame NUMBER counts from one. It
  is the one implementation the ruler and the playhead readout share.
- **`CurveMath.Evaluate` is the EDITOR's preview only** - playback samples a real `AnimationCurve`
  (`LevelValuesExtensions.ToCurve`), so any disagreement is a bug here. That is why `WeightedMode` is
  honoured (solved cubic Bezier; Hermite only at `DefaultWeight`); `TangentMode` is ignored.
- **`HashRandom` is the only randomness a level may replay through** - stateless, same number from any
  thread, job or frame. Never `UnityEngine.Random` or `FastNoise` there (`Docs/Architecture/RANDOMNESS.md`).
- **`ReflectionUtils` is for one-time bootstrapping**: `AllTypes` is computed once at class-load, over
  `CurrentAssemblies.GetLoadedAssemblies()` - not `AppDomain` (unloaded assemblies, UAC0005), not
  `TypeCache` (Editor-only).
- **`DebugUtils.IsDebug()`** is the switch for debug-grade validation (it wires
  `ObjectPoolFactory`'s `collectionCheck`); prefer it to `#if UNITY_EDITOR` when that is the intent.
- **`UnsafeUtils`' `MemCmp` overloads** are wrong for a struct with NaN-sensitive or padded fields -
  use the `IEqualityComparer<T>` ones.
- **`FrameTimeSampler`** resolves one window's statistics TOGETHER, so an average and a minimum never
  come from different samples; `FrameTimeSummary` answers percentiles over a whole run
  (`--frame-stats`).
- **`LocalizationKeyFormat`** is the key grammar's one owner, in `Shared` because the runtime hint
  service and the Editor tool both call it (`Assets/Addressables/CLAUDE.md`).

## Docs

- `Docs/Architecture/SHARED_LAYER.md` - what each helper does, its consumers, and why.
- `Docs/Architecture/FRAMES_AND_SPANS.md` - the frame/count/delta convention `FrameUtils` encodes.
- `Docs/Issues/FRAME_ORIGIN_HISTORY.md` - why the timecode counts from zero while frames count from one.
