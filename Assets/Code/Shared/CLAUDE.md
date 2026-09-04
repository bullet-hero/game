# CLAUDE.md — Assets/Code/Shared

This file is scoped to the `Shared` asmdef — the bottom layer of the dependency stack (rootNamespace
`BH`, everything lives directly under `BH.Shared` or a sub-namespace). It has **no dependents below
it** — engine-light, cross-cutting utilities only: math/collections/spatial primitives, logging, a
generic FSM, and Unity-adjacent extension methods. `Core`, `GamePlayer`, `GameEditor`, and every
`Services.*` assembly depend on this one, directly or transitively.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) — this file only adds folder-local context.

## What lives at the namespace root (no subfolder)

Small, frequently-`using`'d types that don't warrant their own folder — all under `BH.Shared`
directly (files are lowercase to mirror `Unity.Mathematics` naming, e.g. `float2`/`int2`):

- **`BHMath.cs`** — `static partial class BHMath`, the project's math helper library on top of
  `Unity.Mathematics.math` (rotation — four of whose primitives now delegate to `BH.SDK.Math2D`, see
  `Transforms/` — lerp/clamp variants, angle math in both radians and degrees,
  `Approximately` overloads with/without epsilon). `long2`/`long3`/`long4`/`ulong2`/`ulong3`/`ulong4`
  each add a `BHMath` partial with constructors/hash/shuffle — same generated shape as Unity's own
  `int2`/`uint2`/etc, just extended to 64-bit (Unity.Mathematics doesn't ship long/ulong vector
  types). Don't hand-edit the swizzle/operator boilerplate in these files if regenerating.
- **`alignment.cs`** — named `float2` presets for anchor/pivot points, in two groups. The nine
  rectangular ones (`center_middle`, `left_bottom`, ...) span `(0,0)` to `(1,1)` and are what a rect
  HAS. The rest — `rightTriangle`, `equilateral3/5/7/9/11` — are the pivot that rotates a built-in
  shape about its **centre of mass**, and only the six forms whose centre of mass is not their box
  centre have one; every even-sided polygon and the circle balance on `center_middle` exactly.
  **Their meaning reversed** when the shape library was regenerated: the geometry used to be centred
  on each polygon's circumcentre and these moved it onto its bounding box, and now the geometry is
  AABB-centred and these move the pivot the other way. It is one offset seen from either end, so the
  numbers barely changed — they are exact now (`ShapeCatalogService.GetCentroidPivot`), where the
  previous hand-computed set drifted in the fifth decimal. A test pins them against the generated
  geometry rather than against each other.
- **`defaults.cs`** — the canonical fallback values (`position`, `size`, `rotation`, `color`, `uv`,
  ...) for when a per-object keyframe collection is empty. **This is still the name to read**, and
  what root CLAUDE.md's "empty keyframe collections are valid data" note points at — any code reading
  a zero-length keyframe slice directly must fall back to the matching `defaults.xxx` field. Its eight
  TRANSFORM fields now delegate to `BH.SDK.TransformDefaults`, which is where the structs that need
  them live; see `Transforms/` below.
- **`color.cs`** / **`color2.cs`** — `float4`/`(float4,float4)` named-color presets (CSS-style color
  table plus a few project-specific ones like `softRed`/`softBlue`/`yellowNice`). Purely constant
  lookup tables, safe to skim past.
- **`constants.cs`** — currently just `jobInnerBatchCount` (mirrors `CollectionHelper.CacheLineSize`)
  for sizing `IJobParallelFor` batches consistently across `GamePlayer` jobs.
- **`FastNoise.cs`** — vendored third-party noise library (MIT, Jordan Peck) ported to
  `Unity.Mathematics`. Treat as a black box; don't restructure, only consume `GetNoise`/fractal
  variants. **No longer on the playback path**: level randomness moved to `Utils/HashRandom` (see
  below), so this is now only used by the ad-hoc scripts under `Assets/Code/Test/`.
- **`FpsCounter.cs`** — plain interval-averaged FPS counter (`Update()` each frame, reads `FPS`).
- **`InstanceIdManager.cs`** — `IDisposable` allocator for reusable positive `int` instance ids
  (`NativeBitArray` + free-list `NativeQueue<int>`), grow-only `Resize`. `0` is always invalid/unset.
  Used wherever GamePlayer/GameEditor need a stable small-int id instead of an `ObjectId`/GUID.

