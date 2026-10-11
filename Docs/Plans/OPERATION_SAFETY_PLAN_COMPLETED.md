# Operation safety: exceptions, refusals and keyframe guards in the editor's history

## Goal

An editor operation that throws, or refuses, never leaves a node in the history: `LevelEditor.Execute`
retracts the node it just recorded when `Redo` throws or declines, `OpGroup` is atomic over its children, every
refusing operation says so through one flag, and the keyframe primitives refuse instead of inserting a
duplicate key or indexing `-1`.

## Context

Found while fact-checking `Docs/Plans/LEVEL_MCP_PLAN_COMPLETED.md` (2026-10-10) against the code. Each item was
re-read in the source before being written here; line numbers are from that read.

**Why now.** The level MCP lets an AI build levels through these same operations, in batches, with
none of the UI's pre-checks in front of them. Today the UI hides these defects by asking before it
acts (a timeline does not offer a split it would refuse, a hierarchy drop checks depth first). An AI
batch, a future script, or one missed pre-check reaches them directly. `LEVEL_MCP_PLAN_COMPLETED.md` Phase 1
depends on this plan.

### The four defects

1. **`LevelEditor.Execute` records before it applies** (`Assets/Code/GameEditor/LevelEditor.cs`,
   `Execute`, ~line 75): `_operationBuffer.Add(operation)` runs BEFORE `operation.Redo(...)`, with no
   `try`. If `Redo` throws, the node is already in the `OperationGraph`, the level is half-changed,
   `NotifyApplied`/`AnyApplied` never fire, and the next Undo replays an operation that never
   finished.
2. **`OpGroup` is not atomic** (`Assets/Code/GameEditor/Base/OpGroup.cs`, `Redo`, ~line 73): the
   children run in order with no `try`; a child throwing leaves children `0..k-1` applied.
3. **A refusal still makes a history step.** Several operations refuse inside `Redo` as a no-op
   (logged), by design "consistent under Undo" - but `Execute` has already recorded the node, so the
   author gets an Undo step that does nothing, and `LevelDirtyService` (which listens to
   `OperationBuffer.BufferUpdated`) marks the level dirty although nothing changed. The code already
   knows: `OpLevelObjectSplit.cs` ~line 132, "timelines ask BEFORE offering the gesture, as a refusal
   in Redo leaves a no-op step". Refusing operations found (grep `refus` under
   `Assets/Code/GameEditor`):
   - `Base/CreateObjectOperation.cs` - object id budget exhausted (`_refused`, ~line 135);
   - `Operations/Objects/OpLevelObjectParent.cs` - chain deeper than `LevelRules.MaxObjectDepth`
     (~line 74);
   - `Operations/Beat/OpLevelBeatAdd.cs` - overlaps an existing segment, or `MaxBeatEvents` reached
     (`_refused`, ~line 56);
   - `Operations/Objects/OpLevelObjectPrefabId.cs` - a prefab edge that would close a cycle (~line 42);
   - `Operations/Objects/OpLevelObjectSlip.cs` - slipping prefab content outside Prefab Mode (~line 47);
   - `Operations/Objects/OpLevelObjectSplit.cs` - `PrefabRefusal` (~line 69);
   - `Operations/OpLevelDeleteObject.cs` - deleting a prefab template's root (~line 68);
   - `Base/KeyframeOperation.cs` - `InitMove` onto an occupied frame (see `OpLevelObjectSlip.cs`
     ~line 14).
   Read each before changing it; the list is what the grep returned, not a claim that it is complete.
4. **The keyframe primitives trust their caller** (`Assets/Code/GameEditor/Base/KeyframeOperation.cs`
   ~lines 199-212, `Base/KeyframeValueOperation.cs` ~lines 101-108):
   - `InsertKeyframe` (the `InitAdd` path) inserts at `FindInsertIndex` with no check that a key
     already sits on that frame, so a second add makes a DUPLICATE key - while `InitMove` onto an
     occupied frame refuses. Every UI path checks first (`LocalTimelineView` ~line 814
     `if (_keyIdToTimelineId.ContainsKey(keyId)) return;`, `ClipboardService.CanPlaceKeyframe`,
     `GizmosInputService` ~line 160 `FindIndexByFrame(...) < 0`), so this is not reachable by an author
     today.
   - `RemoveKeyframe` and `KeyframeValueOperation.Apply` do `list[FindIndexByFrame(list, frame)]`; a
     missing key is `list[-1]` and throws `ArgumentOutOfRangeException` mid-`Redo` (and, with defect
     1, leaves a broken node).

### What must not change

