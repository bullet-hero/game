# CLAUDE.md — Assets/Code/GamePlayer

This file is scoped to `GamePlayer` (asmdef, `allowUnsafeCode: true`), the runtime **level-playback
/simulation engine**. It depends on `Core`, `Shared`, the SDK, and the vendored
`vertoker.UnityIntervalTree`/`vertoker.CollisionDetection2D` packages. Heavily Unity Jobs + Burst +
DOTS (`Unity.Entities`). Not touched by `GameEditor` (the editing-domain asmdef) — that one only
depends on `Core`/`Shared`; this folder is consumed by `Services.Game` (playback) and
`Services.GameEditor` (in-editor preview simulation) but does not depend on either.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, `BH_USE_BURST` gating, etc.) — this file only adds folder-local context.

## Composition root

- `LevelPlayer.cs` — the entry point of this folder. Owns and wires `LevelFrameState`,
  `LevelFrameStateBuilder`, and every `Providers/*` (including a `UnityEngine.Rendering.Volume`
  constructor param feeding `PostProcessingProvider`, exposed as a `PostProcessingActive` get/set).
  Single per-frame API: `Simulate(ref LevelState state, FrameData data)`. `ClearLevel()` resets text
  cache + audio; `Dispose()` tears down every provider + `LevelFrameState`'s `Allocator.Persistent`
  native containers.
