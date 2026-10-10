# CLAUDE.md - Assets/Code/GamePlayer

This file is scoped to `GamePlayer` (asmdef, `allowUnsafeCode: true`), the runtime **level-playback
/simulation engine**. It depends on `Core`, `Shared`, the SDK, and the vendored
`vertoker.UnityIntervalTree`/`vertoker.CollisionDetection2D` packages. Heavily Unity Jobs + Burst +
DOTS (`Unity.Entities`). Not touched by `GameEditor` (the editing-domain asmdef) - that one only
depends on `Core`/`Shared`; this folder is consumed by `Services.Game` (playback) and
`Services.GameEditor` (in-editor preview simulation) but does not depend on either.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, `BH_USE_BURST` gating, etc.) - this file only adds folder-local context.

**This layer's documentation is per-subfolder.** The index below names every folder and the file that
describes it; each loads only when you touch a file in that folder.

## Folder index

| Folder | What is in it | Its own file |
|---|---|---|
| `Jobs/` | the Build chain (see pipeline above) plus render/collision jobs. Every job struct is… | `Jobs/CLAUDE.md` |
| `Models/` | plain data types: root-level (`AABB2D`, `CircleCollisionData`, `CollisionResult`,… | `Models/CLAUDE.md` |
| `Providers/` | main-thread-owned pools/bridges that turn `LevelFrameState` into actual Unity objects… | `Providers/CLAUDE.md` |
| `Utils/` | static math/helpers consumed by the Jobs (`FrameMath`, `LevelPlayerMath`, `AudioMath`,… | `Utils/CLAUDE.md` |
| `Bots/` | `Reflex/` (the lookahead, its five jobs, its tunables and the pure math they share) and… | `Bots/CLAUDE.md` |
| `Tests/` | `GamePlayer.Tests.asmdef`, EditMode/NUnit. The core four:… | `Tests/CLAUDE.md` |
| `PostProcessing/` | (top-level folder) - just the original `README.md` design spec (PA→URP volume parameter… | - |

## Composition root

- `LevelPlayer.cs` - the entry point of this folder. Owns and wires `LevelFrameState`,
  `LevelFrameStateBuilder`, and every `Providers/*` (including a `UnityEngine.Rendering.Volume`
  constructor param feeding `PostProcessingProvider`, exposed as a `PostProcessingActive` get/set).
  Single per-frame API: `Simulate(ref LevelState state, FrameData data)`. `ClearLevel()` resets text
  cache + audio; `Dispose()` tears down every provider + `LevelFrameState`'s `Allocator.Persistent`
  native containers.
- `LevelPlayerSettings.cs` - `ScriptableObject` tunables: two `Models/LevelCapacityProfile` blocks
  (Desktop/Mobile, picked by `Application.isMobilePlatform`) plus `MaxChildInherit` (16, parent-chain
  depth cap for `BuildInstancesParentingJob`'s `stackalloc`; its assertion message stays a literal - an interpolated one
  allocated a string per chain step per frame, a gen0 GC every few seconds, a periodic multi-10ms stall). `Recommended` is the startup size,
  `Maximum` the per-device hard ceiling **derived** from the profile's parameters + `SystemInfo
  .systemMemorySize` (see "Frame capacities" below), `Resolve(requested)` clamps into that range.

## Frame capacities (read before touching any buffer size)

Per-frame buffers are **not** one number anymore. `Models/FrameCapacities.cs` is a six-field struct
(`Instances`/`ShapesOpaque`/`ShapesTransparent`/`Effects`/`Texts`/`Tracks`, plus the derived
`ShapesTotal`), each family sized independently: an instance slot is a few hundred bytes of native
memory, but an effect or text slot also owns a real GameObject (VFX graph instance /
`UniTextWorld`), so growing them in lockstep with the object count would instantiate thousands of
objects nobody needs.

**The two shape families cannot borrow from each other** - they are separate entity archetypes
(see "The opaque/transparent split" below), so a level that fits in `ShapesTotal` can still overflow
one of them. Both are sized from `LevelHints.Limits.ShapesOpaque`/`ShapesTransparent`, both get their
own `Required*` counter, and their sum should exceed what the single old `Textures` number was.

Capacity changes at three points, all of them going through `LevelPlayer`:
1. **Preallocation** - `PlayerService.InitLevel` measures the level's heaviest frame
   (`BH.SDK.Utils.LevelCapacityUtils.GetPeakUsage`, raised by the level's own advisory
   `LevelHints.Limits` hint and a reserve for inframe objects) and calls
   `LevelPlayer.EnsureCapacity`.
2. **Emergency growth** - `Simulate` checks `FrameIds.HasOverflow` right after `Build`; if the frame
   didn't fit it grows by `LevelCapacityProfile.GrowthFactor` and **rebuilds the same frame once**,
   so the frame still renders in full. Reported as a warning during playback, as a plain log inside
   the editor (`LevelPlayer.RoutineCapacityGrowth`, set by `Services.GameEditor`'s `EditorService`).
   At the ceiling it reports once (`CapacityLimitReached`, surfaced to the player by `PlayerService`
   through `UserLogger`) and keeps playing with the excess objects dropped - it must never crash.
3. **Reset** - `PlayerService.DisposeLevel` calls `ResetCapacity()`, the only path that shrinks.

**Overflow is always handled, never assumed away.** `BuildIdsJob` queries the interval indices
(`NativeIntervalIndex.Query`, which only writes into a `NativeList`) into self-growing scratch lists
(`IdsFrameGroup.QueryScratch`/`AudioQueryScratch`) instead of straight into `Ids` - the vendored
tree it replaced had a `NativeArray` overload with no bounds check at all - then copies only what fits and records the exact demand into `Counts`' `Required*` slots.
Each dense per-type index space is clamped separately; an object that doesn't fit gets
`FrameIndex.Invalid` written into its `Index2XIndex` slot, and `BuildInstancesJob`/
`BuildInstancesParentingJob` skip those. Any new consumer of `Index2ShapeIndex`/`Index2EffectIndex`/
`Index2TextIndex` must check for `FrameIndex.Invalid` too.

**`RenderInstancesSystem` caches `IdsFrameGroup`/`ShapeInstancesFrameGroup` by value** (the only
place in the codebase that does), and that cache has **four** ends, all of them `ShapesProvider`'s:

- **Rebind on reallocation.** After any realloc the cached handles point at freed memory, so
  `ShapesProvider.EnsureCapacity` rebinds unconditionally whenever anything changed
  (`FrameCapacityChange.Any`).
- **Unbind on teardown.** `Init` had no counterpart at all, so nothing ever set `_initialized` back
  to false: once a level had been played, the system went on scheduling
  `RenderShapeInstancesChunkJob` over the disposed frame state on **every** `PresentationSystemGroup`
  tick for the rest of the session. `RenderInstancesSystem.Shutdown` is that counterpart, called from
  `ShapesProvider.Dispose` (before `DestroyEntity`, which is a structural change and therefore syncs
  any job already in flight) and from `OnDestroy` (a world can go away without the provider). It is
  idempotent.
- **`LevelPlayer.Dispose` disposes every provider BEFORE `LevelFrameState`**, which it did not: the
  frame state went first and every provider was then torn down against freed buffers. The by-value
  cache is only what made the general rule's violation visible.

- **Complete before the free.** The three above cover the HANDLES; none of them covers the job
  already **in flight**. `RenderShapeInstancesChunkJob` is the only thing in this assembly that is
  scheduled and never `.Complete()`d - `PresentationSystemGroup` owns its completion - and it holds
  `ShapeMatrices`/`ShapeVisibles`/`MaterialIds`/`MeshIds` by value, so a reallocation frees exactly
  what a running job is reading. The free happens inside `LevelFrameState.Resize`/`EnsureCapacity`,
  *before* `ShapesProvider` is called at all, so the sync cannot live in `EnsureCapacity` - by then
  the memory is gone. `ShapesProvider.CompleteRenderJobs` is the counterpart and **`LevelPlayer`
  calls it first in both capacity paths**. It resolves only this system's `Dependency`, not every
  tracked job in the world. `Dispose` does not need it: it unbinds, then `DestroyEntity` (a
  structural change, therefore a sync point), all before `LevelFrameState` goes.
  **It was invisible until Burst shipped.** The Editor has `ENABLE_UNITY_COLLECTIONS_CHECKS`, so the
  safety system either threw or forced the sync itself; a player has neither, and the first build
  ever to define `BH_USE_BURST` (see root CLAUDE.md - it used to be a hand-flipped rename that was
  always forgotten) turned it into a hard crash on loading a level while another was playing.

Keep all four if you add another by-value holder.

## The opaque/transparent split (read before touching anything that loops over shapes)

Shapes render through **two** pools. The point is early-Z: with real per-shape geometry there is no
transparent padding left to `clip()` away, and dropping `clip()` is what lets an opaque material
reject a fragment before shading it - the measured cost centre on mobile (95-97% of GPU time is
fragment shading, ~60-70x overdraw in the 1000-shape stress scene).

- **It is an archetype split, not a material one.** `RenderMeshUtility.AddComponents` bakes Entities
  Graphics' `DepthSorted_Tag` into the archetype when the template material's `_Surface` is 1, and
  an archetype is fixed at prototype creation. So `ShapesProvider` builds **two prototypes** from
  `GameResources.ShapeMaterialOpaque`/`ShapeMaterialTransparent`; a shape picks its pool by picking
  an index, never by adding or removing a component at runtime.
- **One partitioned index space, one group.** Opaque occupies `[0, ShapesOpaqueCapacity)`,
  transparent `[ShapesOpaqueCapacity, ShapesCapacity)`. `ShapeInstancesFrameGroup` stays a single
  struct and `BuildInstancesJob`/`BuildInstancesParentingJob` are unchanged - they still write one
  array at one index. `BuildIdsJob` is where the fork lives: it reads the per-object verdict
  (`ShapeInstances.Shaders`, `ObjectId → bool`, resolved at load by `Core`'s `ShapeShaderResolver`) and runs
  two cursors, two capacity clamps, two `Required*` counters, two overflow paths.
- **There is no `[0, count)` loop over shapes any more.** Use `FrameIds.ShapeSpace`
  (`ShapeOpaqueEnd`/`ShapeTransparentBase`/`ShapeTransparentEnd`). The failure mode of getting this
  wrong is silent - collision that walks the count instead of the space simply stops seeing every
  transparent object, and the player walks through bullets.
- **Coplanar objects get a deterministic micro Z offset, on BOTH paths.**
  `BuildInstancesParentingJob.GetLayerZOffset` = `(uint)objectId.value % ValueRules
  .LayerZOffsetCount * ValueRules.LayerZOffsetStep` (512 × 0.001, so it can never cross the 1.0 the
  layer coefficient spaces layers by), applied to the composed global Z, once. The two paths need it
  for different reasons that produce the same artefact: an opaque pair at one depth defeats early-Z
  and `ZTest LEqual` hands the pixel to whichever drew last, while a **transparent** pair ties inside
  the depth sort Entities Graphics runs over the `DepthSorted_Tag` archetype - and that tie is broken
  by the dense shape index, which moves between frames for ordinary content (see the sorting bullet
  below). So the transparent case does not merely shade twice, it **reorders**, which is the visible
  flicker. It was gated on the opaque verdict once, which left exactly that case uncovered
  (weathergirl's two `Circle`s under `PUmdle`, both global layer −31, both `Auto` → Transparent
  because their alpha is 0.83/0.89).
  - **Inframe objects are exempt** (`ObjectId.IsInframe()` → offset 0). The editor's overlays and the
    avatar stack themselves by hand at `ValueRules.MinLayerDelta` (0.01) inside the reserved bands
    above `MaxLayer`, and this offset spans 0.511 - fifty of those steps, enough to throw a gizmo
    handle across dozens of its own bands. They also never need it: nothing puts two of them at one
    depth by accident.
  - The ordinal comes from `ObjectId` rather than the frame index because a frame index is unstable
    across frames and an unstable ordinal is precisely the flicker this exists to prevent.
  - It must never reach the randomness key - `BuildInstancesJob` builds `RandomSource.ForObject` from
    the effective layer, deliberately not the offset Z, or every level's random content would change.
    That is why it is applied **after** `GlobalTransforms` is written: only the render matrix sees it,
    and collision keeps reading the authored depth.
  - What it does **not** do is pick a *correct* order. Two overlapping semi-transparent shapes on one
    layer have no author-specified order; this makes the order stable and reproducible, not right. An
    author who needs a specific one separates the layers.
- **Dense opaque indices are handed out SORTED by (material, mesh), not in arrival order.** Entities
  Graphics merges a draw only across adjacent entities of one chunk, and render entities are created
  once in index order - so which object gets which dense index decides whether anything can be
  instanced at all. Arrival order filled every chunk with a random mix of shape meshes and
  measured **968 draw calls for 1000 shapes**; sorting turns each run of equal keys into one
  instanced draw. `BuildIdsJob` collects the frame's opaque shapes into `IdsFrameGroup
  .ShapeOpaqueOrder` (`Models/ShapeBatchOrder.cs`, material packed high, mesh low, one 64-bit
  compare), sorts, then assigns. Two properties are load bearing: the capacity clamp still runs in
  **arrival** order, so *which* objects are dropped on overflow is unchanged and only their order
  moves; and the sort key comes from `BuildInstancesJob.GetMaterialId`, so the order sorted into and
  the material drawn with can never diverge. Only the **opaque** pool is sorted - the transparent
  archetype carries `DepthSorted_Tag` and Entities Graphics re-sorts it by depth, so any batching
  order built for it would not survive.
- **Nothing may assume a dense shape index is stable between frames** - it never was (`GetLayerZOffset`
  takes its ordinal from `ObjectId` for exactly this reason), and the sort above makes it move for
  ordinary content, not just when objects enter or leave the frame.
- **Draw-call count is a mesh-and-material grouping problem, not a material count.** Variation moved
  from material to mesh (2 materials × up to 80 meshes), so collapsing the cloned materials alone
  changes nothing without the grouping above; `SetPass Calls` was already 9 while draws were 968.
- **A shape with no mesh still takes a slot.** `ShapeId` Null - or an id resolving to no registered
  mesh - means "draw nothing", and `BuildInstancesParentingJob` turns that into
  `ShapeVisibles = false` (`MeshIds[i] == 0`). It does NOT drop the object from the index space: the
  same slot is what collision walks, and such an object routinely carries a real `ColliderId`. That
  pairing is how an invisible hitbox is authored.
- **A collider triangle and the rendered mesh go through ONE mapping**, and that is a contract:
  `CollisionUtils.LocalToGlobal(Fast)` is derived from `RectTransform2D.GetRootMatrix`
  (`P = R(rot) * ((v - (pivot - 0.5)) * size * scale) + position`), so a hitbox sits exactly on the
  art it guards. It did not always - the narrowphase scaled by `scale` alone and treated `position`
  (the PIVOT point) as the shape's centre, while the rendered mesh AND this file's own `GetAABB`
  broadphase both went through `size` and `pivot`. Every object with a non-default `Size` or `Pivot`
  therefore had a hitbox matching neither its art nor its own AABB pre-check, and nothing reported
  it: the mismatch only ever showed as a bullet that missed. `GamePlayer.Tests`' `ColliderMappingTests`
  compares the two mappings directly and is what fails if they drift again; the editor's collider
  overlays (`Services.GameEditor`) draw a collider by handing the object's own composed transform
  straight to a shape, which is only correct because of this.
- **Collision reads `GlobalActiveMasks`.** `Active` (the flag that replaced `Visible`) gates both
  paths and composes down the parent chain, so an inactive parent removes its whole subtree from
  collision as well as from the screen. Before this, nothing in the collision path read visibility at
  all and a hidden object went on killing the player.
- **AN ORPHAN IS NOT A ROOT.** A child whose parent is not in this frame gets
  `FrameIndex.Invalid` for its parent index - the same value a real root carries - so
  `BuildInstancesParentingJob` composed it against the scope root and drew it at its own LOCAL
  transform, which for anything authored relative to a parent is the origin. `BuildInstancesJob`
  distinguishes the two (`pid.IsNotNull() && parentIndex == Invalid`) and clears that object's
  Active for the frame. The editor is where it showed: gizmo handles and the selection border are
  inframe objects parented to the selected object and carry no span, so an object leaving its span
  drew its handles at (0, 0) for exactly one frame - the frame their owning service reads before it
  learns the object is gone. Only visibility is taken; the slot, the collider and the layer stay,
  because collision and the editor's hit-testing walk the same index space.
- **The composed mask reaches a per-type array, never a provider.** `BuildInstancesParentingJob`
  folds it into `ShapeVisibles` for shapes and into `EffectRenders` for effects
  (`EffectRenders[i] && visible` - `BuildInstancesJob` wrote the effect RESOURCE's own `Render` flag
  there, and `Active` is per OBJECT, so an effect placed twice needs both). Effects went without it
  for a while and an inactive one kept emitting. Texts are the exception to "a per-type array":
  `TextsProvider.Update` reads `GlobalActiveMasks` itself and blanks a slot whose object is inactive.
- **The pool and the material are two decisions off one verdict, and nothing reconciles them.**
  `BuildIdsJob` picks the index range; `BuildInstancesJob.GetMaterialId` picks the batch material,
  reading `ShapeInstances.Shaders` again rather than deriving it back out of the index. They must
  agree - a shape in the opaque pool drawn by the transparent material has neither early-Z (no
  `ZWrite`) nor per-entity depth sorting (no `DepthSorted_Tag`), i.e. strictly worse than before the
  split existed. A texture with no opaque material registered (every user image) falls back to the
  transparent one, which costs early-Z and nothing else. Pinned by `ShapeMaterialSelectionTests`.
- **Preallocation measures with the same verdicts.** `PlayerService.EnsureLevelCapacity` passes an
  `isOpaque` resolver built from `LevelState.ShapeInstances.Shaders` into
  `LevelCapacityUtils.GetPeakUsage` (and `EditorService.Save` does the same when writing the hint).
  Without it every `Auto` object - the default - measures into the transparent family and the opaque
  pool stays at its recommended size.

## Colliders Only (the game's practice mode)

`LevelPlayer.CollidersOnly` / `CollidersOnlyTransparent` / `CollidersOnlyColor` /
`CollidersOnlyBackground` (read by the camera owner, not by any job), driven by `Services.Game`'s
`GameCollidersOnlyService` from `GraphicsSettings.CollidersMode`. No overlay objects are
created - the editor's overlay route is capped at `ColliderViewMaxObjects` and cannot carry a frame -
the Build jobs substitute data in place instead, in `BuildInstancesJob`'s ShapeObject branch:

| Field | Normal | In this mode |
|---|---|---|
| `MeshIds` | the shape's mesh | the COLLIDER's mesh; 0 (not drawn) when the collider is null or unregistered |
| `MaterialIds` | per texture and verdict | the Null-texture material |
| `ShapeUVs` | the shape's UV | `defaults.uv` |
| `ShapeColorMatrices` | the shape's colour | the flat fill colour |

- Correct because collider ids live in the same `ShapeId` space and resolve through the same
  `ShapeId2MeshId` map - exactly how the editor draws one. Collision reads `ColliderIds`,
  transforms and `CompositeShapes`, never meshes, so it is untouched; `ColliderIds` is still written
  unconditionally.
- **Inframe objects are ALWAYS exempt** (`ObjectId.IsInframe()`): the avatar and the cursor. Level
  effects are hidden in `BuildInstancesParentingJob` (not through `EffectsActive`, which settings
  rewrite and which would hide the avatar's inframe effects too), level texts by
  `TextsProvider.HideLevelTexts`.
- **The pool and the material must still agree.** With alpha used, the material is transparent, so
  `BuildIdsJob` sends every level shape to the TRANSPARENT pool too, and its batch-key helpers mirror
  the substitution. Both jobs ask `Utils/CollidersOnlyMath`, the same way both ask
  `BuildInstancesJob.GetMaterialId` normally. Without alpha each shape keeps its own verdict and the
  Null material follows it.
- **The transparent pool is sized from the level's measured split**, so while transparency is forced
  `LevelPlayer.EnsureCapacity` grows the transparent request by the opaque one
  (`CollidersOnlyMath.ForForcedTransparency`), and turning `CollidersOnlyTransparent` on re-runs it.
  Otherwise the first frame overflows and `TryGrowForFrame` logs a mid-playback warning.
- `BuildGeometry` (the bot lookahead) goes through the same jobs; harmless, since geometry and
  collision read none of the substituted fields.

## Per-frame pipeline (read this before touching any Build/Render job)

`LevelPlayer.Simulate` does two steps:

**Step 1 - Build** (`LevelFrameStateBuilder.Build`, all on `Unity.Jobs`, `.Complete()`d before
returning):
1. Phase A, four independent jobs combined via `JobHandle.CombineDependencies`:
   `BuildIdsJob` (which ids are alive this frame, from the `Frame2Id`/`Audio2Id` interval trees),
   `BuildThemeJob` (resolves the active theme into `FrameTheme`, a `ThemeMatrix` - see "Theme-
   referenced colors" below), `BuildCameraJob`, `BuildPlayerJob`.
2. Phase B, gated by `FrameIds.HasIds`/`HasAudioIds`: `BuildCameraColorJob` (theme-aware level
   background color → `FrameBackground`) and `BuildPostProcessingJob` (→ `FramePostProcessing`)
   always run together whenever *either* id set is present, alongside `BuildAudioJob` (only if
   `HasAudioIds`) and/or `BuildInstancesJob` (only if `HasIds`) - 4 jobs combined when both id sets
   are present, 3 when only one is. **If neither id set is present, none of these four jobs run** -
   `FrameBackground`/`FramePostProcessing` silently keep last frame's stale value on a fully-empty
   frame (e.g. before any level content has started).
3. Phase C: `BuildInstancesParentingJob` runs after `BuildInstancesJob` (needs its local
   transforms, so only when `HasIds`) - walks each instance's parent chain and writes global
   transforms/visibility, and as a phone-perf special case also writes
   `ShapeMatrices`/`ShapeVisibles` inline. This is intentionally conservative sequencing - don't reorder without re-checking the data
   dependencies above.

**Step 2 - Apply** (main thread, against the now-populated `LevelFrameState`):
`_effectsProvider.Apply` → `_textsProvider.Apply` → `_postProcessingProvider.Apply` →
`_audioProvider.Apply` (only when time/speed/play actually changed) →
`OverlapDetectionProvider.ForceUpdateData` (only when `FramePlayerData.Collision` is set).
**The audio half can follow a second clock**: while `LevelPlayer.StartAudioClock` runs, the audio id
query (`BuildIdsJob.AudioFrame`), `BuildAudioJob` and `AudioProvider` see a `FrameData` at real time
read off `dspTime` (one sample shared with `AudioProvider.Apply`), speed 1, playing - whatever the
caller simulates. Only the editor's video export uses it. Cost: the clock is sampled once per
`Simulate`, so keyframed volume, pan and effect parameters move at the simulation's own frame rate, and
a track entering its span starts up to one simulated frame late (position right, first moments missing).
**Shapes have no apply call here** - shape rendering is driven separately every
`PresentationSystemGroup` tick by the DOTS `RenderInstancesSystem`, which reads
`LevelFrameState.FrameShapeInstances`/`FrameIds` directly via a reference stashed by
`ShapesProvider`.

- `LevelFrameState.cs` - the per-frame "blackboard": native containers sized from a
  `FrameCapacities` and reused every frame (no per-frame allocation; they are only ever resized
  through `EnsureCapacity`/`Resize` - see "Frame capacities" above). Composed of the six
  `Models/Groups/*FrameGroup` structs plus `FramePlayerData`/`FrameTheme`/`FrameBackground`/
  `FramePostProcessing` (the latter two `NativeReference<T>`, one value per frame, not per-object).
  Every Build job writes into it; every Provider reads from it.
- `LevelFrameStateBuilder.cs` - the scheduler above; not a job itself.

## Theme-referenced colors (`ThemeMatrix`)

`BuildThemeJob` resolves the level's currently-active theme into `FrameTheme`
(`NativeReference<ThemeMatrix>`), which `BuildInstancesJob`, `BuildCameraColorJob`, and
`BuildPostProcessingJob` all take as a `[ReadOnly]` dependency and pass into `FrameMath.GetColor3`/
`GetColor4`/`GetColor4X4` (both Local and Global families) or `PostProcessingMath.Get*` - any
`Color3KeyState`/`Color4KeyState`/`Color4X4KeyState` field can carry `ColorType.ThemeRef` instead of
a literal value, resolved against this matrix by index. This is why all three jobs schedule after
`BuildThemeJob` (Phase A) despite living in Phase B/C.

## Conventions specific to this folder

- **Empty keyframe collections are valid data** (see root CLAUDE.md) - every `FrameMath.Get*`/
  `GetGlobal*` starts with `if (states.Length == 0)`/`if (slice.Length == 0) return fallbackValue;`, falling back to
  `defaults.*` (`BH.Core.Utils`). Any new code reading a keyframe slice directly must replicate this,
  not assume ≥1 keyframe.
- **`FrameMath`** has two parallel families: "Local" (`GetBool/GetFloat/GetFloat2/.../GetTheme`)
  evaluates a `NativeList<TKeyState>` against absolute frame/time - used for camera/player/theme.
  "Global" (`GetGlobalInt/Float/.../GetGlobalUV`) evaluates a `NativeSlice<TKeyState>` (a per-instance
  slice of a shared array) against the instance's **local** frame/time via
  `FrameUtils.ToLocalFrameClamped`/`ToGlobalFrame` - used for every per-`ObjectId` component track in
  `BuildInstancesJob`. Both families share the same shape:
  `LevelPlayerMath.FindBoundIndexes` → single-keyframe evaluate vs. two-keyframe `GetLerpT` +
  `lerp`. A new keyframe-typed property needs a new `Get*`/`GetGlobal*` pair added here.
- **Every resolver takes `(in RandomSource src, int track)`**, not a shared RNG - `src` is what the
  object/track *is* (seed + effective layer, via `Core`'s native `LayerMath.GetGlobalLayer` over
  `Id2ParentId`/`Layers`, + span start), `track` is which field is being read,
  and a value is drawn at the **keyframe's** frame and then interpolated. Build jobs construct `src`
  once per object (`BuildInstancesJob`) or per level (`RandomSource.Global`, camera/post-processing)
  and pick the `track` from `Core`'s `RandomTracks`. Read `Core`'s CLAUDE.md "Determinism" before
  adding a resolver or a track id - drop the track and two fields sharing a range draw the same
  number, drop the source and every object on screen does. `GetShake` is the one per-frame exception.
- **`LevelPlayerMath.FindBoundIndexes`** is the one index-resolution primitive every `FrameMath.Get*`
  builds on - a linear scan over a slice, with `FindBoundIndexesSorted` as its `NativeSortedList`
  binary-search twin (`FrameMathTests.GetFloat_ListAndSortedOverloads_AgreeOnEveryFrame` is what
  fails if the two drift). **The bracket is `[last keyframe at or before the frame, first keyframe
  after it]`, and an exact match is the LOWER bound, never both.** Answering an exact match with the
  same index twice reads downstream as "one keyframe" and returns its value unchanged - which froze
  every object for the whole cell its keyframe sits on and then snapped it to wherever the
  time-based interpolation had reached, a quarter of the motion on a four-cell gap. The value AT a
  keyframe is identical either way (`t` is zero at the cell's own start); only the rest of that cell
  moves now. **`frame` picks WHICH pair, `time` decides HOW FAR** - the two arguments are not
  redundant. Two keyframes on one frame resolve to the LATER of them, at their own frame and past it
  alike. Two regression tests are worth reading before touching this:
  `LevelPlayerMathTests.FindMatchIndexes_FrameBeforeAllKeyframes_TwoElements_ClampsToClosestUpper`
  (a past bug where the exact-match branch overwrote both indexes) and
  `FindBoundIndexesSorted_RandomQueries_MatchesLinearScanReference`.
- **`[StructLayout(LayoutKind.Explicit)]` + `[FieldOffset]` + unsafe `GetData<T>`** packs
  heterogeneous per-effect/per-audio-slot properties into one fixed-size blittable struct addressable
  by a runtime property index (`AudioProperties`, `EffectProperties`) - this is how
  `AudioMath.SetMixer`/`EffectMath.SetEffect` push arbitrary property types onto
  `AudioMixer`/`VisualEffect` without per-property boilerplate. `EffectProperties` additionally needs
  `Data2Property`/`Property2Data` indirection because field declaration order is packed by size
  (128/16/8/4/1-byte groups) while the logical property index order (from the SDK's
  `EffectGameStatic`) differs. **A new effect property must be added in six places**: this struct
  (a field plus its offset), `EffectProperties.SetElements`' `Add(dataIndex, offset, index)` row,
  `EffectMath.GetEffect*` (population **in every branch** - a shape branch that skips a field
  inherits whatever the previous shape left in it), the `Mask.Set` line beside it, `Core`'s
  `EffectGameStatic` (shader id + `Index_*` + table row) plus `Core`'s `EffectDefaults` if the
  property needs a non-scalar default (a job may read THAT type and never `EffectGameStatic`,
  whose static constructor calls `Shader.PropertyToID` and is therefore Burst-poison - see `Core`'s
  CLAUDE.md), and **both** `.vfx` assets, which are matched by NAME rather than by index. Before adding one, check whether an existing generic slot
  in the matching `*State` is free for the variant you are extending - `EffectShapeState`'s are
  shared on purpose (see `Core`'s CLAUDE.md), and reusing one costs no index at all, which also
  keeps `RandomTracks.Effect` stable for existing levels.
- **`FixedBitArray64` dirty/active mask pattern** recurs in `AudioProvider`/`EffectsProvider`:
  `disableMask = prevMask & ~nextMask`, reset those, then `SetOverrides` for `nextMask` - always
  reset-before-set, and skip entirely when `enableMask.None()`. `AudioMath`/`EffectMath`'s
  `GetAudioX`/`GetEffectX` helpers compute these masks via an approximately-equal "is this
  non-default" check per sub-property, so only overridden params get pushed downstream.
- **Count-driven pool pattern** (not id-driven) repeats verbatim across `AudioProvider`,
  `EffectsProvider`, `TextsProvider`, `TextCharacterCache`: pre-instantiate a pool of that family's
  `FrameCapacities` GameObjects under one root `Transform` (resized only via its own
  `EnsureCapacity`), then each frame
  `SetXActive(count)` grows/shrinks by enabling from the low end / disabling from the high end
  (never mid-pool holes).
- **Native allocator convention**: `Allocator.Persistent` for anything living across frames (all
  `Groups/*`, provider-owned arrays), `Allocator.TempJob` for short-lived per-call scratch
  (`OverlapDetectionProvider`'s result references), `Allocator.Temp` only inside tests /
  `CollisionUtils.GetAABB`'s 4-corner scratch. `[NativeDisableParallelForRestriction]` appears
  wherever a job writes into a type-local dense index different from its `Execute(int index)` loop
  index (e.g. `BuildInstancesJob` writing `ColliderIds[shapeIndex]` while looping `index`).
- **`struct` vs `class`**: `struct` for anything crossing into Burst/job land or stored in a
  `NativeArray` (models, groups, jobs); `class` reserved for main-thread-only orchestration/provider
  code (`LevelPlayer`, `LevelFrameStateBuilder`, all of `Providers/*` except `RenderInstancesSystem`).

## Files that punch above their size (read before extending)

- `Utils/FrameMath.cs` - the keyframe-evaluation engine every Build job depends on; understand the
  Local/Global split and the empty-collection fallback before touching any Build job.
- `LevelFrameStateBuilder.cs` + `LevelFrameState.cs` - the entire per-frame dependency graph; read
  together (see pipeline section above).
- `Models/Effects/EffectProperties.cs` + `Utils/EffectMath.cs` - the packed-struct/property-index/
  mask machinery; any new effect parameter touches both (plus the SDK's `EffectGameStatic`).
- `Jobs/BuildInstancesJob.cs` - the single largest Build job (transform resolution + all three
  `ObjectType` branches). Its header is worth reading for one reason that is not about this job at
  all: the VFX bug its TODO used to blame is long fixed, and `BH_USE_BURST` is off in
  `ProjectSettings` for DEBUGGING, not because of it.
- `Jobs/BuildInstancesParentingJob.cs` - small file, but the `stackalloc` parent-chain walk plus the
  inlined texture-matrix phone-perf optimization is easy to misread as dead code if skimmed.
- `Providers/EffectsProvider.cs` - five-step `Apply` mixing jobs and main-thread VFX calls; the
  "effect identity changed" vs. "dirty mask only" distinction in `UpdateProperties` is easy to miss.
- `Models/Effects/EffectTimeData.cs` - how a scrub is turned into `Simulate` calls, and the one place
  where playback quality is traded against step count. **A replay covers the last `LifetimeMax`
  seconds, not the whole history** (`GetReplayWindow`/`GetReplayStart`): a particle older than its own
  lifetime is gone, and `Core_Loop` gates both of the graph's spawners (constant rate when set, one
  burst at zero when not - see the asset's `Loop` parameter), so a looping effect's window is
  stationary and a one-shot past its lifetime replays *nothing at all*. Before this, the distance
  simulated grew with the playhead, and since VFX Graph spawns one `Simulate` step's worth of
  particles at a single age, the resulting coarse step collapsed a spawn stream into same-age packets -
  read on screen as the effect losing its randomness, though the graph's own per-particle draws
  (all 8 `Operator.Random` nodes are PerParticle, non-constant, and feed only `Initialize`) were never
  involved. `LifetimeMax = 0` means "unknown" and keeps the old full replay. The same window turns a
  long forward jump into a replay too - everything alive dies inside such a jump anyway.
  **The step budget is split by what a coarse step COSTS, not by how often the path runs.**
  `EffectTimeData.ReplayStepBudget` (from `EffectsGraphicsSettings.ReplayStepBudget`, 32 by default,
  reaching the pool through `LevelPlayer.ApplyGraphicsSettings`) covers every replay - an edit's, a backward scrub's, a long forward
  jump's, and a catch-up on a slot sitting at `CurrentTime == 0` (freshly acquired, or scrubbed out of
  its span and back in): all of those rebuild the graph from empty, so every step is a spawn cohort
  and quantizing them returns the whole stream as that many visible packets. `MaxStepsPerSegment` (10)
  is left to a catch-up on a graph that is genuinely mid-flight, where a coarse step costs one gap in
  an otherwise intact stream - that is also the path the GPU feedback-spiral cap was written for, and
  the reason it stays a constant while the replay budget is a setting.
  **The pool's per-frame ceiling is a setting too** (`EffectsGraphicsSettings.FrameStepBudget`, 256 by
  default, held as `EffectsProvider._frameStepBudget` and passed to `EffectCommandBuffer
  .GetCompression`): the replay budget decides how one effect LOOKS, this one decides what the worst
  frame COSTS, and a device that cannot afford the accuracy lowers either.
  Whatever the budget, that path splits into a coarse `head` (step quantized to `TargetDeltaTime * 2^k`,
  aligned to zero, capped by a step budget derived from `MaxScrubTime / TargetDeltaTime`) and an
  exact `tail` (the last `MaxScrubTime` seconds, always at the real step). Both properties are load
  bearing: the quantized head is what makes two neighbouring scrub targets share their commands
  (an unquantized step made every frame of a backward scrub a different simulation, so the particles
  reshuffled at random), and the exact tail is what keeps what's actually on screen matching normal
  forward playback. `MaxScrubTime` therefore means "length of the exact zone", not "far/close
  threshold" - `EffectCommandBuffer` holds up to `MaxSegments` of them, since a stop event splits the
  path in two and each half carries its own head and tail.
- `Providers/ShapesProvider.cs` + `Providers/RenderInstancesSystem.cs` - the job-based-simulation
  → DOTS-presentation bridge; read as a pair.
- `Providers/PostProcessingProvider.cs` - Volume/VolumeProfile bridge; the `FilmGrainType` →
  `FilmGrainLookup` off-by-one shim and `ColorCurves`' lazy `TextureCurve` rebuild-on-change are easy
  to miss.
- `Utils/PostProcessingMath.cs` + `Models/PostProcessing/*FrameData.cs` - parallel structure to
  `EffectMath`/`EffectProperties`, one `Get*`/`Lerp` pair per effect; any new PostProcessing effect
  touches both plus `PostProcessingProvider`.
- `Bots/Reflex/ReflexLookahead.cs` + `Bots/Reflex/Jobs/PickReflexTargetJob.cs` - the two biggest
  files in the folder and the whole of the bot's decision. The lookahead owns the ring, the scratch
  frame state and the build budget; the pick job owns every tie-break, the hysteresis and both
  reasons to spend a dash. Read `Docs/Bots/REFLEX_BOT.md` before changing a number in either.

## Folders with no file of their own

These have no subfolder `CLAUDE.md`, so their description stays here in full.

- **PostProcessing/** (top-level folder) - just the original `README.md` design spec (PA→URP volume
  parameter mapping notes). **The implementation itself lives elsewhere in this assembly, not in
  this folder**: `Models/PostProcessing/`, `Utils/PostProcessingMath.cs`,
  `Jobs/BuildPostProcessingJob.cs`, `Providers/PostProcessingProvider.cs` - see the pipeline and
  central-services sections. Don't take this folder's near-emptiness as "not implemented."
