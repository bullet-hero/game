# AGENTS.md - `Assets/Code/GameEditor/Services`

Read `Assets/Code/GameEditor/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local; the full text is
`Docs/Architecture/OPERATION_GRAPH.md`.

## What lives here

- `OperationGraph` + `OperationNode` - the session's history is a TREE (the editor's **History** tab,
  `Services.GameEditor`'s `LevelHistoryView`), not two ring buffers.
- `OperationBuffer` - the facade keeping the old surface (`Add`/`TryUndo`/`TryRedo`/`Clear`/`IsDirty`/
  `BufferUpdated`), plus `Graph`/`Current`/`TryStepToward` for the tab and the jump driver.
- `LevelEditor` - the facade callers hold; `IsLocked` is the read-only gate.
- `OperationPool` - one `ObjectPool<T>` per concrete operation type, built by reflection once.

## Invariants

- **The graph OWNS every operation**; one capacity, `GameEditorSettings.Savings.HistoryLength`.
- **`PreferredChild` reproduces the redo stack** - Ctrl+Z/Ctrl+Y never wander into a second branch.
- **A lane is assigned once, never reused or compacted.**
- **Eviction takes a WHOLE abandoned branch first** (a node OFF the live path whose PARENT is ON it),
  never a loose leaf; an evicted node is `Reset()` as well as detached (`Contains` walks `Parent`).
- **A loss is never silent**: `DroppedBranches` / `IsTruncated`.
- `IsDirty` compares `Current` against `SavedNode`, never depths; an evicted checkpoint is dirty forever.
- Pointer-moving calls raise nothing; the applier calls `NotifyApplied` after the operation ran.
- `IsLocked`: `Execute` refuses AND releases the operation to the pool; `Undo`/`Redo` return null;
  `TryStepJump` is not gated, and its `notify` suppresses the `Subject`s only, never
  `ResyncIfPrefabScoped`.
- Pair every `OperationPool.Get` with an `Execute` (the graph releases it) or an explicit `Release`.
  `Release` recurses into an `ICompositeOperation`'s children FIRST.
