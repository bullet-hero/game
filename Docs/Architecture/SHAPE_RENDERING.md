# Shape rendering, collision and picking: the `GamePlayer` half

Split out of `Assets/Code/GamePlayer/AGENTS.md` and `Assets/Code/GamePlayer/Providers/AGENTS.md`,
which keep the summary and link here.

How a shape's geometry is baked is `SHAPE_GENERATION.md`; how the frame state that feeds all of this
is built is `FRAME_SIMULATION.md`.

## The DOTS bridge

- **`ShapesProvider`** - sets up the DOTS side: instantiates `FrameCapacities.ShapesTotal` render
  entities from **two** prototype entities (opaque / transparent, see the split below), tags each
  with a `ShapeInstanceIndexComponent` (dense index), then hands the entity array + a
  `LevelFrameState` reference to `RenderInstancesSystem.Init`. It also overwrites `RenderBounds` on
  each prototype with the shape library's **union** bounds, because `RenderMeshUtility
  .AddComponents` writes those once from the prototype's own mesh and nothing recomputes them when
  `MaterialMeshInfo.Mesh` changes per entity every frame - wrong bounds make objects vanish near the
  frustum edge and read as a culling bug. Read it together with `RenderInstancesSystem` - the pair is
  the bridge from job-based simulation into DOTS presentation.
- **`RenderInstancesSystem`** - the only `ISystem` in `Providers/`
  (`[UpdateInGroup(typeof(PresentationSystemGroup))]`); everything else there schedules `Unity.Jobs`
  by hand and `.Complete()`s synchronously, this one runs automatically every ECS frame once `Init`
  has been called. Silently no-ops until then. Owns an `EntityQuery` over
  `ShapeInstanceIndexComponent` and schedules `RenderShapeInstancesChunkJob` each tick - the only
  `RenderShapeInstances*Job` left in `Jobs/`. Its by-value cache and the four ends it needs are
  `FRAME_SIMULATION.md`, "The by-value render cache".

## The opaque/transparent split

Shapes render through **two** pools. The point is early-Z: with real per-shape geometry there is no
transparent padding left to `clip()` away, and dropping `clip()` is what lets an opaque material
reject a fragment before shading it - the measured cost centre on mobile (95-97% of GPU time is
fragment shading, ~60-70x overdraw in the 1000-shape stress scene; `Docs/Issues/SHADER_HISTORY.md`).

- **It is an archetype split, not a material one.** `RenderMeshUtility.AddComponents` bakes Entities
  Graphics' `DepthSorted_Tag` into the archetype when the template material's `_Surface` is 1, and an
  archetype is fixed at prototype creation. So `ShapesProvider` builds **two prototypes** from
  `GameResources.ShapeMaterialOpaque`/`ShapeMaterialTransparent`; a shape picks its pool by picking
  an index, never by adding or removing a component at runtime.
- **One partitioned index space, one group.** Opaque occupies `[0, ShapesOpaqueCapacity)`,
  transparent `[ShapesOpaqueCapacity, ShapesCapacity)`. `ShapeInstancesFrameGroup` stays a single
  struct and `BuildInstancesJob`/`BuildInstancesParentingJob` are unchanged - they still write one
  array at one index. `BuildIdsJob` is where the fork lives: it reads the per-object verdict
  (`ShapeInstances.Shaders`, `ObjectId → bool`, resolved at load by `Core`'s `ShapeShaderResolver`)
  and runs two cursors, two capacity clamps, two `Required*` counters, two overflow paths.
- **There is no `[0, count)` loop over shapes.** Use `FrameIds.ShapeSpace`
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
  flicker. Gating it on the opaque verdict left exactly that case uncovered (weathergirl's two
  `Circle`s under `PUmdle`, both global layer −31, both `Auto` → Transparent because their alpha is
  0.83/0.89).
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
  instanced at all. Arrival order filled every chunk with a random mix of shape meshes and measured
  **968 draw calls for 1000 shapes**; sorting turns each run of equal keys into one instanced draw.
  `BuildIdsJob` collects the frame's opaque shapes into `IdsFrameGroup.ShapeOpaqueOrder`
  (`Models/ShapeBatchOrder.cs`, material packed high, mesh low, one 64-bit compare), sorts, then
  assigns. Two properties are load bearing: the capacity clamp still runs in **arrival** order, so
  *which* objects are dropped on overflow is unchanged and only their order moves; and the sort key
  comes from `BuildInstancesJob.GetMaterialId`, so the order sorted into and the material drawn with
  can never diverge. Only the **opaque** pool is sorted - the transparent archetype carries
  `DepthSorted_Tag` and Entities Graphics re-sorts it by depth, so any batching order built for it
  would not survive.
- **Nothing may assume a dense shape index is stable between frames** - it never was
  (`GetLayerZOffset` takes its ordinal from `ObjectId` for exactly this reason), and the sort above
  makes it move for ordinary content, not just when objects enter or leave the frame.
- **Draw-call count is a mesh-and-material grouping problem, not a material count.** Variation moved
  from material to mesh (2 materials × up to 80 meshes), so collapsing the cloned materials alone
  changes nothing without the grouping above; `SetPass Calls` was already 9 while draws were 968.
- **A shape with no mesh still takes a slot.** `ShapeId` Null - or an id resolving to no registered
  mesh - means "draw nothing", and `BuildInstancesParentingJob` turns that into
  `ShapeVisibles = false` (`MeshIds[i] == 0`). It does NOT drop the object from the index space: the
  same slot is what collision walks, and such an object routinely carries a real `ColliderId`. That
  pairing is how an invisible hitbox is authored.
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

## Visibility, orphans and the collider mapping

- **A collider triangle and the rendered mesh go through ONE mapping**, and that is a contract:
  `CollisionUtils.LocalToGlobal(Fast)` is derived from `RectTransform2D.GetRootMatrix`
  (`P = R(rot) * ((v - (pivot - 0.5)) * size * scale) + position`), so a hitbox sits exactly on the
  art it guards. When the narrowphase scaled by `scale` alone and treated `position` (the PIVOT
  point) as the shape's centre, while the rendered mesh AND the `GetAABB` broadphase both went
  through `size` and `pivot`, every object with a non-default `Size` or `Pivot` had a hitbox matching
  neither its art nor its own AABB pre-check, and nothing reported it: the mismatch only ever showed
  as a bullet that missed. `GamePlayer.Tests`' `ColliderMappingTests` compares the two mappings
  directly and is what fails if they drift; the editor's collider overlays (`Services.GameEditor`)
  draw a collider by handing the object's own composed transform straight to a shape, which is only
  correct because of this.
- **Collision reads `GlobalActiveMasks`.** `Active` (the flag that replaced `Visible`) gates both
  paths and composes down the parent chain, so an inactive parent removes its whole subtree from
  collision as well as from the screen. Without it nothing in the collision path reads visibility,
  and a hidden object goes on killing the player.
- **AN ORPHAN IS NOT A ROOT.** A child whose parent is not in this frame gets `FrameIndex.Invalid`
  for its parent index - the same value a real root carries - so `BuildInstancesParentingJob`
  composed it against the scope root and drew it at its own LOCAL transform, which for anything
  authored relative to a parent is the origin. `BuildInstancesJob` distinguishes the two
  (`pid.IsNotNull() && parentIndex == Invalid`) and clears that object's Active for the frame. The
  editor is where it showed: gizmo handles and the selection border are inframe objects parented to
  the selected object and carry no span, so an object leaving its span drew its handles at (0, 0)
  for exactly one frame - the frame their owning service reads before it learns the object is gone.
  Only visibility is taken; the slot, the collider and the layer stay, because collision and the
  editor's hit-testing walk the same index space.
- **The composed mask reaches a per-type array, never a provider.** `BuildInstancesParentingJob`
  folds it into `ShapeVisibles` for shapes and into `EffectRenders` for effects
  (`EffectRenders[i] && visible` - `BuildInstancesJob` wrote the effect RESOURCE's own `Render` flag
  there, and `Active` is per OBJECT, so an effect placed twice needs both). Without it an inactive
  effect kept emitting. Texts are the exception to "a per-type array": `TextsProvider.Update` reads
  `GlobalActiveMasks` itself and blanks a slot whose object is inactive.

## Collision and the editor's picker

- **`OverlapDetectionProvider`** - player-vs-shape collision entry point,
  `IObservable<CollisionResult> IsCollided`. Also exposes three **static** helpers used elsewhere in
  the codebase for ad-hoc queries outside the per-frame gameplay path: `CollideShapes(point, radius,
  ...)`, `CollideShapes(point, ...)` (no radius), `PickAll(point, ...)`. The two `CollideShapes`
  schedule over `FrameIds.ShapeSpace`, **not** over `[0, ShapeInstanceCount)` - the shape index space
  is partitioned, and a plain count loop would walk the opaque range only, silently making every
  transparent object non-collidable.
- **`PickAll` is the editor's picker and is a different question**, which is why it has its own job
  (`PickObjectsJob`) and its own result type (`PickResult`, id + layer) rather than sharing the damage
  path's. It walks every INSTANCE, not the shape space; it skips inactive objects, reading the same
  `GlobalActiveMasks` the damage jobs do; and it returns its results **sorted front to back**, since
  that order is a property of the answer rather than of whoever asked.
  - **It was AABB-only by decision, and real geometry reversed that**: a library that is mostly
    slices and rings means a rect is mostly padding, so a click landed on whatever object's empty
    corner sat in front. A ShapeObject answers with its **drawn shape OR its collider** - neither
    derives from the other, so a telegraph beam and an invisible wall are both clicked by what they
    are - everything else answers with its rect, and so does a shape whose two ids resolve to no
    triangles at all (Null, or dangling: nothing is drawn for it either, and selectability is not
    lethality).
  - **An EFFECT answers with the box its particles occupy**, handed in per click by
    `EffectsProvider.CollectBounds`: its rect is zero since an empty `Sizes` track stopped meaning a
    unit square (`Docs/Issues/OBJECT_SIZE_DEFAULTS_HISTORY.md`), and it was never what an author aims
    at there anyway. That one branch is also the only picking rule that is not a pure function of the
    model - bounds come from the simulation's current state.
  - The AABB stays the broadphase in every branch, which is exact rather than conservative since
    geometry is fitted to its own bounding box. `GameEditorSettings.Selection.PickInvisibleAABB` (off)
    restores the old whole-rect behaviour.

## Colliders Only (the game's practice mode)

`LevelPlayer.CollidersOnly` / `CollidersOnlyTransparent` / `CollidersOnlyColor` /
`CollidersOnlyBackground` (read by the camera owner, not by any job), driven by `Services.Game`'s
`GameCollidersOnlyService` from `GraphicsSettings.CollidersMode`. No overlay objects are created -
the editor's overlay route is capped at `ColliderViewMaxObjects` and cannot carry a frame - the
Build jobs substitute data in place instead, in `BuildInstancesJob`'s ShapeObject branch:

| Field | Normal | In this mode |
|---|---|---|
| `MeshIds` | the shape's mesh | the COLLIDER's mesh; 0 (not drawn) when the collider is null or unregistered |
| `MaterialIds` | per texture and verdict | the Null-texture material |
| `ShapeUVs` | the shape's UV | `defaults.uv` |
| `ShapeColorMatrices` | the shape's colour | the flat fill colour |

- Correct because collider ids live in the same `ShapeId` space and resolve through the same
  `ShapeId2MeshId` map - exactly how the editor draws one. Collision reads `ColliderIds`, transforms
  and `CompositeShapes`, never meshes, so it is untouched; `ColliderIds` is still written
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