- `LevelPlayerSettings.cs` — `ScriptableObject` tunables: two `Models/LevelCapacityProfile` blocks
  (Desktop/Mobile, picked by `Application.isMobilePlatform`) plus `MaxChildInherit` (16, parent-chain
  depth cap for `BuildInstancesParentingJob`'s `stackalloc`). `Recommended` is the startup size,
  `Maximum` the per-device hard ceiling **derived** from the profile's parameters + `SystemInfo
  .systemMemorySize` (see "Frame capacities" below), `Resolve(requested)` clamps into that range.

## Frame capacities (read before touching any buffer size)

Per-frame buffers are **not** one number anymore. `Models/FrameCapacities.cs` is a six-field struct
(`Instances`/`ShapesOpaque`/`ShapesTransparent`/`Effects`/`Texts`/`Tracks`, plus the derived
`ShapesTotal`), each family sized independently: an instance slot is a few hundred bytes of native
memory, but an effect or text slot also owns a real GameObject (VFX graph instance /
`UniTextWorld`), so growing them in lockstep with the object count would instantiate thousands of
objects nobody needs.

**The two shape families cannot borrow from each other** — they are separate entity archetypes
(see "The opaque/transparent split" below), so a level that fits in `ShapesTotal` can still overflow
one of them. Both are sized from `LevelHints.Limits.ShapesOpaque`/`ShapesTransparent`, both get their
own `Required*` counter, and their sum should exceed what the single old `Textures` number was.

Capacity changes at three points, all of them going through `LevelPlayer`:
1. **Preallocation** — `PlayerService.InitLevel` measures the level's heaviest frame
   (`BH.SDK.Utils.LevelCapacityUtils.GetPeakUsage`, raised by the level's own advisory
   `LevelHints.Limits` hint and a reserve for inframe objects) and calls
   `LevelPlayer.EnsureCapacity`.
2. **Emergency growth** — `Simulate` checks `FrameIds.HasOverflow` right after `Build`; if the frame
   didn't fit it grows by `LevelCapacityProfile.GrowthFactor` and **rebuilds the same frame once**,
   so the frame still renders in full. Reported as a warning during playback, as a plain log inside
   the editor (`LevelPlayer.RoutineCapacityGrowth`, set by `Services.GameEditor`'s `EditorService`).
   At the ceiling it reports once (`CapacityLimitReached`, surfaced to the player by `PlayerService`
   through `UserLogger`) and keeps playing with the excess objects dropped — it must never crash.
3. **Reset** — `PlayerService.DisposeLevel` calls `ResetCapacity()`, the only path that shrinks.

**Overflow is always handled, never assumed away.** `BuildIdsJob` queries the interval trees into
self-growing scratch `NativeList`s (`IdsFrameGroup.QueryScratch`/`AudioQueryScratch`) instead of
straight into `Ids` — the `NativeArray` overload of `NativeTreeExtensions.Query` has no bounds check
at all — then copies only what fits and records the exact demand into `Counts`' `Required*` slots.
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
reject a fragment before shading it — the measured cost centre on mobile (95-97% of GPU time is
fragment shading, ~60-70x overdraw in the 1000-shape stress scene).

- **It is an archetype split, not a material one.** `RenderMeshUtility.AddComponents` bakes Entities
  Graphics' `DepthSorted_Tag` into the archetype when the template material's `_Surface` is 1, and
  an archetype is fixed at prototype creation. So `ShapesProvider` builds **two prototypes** from
  `GameResources.ShapeMaterialOpaque`/`ShapeMaterialTransparent`; a shape picks its pool by picking
  an index, never by adding or removing a component at runtime.
- **One partitioned index space, one group.** Opaque occupies `[0, ShapesOpaqueCapacity)`,
  transparent `[ShapesOpaqueCapacity, ShapesCapacity)`. `ShapeInstancesFrameGroup` stays a single
  struct and `BuildInstancesJob`/`BuildInstancesParentingJob` are unchanged — they still write one
  array at one index. `BuildIdsJob` is where the fork lives: it reads the per-object verdict
  (`ShapeOpaque`, `ObjectId → bool`, resolved at load by `Core`'s `ShapeShaderResolver`) and runs
  two cursors, two capacity clamps, two `Required*` counters, two overflow paths.
- **There is no `[0, count)` loop over shapes any more.** Use `FrameIds.ShapeSpace`
  (`ShapeOpaqueEnd`/`ShapeTransparentBase`/`ShapeTransparentEnd`). The failure mode of getting this
  wrong is silent — collision that walks the count instead of the space simply stops seeing every
  transparent object, and the player walks through bullets.
- **Coplanar objects get a deterministic micro Z offset, on BOTH paths.**
  `BuildInstancesParentingJob.GetLayerZOffset` = `(uint)objectId.value % ValueRules
  .LayerZOffsetCount * ValueRules.LayerZOffsetStep` (512 × 0.001, so it can never cross the 1.0 the
  layer coefficient spaces layers by), applied to the composed global Z, once. The two paths need it
  for different reasons that produce the same artefact: an opaque pair at one depth defeats early-Z
  and `ZTest LEqual` hands the pixel to whichever drew last, while a **transparent** pair ties inside
  the depth sort Entities Graphics runs over the `DepthSorted_Tag` archetype — and that tie is broken
  by the dense shape index, which moves between frames for ordinary content (see the sorting bullet
  below). So the transparent case does not merely shade twice, it **reorders**, which is the visible
  flicker. It was gated on the opaque verdict once, which left exactly that case uncovered
  (weathergirl's two `Circle`s under `PUmdle`, both global layer −31, both `Auto` → Transparent
  because their alpha is 0.83/0.89).
  - **Inframe objects are exempt** (`ObjectId.IsInframe()` → offset 0). The editor's overlays and the
    avatar stack themselves by hand at `ValueRules.MinLayerDelta` (0.01) inside the reserved bands
    above `MaxLayer`, and this offset spans 0.511 — fifty of those steps, enough to throw a gizmo
    handle across dozens of its own bands. They also never need it: nothing puts two of them at one
    depth by accident.
  - The ordinal comes from `ObjectId` rather than the frame index because a frame index is unstable
    across frames and an unstable ordinal is precisely the flicker this exists to prevent.
  - It must never reach the randomness key — `BuildInstancesJob` builds `RandomSource.ForObject` from
    the effective layer, deliberately not the offset Z, or every level's random content would change.
    That is why it is applied **after** `GlobalTransforms` is written: only the render matrix sees it,
    and collision keeps reading the authored depth.
  - What it does **not** do is pick a *correct* order. Two overlapping semi-transparent shapes on one
    layer have no author-specified order; this makes the order stable and reproducible, not right. An
    author who needs a specific one separates the layers.
- **Dense opaque indices are handed out SORTED by (material, mesh), not in arrival order.** Entities
  Graphics merges a draw only across adjacent entities of one chunk, and render entities are created
  once in index order — so which object gets which dense index decides whether anything can be
  instanced at all. Arrival order filled every chunk with a random mix of shape meshes and
  measured **968 draw calls for 1000 shapes**; sorting turns each run of equal keys into one
  instanced draw. `BuildIdsJob` collects the frame's opaque shapes into `IdsFrameGroup
  .ShapeOpaqueOrder` (`Models/ShapeBatchOrder.cs`, material packed high, mesh low, one 64-bit
  compare), sorts, then assigns. Two properties are load bearing: the capacity clamp still runs in
  **arrival** order, so *which* objects are dropped on overflow is unchanged and only their order
  moves; and the sort key comes from `BuildInstancesJob.GetMaterialId`, so the order sorted into and
  the material drawn with can never diverge. Only the **opaque** pool is sorted — the transparent
  archetype carries `DepthSorted_Tag` and Entities Graphics re-sorts it by depth, so any batching
  order built for it would not survive.
- **Nothing may assume a dense shape index is stable between frames** — it never was (`GetLayerZOffset`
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
- **The composed mask reaches a per-type array, never a provider.** `BuildInstancesParentingJob`
  folds it into `ShapeVisibles` for shapes and into `EffectRenders` for effects
  (`EffectRenders[i] && visible` — `BuildInstancesJob` wrote the effect RESOURCE's own `Render` flag
  there, and `Active` is per OBJECT, so an effect placed twice needs both). Effects went without it
  for a while and an inactive one kept emitting; **`TextsProvider` still reads no visibility at all**,
  so `Active` currently does nothing to a `TextObject`.
- **The pool and the material are two decisions off one verdict, and nothing reconciles them.**
  `BuildIdsJob` picks the index range; `BuildInstancesJob.GetMaterialId` picks the batch material,
  reading `ShapeInstances.Shaders` again rather than deriving it back out of the index. They must
  agree — a shape in the opaque pool drawn by the transparent material has neither early-Z (no
  `ZWrite`) nor per-entity depth sorting (no `DepthSorted_Tag`), i.e. strictly worse than before the
  split existed. A texture with no opaque material registered (every user image) falls back to the
  transparent one, which costs early-Z and nothing else. Pinned by `ShapeMaterialSelectionTests`.
- **Preallocation measures with the same verdicts.** `PlayerService.EnsureLevelCapacity` passes an
  `isOpaque` resolver built from `LevelState.ShapeInstances.Shaders` into
  `LevelCapacityUtils.GetPeakUsage` (and `EditorService.Save` does the same when writing the hint).
  Without it every `Auto` object — the default — measures into the transparent family and the opaque
  pool stays at its recommended size.

## Per-frame pipeline (read this before touching any Build/Render job)

`LevelPlayer.Simulate` does two steps:

**Step 1 — Build** (`LevelFrameStateBuilder.Build`, all on `Unity.Jobs`, `.Complete()`d before
returning):
1. Phase A, four independent jobs combined via `JobHandle.CombineDependencies`:
   `BuildIdsJob` (which ids are alive this frame, from the `Frame2Id`/`Audio2Id` interval trees),
   `BuildThemeJob` (resolves the active theme into `FrameTheme`, a `ThemeMatrix` — see "Theme-
   referenced colors" below), `BuildCameraJob`, `BuildPlayerJob`.
2. Phase B, gated by `FrameIds.HasIds`/`HasAudioIds`: `BuildCameraColorJob` (theme-aware level
   background color → `FrameBackground`) and `BuildPostProcessingJob` (→ `FramePostProcessing`)
   always run together whenever *either* id set is present, alongside `BuildAudioJob` (only if
   `HasAudioIds`) and/or `BuildInstancesJob` (only if `HasIds`) — 4 jobs combined when both id sets
   are present, 3 when only one is. **If neither id set is present, none of these four jobs run** —
   `FrameBackground`/`FramePostProcessing` silently keep last frame's stale value on a fully-empty
   frame (e.g. before any level content has started).
3. Phase C: `BuildInstancesParentingJob` runs after `BuildInstancesJob` (needs its local
   transforms, so only when `HasIds`) — walks each instance's parent chain and writes global
   transforms/visibility, and as a phone-perf special case also writes
   `ShapeMatrices`/`ShapeVisibles` inline. `// TODO found a way to parallelize jobs` marks this
   as intentionally conservative sequencing — don't reorder without re-checking the data
   dependencies above.

**Step 2 — Apply** (main thread, against the now-populated `LevelFrameState`):
`_effectsProvider.Apply` → `_textsProvider.Apply` → `_postProcessingProvider.Apply` →
`_audioProvider.Apply` (only when time/speed/play actually changed) →
`OverlapDetectionProvider.ForceUpdateData` (only when `FramePlayerData.Collision` is set).
**Shapes have no apply call here** — shape rendering is driven separately every
`PresentationSystemGroup` tick by the DOTS `RenderInstancesSystem`, which reads
`LevelFrameState.FrameShapeInstances`/`FrameIds` directly via a reference stashed by
`ShapesProvider`.

- `LevelFrameState.cs` — the per-frame "blackboard": native containers sized from a
  `FrameCapacities` and reused every frame (no per-frame allocation; they are only ever resized
  through `EnsureCapacity`/`Resize` — see "Frame capacities" above). Composed of the six
  `Models/Groups/*FrameGroup` structs plus `FramePlayerData`/`FrameTheme`/`FrameBackground`/
  `FramePostProcessing` (the latter two `NativeReference<T>`, one value per frame, not per-object).
  Every Build job writes into it; every Provider reads from it.
- `LevelFrameStateBuilder.cs` — the scheduler above; not a job itself.

## Theme-referenced colors (`ThemeMatrix`)

`BuildThemeJob` resolves the level's currently-active theme into `FrameTheme`
(`NativeReference<ThemeMatrix>`), which `BuildInstancesJob`, `BuildCameraColorJob`, and
`BuildPostProcessingJob` all take as a `[ReadOnly]` dependency and pass into `FrameMath.GetColor3`/
`GetColor4`/`GetColor4X4` (both Local and Global families) or `PostProcessingMath.Get*` — any
`Color3KeyState`/`Color4KeyState`/`Color4X4KeyState` field can carry `ColorType.ThemeRef` instead of
a literal value, resolved against this matrix by index. This is why all three jobs schedule after
`BuildThemeJob` (Phase A) despite living in Phase B/C.

## Layer map (folders)

- **Jobs/** — the Build chain (see pipeline above) plus render/collision jobs. Every job struct is
  wrapped `#if BH_USE_BURST [BurstCompile(FloatPrecision.Low, FloatMode.Fast,
  OptimizeFor.Performance)] #endif` — copy this attribute verbatim for any new job. **No job is
  exempt any more**: the two that once carried the attribute commented out are gated like the rest,
  and `BuildInstancesJob`'s TODO blaming a VFX bug outlived the fix by long enough to mislead (its
  header now says so). The define being off in `ProjectSettings` is a DEBUGGING choice — see root
  CLAUDE.md — so anything measured with Burst off measures that configuration, not the game.
- **Models/** — plain data types: root-level (`AABB2D`, `CircleCollisionData`, `CollisionResult`,
  `LevelPlayerInfo`, `PlayerFrameData`, `TextFrameData`), `Audio/` (`AudioProperties`,
  `TrackTimeControl`), `Effects/` (`EffectCommandBuffer`, `EffectControlData`, `EffectProperties`,
  `EffectTimeData`), `PostProcessing/` (`PostProcessingFrameState` — `LevelFrameState.
  FramePostProcessing`'s payload — plus one `<Effect>FrameData` per URP volume effect, each with a
  `Lerp` static method; bool/enum fields never blend, matching `FrameMath.GetBool`'s Floor
  convention), `Groups/` (the six per-object-type frame buffers — see below).
- **Providers/** — main-thread-owned pools/bridges that turn `LevelFrameState` into actual
  Unity objects (`AudioSource`, `VisualEffect`, `UniTextWorld`, ECS entities). See "Central
  services" below.
- **Utils/** — static math/helpers consumed by the Jobs (`FrameMath`, `LevelPlayerMath`,
  `AudioMath`, `EffectMath`, `PostProcessingMath` — parallel to `EffectMath`/`AudioMath`, one `Get*`
  per effect, theme-aware for Bloom/Vignette/LiftGammaGain/ShadowsMidtonesHighlights,
  `CollisionUtils`, `NameUtils`).
  - **The avatar's movement is NOT here any more** — it is the SDK's `BH.SDK.Avatars.AvatarMovement`
    (`Assets/Plugins/BulletHeroSDK/UnityExtensions/Avatars/`). It used to be `AvatarStepMath` plus
    three value types in `Models/`, placed in this assembly because `Services.Shared` references it
    and not the reverse, so the bake — native, jobs-bound, therefore this assembly's — could reach it
    while `AvatarController` could not have been reached the other way. Moving it into the SDK put it
    below BOTH of them and collapsed something the old note got wrong: **there was exactly one copy of
    the ARITHMETIC and three of the STATE MACHINE around it.** The controller held the timers as loose
    fields, a per-frame `AvatarStepState` re-assembled them, and this assembly's own
    `WarmReplayCheckpoint` restated the whole thing by hand — its header said so — because the
    `TimePoint` it needed was private to a class three assemblies above. `WarmBake` now replays an
    `AvatarMovement`, which is the value the player's avatar is moved by.
  - **`AvatarStepResult.TargetSpeed` is the speed TRAVELLED, not the setting** (over in the SDK with
    the rest of it, but recorded here because this assembly is where the bug it fixes was seen), and
    the distinction is what separates
    a crawl from a sprint for everything downstream. In target mode the last fraction of a unit is
    approached at the speed that fraction needs; the position is identical either way (the snap onto
    the target was already exact), but `AvatarController` reads it back to decide whether the avatar
    is travelling at all. Before that, following a route reported full walking speed for a step of a
    hundredth of a unit, so the move trail was emitted at sprinting velocity while the avatar
    crawled - the particles sat under it instead of behind it - and the flag flipped at frame rate
    around `ArrivedDistance`, blinking the trail and restarting the stop-squish spring several times
    a second. **The dash and the knockback are deliberately exempt**: both cover a distance the
    balance is built on rather than closing on a point.
- **Bots/** — `Reflex/` (the lookahead, its five jobs, its tunables and the pure math they share)
  and `Warm/` (the whole-level route bake: `WarmBake`'s five sliced phases, `PropagateWarmLayerJob`,
  its tunables and its own math). Nothing in the simulation core references either (see the sections
  below). The two share the clearance field verbatim - `Warm` schedules `RasterizeClearanceGridJob`
  and reads `ReflexMath` rather than restating any of it, because two bots planning against two
  subtly different fields is how one of them ends up wrong in a way nobody can reproduce in the
  other.
  - **`BuildGeometry` takes `withPlayer`, and a whole-level bake must pass it.** The method skips
    `BuildPlayerJob` by default, which is right for the reflex bot - it reads the avatar off the LIVE
    frame, since it plans for the tick it is in - and silently wrong for the warm bake, which plans
    frames it will never live through. The failure is invisible rather than loud: `LevelFrameState`
    CONSTRUCTS `FramePlayerData` as `PlayerFrameData.Default`, so a bake that skips the job does not
    read as missing data; it reads as a level where the avatar is always visible, always steering and
    always size 1. Every `WarmSlot` of every bake carried those defaults until this was found.
  - **A slot's grid is a SWEPT minimum, not a snapshot.** `RasterizeClearanceGridJob` writes an
    atomic minimum, so several frames of one slot rasterized into the same `SlotBase` without
    clearing between them give the lowest clearance any of them had - which is how a plan whose slots
    are several frames long sees a bullet that crosses a cell inside one (`WarmBotSettings
    .SweepSubSamples`). Every sub-sample must use the SLOT'S OWN camera: a grid is addressed in
    exactly one camera, since the plan turns its cells back into world points through it.
  - **A PLANNING SLOT MUST BE LONG ENOUGH TO CROSS A GRID CELL, and getting that wrong froze the bot
    completely.** The warm bot's layer transition may only step to a cell the avatar could reach
    inside one slot; below one cell of walking the only reachable cell is the one it stands in, so
    the plan is correct, produces a route of identical waypoints, and reads on screen as the bot
    standing still rather than as a bug. Cameras here are tens of world units across - weathergirl's
    is 107, so a 64-cell grid has cells of 1.67 while a two-frame slot covers 0.33. The stride is
    therefore RESOLVED from the level's own camera (`WarmMath.StrideForCell`, fed by `WarmBake`'s
    calibration phase), never authored; `WarmBotSettings.PreferredStride` is a floor.
- **Tests/** — `GamePlayer.Tests.asmdef`, EditMode/NUnit, ~25 fixtures. The core four:
  `TrackTimeControlTests` (the audio sync decision struct — see `AudioProvider` below),
  `LevelPlayerMathTests` (`LevelPlayerMath.FindMatchIndexes`, including the regression case below),
  `FrameCapacitiesTests` (the whole `FrameCapacities` algebra — `Max`/`Clamp`/`Scale`/`AnyGreater`/
  `Plus`/`GetTotalBytes`, `FromHint`/`ToHint` round-trip, and `LevelCapacityProfile`'s
  memory-derived `Maximum` fallbacks) and `LevelFrameStateCapacityTests` (`EnsureCapacity` grows only
  the requested family and never lowers one, `FrameIds` always reallocates since it spans every
  family, `Resize` is the only path that shrinks, `HasOverflow`).
  **"Jobs are untested at this layer" stopped being true.** A job whose inputs are arrays rather than
  a `LevelState` is tested by calling `Execute` directly instead of scheduling it — what needs
  pinning is the arithmetic, not Unity's scheduler, and nothing then has to build a level. That
  covers the shape index/batch/material jobs (`ShapeIndexPartitionTests`, `ShapeIndexAssignmentTests`,
  `ShapeBatchOrderTests`, `ShapeMaterialSelectionTests`, `ShapeCollisionRangeTests`),
  `TextComposeJobTests`, `PickObjectsTests`, and four of the reflex bot's five jobs
  (`ClearanceGridTests` for rasterize + collapse, `RouteClearanceGridTests`, `ReflexSteeringTests`
  for the pick, plus `ReflexMathTests`/`ReflexRingKeyTests` for the pure halves — the exact-collision
  probe is shipped off and untested). **Providers stay untested**: they own real `AudioSource`/
  `VisualEffect`/entity objects and need PlayMode. Per root CLAUDE.md's Testing priority, new
  plain-data/math additions to `Models/`/`Utils/` should get tests here first.
- **PostProcessing/** (top-level folder) — just the original `README.md` design spec (PA→URP volume
  parameter mapping notes). **The implementation itself lives elsewhere in this assembly, not in
  this folder**: `Models/PostProcessing/`, `Utils/PostProcessingMath.cs`,
  `Jobs/BuildPostProcessingJob.cs`, `Providers/PostProcessingProvider.cs` — see the pipeline and
  central-services sections. Don't take this folder's near-emptiness as "not implemented."

## Central services (Providers/ — read these before touching the Apply step)

- **`ShapesProvider`** — sets up the DOTS side: instantiates `FrameCapacities.ShapesTotal` render
  entities from **two** prototype entities (opaque / transparent, see "The opaque/transparent split"
  below), tags each with a `ShapeInstanceIndexComponent` (dense index), then hands the entity array
  + a `LevelFrameState` reference to `RenderInstancesSystem.Init`. It also overwrites `RenderBounds`
  on each prototype with the shape library's **union** bounds, because `RenderMeshUtility
  .AddComponents` writes those once from the prototype's own mesh and nothing recomputes them when
  `MaterialMeshInfo.Mesh` changes per entity every frame — wrong bounds make objects vanish near the
  frustum edge and read as a culling bug. Read this together with `RenderInstancesSystem` — it's the
  bridge from job-based simulation into DOTS presentation.
- **`RenderInstancesSystem`** — the only `ISystem` in the folder
  (`[UpdateInGroup(typeof(PresentationSystemGroup))]`); everything else in this folder schedules
  `Unity.Jobs` by hand and `.Complete()`s synchronously, this one runs automatically every ECS frame
  once `Init` has been called. Silently no-ops until then. Owns an `EntityQuery` over
  `ShapeInstanceIndexComponent` and schedules `RenderShapeInstancesChunkJob` each tick — the
  only one of the three `RenderShapeInstances*Job` variants actually wired into production;
  `RenderShapeInstancesEntityJob`/`RenderShapeInstancesParallelJob` are earlier perf experiments
  (their comments record benchmark numbers) left in the codebase, not dead-obviously but worth
  confirming with the author before extending either.
- **THE TWO `.vfx` ASSETS COST PER FRAME WHATEVER THE SIMULATION DOES**, and the numbers on them are
  load bearing. `UniversalVFX_Local`/`UniversalVFX_World` are the only two graphs the pool
  instantiates, and their per-frame passes dispatch over the system's **capacity**, not over its live
  particle count. Two settings therefore decide what a heavy scene costs before any content does:
  - **`capacity` is 1024.** It was **32 768** — exactly `EffectRules.ParticleCount_Max`, i.e. the
    graph was cut for the largest number the format allows rather than for anything authored. Real
    content asks far less: weathergirl's heaviest effect is **500** particles (median 172 over 173
    authored values), volcano's is **130** (median 13), and `ParticleCount_Default` is **10**. At 32
    768 the mobile pool's 32 recommended slots processed a million particle slots every frame to
    carry a few hundred.
  - **`m_CullingFlags` is 3 (`CullDefault`).** It was **0** (`CullNone`) — "always recompute bounds
    and simulate", regardless of visibility, which is why effects cost the same **while the game was
    paused**: `Construct` sets `effect.pause = true` so the level's own clock is the only thing that
    advances a graph, but pause stops only the update pass. The automatic bounds pass
    (`boundsMode: 2`) and the sort (`needsOwnSort: 1`) run per frame per instance over capacity and
    ignore it entirely. The graph editor had raised exactly this warning and it had been silenced -
    `m_UIIgnoredErrors` still carries `CullingFlagAlwaysSimulate`.
  - **Measured**: a Snapdragon realtime capture of the heavy weathergirl scene had the GPU at 99.96%
    utilization with `% Shaders Busy` 94.19% and **`% Time Compute` 86.86%** against 5.88% fragment
    and 7.27% vertex - i.e. neither fill nor draw, and not the CPU either (`PostLateUpdate.VFXUpdate`
    was 1.04 ms). Bandwidth was idle (`GPU % Bus Busy` 6.63%, `% Stalled on System Memory` 0.28%).
    Overdraw was ~2x, which is unremarkable. Anything measured on this subsystem should be read
    against those, not against a step count.
  - **`boundsMode: 2` (Automatic) is still that**, and it is the next lever if one is needed: the
    bounds pass is now culled when the effect is invisible but still runs for every visible one,
    while this assembly already computes every effect's transform itself
    (`RenderEffectTransformsJob`) and could supply bounds without asking the GPU.
  - **`EffectRules.Core.ParticleCount_Max` moved to 1024 with them**, so the format permits exactly
    what a graph holds. The two are one number in three files and `EffectGraphCapacityTests` is what
    fails if they drift; `RuleInRange` repairs itself by clamping, so a level authored above the old
    ceiling comes down through `ValidateAndFix` rather than breaking.
  - **CAPACITY IS WHAT FIXED IT**, confirmed on device: the lag is gone. Culling shipped in the same
    build and its own contribution was never separated, so it stays unmeasured rather than proven.
  - **AND IT WAS VERY NEARLY NOT TRIED**, which is the part worth remembering.
    `docs/issues/EFFECTS_HISTORY.md` §5 - "Hypotheses ruled out by measurement, do not re-test
    these" - carries "Particle capacity. 32 768 -> 512 changed nothing". That line is TRUE. It was
    ruled out against a device-level driver kill (`IOCTL_KGSL_GPU_COMMAND errno 71`, process death)
    whose cause was `EffectCoreState.render` wired into the `alive` attribute; capacity did not stop
    the device dying because capacity was not what killed it. A ruled-out hypothesis is only ruled
    out against THE FAILURE IT WAS TESTED ON, and this was a different failure - nothing crashed,
    the GPU was simply saturated.

- **`EffectsProvider`** — the VFX Graph analog of `ShapesProvider`: pool of
  `FrameCapacities.Effects` VFX GameObjects. `Apply` pipeline: `SetEffectsActive` → `SyncRender` →
  schedule `RenderEffectTransformsJob` over the active `TransformAccessArray` → `UpdateProperties`
  (push changed `EffectProperties`; only re-pushes *all* properties when the pool slot's effect
  identity changed, otherwise only the incremental `EffectUpdateMasks` dirty bits — an important
  perf invariant) → schedule `RenderEffectSimulateJob` (builds an `EffectCommandBuffer` per effect)
  → `Simulate` (main-thread `VisualEffect.Simulate`/`Reinit`/`SendEvent` playback).
  **Three slot operations, not two, and conflating them is a real regression**: `AcquireSlot`/
  `ReleaseSlot` are the pool's own count changing (seed, `Reinit`, identity and clock reset), while
  `SetSlotVisible` is the authored `Render` flag and touches nothing but the enabled bit. A paused,
  disabled graph stands where it was left, so a slot coming back needs no rewind — and
  `RenderEffectSimulateJob` skips hidden slots entirely so their `EffectTimeData.CurrentTime` stays
  in step with the graph across the gap. Folding hiding into `Acquire`/`Release` made a strobing
  `Render` flag cost two `Reinit`s and a replay from zero every frame.
  **Nothing but `EffectCommandBuffer.MaxStepsPerFrame` bounds a frame's total dispatch count** —
  `EffectTimeData.MaxStepsPerSegment` bounds one segment, and the pool multiplies it by the active
  count. Over budget, `Simulate` compresses every segment by one frame-wide factor: same duration,
  fewer steps. It cannot skip commands — `CurrentTime` has already moved, so an unplayed command
  desyncs the graph permanently.
  **THE WORLD GRAPH IS THE GAME'S, NOT A LEVEL'S, and that is a scope decision the format
  enforces.** `EffectCoreState.isLocal` picks which of the two assets a slot runs
  (`GetAssetIndex`), and nothing authored writes it: `EffectObjectCore` has no such field, so a
  level's particles are always local and ride their object's transform. `UniversalVFX_World.vfx`
  exists for debug work and the game's own in-world effects. The reason to keep it there is
  mechanical rather than tidy: **a world-space slot cannot be replayed.**
  `RenderEffectTransformsJob` writes a slot's transform once per frame and
  `EffectCommandBuffer.Playback` then issues every `Simulate` step of the replay under that one
  transform, so a moving world-space effect emits its whole window from where it stands NOW - a
  trail collapses into a burst. Local particles follow the transform, so they are unaffected. Every
  replay path is involved (a backward scrub, an edit's `ForceResimulate`, a long forward jump, a
  fresh slot's catch-up), and fixing it would need the historical transform per step, which the
  frame state does not carry. Anything that starts writing `isLocal = false` owns that problem.
  **Whether the graph exposes a property is cached per ASSET** (`EffectMath.GetSupportedMask`, two
  assets), and `_masks` stores the EFFECTIVE mask — what was really pushed — so the curve/gradient
  pool never sees a return without a matching get.
  **Slot identity is `ObjectId` *plus* `EffectControlData.StateVersion`** (`Core`'s
  `EffectInstancesGroup.StateVersions`, a content hash of the state — read that entry before assuming
  a write moves it) — an `ObjectId` alone never changes while the object stays
  in frame, so an edit of the effect's own data used to reach the graph only after the object left
  and re-entered the frame. A changed version re-pushes every property **and** sets
  `EffectTimeData.ForceResimulate`, since pushing properties into a graph that already played
  changes nothing on screen; the replay from zero is what makes the edit visible under a paused
  playhead. `ForceRefreshAll` (editor refresh, Undo/Redo) does the same thing by hand.
  **A graph's own particle randomness is seeded in `UpdateProperties`, on an identity change** —
  deliberately not in `AcquireSlot`. `resetSeedOnPlay` goes off once per pooled instance in
  `Construct`, and `startSeed` is written from `EffectControlData.RandomSeed` whenever a slot's
  `ObjectId` moves, so the `Reinit` that same branch queues latches it. Seeding on the way up instead
  missed every slot that changes hands **with the count unchanged** (one object leaves the frame as
  another enters, which is the ordinary case), leaving the newcomer replaying with its predecessor's
  seed. The seed itself is derived in `BuildInstancesJob` (which has the effect object's layer/start
  frame; the pool slot doesn't) and carried through as plain data.
  **Particle geometry (`ParticleMesh`) is a shape, not a mesh, until the last moment.**
  `EffectObjectCore.ParticleShapeId` (SDK) → `EffectCoreState.particleShapeId` (`Core`) →
  `EffectProperties.Core_ParticleShapeId`; only `EffectMath.SetEffect` resolves it, through
  `ShapeMeshRegistry.TryGetMesh`, because a `Mesh` is an engine object and cannot ride in a frame
  buffer. **`ShapeId.Square` — the quad — is the default and pushes NOTHING**, since the quad is
  what the graph is authored with; **`ShapeId.Null` is pushed and draws nothing**, the same verdict
  `MeshIds[i] == 0` reaches on the object path, and an id resolving to no mesh is deliberately
  indistinguishable from it. Null used to reset the override instead, which handed the slot back to
  the graph's quad and made "None" in the picker unreachable. What is pushed is
  `ShapeMeshRegistry.EmptyMesh` — one degenerate triangle, session-lived, registered under no id —
  because **`VisualEffect.SetMesh` throws `ArgumentNullException` on null**: a graph cannot be told
  "no mesh" the way an ECS slot can. The **texture** case next
  to it still resets, because there the graph's own default (a white map) *is* the neutral value.
  Two consequences of Null meaning something: `EffectDataPresetScriptable` seeds its own
  `_particleShapeGuid` with Square rather than `Empty`, and an `EffectState` deserialized out of a
  Unity asset arrives with `particleShapeId` at Null whatever the author set (the field is
  `[NonSerialized]` — a `Guid` cannot live in a struct jobs read), which is why `Services.Shared`'s
  `AvatarData.Idle` restores the default explicitly for all three avatar effects.
  It is in `GpuResourceMask` alongside
  texture/curve/gradient: `SetMesh` rebinds a vertex/index buffer, so it must never ride the
  per-frame dirty path. The mesh's UV channel is what makes the texture land on a particle the way
  it lands on an object — see `Core`'s CLAUDE.md on `ShapeMeshUtils.CreateMesh`.
- **A track's volume is a PRODUCT, resolved in `BuildAudioJob`**: its keyframed curve
  (`Audio.VolumeStates`, randomizable like any other value track) times the track's own constant
  fader (`AudioInstance.Volume`, from the SDK's `LevelTrack.Volume`). Both live in `[0, 1]`, so the
  result does too and nothing clamps afterwards. `AudioProvider` reads only the product
  (`FrameAudio.Volumes`) and knows nothing about either half — its own `Muted` override is the third,
  editor-only tier and deliberately bypasses the array rather than writing into it.
- **`AudioProvider`** — mirrors `FrameAudio` onto a fixed pool of `AudioSource`s +
  `AudioMixer`/`AudioMixerGroup`. Sync is **two-tier**, decided per track by `Models/Audio/
  TrackTimeControl` (a pure struct, no `AudioSource` in it, covered by `Tests/TrackTimeControlTests`).
  **`AudioSource.time` is never read** — it updates once per audio buffer (~21ms) and reports the
  START of that buffer, so per frame it is a staircase offset from the truth, and comparing it to a
  smooth game clock yields a sawtooth that periodically crosses any threshold and fires a hard seek
  (heard as the audio stuttering every few frames; two rewrites chased that number before the signal
  itself turned out to be the problem). Instead the source's position is INTEGRATED from
  `AudioSettings.dspTime` — the same clock playback advances on — by re-anchoring
  `(dspTime, clipTime, pitch)` every frame. Drift is `predicted - estimate`: past
  `AudioGraphicsSettings.ResyncJumpTime` on the RAW value it hard-seeks (a scrub or loop wrap must
  not be averaged away), and a smoothed value rides a `PitchCorrection` multiplier on the source's
  pitch otherwise — smoothed because `dspTime` is itself buffer-quantized, and feeding that jitter
  into the rate would wobble the pitch at frame rate. Those three (plus `SyncDeadZone`) reach the
  struct as one `TrackSyncSettings`; the loop's own gain (`DriftSmoothing`) stays a private const,
  since a wrong value there makes it oscillate rather than makes it tighter. **The dead zone
  defaults wide (20ms)**: any pitch other than exactly 1 puts Unity's resampler in the signal path,
  so under a healthy level clock the correction never engages and the resampler stays out of it —
  and `PitchCorrection = 0` disables it outright, leaving the hard reseek as the only correction. When it *did* engage continuously, the cause was
  never in this folder — `Services.GameEditor`'s timeline cursor was writing `PlayData.timeLevel`
  back snapped to the frame grid ~30×/s (see `TimeArrowDrawer.SetFrameWithoutNotify`), which made the
  level clock itself run ~15% slow. **While paused it compares against the last position
  IT applied**, not against the source — a paused source's `time` is buffer-quantized, so a one-frame
  scrub is invisible in it, and on the pause frame itself nothing moved, which is what keeps pausing
  from firing an audible scrub burst. Effective pitch is `data.Speed * FrameAudio.Speeds[i] *
  correction`, so it legitimately reaches past ±4 (Unity's own ±3 is an inspector slider, not an API
  bound). **`FrameAudio.AudioLocalTimes` is not a clip position** — it is how far the track has
  travelled into its clip from its own starting edge, and `ToClipTime` finishes the conversion here
  because a reversed track (`LevelTrack.Speed < 0`) starts at the clip's END, which only the provider
  can know (`clip.length` is a resource property; a job never sees one). Four invariants that each
  fix a real bug, the first of them silently: **a position is only ever written AFTER `Play()`, and
  `Play()` is only called on a source that isn't already running** (`SeekPlaying`) — `AudioSource
  .Play()` restarts a playing source from zero and throws away a `time` written just before it, so
  the write-then-play order left the source replaying its first audio buffer forever while the level
  clock ran off, which then read as an ever-growing desync and re-seeked it every single frame.
  Beyond that: pool slots are keyed by `FrameIds.AudioIds[i]`
  and not by `AudioResourceId` alone (the dense index is reassigned as tracks enter/leave a frame),
  `AudioSource.isPlaying` is only trusted as a self-stop signal when `_played[i]` says it should be
  running (`isPlaying` is false for a PAUSED source too), and `UnPause` is never used — a start is
  always `time = predicted; Play()`. Scrub bursts carry a version stamp plus the provider's
  `CancellationTokenSource`, so one can never pause a track that has legitimately resumed or touch a
  destroyed source.
- **`PostProcessingProvider`** — main-thread bridge from `FramePostProcessing` into a real
  `UnityEngine.Rendering.Volume`/`VolumeProfile` (Bloom, ChromaticAberration, Vignette,
  LensDistortion, FilmGrain, MotionBlur, ColorCurves, LiftGammaGain, ShadowsMidtonesHighlights,
  WhiteBalance, plus `AnalogGlitchVolume`/`DigitalGlitchVolume` from the vendored `URPGlitch`
  package — a plugin dependency not otherwise mentioned in this file). Force-overrides every
  parameter once at construction, then only writes `.value` per frame thereafter. `Enabled` drives
  `Volume.weight`; `ForceDisabled` mirrors `AudioProvider`'s mute flag / `LevelPlayer.PostProcessingActive`.
  **`Enabled` also mirrors onto the camera's `UniversalAdditionalCameraData.renderPostProcessing`**,
  because a weight-0 volume only silences the *effects* — URP still schedules its color-grading LUT
  and UberPost passes, and every `ScriptableRendererFeature` gated on `postProcessEnabled` (both
  `URPGlitch` ones) still runs, so the menu paid several full-screen passes per frame for a stack
  that resolved to defaults. That flag also owns FXAA/SMAA, dithering and Stop NaN — all off on this
  project's camera, which is the only reason the mirroring is visually free.
- **`OverlapDetectionProvider`** — player-vs-shape collision entry point,
  `IObservable<CollisionResult> IsCollided`. Also exposes three **static** helpers used elsewhere in
  the codebase for ad-hoc queries outside the per-frame gameplay path: `CollideShapes(point,
  radius, ...)`, `CollideShapes(point, ...)` (no radius), `PickAll(point, ...)`. The two
  `CollideShapes` schedule over `FrameIds.ShapeSpace`, **not** over `[0, ShapeInstanceCount)` — the
  shape index space is partitioned, and a plain count loop would walk the opaque range only, silently
  making every transparent object non-collidable (see below).
- **`PickAll` is the editor's picker and is a different question**, which is why it has its own job
  (`PickObjectsJob`) and its own result type (`PickResult`, id + layer) rather than sharing the
  damage path's. It walks every INSTANCE, not the shape space; it skips inactive objects, reading the
  same `GlobalActiveMasks` the damage jobs do; and it returns its results **sorted front to back**,
  since that order is a property of the answer rather than of whoever asked. It **was** AABB-only by
  decision, and real geometry reversed that: a library that is mostly slices and rings means a rect
  is mostly padding, so a click landed on whatever object's empty corner sat in front. A ShapeObject
  now answers with its **drawn shape OR its collider** - neither derives from the other, so a
  telegraph beam and an invisible wall are both clicked by what they are - everything else answers
  with its rect, and so does a shape whose two ids resolve to no triangles at all (Null, or dangling:
  nothing is drawn for it either, and selectability is not lethality). The AABB stays the broadphase
  in every branch, which is exact rather than conservative since geometry is fitted to its own
  bounding box. `GameEditorSettings.Selection.PickInvisibleAABB` (off) restores the old whole-rect behaviour.
- **`TextsProvider`** vs **`TextCharacterCache`** — easy to conflate. `TextsProvider` renders
  per-frame `TextObject` instances (pool sized `FrameCapacities.Texts`), driven every `Simulate`.
  `TextCharacterCache` is the font **glyph atlas warm-up cache** (keyed by `FontResourceId`), driven
  directly by `LevelPlayer` at construction/`ClearLevel` — not part of the per-frame pipeline. It
  reads the level's own `LevelHints.FontCharacters` and never computes anything: an absent or
  empty set means "warm nothing for this font", and text renders identically without it.
  - **`TextsProvider` holds two `PagedBufferManaged<char>`** (`Shared.Collections`), one slot per
    pool index, slot length `ValueRules.MaxGameString`: `_source` is what the author typed, `_output`
    is what is drawn. They cannot be one buffer — the per-frame string operations are lossy, so
    composing in place would consume the source the next frame still reads. **Paged is load
    bearing**: `UniTextBase.SetText(char[], start, length)` *retains* the array, so a flat buffer
    reallocated on growth would leave every live `UniTextWorld` reading a dropped one.
  - **A string is copied only when a slot changes hands or its text version changes**
    (`_slotOwners`/`_slotVersions` against `LevelState.Texts`, copied in at the top of every `Apply`) —
    a settled frame copies nothing, and so does retyping a string into the same characters, since a
    version is that entry's content hash.
    `BuildInstancesJob` writes only the owning `ObjectId` into `TextInstancesFrameGroup
    .TextObjectIds`; a job cannot touch a managed string.
  - **A third buffer holds the appearing masks** (slot `TextRules.MaxAppearingMask`), refreshed by
    the same trigger — the mask is a string, so it cannot live on the unmanaged `TextInstance` and
    rides in `TextsGroup`'s entry beside the text.
  - **`TextComposeJob`** (`IJobParallelFor`, Burst) turns each `_source` slot into its `_output` slot
    and reports the drawn length — an *output*, since a fill operation shortens the text. It applies
    **appearing then fillment**, and both predicates are asked about the ORIGINAL index and length,
    so moving the fill can never reshuffle which characters are masked. Its per-character random
    draws (`RandomTracks.Object_TextAppearingOrder`/`Glyph`) are keyed at **frame 0**, not at the
    playhead — that is what makes the hidden set a property of the object, so raising the value
    resolves the text instead of reshuffling it every frame. `GetShake` is the engine's one
    deliberately frame-dependent draw; this is the opposite case. The `RandomSource` reaches the job
    through `TextFrameData`, because only `BuildInstancesJob` can compute an effective layer.
    Scheduled and completed inside `Apply`, and that placement is a requirement: UniText retains the
    output pages and meshes them later in the frame, so the next frame's job must not start first.
    Never move it into `LateUpdate` or defer it past `Apply`.
- **`EffectPropertyPool<T>` is gone.** It existed to materialize a managed `AnimationCurve`/
  `Gradient` per slot out of unmanaged state; curves now live in `LevelState.Curves` as
  real objects keyed by `EffectId`, shared by every slot playing that effect, so there is nothing to
  pool and nothing to hand back. `EffectMath.SetEffect` takes the registry and an `EffectId`
  (carried on `EffectControlData`) instead.

## `Models/Groups/*FrameGroup` pattern

All six share one shape: `struct : IDisposable`, constructed with a capacity int that allocates
every field as `NativeArray<T>(count, Allocator.Persistent)` (or `NativeHashMap`/`NativeReference`),
disposed field-by-field. They are structure-of-arrays per-object-type frame buffers, indexed by a
**type-local dense index**, not by `ObjectId` or frame index directly.

- **`IdsFrameGroup`** — the hub. `Counts` (indexed by `RectIndex`/`ShapeOpaqueIndex`/
  `ShapeTransparentIndex`/`EffectIndex`/`TextIndex`/`AudioTrackIndex` constants, exposed as
  `InstanceCount`/`ShapeOpaqueCount`/`ShapeTransparentCount`/... with `ShapeInstanceCount` the sum
  of the two, plus the six matching `Required*Index` slots holding the pre-clamp demand — see
  "Frame capacities"), the partition accessors `ShapeTransparentBase`/`ShapeOpaqueEnd`/
  `ShapeTransparentEnd` and their blittable roll-up `ShapeSpace` (`Models/ShapeIndexSpace.cs`),
  `Id2Index`/`ParentFrameIndexes`, the bidirectional `Index2X`/`XIndex2Index` maps translating
  global frame index ↔ each type's dense index space, and the `QueryScratch`/`AudioQueryScratch`
  lists `BuildIdsJob` queries into. `HasIds`/`HasAudioIds` gate the builder's job-scheduling branch
  (see pipeline above); `HasOverflow` drives the growth path. `Index2X` maps are sized by the
  instance capacity, `XIndex2Index` maps by their own family's.
- **`InstancesFrameGroup`** — local/global visible masks + `RectTransform2D` transforms.
  `CameraTransform`/`CameraVisible` are indexer properties onto the reserved `FrameIndex.Camera`
  slot. Local and Global are deliberately separate arrays, not in-place updated
  (`// 2 array, 2 jobs, parenting requires precalculation in 1 job`).
- **`ShapeInstancesFrameGroup`** / **`EffectInstancesFrameGroup`** / **`TextInstancesFrameGroup`**
  / **`AudioFrameGroup`** — per-type payload, each consumed by its matching `Providers/*`, each sized
  by its own `FrameCapacities` family (`ShapesTotal`/`Effects`/`Texts`/`Tracks` respectively);
  `InstancesFrameGroup` by `Instances`. `ShapeInstancesFrameGroup` stays **one** struct across both
  render paths — the split is an index range inside it, not a second group (see below).

## The reflex bot's lookahead (`Bots/Reflex/`)

`Docs/Bots/README.md` (what is true of every bot) and `Docs/Bots/REFLEX_BOT.md` (this one's shipped
tuning, its measured negatives, its corpus results) are **the record** — none of that is restated
here. What matters inside *this* assembly:

- **It is a passenger, not a stage of the pipeline.** `LevelPlayer.Simulate` has not gained a line
  for it, and that is a requirement rather than tidiness: the editor simulates while paused, so
  anything folded into `Simulate` is paid for on the one screen where the bot is off by default. The
  host — `Services.Root`'s `ReflexBotDriver` — owns a `ReflexLookahead` and ticks it itself.
- **A ring of GRIDS, not of frame states.** A `LevelFrameState` is every per-frame buffer at the
  level's own capacity, so K of them is K times the whole simulation's working set; K clearance grids
  is a few hundred kilobytes. One scratch `LevelFrameState` is unavoidable — a Build has to write
  somewhere — and K is not. That is why `ReflexLookahead` takes `EnsureCapacity(FrameCapacities)`
  like everything else here: its scratch is sized off the same six numbers.
- **Two `LevelFrameStateBuilder`s run over one `LevelState`** (the live one and the lookahead's),
  which is sound only because `NativeQuickIntervalTree.Query` does not mutate the tree. Nothing has
  misbehaved, but this was reasoned about rather than read — if bot playback ever produces frames the
  live simulation disagrees with, that is the first place to look.
- **The jobs are gated on `BH_USE_BURST` like every other job here.** Exempting them was tried and
  rejected: the define is a debugging switch, and a job that ignores it cannot be stepped into. The
  gap is why it keeps coming up — `RasterizeClearanceGridJob` costs **22 ms managed against 0.6 ms
  compiled** on the same tick, so a budget argued from the debugging configuration is worthless.
- **Wall-clock milliseconds cannot judge a change to the rasterizer.** An unfocused Unity is
  throttled, so a per-tick maximum measures the OS scheduler — a change that could only ever skip
  work tripled it while the mean stayed flat. `RasterizeClearanceGridJob.Work` (cells entered,
  closest-point solves, one `Interlocked.Add` per shape) is the deterministic instrument that
  replaced it: a function of the level, the seed and the tick alone.
- **Memory is taken lazily and never given back** — `Invalidate()` marks the ring stale and the ring
  refills at `MaxBuildsPerTick` per tick, `Dispose()` is the only release. Same rule as every other
  native buffer in this assembly.


## Conventions specific to this folder

- **Empty keyframe collections are valid data** (see root CLAUDE.md) — every `FrameMath.Get*`/
  `GetGlobal*` starts with `if (states.Length == 0) return fallbackValue;`, falling back to
  `defaults.*` (`BH.Core.Utils`). Any new code reading a keyframe slice directly must replicate this,
  not assume ≥1 keyframe.
- **`FrameMath`** has two parallel families: "Local" (`GetBool/GetFloat/GetFloat2/.../GetTheme`)
  evaluates a `NativeList<TKeyState>` against absolute frame/time — used for camera/player/theme.
  "Global" (`GetGlobalInt/Float/.../GetGlobalUV`) evaluates a `NativeSlice<TKeyState>` (a per-instance
  slice of a shared array) against the instance's **local** frame/time via
  `FrameUtils.ToLocalFrame`/`ToGlobalFrame` — used for every per-`ObjectId` component track in
  `BuildInstancesJob`. Both families share the same shape:
  `LevelPlayerMath.FindMatchIndexes` → single-keyframe evaluate vs. two-keyframe `GetLerpT` +
  `lerp`. A new keyframe-typed property needs a new `Get*`/`GetGlobal*` pair added here.
- **Every resolver takes `(in RandomSource src, int track)`**, not a shared RNG — `src` is what the
  object/track *is* (seed + effective layer, via `Core`'s native `LayerMath.GetGlobalLayer` over
  `Id2ParentId`/`Layers`, + span start), `track` is which field is being read,
  and a value is drawn at the **keyframe's** frame and then interpolated. Build jobs construct `src`
  once per object (`BuildInstancesJob`) or per level (`RandomSource.Global`, camera/post-processing)
  and pick the `track` from `Core`'s `RandomTracks`. Read `Core`'s CLAUDE.md "Determinism" before
  adding a resolver or a track id — drop the track and two fields sharing a range draw the same
  number, drop the source and every object on screen does. `GetShake` is the one per-frame exception.
- **`LevelPlayerMath.FindMatchIndexes`** is the one index-resolution primitive every `FrameMath.Get*`
  builds on — currently a linear scan (`// TODO make version for binary search (there is guarantee
  for keyframes in sorted way)`). Has a regression test documenting a past bug where the
  exact-match branch could overwrite both indexes incorrectly — read
  `LevelPlayerMathTests.FindMatchIndexes_FrameBeforeAllKeyframes_TwoElements_ClampsToClosestUpper`
  before touching this function.
- **`[StructLayout(LayoutKind.Explicit)]` + `[FieldOffset]` + unsafe `GetData<T>`** packs
  heterogeneous per-effect/per-audio-slot properties into one fixed-size blittable struct addressable
  by a runtime property index (`AudioProperties`, `EffectProperties`) — this is how
  `AudioMath.SetMixer`/`EffectMath.SetEffect` push arbitrary property types onto
  `AudioMixer`/`VisualEffect` without per-property boilerplate. `EffectProperties` additionally needs
  `Data2Property`/`Property2Data` indirection because field declaration order is packed by size
  (128/16/8/4/1-byte groups) while the logical property index order (from the SDK's
  `EffectGameStatic`) differs. **A new effect property must be added in six places**: this struct
  (a field plus its offset), `EffectProperties.SetElements`' `Add(dataIndex, offset, index)` row,
  `EffectMath.GetEffect*` (population **in every branch** — a shape branch that skips a field
  inherits whatever the previous shape left in it), the `Mask.Set` line beside it, `Core`'s
  `EffectGameStatic` (shader id + `Index_*` + table row) plus `Core`'s `EffectDefaults` if the
  property needs a non-scalar default (a job may read THAT type and never `EffectGameStatic`,
  whose static constructor calls `Shader.PropertyToID` and is therefore Burst-poison — see `Core`'s
  CLAUDE.md), and **both** `.vfx` assets, which are matched by NAME rather than by index. Before adding one, check whether an existing generic slot
  in the matching `*State` is free for the variant you are extending — `EffectShapeState`'s are
  shared on purpose (see `Core`'s CLAUDE.md), and reusing one costs no index at all, which also
  keeps `RandomTracks.Effect` stable for existing levels.
- **`FixedBitArray64` dirty/active mask pattern** recurs in `AudioProvider`/`EffectsProvider`:
  `disableMask = prevMask & ~nextMask`, reset those, then `SetOverrides` for `nextMask` — always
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

- `Utils/FrameMath.cs` — the keyframe-evaluation engine every Build job depends on; understand the
  Local/Global split and the empty-collection fallback before touching any Build job.
- `LevelFrameStateBuilder.cs` + `LevelFrameState.cs` — the entire per-frame dependency graph; read
  together (see pipeline section above).
- `Models/Effects/EffectProperties.cs` + `Utils/EffectMath.cs` — the packed-struct/property-index/
  mask machinery; any new effect parameter touches both (plus the SDK's `EffectGameStatic`).
- `Jobs/BuildInstancesJob.cs` — the single largest Build job (transform resolution + all three
  `ObjectType` branches). Its header is worth reading for one reason that is not about this job at
  all: the VFX bug its TODO used to blame is long fixed, and `BH_USE_BURST` is off in
  `ProjectSettings` for DEBUGGING, not because of it.
- `Jobs/BuildInstancesParentingJob.cs` — small file, but the `stackalloc` parent-chain walk plus the
  inlined texture-matrix phone-perf optimization is easy to misread as dead code if skimmed.
- `Providers/EffectsProvider.cs` — five-step `Apply` mixing jobs and main-thread VFX calls; the
  "effect identity changed" vs. "dirty mask only" distinction in `UpdateProperties` is easy to miss.
- `Models/Effects/EffectTimeData.cs` — how a scrub is turned into `Simulate` calls, and the one place
  where playback quality is traded against step count. **A replay covers the last `LifetimeMax`
  seconds, not the whole history** (`GetReplayWindow`/`GetReplayStart`): a particle older than its own
  lifetime is gone, and `Core_Loop` gates both of the graph's spawners (constant rate when set, one
  burst at zero when not — see the asset's `Loop` parameter), so a looping effect's window is
  stationary and a one-shot past its lifetime replays *nothing at all*. Before this, the distance
  simulated grew with the playhead, and since VFX Graph spawns one `Simulate` step's worth of
  particles at a single age, the resulting coarse step collapsed a spawn stream into same-age packets
  — read on screen as the effect losing its randomness, though the graph's own per-particle draws
  (all 8 `Operator.Random` nodes are PerParticle, non-constant, and feed only `Initialize`) were never
  involved. `LifetimeMax = 0` means "unknown" and keeps the old full replay. The same window turns a
  long forward jump into a replay too — everything alive dies inside such a jump anyway.
  **The step budget is split by what a coarse step COSTS, not by how often the path runs.**
  `EffectTimeData.ReplayStepBudget` (from `EffectsGraphicsSettings.ReplayStepBudget`, 32 by default,
  reaching the pool through `LevelPlayer.ApplyGraphicsSettings`) covers every replay — an edit's, a backward scrub's, a long forward
  jump's, and a catch-up on a slot sitting at `CurrentTime == 0` (freshly acquired, or scrubbed out of
  its span and back in): all of those rebuild the graph from empty, so every step is a spawn cohort
  and quantizing them returns the whole stream as that many visible packets. `MaxStepsPerSegment` (10)
  is left to a catch-up on a graph that is genuinely mid-flight, where a coarse step costs one gap in
  an otherwise intact stream — that is also the path the GPU feedback-spiral cap was written for, and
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
  threshold" — `EffectCommandBuffer` holds up to `MaxSegments` of them, since a stop event splits the
  path in two and each half carries its own head and tail.
- `Providers/ShapesProvider.cs` + `Providers/RenderInstancesSystem.cs` — the job-based-simulation
  → DOTS-presentation bridge; read as a pair.
- `Providers/PostProcessingProvider.cs` — Volume/VolumeProfile bridge; the `FilmGrainType` →
  `FilmGrainLookup` off-by-one shim and `ColorCurves`' lazy `TextureCurve` rebuild-on-change are easy
  to miss.
- `Utils/PostProcessingMath.cs` + `Models/PostProcessing/*FrameData.cs` — parallel structure to
  `EffectMath`/`EffectProperties`, one `Get*`/`Lerp` pair per effect; any new PostProcessing effect
  touches both plus `PostProcessingProvider`.
- `Bots/Reflex/ReflexLookahead.cs` + `Bots/Reflex/Jobs/PickReflexTargetJob.cs` — the two biggest
  files in the folder and the whole of the bot's decision. The lookahead owns the ring, the scratch
  frame state and the build budget; the pick job owns every tie-break, the hysteresis and both
  reasons to spend a dash. Read `Docs/Bots/REFLEX_BOT.md` before changing a number in either.