## `Async/`

- **`AsyncRunner`** / **`AsyncRunner<T1..T4>`** — debounce/cancel-and-restart wrapper around a
  `Func<..., CancellationToken, UniTask>`. `CallAsync()`/`CallTaskAsync()` cancel any in-flight call
  first, then optionally wait `delay` seconds before invoking — this is the standard pattern for
  "debounced text field commit" across `Services.*` (see `GameEditorSettings.Interface.DirtyFieldDelay` usage in
  `Services.GameEditor`). `OperationCanceledException` from the cancel is swallowed intentionally.

## `Collections/`

Custom collections, split between managed (`BiDictionary`, `CircularBuffer`, `TimelineElementPool`)
and native/Burst-friendly (`NativeBlockAllocator`, `NativeFlattenedList`, `NativeListedHashMap`,
`NativePool`, `NativeSortedList`, `TimelineSegmentTree`). Fixed-width bitsets/handles used to live
here too but have moved to `Primitives/` (see below).

- **`NativeSortedList<TKey, TValue>`** — flat native counterpart to
  `System.Collections.Generic.SortedList`: one `NativeList<Entry>` kept sorted ascending by binary
  search (`LowerBound`/`UpperBound`, O(log n) lookup, O(n) insert/remove). Intended use (per its own
  doc comment): level-global keyframe timelines where `TKey` is the frame and `TValue` the keyframe
  payload — this is the actual backing type for `Core`'s `CameraGroup`/`PlayerGroup`/`ThemesGroup`/
  `PostProcessingGroup` fields, not a plain `NativeList<TKeyState>`.
- **`NativeCollectionsValues`** — shared capacity constants (`MaxCapacity`,
  `DefaultListsCapacity`, `DefaultElementCapacity`) used by `NativeFlattenedList`/`NativeSortedList`.
- **`NativeArrayUtils.Resize<T>(ref NativeArray<T>, length, allocator)`** — reallocate-and-copy for a
  plain `NativeArray` (keeps the first `min(old, new)` elements, disposes the old allocation, no-ops
  when the length already matches). Exists for `GamePlayer`'s per-frame pools, which legitimately
  change size mid-level (`LevelFrameState.EnsureCapacity`) — it is *not* a per-frame operation, so
  don't reach for it inside a job or a `Simulate` path.

- **`NativeFlattenedList<T>`** — the foundational one; a "jagged list for Jobs" (one flat
  `NativeList<T>` + a `NativeList<SubList>` of offset/length/capacity per sub-list) that avoids
  nested native containers. `AddSubList`/`Resize`/`RemoveListAt` grow/shrink individual sub-lists in
  place; `Defragment()` compacts after enough invalid (removed) sub-lists accumulate — see
  `DefragmentRatio`/`DefragmentElementsRatio` (root CLAUDE.md references this type's
  "empty is valid data" pattern via `TryGetSlice`).
- **`NativeListedHashMap<TKey, TValue>`** — `NativeHashMap<TKey, int> + NativeFlattenedList<TValue>`
  composed together: a key maps to one variable-length value list. This is the actual backing type
  for `RectInstancesGroup`'s per-field keyframe slices (`Positions`, `Rotations`, ...) mentioned in
  root CLAUDE.md.
- **`PagedBufferManaged<T>`** + **`PagedSlotView<T>`** — the one **managed** collection in this
  folder, and the name says so: it owns `T[]` pages and their pinning `GCHandle`s, so it is a `class`
  rather than a `struct` and is incompatible with DOTS in everything except the raw pointers
  `PagedSlotView` hands a job. Managed pages are the requirement, not a compromise — UniText's only
  zero-copy entry point (`SetText(char[], start, length)`) **retains** the array it is given.
  Fixed-size slots laid out across fixed-size pages; growth appends a page and **never moves,
  copies or frees an existing one**, which is what keeps a retained pointer (or a retained
  `ReadOnlyMemory`) valid for the buffer's whole life — the failure a flat reallocating array causes
  is exactly the "someone cached the old pointer" class of bug the per-frame buffers elsewhere need
  an explicit rebind to survive. `PagedSlotView<T>` is the blittable half: one pointer per *page*
  plus shift/mask constants, so `GetSlot(i)` is arithmetic and `Execute(i)` touching only slot `i` is
  disjoint by construction rather than by a safety attribute. Take a fresh `View` per schedule -
  growth rebuilds the page array. First consumer: `GamePlayer`'s `TextsProvider`/`TextComposeJob`.