- Undo/redo of every operation that applies normally: same order, same results, same signals.
- `IsLocked` behaviour (release the operation, record nothing).
- "A REFUSED OPERATION IS RELEASED, NEVER JUST DROPPED" (the comment above `Execute`) - every new
  early-out releases to `OperationPool`.
- No on-disk format change. Nothing here touches the SDK.

## Files

Modified:
- `Assets/Code/GameEditor/Base/LevelEditorOperation.cs` - `public virtual bool WasRefused => false;`
- `Assets/Code/GameEditor/LevelEditor.cs` - `Execute` returns `bool`, retracts the node on an
  exception or a refusal.
- `Assets/Code/GameEditor/Services/OperationGraph.cs` - `TryRetractLast()`;
  `Assets/Code/GameEditor/Services/OperationBuffer.cs` - a passthrough.
- `Assets/Code/Services/GameEditor/Utils/GroupBuilder.cs` - `Commit` returns `Execute`'s result.
- `Assets/Code/GameEditor/Base/OpGroup.cs` - atomic `Redo`, `WasRefused`.
- `Assets/Code/GameEditor/Base/KeyframeOperation.cs`, `Base/KeyframeValueOperation.cs` - guards +
  `WasRefused`. The same treatment for the two parallel pairs, after checking they index the same way:
  `Base/LevelKeyframeOperation.cs` + `Base/LevelKeyframeValueOperation.cs`, and
  `Base/AudioKeyframeOperation.cs` + `Base/AudioKeyframeValueOperation.cs`.
- Every refusing operation of the list above - expose its existing refusal through `WasRefused`.
- `Assets/Code/Services/GameEditor/Utils/EditorExtensions.cs` - the `GameData`-shaped `Execute`
  overloads return the `bool` too.
- Tests: `Assets/Code/GameEditor/Tests/LevelEditorSignalsTests.cs`, `OpGroupTests.cs`,
  `KeyframeOperationTests.cs` (extend), plus one new file if a fixture does not fit:
  `Assets/Code/GameEditor/Tests/OperationRefusalTests.cs`.
- `Assets/Code/GameEditor/CLAUDE.md` (or `Base/CLAUDE.md`, whichever documents `Execute` and
  `OpGroup`) - the new contract in a few lines.

## Steps

1. **`WasRefused`.** Add `public virtual bool WasRefused => false;` to `LevelEditorOperation`
   (`<summary>`: true when the last `Redo` changed nothing because the operation declined). Override it
   in each refusing operation from the list, returning the state each already tracks (a `_refused`
   field, or the branch that returns early - add a private `bool _refused` set in that branch and
   cleared at the top of `Redo` and in `Reset`). `OpRunGenerator`: `WasRefused => !HasChanges`.
   Test (`OperationRefusalTests`): for `OpLevelObjectParent` over depth, `OpLevelBeatAdd` overlapping,
   `OpLevelDeleteObject` on a template root, and `CreateObjectOperation` with an exhausted counter -
   `Redo` leaves the level unchanged and `WasRefused` is true; after `Reset` it is false.

