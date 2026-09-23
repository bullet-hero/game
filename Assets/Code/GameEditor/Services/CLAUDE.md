# CLAUDE.md — Assets/Code/GameEditor/Services

Read `Assets/Code/GameEditor/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Services/`

- **`OperationGraph` + `OperationNode` — the session's history is a TREE, and it replaced the two
  ring buffers.** Pushing an operation after an undo used to destroy the redo tail: it was released
  into `OperationPool`, whose release hook runs `Reset()`, so the abandoned branch was gone as data
  rather than merely unreachable. It is now kept, which is what makes the editor's **History** tab
  (`Services.GameEditor`'s `LevelHistoryView`) able to walk back into one. Five things decide the
  shape:
  - **The graph OWNS every operation.** Replaying a branch needs live instances, so there is one
    owner and therefore one capacity — `LevelEditorSettings.OperationGraphLength` (512), larger than
    the 128 the buffers shared because branches multiply nodes.
  - **`PreferredChild` reproduces the redo stack exactly**: it is the branch most recently left (by
    an Undo) or created (by an Add), and Redo follows it. Ctrl+Z/Ctrl+Y feel unchanged, and no
    shortcut can wander into a second branch by accident.
  - **A lane is assigned once and never reused or compacted.** `Add` onto a leaf continues that
    leaf's lane, `Add` onto a node that already has children takes `++_laneCounter`. Lane 0 is the
    first chain off the root, i.e. the main line, and a branch keeps its column for the session even
    after every node in it is evicted — which is the only reason the drawing is legible across two
    glances.
  - **Eviction takes a WHOLE abandoned branch first**, oldest fork first, and only when none is
    left does the root slide forward along the current path. Whole is the point: dropping the oldest
    loose LEAF instead — which this replaced — eats a kept branch from its tip backwards, leaving a
    stump that still replays and is still drawn but no longer reaches the state the author left it
    in, which is the one thing keeping branches was for. An "abandoned branch root" is a node OFF
    the live path whose PARENT is ON it, rather than one of several children — a sibling count stops
    matching as soon as the first of two branches off one fork has gone. An evicted node is
    `Reset()` as well as detached, since `Contains` answers by walking `Parent` and a node still
    pointing at its old parent goes on reading as part of the graph.
  - **A loss to the capacity is never silent.** `DroppedBranches` counts whole branches the budget
    took this session and `IsTruncated` says the root has moved, so the History tab's first row reads
    "Earlier history dropped" instead of claiming to be the level being opened. The budget is finite,
    so a long enough session WILL drop work that was asked to be kept; a branch that vanishes with
    nothing said reads as the feature having lost it rather than as a limit being reached.
  - **`IsDirty` is now exact**: it compares `Current` against `SavedNode` rather than comparing undo
    depths. The old `_dirtyUndoCountCached`/`_dirtyBranchChanged` pair existed because a stack depth
    cannot express "am I back where I saved" — two states share a depth, and a full ring buffer's
    depth stopped moving at all. An evicted checkpoint reads dirty forever, since the state it named
    can no longer be reached.
- `OperationBuffer` — the facade over that graph, keeping the surface every consumer already holds
  (`Add`/`TryUndo`/`TryRedo`/`Clear`/`CanUndo`/`CanRedo`/`IsDirty`/`ResetDirty`/`BufferUpdated`).
  The pointer-moving calls no longer raise `BufferUpdated` themselves; the applier calls
  `NotifyApplied` once the operation has run, so no listener sees the level from before the edit.
  `Graph` and `Current` are the new doors, for the history tab and the jump driver; `TryStepToward`
  is one step of a jump. `UndoBuffer`/`RedoBuffer` are now the root→`Current` path and the preferred
  chain rather than two arrays.
- `LevelEditor.IsLocked` — the editor's **read-only** gate, set by `Services.GameEditor`'s
  `EditorReadOnlyService` while a history jump replays. `Execute` refuses **and releases the refused
  operation into the pool** (every caller rents before calling, so an early return leaks it);
  `Undo`/`Redo` refuse and return null. `TryStepJump` is deliberately NOT gated — it is what holds
  the lock. Its `notify` parameter suppresses the `Subject`s alone, never `ResyncIfPrefabScoped`,
  which is part of applying rather than of reporting.
- `OperationPool` — reflects `ReflectionUtils.GetImplementations<LevelEditorOperation>()` once
  (static ctor) to build one `ObjectPool<T>` per concrete operation type; `Get<TOp>()`/`Get(Type)`
  both exist because some callers (timeline drag/drop) only have a `System.Type` at hand. Always
  pair `Get` with either an `Execute` (the GRAPH releases it — on `LevelEditor.Clear()`, or when it
  is evicted) or an explicit `Release` if you decide not to execute it after all. `LevelEditor.Clear`
  no longer walks the buffers itself: those two loops only ever reached the line the author was
  standing on, so every abandoned branch would have leaked once branches started being kept.
  `Release` recurses into an `ICompositeOperation`'s children **first** — see that interface's own
  entry in `Base/` for why the order is not negotiable.
