# CLAUDE.md - Assets/Code/Shared/Utils

Read `Assets/Code/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Utils/`

Static helper classes, one concern per file.

- **`FrameUtils`** - the canonical frame↔time conversion, and it is TWO pairs rather than one.
  `ToFrame`/`ToTime` take a frame POSITION and carry the origin (the timeline counts frames from
  `FrameRules.MinFrame`, so `ToTime` subtracts it and `ToFrame` adds it back - the first frame
  begins at t = 0). `ToFrameCount`/`ToSecondsCount` take a COUNT of frames and carry none: a length
  is the same number of frames wherever it starts. **They are not interchangeable**, and reaching for
  `ToFrame` to compute a duration is the mistake this split exists to prevent - it silently adds a
  frame. `ToFrame` floors rather than rounds: a time inside a cell belongs to that cell. Plus
  clamping (`ClampFrame`/`ClampTime`/`ClampFramerate`/`ClampSpeed`), local/global frame conversion
  (`ToLocalFrame`/`ToGlobalFrame` - a local frame is a FRAME, so a span's own first frame is local
  `MinFrame`, never zero), and lerp (`LerpFrame` floors to a discrete frame, `LerpTime` does not -
  time is continuous). All frame/time inputs are validated via `BH.SDK.Rules.FrameRules` asserts.
  `ToTimeText`/`ToSpeedText` are hand-rolled zero-allocation formatters (no
  `string.Format`/interpolation) backed by a shared `StringBuilder` - not thread-safe, UI-thread-only.
- **`TimeTextFormatter`** - the one timecode implementation, shared by the ruler and the playhead
  readout so the two cannot disagree. **A timecode is a measurement, so every field counts from
  zero - the frame field included**, however much it looks like a frame number. It is not one: it
  is the subdivision of a second the way seconds subdivide a minute, so at 60 fps a second reads
  `.00` through `.59` and the timeline's first frame is `0:00.00`. That is what makes truncating to
  `MM:SS` honest - the shorter form is a prefix of the same instant. The frame NUMBER still counts
  from one; the timecode measures the instant that numbered cell begins. Auto-precision is the
  non-obvious half: a format names the maximum detail a label may carry, and the frame field is
  dropped wherever the step makes it constant.
- **`ColorUtils`** - `InverseRGBA`/`InverseRGB`/`InverseA` on `float4`/`float4x4` (per-channel
  `1-x`, with `float4x4` treated as 4 packed colors, one per column - see `defaults.color4x4`).
- **`TriangleUtils.GetClosestPointOnTriangle`** - barycentric-coordinate point-in-triangle test with
  closest-edge fallback; used by collider preview/selection code that needs "closest point on this
  shape" rather than a strict boolean hit test.
- **`CurveMath.Evaluate`** - cubic sampling between two SDK `CurveKeyframeValue` keys, and the
  EDITOR's own preview of a curve: playback does not come through here at all, since `Core`'s
  `LevelValuesExtensions.ToCurve` hands the model to a real `AnimationCurve`. So a disagreement
  between the two is a bug in this file, which is why `WeightedMode` is honoured rather than ignored -
  a weighted segment is a cubic Bezier whose parameter has to be SOLVED for from x, and the cheap
  Hermite branch survives only because at `DefaultWeight` (one third) the two forms are provably the
  same curve. `TangentMode` is still ignored, being authored intent nothing derives anything from.
  References `ValueRules.MaxCurveKeys`.
- **`ReflectionUtils`** - process-wide type/instance discovery (`GetImplementations<T>()`,
  `GetUniqueInstances<T>()`), over `UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()`
  rather than `AppDomain.CurrentDomain.GetAssemblies()`: the latter can hand back assemblies Unity
  has already unloaded (analyzer UAC0005), and the analyzer's other suggestion, `TypeCache`, is
  UnityEditor-only while this runs in a build. `AllTypes` is computed once, statically, at class-load - expensive, so
  don't call this from a hot path or per-frame code; it's meant for one-time registry bootstrapping.
- **`FactoryGo`** - `GameObject`/`Component` creation helpers in world-space (`CreateContainer`/
  `CreateComponent`) and local-space (`CreateLocalContainer`/`CreateLocalComponent`) flavors, both
  with the same cascading-overload shape (name/position/rotation/parent, any subset omitted).
- **`ObjectPoolFactory`** - thin factory wrappers around `UnityEngine.Pool.ObjectPool<T>` for the
  common cases: `CreateDefault<T>` (plain `new()`/custom factory), `CreateComponentOnlyCreate`
  (Instantiate-only, no enable/disable), `CreateComponentToggleGo` (also toggles
  `gameObject.SetActive` on get/release), `CreateComponentToggleGoAndDestroy` (+ destroys the
  GameObject when the pool itself is cleared/over capacity). All wire `collectionCheck` to
  `DebugUtils.IsDebug()` so double-release detection is free in Editor/dev builds and skipped in
  release.
- **`HashRandom`** - the stateless xxHash32-mixing hash every random-tagged level value resolves
  through (`Hash(seed, a, b, c, d, channel)` + `ToFloat01`/`ToFloatM11`). No state to advance, so the
  same inputs give the same number from any thread, job or frame - which is what makes a level's
  randomness replayable. `Core`'s `RandomSource`/`RandomKey`/`RandomTracks` decide what goes into
  those five coordinates; see `Core/Models/CLAUDE.md` "Determinism". Don't reach for `UnityEngine.Random`
  or `FastNoise` on anything a level has to replay.
- **`DebugUtils.IsDebug()`** - single source of truth for "are we in a build configuration where
  extra validation is worth its cost" (Editor, dev build, or `DEBUG`/`UNITY_ASSERTIONS` defined) -
  prefer this over ad-hoc `#if UNITY_EDITOR` checks when the intent is specifically "debug-grade
  validation," not "Editor-only behavior."
- **`EnumUtils`** - `int`-based bitflag helpers (`Contains`/`Add`/`Remove`/`And`/`Or`) for flag enums
  stored/manipulated as raw `int` (e.g. in Burst jobs where a real `[Flags] enum` bitwise op would
  need a cast anyway).
- **`UnsafeUtils`** - `NativeArray`/`NativeSlice` equality helpers: raw `MemCmp` byte-equality
  overloads (fastest, requires `T` to have no padding-sensitive `Equals` semantics) and
  generic-comparer overloads (`IEqualityComparer<T>` per-element, for when byte-equality isn't
  correct - e.g. a struct with float NaN-sensitive fields).

- **`FrameTimeSampler`** - one window's worth of frame timings, resolved TOGETHER into a
  `FrameTimeStats` so a reader never sees an average and a minimum measured over different sets of
  samples. `Services.Root`'s `StatsOverlayView` is the consumer.
- **`FrameTimeSummary`** - the other question about frame times: percentiles (nearest rank) and the
  count of frames past 20 / 33.4 ms, over a whole run rather than a rolling second. An average cannot
  tell smooth from torn; this can. `Services.Root`'s `FrameStatsReporter` (`--frame-stats`) is the
  consumer.
- **`LocalizationKeyFormat`** - the one place that knows what a localization key looks like, and
  it exists because the format is a RULE rather than a habit: `<scope>_<domain>_<key>`, at least
  three segments, a single underscore between them, kebab-case inside one. The table once carried
  `menu__quit-window__title`, an entry with an EMPTY key and a duplicated key, and nothing in the
  project could have caught any of the three. It sits here rather than beside either caller because
  it has two on opposite sides of the project: the runtime hint service resolving a key, and the
  Editor tool validating one. See `Assets/Addressables/CLAUDE.md`.
