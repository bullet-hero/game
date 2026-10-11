# The `Shared` layer: root types and `Utils/`

Split out of `Assets/Code/Shared/CLAUDE.md` and `Assets/Code/Shared/Utils/CLAUDE.md`, which keep the
summary and link here.

`Shared` is the bottom of the dependency stack (rootNamespace `BH`, everything under `BH.Shared` or a
sub-namespace): engine-light, cross-cutting utilities only, with no dependents below it. `Core`,
`GamePlayer`, `GameEditor` and every `Services.*` assembly depend on it, directly or transitively.
This file is the per-type tour of what lives at its namespace root and in `Utils/`; the collections
are `Docs/Architecture/NATIVE_COLLECTIONS.md`.

## The namespace root (no subfolder)

Small, frequently-`using`'d types that don't warrant their own folder - all under `BH.Shared`
directly, except `alignment`, `defaults`, `color`/`color2` and `constants`, which are `BH.SDK`
(`Assets/Plugins/BH.SDK/UnityExtensions/`) under the same names (files are lowercase to mirror
`Unity.Mathematics` naming, e.g. `float2`/`int2`):

- **`BHMath.cs`** - `static partial class BHMath`, the project's math helper library on top of
  `Unity.Mathematics.math` (rotation - five of whose primitives delegate to `BH.SDK.Math2D`, see
  below - lerp/clamp variants, angle math in both radians and degrees, `Approximately` overloads
  with/without epsilon). `long2`/`long3`/`long4`/`ulong2`/`ulong3`/`ulong4` each add a `BHMath`
  partial with constructors/hash/shuffle - same generated shape as Unity's own `int2`/`uint2`/etc,
  just extended to 64-bit (Unity.Mathematics doesn't ship long/ulong vector types). Don't hand-edit
  the swizzle/operator boilerplate in these files if regenerating.
- **`alignment.cs`** - named `float2` presets for anchor/pivot points, in two groups. The nine
  rectangular ones (`center_middle`, `left_bottom`, ...) span `(0,0)` to `(1,1)` and are what a rect
  HAS. The rest - `rightTriangle`, `equilateral3/5/7/9/11` - are the pivot that rotates a built-in
  shape about its **centre of mass**, and only the six forms whose centre of mass is not their box
  centre have one; every even-sided polygon and the circle balance on `center_middle` exactly. The
  generated geometry is AABB-centred and these move the pivot onto the centre of mass. That is the
  reverse of their earlier meaning (geometry centred on each polygon's circumcentre, these moving it
  onto the bounding box) - one offset seen from either end, so the numbers barely changed. They are
  exact (`ShapeCatalogService.GetCentroidPivot`), where the previous hand-computed set drifted in the
  fifth decimal, and a test pins them against the generated geometry rather than against each other.
- **`defaults.cs`** - the canonical fallback values (`position`, `size`, `rotation`, `color`, `uv`,
  ...) for when a per-object keyframe collection is empty. **This is the name to read**, and what
  `Docs/Architecture/KEYFRAME_FALLBACKS.md` points at - any code reading a zero-length keyframe slice
  directly must fall back to the matching `defaults.xxx` field. Seven of its eight TRANSFORM fields
  delegate to `BH.SDK.TransformDefaults`, which is where the structs that need them live (below).
- **`color.cs`** / **`color2.cs`** - `float4`/`(float4,float4)` named-color presets (CSS-style color
  table plus a few project-specific ones like `softRed`/`softBlue`/`yellowNice`). Purely constant
  lookup tables, safe to skim past.
- **`constants.cs`** - currently just `jobInnerBatchCount` (mirrors `CollectionHelper.CacheLineSize`)
  for sizing `IJobParallelFor` batches consistently across `GamePlayer` jobs.
- **`FastNoise.cs`** - vendored third-party noise library (MIT, Jordan Peck) ported to
  `Unity.Mathematics`. Treat as a black box; don't restructure, only consume `GetNoise`/fractal
  variants. **Not on the playback path**: level randomness is `Utils/HashRandom` (below), so this is
  only used by the ad-hoc scripts under `Assets/Code/Test/`.
- **`FpsCounter.cs`** - plain interval-averaged FPS counter (`Update()` each frame, reads `FPS`).
- **`InstanceIdManager.cs`** - `IDisposable` allocator for reusable positive `int` instance ids
  (`NativeBitArray` + free-list `NativeQueue<int>`), grow-only `Resize`. `0` is always invalid/unset.
  Used wherever GamePlayer/GameEditor need a stable small-int id instead of an `ObjectId`/GUID.

## `Transforms/` is gone: the transform structs are the SDK's

`Transform2D` and `RectTransform2D` are `BH.SDK.Transforms`
(`Assets/Plugins/BH.SDK/UnityExtensions/Transforms/`). Nothing about either struct changed in the
move - same fields, same `Apply` composition, same `ApplyTo` overloads - only which assembly owns
them, so every call site took one `using` and nothing else. `Shared` references
`BH.SDK.UnityExtensions` for them.

Two things DELEGATE, so there is still one source of truth for each:

- **`defaults`' transform fields** (`position`, `layer`, `rotation`, `scale`, `anchor_min`,
  `anchor_max`, `pivot`) read `BH.SDK.TransformDefaults`. `size` is the eighth and does NOT - it is
  zero, where `TransformDefaults.Size` is `(1, 1)` (`Docs/Architecture/KEYFRAME_FALLBACKS.md`).
  `defaults` itself, with `alignment` and `color`, is `BH.SDK` too (`UnityExtensions/`), a separate
  type from `TransformDefaults`.
- **`BHMath`'s five rotation primitives** (`RotateVector`, `RotateVectorFast`, `GetVector`,
  `GetVectorFast`, `RotateZ`) call `BH.SDK.Math2D`. They keep their extension-method form here; the
  SDK's are plain statics, because a second `RotateVector(this float2, …)` would be ambiguous in every
  file that has both namespaces in scope - which is most of the project.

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
  The convention itself is `Docs/Architecture/FRAMES_AND_SPANS.md`.
- **`TimeTextFormatter`** - the one timecode implementation, shared by the ruler and the playhead
  readout so the two cannot disagree. **A timecode is a measurement, so every field counts from
  zero - the frame field included**, however much it looks like a frame number. It is not one: it
  is the subdivision of a second the way seconds subdivide a minute, so at 60 fps a second reads
  `.00` through `.59` and the timeline's first frame is `0:00.00`. That is what makes truncating to
  `MM:SS` honest - the shorter form is a prefix of the same instant. The frame NUMBER still counts
  from one; the timecode measures the instant that numbered cell begins. Auto-precision is the
  non-obvious half: a format names the maximum detail a label may carry, and the frame field is
  dropped wherever the step makes it constant. The record is `Docs/Issues/FRAME_ORIGIN_HISTORY.md`.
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
  UnityEditor-only while this runs in a build. `AllTypes` is computed once, statically, at
  class-load - expensive, so don't call this from a hot path or per-frame code; it's meant for
  one-time registry bootstrapping.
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
  those five coordinates; see `Docs/Architecture/RANDOMNESS.md` (and `Core/Models/CLAUDE.md`
  "Determinism"). Don't reach for `UnityEngine.Random` or `FastNoise` on anything a level has to
  replay.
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
- **`LocalizationKeyFormat`** - the one place that knows what a localization key looks like:
  `<scope>_<domain>_<key>`, at least three segments, a single underscore between them, kebab-case
  inside one. Why it is a rule and why it sits in `Shared`: `Docs/Architecture/LOCALIZATION.md` §3.
