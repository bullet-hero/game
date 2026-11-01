# AGENTS.md - `Assets/Code/GameEditor`

Read root `AGENTS.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) - this file only adds folder-local context.

The `GameEditor` asmdef is the engine/UI-agnostic level-*editing* domain logic: an operation/command
pattern implementing undo/redo over `Level`/`LevelMeta`/`LevelState`. Depends on `Core`, `Shared`;
**not** depended on by `GamePlayer` - edit-time only. Consumed by `Services.GameEditor`
(`Assets/Code/Services/GameEditor/`, the VContainer scope + UI Toolkit screens - selection, timelines,
inspector), whose viewport gizmos (`GizmosModeService` / `GizmosOverlayService` /
`GizmosInputService`) are this editor's own drag handles built from ordinary inframe render objects -
unrelated to `MonoBehaviour.OnDrawGizmos`, no Unity Editor gizmo API.

**This layer's documentation is per-subfolder.** Read the relevant file below before editing a file in that folder.

## Folder index

| Folder | Owns | File |
|---|---|---|
| `Agent/` | the AI batch's domain half: the composite and the step contract | `Agent/AGENTS.md` |
| `Base/` | operation bases, `TargetScope`, prefab overrides, `Describe` - read before a new `OpXxx` | `Base/AGENTS.md` |
| `Composites/` | Operation-agnostic value widgets (`IValueView<T>`), field limits, mixed values | `Composites/AGENTS.md` |
| `Operations/` | the concrete `OpXxx` leaves; prefab flatten and pack | `Operations/AGENTS.md` |
| `Raw/` | the level file as an addressable tree (the Raw tab's domain half) | `Raw/AGENTS.md` |
| `Services/` | `LevelEditor`, `OperationBuffer` over `OperationGraph`, `OperationPool` | `Services/AGENTS.md` |
| `Tests/` | `GameEditor.Tests` (EditMode) | `Tests/AGENTS.md` |

## Mental model

- **Every edit is a pooled `LevelEditorOperation`**: `Init(...)` captures, `Redo(level, meta, ref
  levelState)` applies (the first execution too), `Undo(...)` reverts. Rent from `OperationPool`
  (one `ObjectPool<T>` per concrete type), never `new`:
  `operationPool.Get<OpLevelObjectName>()` -> `op.Init(objectId, newName)` ->
  `levelEditor.Execute(op, level, meta, ref levelState)`.
- **Never mutate `Level`/`LevelMeta`/`LevelState` outside an operation** - that's what breaks undo/redo.
- `LevelEditor` (`Execute`/`Undo`/`Redo`/`Clear`) is what callers hold. `UndoApplied`/`RedoApplied`
  mean a history step only; a fresh `Execute` fires `AnyApplied` alone, so follow every edit there.
  `OperationBuffer.BufferUpdated` fires AFTER the operation ran (`NotifyApplied`).
- **`Execute` never leaves a failed edit in the history**: it records before applying
  (`OperationGraph.RetainedObjects`) and takes the node back with `OperationGraph.TryRetractLast` on a
  throw (logged, rethrown) or `WasRefused`; releases, fires nothing, returns `false`. `OpGroup.Redo` is
  atomic over exceptions; a group is refused only when every child is.
- **Three data targets, kept in sync in one atomic step**: `Level` (persisted), `LevelMeta` (name,
  description), `LevelState` (the native mirror `GamePlayer` reads - `Frame2Id`, `ShapeInstances`).
  Reach for `LevelStateBuilder` (`StateBuilder`, `AddObject`/`RemoveObject`) before hand-rolling
  native-collection writes.

## Conventions

- Names: `Op<Scope><Subject>[<Detail>]` - `OpLevel...`, `OpMeta...`, `OpKey...`/`OpKey...Value`,
  `OpGameKey...`/`OpGameKey...Value` (level-global tracks); the folder under `Operations/` matches.
- `OpLevelObjectEffectXxx` edits a shared `EffectData` **resource** by `EffectId`
  (`EditEffectResourceOperation<TValue>`), not one object; only `OpLevelObjectEffectId` is per-object.
- `OperationNameKey` is a localization key, not a display string; its `_`/`-` separators are
  inconsistent - match the nearest sibling file.
- A new animatable field = an `OpKeyXxx` + `OpKeyXxxValue` pair, plus `KeyOperationTypes` in
  `Services.GameEditor`.

## Docs

- `Docs/Architecture/LEVEL_OPERATIONS.md` - the operation model, the three data targets and naming in
  full, every base and direct subclass, and the mechanics that fail silently.
- `Docs/Architecture/OPERATION_GRAPH.md` - the history tree, `OperationBuffer`, the read-only gate, the
  pool.
- `Docs/Editor/PREFAB_MODE.md` - Prefab Mode, flatten and pack from the editor's side.
- `Docs/Editor/VALUE_VIEWS.md` - the value widgets in `Composites/`.
- `Docs/Editor/RAW_TAB.md` - the Raw tree.
- `Docs/TESTING-LOCKS.md` ("`GameEditor.Tests`") - what each fixture pins.
