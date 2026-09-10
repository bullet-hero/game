# CLAUDE.md — Assets/Code/Shared/Utils

Read `Assets/Code/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Utils/`

Static helper classes, one concern per file.

- **`FrameUtils`** — the canonical frame↔time conversion (`ToFrame`/`ToTime`, always `Math.Floor`,
  never `Round` — "easier to use [the result] for indexing arrays"), plus clamping
  (`ClampFrame`/`ClampTime`/`ClampFramerate`/`ClampSpeed`), local/global frame conversion
  (`ToLocalFrame`/`ToGlobalFrame`), and lerp (`LerpFrame` floors to a discrete frame, `LerpTime`
  does not — time is continuous). All frame/time inputs are validated via `BH.SDK.Rules.FrameRules`
  asserts. `ToTimeText`/`ToSpeedText` are hand-rolled zero-allocation formatters (no
  `string.Format`/interpolation) backed by a shared `StringBuilder` — not thread-safe, UI-thread-only.
- **`ColorUtils`** — `InverseRGBA`/`InverseRGB`/`InverseA` on `float4`/`float4x4` (per-channel
  `1-x`, with `float4x4` treated as 4 packed colors, one per column — see `defaults.color4x4`).
- **`TriangleUtils.GetClosestPointOnTriangle`** — barycentric-coordinate point-in-triangle test with
  closest-edge fallback; used by collider preview/selection code that needs "closest point on this
  shape" rather than a strict boolean hit test.
- **`CurveMath.Evaluate`** — cubic Hermite spline sampling between two SDK `CurveKeyframeValue` keys;
  per its own doc comment, the only curve-evaluation code in the project so far (first consumer:
  `Services.GameEditor`'s `CurveEditCanvas`). `WeightedMode`/`TangentMode` are ignored (treated as
  plain Free-tangent); references `ValueRules.MaxCurveKeys`.
- **`ReflectionUtils`** — process-wide type/instance discovery (`GetImplementations<T>()`,
  `GetUniqueInstances<T>()`), over `UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()`
  rather than `AppDomain.CurrentDomain.GetAssemblies()`: the latter can hand back assemblies Unity
  has already unloaded (analyzer UAC0005), and the analyzer's other suggestion, `TypeCache`, is
  UnityEditor-only while this runs in a build. `AllTypes` is computed once, statically, at class-load — expensive, so
  don't call this from a hot path or per-frame code; it's meant for one-time registry bootstrapping.
- **`FactoryGo`** — `GameObject`/`Component` creation helpers in world-space (`CreateContainer`/
  `CreateComponent`) and local-space (`CreateLocalContainer`/`CreateLocalComponent`) flavors, both
  with the same cascading-overload shape (name/position/rotation/parent, any subset omitted).
- **`ObjectPoolFactory`** — thin factory wrappers around `UnityEngine.Pool.ObjectPool<T>` for the
  common cases: `CreateDefault<T>` (plain `new()`/custom factory), `CreateComponentOnlyCreate`
  (Instantiate-only, no enable/disable), `CreateComponentToggleGo` (also toggles
  `gameObject.SetActive` on get/release), `CreateComponentToggleGoAndDestroy` (+ destroys the
  GameObject when the pool itself is cleared/over capacity). All wire `collectionCheck` to
  `DebugUtils.IsDebug()` so double-release detection is free in Editor/dev builds and skipped in
  release.
- **`HashRandom`** — the stateless xxHash32-mixing hash every random-tagged level value resolves
  through (`Hash(seed, a, b, c, d, channel)` + `ToFloat01`/`ToFloatM11`). No state to advance, so the
  same inputs give the same number from any thread, job or frame — which is what makes a level's
  randomness replayable. `Core`'s `RandomSource`/`RandomKey`/`RandomTracks` decide what goes into
  those five coordinates; see `Core/Models/CLAUDE.md` "Determinism". Don't reach for `UnityEngine.Random`
  or `FastNoise` on anything a level has to replay.
- **`DebugUtils.IsDebug()`** — single source of truth for "are we in a build configuration where
  extra validation is worth its cost" (Editor, dev build, or `DEBUG`/`UNITY_ASSERTIONS` defined) —
  prefer this over ad-hoc `#if UNITY_EDITOR` checks when the intent is specifically "debug-grade
  validation," not "Editor-only behavior."
- **`EnumUtils`** — `int`-based bitflag helpers (`Contains`/`Add`/`Remove`/`And`/`Or`) for flag enums
  stored/manipulated as raw `int` (e.g. in Burst jobs where a real `[Flags] enum` bitwise op would
  need a cast anyway).
- **`UnsafeUtils`** — `NativeArray`/`NativeSlice` equality helpers: raw `MemCmp` byte-equality
  overloads (fastest, requires `T` to have no padding-sensitive `Equals` semantics) and
  generic-comparer overloads (`IEqualityComparer<T>` per-element, for when byte-equality isn't
  correct — e.g. a struct with float NaN-sensitive fields).

- **`FrameTimeSampler`** — one window's worth of frame timings, resolved TOGETHER into a
  `FrameTimeStats` so a reader never sees an average and a minimum measured over different sets of
  samples. `Services.Root`'s `StatsOverlayView` is the consumer.
- **`LocalizationKeyFormat`** — the one place that knows what a localization key looks like, and
  it exists because the format is a RULE rather than a habit: `<scope>_<domain>_<key>`, at least
  three segments, a single underscore between them, kebab-case inside one. The table once carried
  `menu__quit-window__title`, an entry with an EMPTY key and a duplicated key, and nothing in the
  project could have caught any of the three. It sits here rather than beside either caller because
  it has two on opposite sides of the project: the runtime hint service resolving a key, and the
  Editor tool validating one. See `Assets/Addressables/CLAUDE.md`.