- **`NativeBlockAllocator<T>`** — free-list allocator over one flat `NativeList<T>`
  (FirstFit/BestFit/WorstFit), hands back a `SegmentHandle` (never a raw pointer/slice) specifically
  so growing the backing list can't invalidate anything a caller is holding.
- **`SegmentHandle`** — bare `(Offset, Length)` struct, the currency `NativeBlockAllocator` deals in;
  dereference via the *owning* allocator's `GetSlice`/`Get`/`Set`, never store a pointer yourself.
- **`NativePool<T, TPolicy>`** — `UnityEngine.Pool.ObjectPool<T>`-equivalent for `unmanaged` types;
  takes a `struct TPolicy : INativePoolPolicy<T>` (Create/OnGet/OnRelease/OnDestroy) instead of 4
  delegates, since delegates can't live in Burst-compiled/native code. `DefaultPolicy<T>` is the
  no-op policy for plain recyclable values.
- **`TimelineSegmentTree`** — spatial index for timeline items (`(Id, StartX, Width, Lane)`), one
  sorted-by-`StartX` sub-list per lane inside a `NativeFlattenedList`. `Query(viewport, results)`
  does a lane-range scan + binary search per lane; the same `BinarySearchFirstGreater` is reused by
  both `Add` (insertion point) and `Query` (cutoff) to keep insert/search order-invariants in sync.
  Backs every timeline in `Services.GameEditor`. Three things about it are decisions rather than
  defaults, all of them about a level with thousands of items on a handful of lanes (an AfterBeat
  import's own shape), which is where the naive version of each shows:
  - **`Build(items)` is how a rebuild fills it**, not `Add` per item. One `List.Sort` by lane then
    start, then each lane is filled in order into a sub-list allocated at exactly its final size —
    no tail shift per insert, and no capacity growth (which shifts every lane after it as well).
    The list is sorted IN PLACE, so it is expected to be the caller's own scratch buffer.
  - **`Clear()` keeps the memory.** It replaced a `Dispose` + `new` in `BaseTimelineView
    .ClearTimeline`, which threw the whole index away and allocated it again for a level of the
    same size, after every applied operation.
  - **`Query` starts its scan at `xMin - LaneMaxWidth[lane]`**, not at index 0 — it used to walk
    every item in the lane starting left of the viewport, i.e. the whole lane once the author had
    scrolled to the end of a long level. `LaneMaxWidth` is only ever RAISED (a removal leaves it
    alone rather than recomputing), so it can over-estimate and widen a scan, never under-estimate
    and miss. The lower bound is `BinarySearchFirstAtLeast`, deliberately not the strict twin: an
    item starting exactly on the bound still ends on `xMin`, which counts as inside.
- **`TimelineElementPool<T>`** (`VisualElement` pool) — UI Toolkit-specific pool where "release" is
  `display:none` and "rent" is `display:flex`, never actual `Add`/`Remove` from the hierarchy (those
  are expensive layout/style operations in UI Toolkit) — the element is added to its parent exactly
  once, in the factory passed to the constructor.
- **`BiDictionary<TFirst, TSecond>`** — strict 1:1 bidirectional dictionary (`Add` throws on either
  side already existing; `TryAdd` for the non-throwing form).
- **`CircularBuffer<T>`** — fixed-capacity ring buffer supporting *both* queue (`Enqueue` overwrites
  oldest on overflow) and stack (`Push`/`Pop`, `Assert`s instead of overwriting) semantics on the
  same backing array — pick whichever pair of methods matches your use case, don't mix them on one
  instance.

## `Primitives/`

Small value types, namespaced `BH.Shared` (namespace-root, like `BHMath`/`alignment`/`defaults`
above) despite physically living in this subfolder rather than loose at the folder root.

- **`BitMask64`** — a 64-bit `IEnumerable<bool>` where the top 2 bits (`AllowMultipleIndex`=62,
  `AllowEmptyIndex`=63) are selection-policy *flags*, not data — the low 62 bits are the actual
  bitset. Setting a bit auto-corrects to satisfy `allowMultiple`/`allowEmpty`. `GetDisableMask`/
  `GetEnableMask` compute prev→next diffs and deliberately bypass that auto-correction (a diff isn't
  itself a valid "selection state", so forcing it through the same invariants would corrupt it).
- **`FixedBitArray8/16/32/64`** — plain fixed-width bitsets (`byte`/`ushort`/`uint`/`ulong`-backed),
  no selection-policy flags (unlike `BitMask64`) — just `Get`/`Set`/`And`/`Or`/`Xor`/`Not` and an
  `EnumerateTrue`/`EnumerateFalse` iterator pair. Pick the smallest one that fits your bit count.
- **`SegmentHandle`** — bare `(Offset, Length)` struct, the currency `NativeBlockAllocator` deals in;
  dereference via the *owning* allocator's `GetSlice`/`Get`/`Set`, never store a pointer yourself.
- **`long2/long3/long4`/`ulong2/ulong3/ulong4`** — see `BHMath.cs`'s entry above; the actual struct
  definitions live here, the `BHMath` partials (constructors/hash/shuffle) live at the namespace root.
- **`SerializableGuid`** — `[Serializable] class : ISerializationCallbackReceiver` wrapping
  `System.Guid` for editor-safe string serialization, with implicit `Guid`↔`SerializableGuid`
  conversion and `GetEmpty()`/`GetNewGuid()`/`NewGuid()` helpers.

## `Extensions/`

Static extension methods, grouped by target type. All are `[MethodImpl(AggressiveInlining)]` where
trivial.

- **`MathExtensions.cs`** — the biggest file in this folder by far: a full N×M conversion matrix
  (`ToInt2/3/4`, `ToUInt2/3/4`, `ToFloat2/3/4`, `ToVector2/3/4`, `ToVector2Int/3Int`, ...) across
  every vector-ish type the project touches (`int2/3/4`, `uint2/3/4`, `float2/3/4`, `Vector2/3/4`,
  `Vector2Int/3Int`, `long2/3/4`, `ulong2/3/4`, `double2/3/4`, `Color`). If a conversion you need
  isn't here, it's almost certainly missing by omission, not by design — add it following the
  existing per-type `#region` pattern rather than doing an inline cast at the call site.
- **`ColorExtensions.cs`** — `ToHex()` for `float4`/`Color` (omits alpha channel from the hex string
  when alpha is opaque).
- **`NativeCollectionsExtensions.cs`** — `NativeArray<T>.Fill(value)`, and `GetUnsafeRef`/
  `GetUnsafeReadOnlyRef` to get a `ref T`/`ref readonly T` directly out of a `NativeReference<T>`
  instead of round-tripping through `.Value`.
- **`UIElementsExtensions.cs`** — `IDisposable`-returning `SubscribeCallback`/`SubscribeValueChanged`
  wrappers around UI Toolkit's `RegisterCallback`/`Scroller.valueChanged` (UniRx `Disposable.Create`
  for the unsubscribe) — the standard way `Services.*` views wire up UI Toolkit events so they can be
  disposed alongside everything else, instead of raw `+=`/`-=` pairs. Also `Scroller.GetProgress()`
  (normalizes `value` into the scroller's `[lowValue, highValue]` range).
- **`UnityValuesExtensions.cs`** — small `Rect` helpers: `Random(xt, yt)` (point in rect at the given
  interpolants — it takes them rather than drawing them; the parameterless `UnityEngine.Random`
  overload was removed, see `Utils/HashRandom`),
  `Unlerp()` (world point → normalized `[0,1]` within the rect).

## `Localization/`

The contract every layer above resolves text through, and the two helpers built on it. It sits in
`Shared` rather than in `Services.Shared` because the DOMAIN layer needs it too: `GameEditor`'s
`Composites/Values/*ValueView` own enum dropdowns whose choices a player reads, and that assembly
depends on nothing above `Core`.

- **`ILocalizedText`** - `TryGet`/`Get`/`GetOr`/`Get(key, args)`, `LanguageChanged`,
  `KeysWithPrefix`, `AvailableLanguages`. No Unity Localization types anywhere in it, which is what
  lets every layer reference it; the one implementation is `Services.Root`'s
  `LocalizationTextService`.
- **`EnumKeys`** - `enum_<type-kebab>_<value-kebab>`, derived rather than written per value, so a
  member added to an enum names itself. `ToKebabCase` keeps an acronym whole (`MSAAMode` ->
  `msaa-mode`).
- **`LocalizedBinder`** - keeps text SET FROM C# following the language: one subscription per
  application, elements held weakly, dead entries pruned on the next apply.
- **`LocalizedEnumDropdown<T>`** - a `DropdownField` whose choices are localized and whose value is
  read back BY INDEX, which is the whole point: `Enum.Parse(dropdown.value)` throws the moment
  "Loop" reads «Зациклить», and only in the language nobody develops in.

## `Logging/`

- **`BHLogger`** — **use this instead of `Debug.Log`/`Debug.LogWarning`/`Debug.LogError` everywhere**
  (per root CLAUDE.md convention). Prefixes every message with `[TypeName]:` — `TypeName` comes from
  `[CallerMemberName]` by default, or pass `memberNameManual` / the `Log<T>(...)` generic overload to
  override it explicitly. In `UNITY_EDITOR` the prefix is rich-text-colored per type name (via
  `ColorNameCache`, stable random color per name) and newlines are preserved; outside the Editor
  (Android/server), newlines are collapsed to spaces because Android LogCat doesn't handle them, and
  no rich text is emitted (unsupported outside the Editor). Also has `StringBuilder`-taking overloads
  to avoid an intermediate `.ToString()` allocation at call sites that already build one.
- **`ColorNameCache`** — deterministic-but-random `Color32`/hex-string per string key (hashed, RGB
  channels floored to `MinLightColor`+ so it stays legible on a dark log background), cached by hash.
- **`RichTextColorize`** — `string % RichTextColorize.Red` operator sugar for wrapping text in a UGUI
  rich-text `<color>` tag; also `AutoColorize(text)` which auto-wraps `[bracketed]` and `*single-star*`
  spans in two different default colors (used for structured log message formatting).

## `Progress/`

`ILoadingProgress`, `LoadingStage`, `NullLoadingProgress` — **the contract lives here, the
implementation does not**, and the split is forced rather than stylistic: the `Reading` and
`Validating` stages are born in `Core`'s `LevelLoaderService`, and `Core` cannot reference
`Services.Shared` because the layers run bottom-up. So the two members `Core` actually needs sit in
the assembly everything already references, while the state a screen reads back lives up in
`Services.Shared`'s `LoadingScreenService`.

- **Reporting is ADVISORY**: it never blocks, never throws, and a caller with no screen behind it is
  a no-op (`NullLoadingProgress`). That is what lets `Core` report unconditionally without knowing
  whether anything is listening.
- **A stage is named after what the PLAYER is waiting for**, not after the method that happens to be
  running.
- **A percentage is the exception, not the rule.** Every stage but one is a single sweep over the
  whole level with no honest halfway point, so a bar over it would either lie or tick once per stage
  — which is what the stage name already says, in words. A stage may OFFER a number; every other
  one declines by never calling.


## `Rendering/`

The one URP-facing folder in this assembly (and the reason `Shared.asmdef` references URP at all).

- **`OverlayUICompositeFeature`** + **`OverlayUIComposite.shader`** — a `ScriptableRendererFeature`
  wired into `Assets/Settings/Graphics/Renderer.asset` that draws the UI Toolkit panel's render texture
  over the finished frame, at `RenderPassEvent.AfterRendering` (URP records that event's custom passes
  after the final blit, so `activeColorTexture` is the backbuffer and the UI is not itself bloomed or
  tone-mapped). **This is what makes UI Toolkit clipping work in this project** — read the file's header
  before touching any of it: UI Toolkit's rendering is broken in the presence of URP post-processing
  (Bloom most sharply), *both* ways of drawing a screen-space overlay panel fail, and the header
  enumerates all five state-restoring fixes that were measured and rejected before the UI was given its
  own target. Two knobs exist because their correct value is not derivable: `Premultiplied Alpha` (a
  dark halo around text means the other pass) and `Flip` (`Auto` follows
  `SystemInfo.graphicsUVStartsAtTop` — a render texture and the screen disagree on which way up they
  are, and which of them is flipped depends on the graphics API, so a constant would mirror the UI on
  half the platforms).
- **The pass sets its own viewport, and paints the letterbox bars before the UI.** Running after the
  final blit means inheriting that blit's viewport — `camera.pixelRect` — so on any letterboxed screen
  (`Services.Game`'s `GameCameraService` writes `camera.rect` every frame) render graph merged the two
  passes and squeezed the UI into the frame while the panel's layout and hit-testing stayed
  full-screen. The pass now sets the viewport back to the whole attachment. The bars are painted in the
  same pass because nothing else clears them: URP imports the backbuffer with `clearOnFirstUse` off and
  a camera's own clear honours its viewport, so on a tile-based mobile GPU the region outside the frame
  is never resolved and flickers with old frames — reported from a phone, invisible on PC. See
  **`LetterboxRects`** for the decomposition and its tests.
- **`OverlayUICompositeFeature.Current`** — the static holding that render texture, and the only state
  shared between the feature and `Services.Root`'s `OverlayUIPanelService` (which owns the texture's
  lifetime). Read in `AddRenderPasses`, and deliberately allowed to be null there: the pass is enqueued
  anyway so the bars are still painted on the one frame the panel's texture is being rebuilt. A static
  rather than injection because a `ScriptableRendererFeature` is an asset the pipeline instantiates and
  takes part in no container; it holds no URP types on purpose, so the owning service does not need URP
  references to reach it.

- **`OverlayUIOwnershipFeature`** — one line, and **a MEASURING TOOL rather than part of how this
  project renders its UI**: it takes overlay UI away from URP and hands it back to the engine. The
  shipping path is the offscreen panel above. It is kept because it is the only way to reach the
  SECOND of the two Unity defects this project ran into (with URP drawing the overlay, UI Toolkit's
  stencil clipping fails whenever the camera needs an intermediate texture, i.e. whenever
  post-processing is on — measured as independent of Forward vs Forward+ and of `UIDocument` vs
  `PanelRenderer`), and reaching a defect is what a bug report needs. Do not wire it into the
  shipping renderer.

## `Spatial/`

Uniform-grid spatial hashing, in 32-bit (`uint`-cell) and 64-bit (`ulong`-cell) flavors, and 2/3/4-D
voxel space wrappers over them.

- **`SpatialUtils.WorldToCell32/64`** — world-space float(s) → unsigned integer cell coordinate(s),
  `Assert`s the result doesn't overflow the target type's range (catches "world bounds too large for
  cell size" misconfiguration early instead of silently wrapping).
- **`SpatialHash32`/`SpatialHash64`** — thin `IEquatable` wrapper around a single `uint`/`ulong`
  hash value (usable directly as a `NativeHashMap`/`NativeParallelMultiHashMap` key).
- **`VoxelSpace2_32`/`VoxelSpace3_32`/`VoxelSpace4_32`** (and the `_64` variants) — precompute
  `InvCellSize`/`Min`/`Space` (cell counts per axis) from a `(cellSize, min, max)` AABB, then
  `IndexCellHash(cell)`/`IndexPointHash(worldPos)` produce a `SpatialHash32/64` via a row-major
  `y*Space.x+x`-style flattening (extended to 3/4 dimensions accordingly). All dimension/bit-width
  combinations follow the exact same shape — read one (`VoxelSpace2_32`) to understand all six.

## `States/`

A minimal generic FSM, deliberately Unity-`MonoBehaviour`-agnostic (plain C# classes).

- **`IState`** (`Enter`/`Exit`) is the only required contract; **`IStateTickable`**/
  **`IStateFixedTickable`** are opt-in per-state (implement only if a state needs per-frame/
  per-fixed-frame work — the state machine itself doesn't call `Tick`/`FixedTick` automatically,
  the *owner* of the machine is expected to route its own Update/FixedUpdate into
  `CurrentState as IStateTickable`).
- **`State`** — abstract base implementing `IState` with no-op `Enter`/`Exit` and a `StateMachine`
  back-reference (set by `StateMachine.Create<T>`/`Add<T>`, not by the state itself).
- **`StateMachine`** — register states via `Add<TState>()` (creates + registers) or `Add(instance)`,
  transition via `Enter<TState>()`/`TryEnter<TState>()` (the `Try` variant returns `false` instead of
  `Debug.LogError`-ing on an unregistered state or a same-state re-entry attempt). `LogActions`
  (protected, default `false`) opts a subclass into `Debug.Log` transition tracing. Implements
  `IStateMachine` (`States`, `CurrentState`, `CurrentTypeIs<TState>()`/`CurrentTypeIs(Type)`,
  `TryEnter<TState>`/`Enter<TState>`/`ExitCurrent()`) — the abstraction point for DI/mocking a
  consumer that only needs to drive/query a state machine, not construct one.

## `Transforms/` — GONE, and where it went

`Transform2D` and `RectTransform2D` are `BH.SDK.Transforms` now
(`Assets/Plugins/BulletHeroSDK/UnityExtensions/Transforms/`). Nothing about either struct changed -
same fields, same `Apply` composition, same `ApplyTo` overloads - only which assembly owns them, so
every call site took one `using` and nothing else. `Shared` references `BulletHeroSDK.UnityExtensions`
for them.

Two things stayed behind and now DELEGATE, so there is still one source of truth for each:

- **`defaults`' eight transform fields** (`position`, `layer`, `rotation`, `scale`, `size`,
  `anchor_min`, `anchor_max`, `pivot`) read `BH.SDK.TransformDefaults`. The rest of `defaults` -
  `color`, `uv`, `cameraZoom`, `shake`, `layer_int`, `scaleUniform` - reaches for `alignment` and
  `color`, which stay here, so the type could not follow the structs down.
- **`BHMath`'s four rotation primitives** (`RotateVector`, `RotateVectorFast`, `GetVector`,
  `RotateZ`) call `BH.SDK.Math2D`. They keep their extension-method form here; the SDK's are plain
  statics, because a second `RotateVector(this float2, …)` would be ambiguous in every file that has
  both namespaces in scope - which is most of the project.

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
  those five coordinates; see `Core`'s CLAUDE.md "Determinism". Don't reach for `UnityEngine.Random`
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

## `AsmRefs/`

A trick folder, not a normal part of this asmdef: `AsmRefs/Unity.Collections/` holds a
`Unity.Collections.asmref` (pointing at Unity's own `Unity.Collections` assembly GUID) plus
`UnsafeCollectionsExtensions.cs` (namespace `Shared.Unity.Collections`, deliberately **not**
`BH.Shared`). An `.asmref` physically compiles that one file *into* `Unity.Collections` itself rather
than into `Shared` — done specifically so `GetUnsafeRefValue<TKey,TValue>` can reach `internal` fields
(`NativeHashMap.m_Data`/`UnsafeHashMap.m_Data`) that aren't reachable even via
`InternalsVisibleTo`. Don't move this file into a normal `Shared` folder — it would stop compiling.

## `Editor/`

`#if UNITY_EDITOR`-gated `PropertyDrawer`s for this assembly's own `Primitives/` types — same kind of
thing as root CLAUDE.md's `Services/UnityEditor` distinction (genuine Unity Editor tooling, not the
in-game level editor), just scoped to `Shared`.

- **`BitMask64Drawer`** — custom 62-cell bit-grid inspector; deliberately routes all writes through
  `BitMask64.Get`/`Set`/the `Value` setter (never raw bit twiddling), so the drawer can't produce a
  state `IsValid` would reject.
- **`FixedBitArrayDrawerBase`** + four sealed subclasses (`FixedBitArray8/16/32/64Drawer`) — same
  "read one, understand all" duplication pattern as `VoxelSpace2/3/4_32/64`.
- **`SerializableGuidDrawer`** — right-click context menu (Copy/Paste/New Guid/Empty Guid) over a
  text field.

## `Tests/`

`Shared.Tests.asmdef`, EditMode/NUnit, `[InternalsVisibleTo("Shared.Tests")]` is declared in
`AssemblyInfo.cs` (so tests can reach `internal` members, e.g. `NativeFlattenedList.Data`/`SubLists`,
`NativeBlockAllocator.FreeBlocks`, `TimelineSegmentTree.Items`). One test file per production type
(`NativeFlattenedListTests`, `BHMathTests`, `StateMachineTests`, ...) — when adding a new
type/extension class to this folder, add its test file here following that 1:1 naming convention.
`CurveMath` and `SerializableGuid` don't have test files yet despite fitting the "plain data/math,
no Unity dependency" coverage priority in root CLAUDE.md's Testing section.