2. **Keyframe guards.** In `KeyframeOperation`:
   - the add path: if `FindIndexByFrame(list, frame) >= 0`, set `_refused`, log a warning naming the
     object and frame, and return without inserting (mirror `InitMove`'s refusal);
   - the remove path: if the index is `< 0`, refuse the same way instead of indexing;
   - `Undo` of a refused add/remove does nothing.
   In `KeyframeValueOperation.Apply`: index `< 0` -> refuse (no write, no `_previousKeyframe`), and
   `Undo` of a refused value edit does nothing.
   Apply the same to the level-keyframe and audio-keyframe bases if they share the primitives.
   Tests in `KeyframeOperationTests`: add twice at one frame -> one key, second op `WasRefused`;
   remove a missing frame -> no exception, `WasRefused`; value edit at a missing frame -> no exception,
   `WasRefused`, list unchanged; each Undo restores the exact list.

3. **Atomic `OpGroup.Redo`.** Wrap each child's `Redo`; on an exception at child `k`, call `Undo` on
   children `k-1 .. 0` in reverse, then rethrow. `WasRefused` on the group = it has zero children, or
   every child reports `WasRefused`. A group where only SOME children refused stays a normal applied
   group (it changed something). Tests in `OpGroupTests`: a 3-child group whose 3rd child throws leaves
   the level exactly as before and the exception reaches the caller; a group of two refusing children
   is refused; a group of one refusing and one applying child is not.

4. **`LevelEditor.Execute` keeps its order and retracts on failure.**

   **Do NOT move `Redo` before `_operationBuffer.Add`.** That was the first idea and a second
   fact-check rejected it: `OperationGraph.Add` ends in `Trim()`, which reads `RetainedObjects`, a
   value `Redo` sets (a delete caches its subtree there). The current lag is deliberate -
   `OperationGraph.cs` ~line 55 ("RECOMPUTED, NEVER ACCUMULATED: Add runs BEFORE Redo ... Enforced on
   the next edit") and `Tests/OperationGraphObjectBudgetTests.cs` ~line 13 ("The lag is asserted"). With
   the order flipped, one heavy edit on a mobile `ObjectCapacity` would be counted at its own `Add`, and
   `TrySlideRoot` could slide the root onto the node just added and release its operation - the edit
   would be impossible to undo at once.

   Instead, add `OperationGraph.TryRetractLast()`: valid only when `Current` is the node returned by
   the most recent `Add` and has no children. It restores everything that `Add` changed that can be
   restored: the parent's `PreferredChild` (saved inside `Add` before overwriting it), `Current` = the
   parent, the node removed from the parent's `Children` and from `_all`, and `_laneCounter`
   decremented when that `Add` forked a new lane. `_idCounter` is not rewound (ids only need to be
   unique). Whatever `Trim()` evicted inside that `Add` stays evicted - it would have been evicted by
   the next edit anyway; say so in the method's summary. It does NOT release the operation (the caller
   does). `OperationBuffer` gets a passthrough.

   New `Execute`:
   1. `IsLocked` -> release, return `false` (unchanged behaviour, new return value).
   2. `_operationBuffer.Add(operation)` (unchanged).
   3. `operation.Redo(...)` inside `try`; on an exception: `TryRetractLast()`, release the operation,
      log `BHLogger.LogError<LevelEditor>` with `OperationNameKey` and the exception, rethrow.
   4. `operation.WasRefused` -> `TryRetractLast()`, release, log at `BHLogger.Log` level
      (`Refused {OperationNameKey}`), return `false`. No `NotifyApplied`, no `AnyApplied`.
   5. Otherwise everything `Execute` does today after `Redo` (`ResyncIfPrefabScoped`,
      `_appliedCount++`, `node.Details`, `NotifyApplied`, the log, `_anyApplied.OnNext`), return `true`.

   Tests: in the `OperationGraph` test file(s) (find them next to `OperationGraphObjectBudgetTests`):
   `TryRetractLast` after a plain `Add` restores `Current`, the parent's `PreferredChild` and the
   child list; after a FORKING `Add` (the parent already had a child) it also restores the lane
   counter, so the next fork gets the lane the retracted one had; it refuses when `Current` has
   children or is not the last added node. In `LevelEditorSignalsTests`: an operation that throws ->
   `Graph.Current` is the node from before, no `AnyApplied`, `BufferUpdated` not raised, the exception
   propagates; a refused operation -> `Execute` returns false, same history, no signals; a normal
   operation -> returns true, signals exactly as before. `OperationGraphObjectBudgetTests` must pass
   UNCHANGED.

5. **Callers that read the operation after `Execute`.** A refused operation is now RELEASED (reset)
   where before it stayed recorded. Grep `Services.GameEditor` for reads of an operation instance after
   it was passed to `Execute`/`ExecuteAndSelect`/`ExecuteAndSelectKey` (e.g. `GeneratorsView` reading
   `CreatedIds`, `ExecuteAndSelect` reading `CreatedObjectId`, `SelectionSnapshotBefore/After`
   writes). For each: either read what it needs from the `bool` result first, or confirm the reset
   values (empty list, `ObjectId.Null`) are the correct "nothing happened" answer. List each call site
   you checked in the progress note. The `IsLocked` path already releases, so any site that breaks here
   was already broken under the read-only lock - say so if you find one.

6. **`EditorExtensions`.** `Execute(this LevelEditor, LevelEditorOperation, GameData)` (~line 20) and
   every other overload that forwards to `LevelEditor.Execute` (`ExecuteAndSelect`,
   `ExecuteAndSelectKey`, `ExecuteForEach`) return the `bool`. Existing callers that ignore it keep
   compiling. `GroupBuilder.Commit` (`Services/GameEditor/Utils/GroupBuilder.cs` ~78-95) returns
   `Execute`'s result instead of `true` unconditionally and leaves `Committed` null when it is false;
   `EditorExtensions.CommitAndReselectKeys` (~183-195) and every other reader of `Committed` skip the
   selection snapshot when it is null (they would otherwise write onto a released operation).

7. **Docs.** Three or four lines in the `GameEditor` CLAUDE.md that documents operations: `Execute`
   still records before it applies (the budget lag) and retracts the node on a throw or a refusal, so
   neither leaves history behind; `WasRefused` is how an operation
   declines; `OpGroup` is atomic over exceptions. Respect `.claude/rules/code-comments.md` limits in
   any comment you touch (`//` block at most 3 lines, `<summary>` at most 4).

## Verification

- Unity, Pinpoint assemblies mode (`Docs/TESTING.md`): `GameEditor.Tests` and
  `Services.GameEditor.Tests` - all pass, totals reported, the new tests among them. Refresh Unity and
  wait for the domain reload before running (a total that did not move means a stale assembly).
- By hand (the author), in the editor:
  1. Drag an object onto a parent so the chain would exceed the depth limit, if the drop is offered;
     or split a prefab copy on the timeline if that gesture is offered. Expected: no new row in Level
     Settings > History, the level does not turn dirty (no unsaved marker), a log line says refused.
  2. Ordinary edits (move, add key, delete, paste, a generator run): History shows them exactly as
     before, Ctrl+Z/Ctrl+Y behave as before.

## Out of scope

- Making every leaf operation atomic against its own partial failure (a leaf that throws halfway still
  leaves its partial change; this plan only guarantees nothing is recorded and groups roll back).
- Changing what any operation refuses, or the UI pre-checks that avoid refusals.
- The level MCP itself (`LEVEL_MCP_PLAN_COMPLETED.md`), which consumes this contract.

## Execution notes (2026-10-10)

Executed as written; verified by `GameEditor.Tests` + `Services.GameEditor.Tests` (1423 passed, 0
failed, the 14 new cases among them) and `Shared.Tests` (925 passed - `CommentLimitTests`).
`OperationGraphObjectBudgetTests` passed unchanged.

Absorbed while executing, none of it changes what was built:

- **More refusing operations than the grep listed.** `OpLevelBeatSpan` (`!_applied`),
  `OpLevelObjectPrefabFlatten` (nothing collected), `OpLevelObjectPrefabPack` (nothing built) refuse
  the same way and got `WasRefused` too. `OpLevelObjectSplit` reports every early return before its
  first write, not only `PrefabRefusal`. `OpLevelObjectSlip` reports `_appliedDelta == 0`, so a clamp
  to nothing is refused like the two prefab branches.
- **`Undo` of a refusal is now a guarded no-op** in `OpLevelObjectParent`, `OpLevelObjectPrefabId`
  and `OpLevelDeleteObject`. The delete one was a real defect: its Undo dereferenced a null
  `_cachedObject`, which the atomic `OpGroup` rollback could reach.
- **Keyframe bases (all three pairs share the primitives):** a Move whose SOURCE frame holds no key
  refuses as well (it indexed `-1` the same way). `MoveSkipped` counts as `WasRefused`, so a lone
  skipped move leaves no history step; a refused Redo records no prefab override and resyncs no
  shader verdict, so the retracted node leaves nothing behind.
- **`LevelEditor.Execute` releases a retracted operation only when `TryRetractLast` succeeded.** The
  one case it fails inside `Execute` is a Trim that slid the root onto the new node, which has
  already released that operation; releasing again would hand one instance out twice.

Step 5 call sites checked (reads of an operation after `Execute`):

- `InspectorKeyView.OnFrameChanged` (event, audio, object branches) read `MoveSkipped` after Execute -
  now reads Execute's `bool`. **Already broken under the read-only lock**: a locked Execute released
  the operation, `MoveSkipped` read false, and the view selected a key that does not exist.
- `GeneratorsView.RunConfirmed` (`CreatedIds`) - gated on the `bool`; the reset value (empty) was
  already the right answer.
- `ClipboardService` paste, Prefab domain (`Created`) - paste exposes no refusal; under the lock the
  reset value (null -> no roots) is the right answer. Level domain goes through `ExecuteAndSelect`.
- `PrefabPackService` (`CreatedObjectId` in the `ExecuteAndSelect` callback) - the callback no longer
  runs on false.
- `EditorExtensions.ExecuteAndSelect` (both), `ExecuteAndSelectKey`, `ExecuteAndReselectKeyUnlessSkipped`
  wrote selection snapshots onto the operation after Execute - **already broken under the lock** (they
  wrote onto a released instance); all return early on false now.
- `GroupBuilder.Commit` / `CommitAndReselectKeys` and the two readers of it
  (`LocalTimelineView.OnItemsDragged`, `EventsTimelineView` keyframe drag, both reading children's
  `MoveSkipped` inside the callback) - an all-skipped batch is refused, Commit is false, `Committed`
  stays null and the callback does not run; a partly skipped batch is an applied group whose children
  are still live.
- `SearchInvalidation` (`CreatedObjectId`) listens to `AnyApplied`, which a refusal never fires.
