# The operation history is a tree

Undo/redo used to be two ring buffers, and pushing an edit after an undo **destroyed** the redo tail:
it was released into `OperationPool`, whose release hook runs `Reset()`, so the abandoned line was
gone as data rather than merely unreachable.

It is a tree now - `GameEditor`'s `OperationGraph` - the editor draws it, and a click walks the level
into any node of it: Level Settings > **History**.

## The graph owns every operation

Replaying a branch needs live instances, so the graph is the owner. One owner, therefore one
capacity: `UserSettings.GameEditor.Savings.HistoryLength` (**512** by default), not the 128 the two buffers shared,
since branches multiply nodes.

## Ctrl+Z / Ctrl+Y did not change

`PreferredChild` is the branch most recently left or created, and Redo follows it - exactly what a
redo stack answered. A second branch is invisible until the History tab is opened, and no shortcut
can wander into one.

## A lane is assigned once and never reused or compacted

Lane 0 is the first chain off the root, i.e. the main line, always leftmost. A branch keeps its
column for the session even after every node in it is evicted. That is what makes the drawing legible
across two glances, and it is paid for with gaps in the lane numbering.

## A jump applies one operation per FRAME

So the author watches the level rewind instead of waiting on a frozen screen - and the editor goes
**read-only** for the duration rather than being blocked, since a full-screen panel would hide the
thing being watched.

The hard gate is `LevelEditor.IsLocked`, set by `Services.GameEditor`'s `EditorReadOnlyService`.
Everything that writes passes through Execute/Undo/Redo, so one flag covers keybindings, the command
palette and a gizmo drag committing on release. The viewport and the transport stay live. Cancel is
safe by construction - every step lands on a real node.

## Capacity takes a WHOLE branch at a time, and says so

Eviction drops the oldest abandoned branch entire, then slides the root. It never nibbles a branch
from its tip, since a stump replays but no longer reaches where the author left it.
`DroppedBranches` / `IsTruncated` surface both losses in the tab rather than letting a branch vanish
quietly.

**Nothing is ever left unreplayable**: every surviving node still walks to the root, which is what
`Contains` asks and what every holder of a node re-checks.

## The history is session-only

Nothing is written to disk and a level reload clears it. A jump is not itself an undoable step: it
moves the pointer, it pushes nothing.

## `IsDirty` became exact

A side effect of the change: it compares the current node against the saved one rather than comparing
undo depths, which two different states can share.

## `EditorReadOnlyService` + `OperationHistoryJumpService` - the History tab's engine

The tab (`ViewsUnmanaged/LevelHistoryView`) draws `GameEditor`'s `OperationGraph`; clicking a row
walks the level to that node. Four decisions carry it:
- **The walk runs ONE OPERATION PER FRAME** (`UseFrameBudget`, a `static readonly bool` to switch
  to a per-frame time budget instead - not a `const`, or the branch it is not taking is
  unreachable and CS0162 breaks the build in whichever position it is not currently in). Every step fires `AnyApplied` (beside `UndoApplied`/`RedoApplied`), which reaches
  `PlayerService.ForceUpdate` through `EditorService`, so the level visibly re-simulates between
  steps and a jump reads as the level rewinding rather than as a freeze. It is also honest about
  the cost: `AnyApplied` has a long list of subscribers, several of which rebuild wholesale.
- **The loop lives here and not in `LevelEditor` for a mechanical reason**: applying takes
  `ref LevelState`, and a `ref` parameter cannot cross an `await`. So the driver sits where
  `GameData` does and calls `EditorExtensions.TryStepJump(target, gameData)` once per frame -
  exactly the shape `EditorExtensions.Undo(editor, gameData)` already had.
