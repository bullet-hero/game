# AGENTS.md - `Assets/Code/GameEditor/Base`

Read `Assets/Code/GameEditor/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local; the full text of every point below is
`Docs/Architecture/LEVEL_OPERATIONS.md`.

## Prefab Mode / `TargetScope`

- Every operation carries `TargetScope` (`IObjectScope`) + `TargetCounter`, pinned once before the first
  `Redo` (`EditorExtensions.Execute`); every base reads `TargetScope ?? level.Game`, never `level.Game`.
- A template-scoped edit has no `LevelState` entry: `ActiveState` writes and `ShapeVerdictResync` are
  skipped unless the scope is `level.Game` - `ObjectId` numbering is scope-relative, so a template id
  can collide with an unrelated level object's.
- `LevelEditor.ResyncIfPrefabScoped` runs on Execute/Undo/Redo: a template edit ->
  `PrefabMaterializer.Resync` of every placement; an `IObjectTargetedOperation` on a placement -> its
  own children.

## Per-instance prefab overrides

- An edit on a materialized child is ALSO recorded as a `Modification` on the owning placement
  (`ModificationRecorder`: `TryFind`/`Record`/`Revert`), or the next resync discards it.
- **Order matters**: a materialized CHILD (keyed by its template-inner id) is checked before "the
  object IS a placement and the field `ModificationFields.IsPrefabRootField`" (keyed
  `ObjectId.PrefabRoot`) - case 2 is what keeps a placement draggable at all.
- Opt in by overriding `ModificationField` to a `ModificationFields.Xxx` constant; keyframe bases record
  the whole track (`CopyList()`), not one key.
- **Always pass the pinned scope; never add a "skip if in Prefab Mode" guard; re-derive on EVERY
  `Redo`.** Operations never pass a `PlacementOwnerIndex` (Redo mutates while it runs); the UI does.

## Invariants for a new `OpXxx`

- Pick the narrowest base: `UpdateValueOperation`, `EditObjectOperation`, `CreateObjectOperation`,
  `KeyframeOperation`/`KeyframeValueOperation`, `EditEffectResourceOperation`, `LevelSnapshotOperation`,
  the `Audio*`/`LevelKeyframe*`/`BeatSegmentOperation` families; a bare `LevelEditorOperation` only
  when none fits.
- `Reset()` must null/zero every field - a pooled instance must not leak into its next `Init`.
- **Implement `IObjectTargetedOperation` on any new single-object-targeted operation.**
  `ICompositeOperation` is `OpGroup`'s alone; its children are released BEFORE the group.
- **Never write `InsertState`'s shifted result back with `SetSlice`/`SetRange`** (APPEND semantics).
- `CreateObjectOperation`: mint once, replay the cached instance; the size seed is `SizeSeed`; a new
  object with a parent spans it, anchored both ends; the layer is `FindFirstFreeLayer` over EFFECTIVE
  layers - never collision-check `obj.Layer`.
- `Describe` is called once after the first `Redo`, copied to `OperationNode.Details`, may not throw
  (`LevelEditor.SafeDescribe`), null by default - implement it on a base, not a leaf.
- Refuse through `WasRefused` (no write, `Undo` a no-op); `OpGroup` Undo runs children in reverse.
- Resource operations are asymmetric by design: a redo-after-undo does not reload memory; Reimport does.

## Docs

- `Docs/Architecture/LEVEL_OPERATIONS.md` - `TargetScope`, overrides, `Describe`, every base and direct
  subclass (`OpLevelObjectSlip`, `OpLevelObjectSplit`, `OpLevelObjectParent`, `OpRunGenerator`, ...),
  and the keyframe/audio/beat/prefab/resource mechanics.
- `Docs/Editor/PREFAB_MODE.md` - Prefab Mode and `PrefabMaterializer` from the editor's side.
- `Docs/Issues/PREFAB_ROOT_HISTORY.md`, `Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md` - why a
  placement records root overrides, and why a field is a number.
