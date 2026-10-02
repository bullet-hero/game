# CLAUDE.md - Assets/Code/GamePlayer/Models

Read `Assets/Code/GamePlayer/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Models/

plain data types: root-level (`AABB2D`, `CircleCollisionData`, `CollisionResult`,
  `LevelPlayerInfo`, `PlayerFrameData`, `TextFrameData`), `Audio/` (`AudioProperties`,
  `TrackTimeControl`), `Effects/` (`EffectCommandBuffer`, `EffectControlData`, `EffectProperties`,
  `EffectTimeData`), `PostProcessing/` (`PostProcessingFrameState` - `LevelFrameState.
  FramePostProcessing`'s payload - plus one `<Effect>FrameData` per URP volume effect, each with a
  `Lerp` static method; bool/enum fields never blend, matching `FrameMath.GetBool`'s Floor
  convention), `Groups/` (the six per-object-type frame buffers - see below).

## `Models/Groups/*FrameGroup` pattern

All six share one shape: `struct : IDisposable`, constructed with a capacity int that allocates
every field as `NativeArray<T>(count, Allocator.Persistent)` (or `NativeHashMap`/`NativeReference`),
disposed field-by-field. They are structure-of-arrays per-object-type frame buffers, indexed by a
**type-local dense index**, not by `ObjectId` or frame index directly.

- **`IdsFrameGroup`** - the hub. `Counts` (indexed by `RectIndex`/`ShapeOpaqueIndex`/
  `ShapeTransparentIndex`/`EffectIndex`/`TextIndex`/`AudioTrackIndex` constants, exposed as
  `InstanceCount`/`ShapeOpaqueCount`/`ShapeTransparentCount`/... with `ShapeInstanceCount` the sum
  of the two, plus the six matching `Required*Index` slots holding the pre-clamp demand - see
  "Frame capacities"), the partition accessors `ShapeTransparentBase`/`ShapeOpaqueEnd`/
  `ShapeTransparentEnd` and their blittable roll-up `ShapeSpace` (`Models/ShapeIndexSpace.cs`),
  `Id2Index`/`ParentFrameIndexes`, the bidirectional `Index2X`/`XIndex2Index` maps translating
  global frame index ↔ each type's dense index space, and the `QueryScratch`/`AudioQueryScratch`
  lists `BuildIdsJob` queries into. `HasIds`/`HasAudioIds` gate the builder's job-scheduling branch
  (see pipeline above); `HasOverflow` drives the growth path. `Index2X` maps are sized by the
  instance capacity, `XIndex2Index` maps by their own family's.
- **`InstancesFrameGroup`** - local/global active masks (`LocalActiveMasks`/`GlobalActiveMasks`) +
  `RectTransform2D` transforms. `CameraTransform`/`CameraActive` are indexer properties onto the reserved `FrameIndex.Camera`
  slot. Local and Global are deliberately separate arrays, not in-place updated
  (`// 2 array, 2 jobs, parenting requires precalculation in 1 job`).
- **`ShapeInstancesFrameGroup`** / **`EffectInstancesFrameGroup`** / **`TextInstancesFrameGroup`**
  / **`AudioFrameGroup`** - per-type payload, each consumed by its matching `Providers/*`, each sized
  by its own `FrameCapacities` family (`ShapesTotal`/`Effects`/`Texts`/`Tracks` respectively);
  `InstancesFrameGroup` by `Instances`. `ShapeInstancesFrameGroup` stays **one** struct across both
  render paths - the split is an index range inside it, not a second group (see below).