- **The editor goes READ-ONLY rather than being blocked.** A full-screen panel would hide the very
  thing being watched. The hard gate is `LevelEditor.IsLocked`, set by `EditorReadOnlyService`
  (sessions nest by counting, `LoadingScreenService`'s shape) - everything that writes passes
  through Execute/Undo/Redo, so one flag covers keybindings, the command palette and a gizmo drag
  committing on release. `EditorView` and `LevelSettingsView` only make the refusal VISIBLE, and
  they fold it into the existing writers rather than adding a second one (`UpdateUndoRedo`,
  `RefreshClipboardStatus`) - the trap `BusyButtonView`'s own `available` parameter exists to
  avoid. **`input-camera` and the transport stay enabled**: panning, zooming and scrubbing are what
  "still interactive" means here.
- **The busy slot is held too**, which is what keeps `AutosaveService` (already checking `IsBusy`)
  from writing mid-walk and makes a concurrent Ctrl+S refuse silently. **Cancel is safe by
  construction**: every step lands on a real node, so a stopped walk is an ordinary position rather
  than a half-state - nothing is unwound.

## The node budget is a cliff on mobile, and absent on desktop

`HistoryBudgetPlanner.Resolve` turns the author's `HistoryObjects` and the platform into one ceiling
on the cached level objects the history may hold. It sits in `Core` rather than `GameEditor` because
deciding and enforcing are different questions (`OperationGraph` only obeys a ceiling) and a pure
static needs no editor, settings file or engine to test. It has the shape of `AudioLoadPlanner`, and
the split is the same: the game pays where memory is scarce.

- **A desktop gets no ceiling.** The history is bounded by `HistoryLength` anyway, and a desktop that
  runs out of memory swaps; a phone is killed, with no second warning on iOS.
- **The mobile number is a cliff, not a budget.** It is roughly four whole copies of the heaviest
  level the project has, so an ordinary session of 512 operations or a few mass edits cannot reach it;
  it catches the run that would take the process out. It is sized from a measurement: the 55k-object
  level is ~17.6 MB native plus ~1.5 MB managed model, so the ceiling is worth a couple of hundred MB
  in the worst case, against a phone budget of roughly 1.5 GB.

## Rules of the tree code that a refactor breaks silently

- **A fork needs no state.** A new branch is a node added onto a node that already has children; adding
  onto a leaf continues that leaf's lane, adding onto a fork takes the next lane number, which is never
  handed out twice.
- **An evicted checkpoint is dirty forever.** The state the save point named can no longer be reached,
  so claiming the file matches it would be a lie.
- **Two budgets, one eviction order.** `Capacity` counts nodes; `ObjectCapacity` counts the level objects
  the operations cache (`LevelEditorOperation.RetainedObjects`), which is what actually bounds memory:
  "select all and delete" on a 50k-object level is ONE node holding 50k clones. The object ceiling bounds
  accumulation, not one edit: the live path is protected, so a single operation heavier than the whole
  budget is kept (Trim finds nothing to drop and stops); what it prevents is the tenth such edit being held
  beside the first nine. Which budget is over does not change WHAT goes, so `DroppedBranches` stays one
  number. A zero `ObjectCapacity` short-circuits the check, so a desktop never pays the per-node virtual
  call on every Add.
- **The retained total is recomputed, never accumulated.** `LevelEditor.Execute` calls Add BEFORE Redo, so
  a total sampled at Add reads zero for exactly the deletes the budget exists to catch; it is therefore
  enforced on the NEXT edit (the node just added is Current and protected either way).
- **A branch root is a node OFF the live path whose PARENT is ON it.** Testing that, rather than counting
  siblings, stays correct after the first eviction (a fork left with one abandoned child still has a branch
  root). The node list is in creation order, so the first match is the branch that forked earliest. Eviction
  order: oldest abandoned branch first; only when none is left does the root move forward, taking every
  other subtree off the old root with it - counted, as the one eviction the author did not cause by branching.
- **An evicted node is Reset LAST and never skipped.** `Contains` walks `Parent` to the root, so a node cut
  out of the node list while still pointing at its parent keeps reading as part of the graph, including to
  a jump holding it across frames.
- **A jump re-derives its direction on every step.** A jump spans frames and Trim may evict in between, so
  a list of nodes planned up front could name one that is gone; the re-derivation is a walk of the tree's
  depth, bounded by the capacity, and makes a cancelled jump an ordinary position.
- **Memory pressure drops `DropAbandonedBranches`, never `Clear()`.** Clear takes Ctrl+Z with it; an
  abandoned branch is the one part no undo or redo can walk to (only a History jump can), and it is what
  Trim reaches for first anyway.
- **`OperationBuffer.BufferUpdated` fires after the operation has run.** The pointer moves first (Undo
  cannot know what to revert otherwise), and firing there handed listeners the level as it was BEFORE the
  edit (`LevelDurationSyncService` mirrored the previous length); `LevelEditor` calls `NotifyApplied` after.
- **Capacities are read once.** Both are the author's (`UserSettings.GameEditor.Savings`); resizing a live
  tree would have to choose which branch to drop, a content decision nothing here may make, so a change
  applies the next time the editor opens, when the tree is empty. The platform is a parameter, not an engine
  read, so `OperationBuffer` is constructible in a test.

## `GameEditor`'s `Services/`: the graph, the facade, the gate and the pool

Summarised in `Assets/Code/GameEditor/Services/AGENTS.md`, which links here.

- **`OperationGraph` + `OperationNode`** - the tree above. Its capacity is
  `GameEditorSettings.Savings.HistoryLength` (the `UserSettings.GameEditor.Savings` value, 512). A lane:
  `Add` onto a leaf continues that leaf's lane, `Add` onto a node that already has children takes
  `++_laneCounter`. **`IsDirty` compares `Current` against `SavedNode`**; the old
  `_dirtyUndoCountCached`/`_dirtyBranchChanged` pair existed because a stack depth cannot express "am I
  back where I saved" - two states share a depth, and a full ring buffer's depth stopped moving at all.
  An evicted node is `Reset()` as well as detached, since `Contains` answers by walking `Parent`.
  `DroppedBranches` counts whole branches the budget took this session and `IsTruncated` says the root
  has moved, so the History tab's (`LevelHistoryView`) first row reads "Earlier history dropped" instead
  of claiming to be the level being opened: the budget is finite, so a long enough session WILL drop work
  that was asked to be kept, and a branch that vanishes with nothing said reads as the feature having
  lost it rather than as a limit being reached.
- **`OperationBuffer`** - the facade over that graph, keeping the surface every consumer already holds
  (`Add`/`TryUndo`/`TryRedo`/`Clear`/`CanUndo`/`CanRedo`/`IsDirty`/`ResetDirty`/`BufferUpdated`). The
  pointer-moving calls do not raise `BufferUpdated` themselves; the applier calls `NotifyApplied` once the
  operation has run, so no listener sees the level from before the edit. `Graph` and `Current` are the
  doors for the history tab and the jump driver; `TryStepToward` is one step of a jump. `UndoBuffer`/
  `RedoBuffer` are the root->`Current` path and the preferred chain rather than two arrays.
- **`LevelEditor.IsLocked`** - the editor's **read-only** gate, set by `EditorReadOnlyService` while a
  history jump replays. `Execute` refuses **and releases the refused operation into the pool** (every
  caller rents before calling, so an early return leaks it); `Undo`/`Redo` refuse and return null.
  `TryStepJump` is deliberately NOT gated - it is what holds the lock. Its `notify` parameter suppresses
  the `Subject`s alone, never `ResyncIfPrefabScoped`, which is part of applying rather than of reporting.
- **`OperationPool`** - reflects `ReflectionUtils.GetImplementations<LevelEditorOperation>()` once
  (static ctor) to build one `ObjectPool<T>` per concrete operation type; `Get<TOp>()`/`Get(Type)` both
  exist because some callers (timeline drag/drop) only have a `System.Type` at hand. Always pair `Get`
  with either an `Execute` (the GRAPH releases it - on `LevelEditor.Clear()`, or when it is evicted) or an
  explicit `Release` if you decide not to execute it after all. `LevelEditor.Clear` does not walk the
  undo/redo lines itself: such loops only ever reach the line the author is standing on, so every
  abandoned branch would leak. `Release` recurses into an `ICompositeOperation`'s children **first** -
  the pool's release hook runs `Reset()`, which empties the child list
  (`Docs/Architecture/LEVEL_OPERATIONS.md`, `ICompositeOperation`).
