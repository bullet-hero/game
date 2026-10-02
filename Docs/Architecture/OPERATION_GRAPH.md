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
