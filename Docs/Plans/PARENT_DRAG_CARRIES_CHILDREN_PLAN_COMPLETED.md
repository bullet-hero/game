# Dragging a parent carries its children

**Executed 2026-09-20.** All seven steps landed as written, with one deviation worth recording: the
drag preview moves a carried clip on BOTH axes, not only horizontally. A timeline lane IS the
effective layer, so a child's row follows its parent's lane change although nothing of the child's
is written — previewing the horizontal half alone would have shown a move the commit does not make.
`GameEditor.Tests` 290/290, `Services.GameEditor.Tests` green with it (1191 together, 0 failed);
the new fixture is 11 tests.

**Goal.** Dragging an object's clip along a timeline moves every descendant's authored span by the
same frame delta, so a hierarchy keeps its internal timing and nothing is silently clipped away.

## Context

`FIXES_3.md`, Hard bucket: *"Dragging a parent must carry its children. Children of a prefab are
already bound to the prefab and behave exactly as wanted — ordinary objects must do the same."*

Today `OpLevelObjectMove` shifts exactly one object's span and then re-resolves the subtree into
`LevelState`. Re-resolving is not moving: the descendants' authored spans stay where they were, so
dragging a parent right by 30 frames leaves the children behind, and `FrameSpanFitMath.TryResolve`
either clips them or drops them from the frame entirely (`ClearSpan`). A placement does not behave
this way because its children are not authored at all — `PrefabMaterializer` recomputes them from
the placement's own span on every resync.

What must not break:

- **Authored spans stay authored.** Nothing here fits a child into its parent; the carry is a
  translation, and `FrameSpanFitMath` keeps resolving on read exactly as it does now (root
  `CLAUDE.md`, *Frames, spans and the timeline*).
- **A materialized child is never written to.** Copies belonging to a `PrefabObject` are regenerated
  from the template; shifting them here would be overwritten by the next resync and would double-move
  them meanwhile.
- **One drag is one undo step.** The group the views already open stays the unit; the carry happens
  inside the single operation, not as extra children.
- **Trim and slip are untouched.** Dragging the START edge deliberately retimes an object's content
  (`LevelTimelineView.OnItemEdgeDragged`'s header) — that decision is not reopened here.

## Files

Modified:

- `Assets/Code/GameEditor/Operations/Objects/OpLevelObjectMove.cs` — carries the subtree; owns the
  two statics the callers need.
- `Assets/Code/Services/GameEditor/Timelines/LevelTimelineView.cs` — drops redundant dragged ids,
  clamps against the whole subtree, keeps carried clips out of the snap candidates.
- `Assets/Code/Services/GameEditor/Timelines/PrefabTimelineView.cs` — the same, bounded by the
  template's own timeline.
- `Assets/Code/Services/GameEditor/Timelines/Drawers/TimelineItemsDrawer.cs` — the live preview moves
  the carried clips too.

Created:

- `Assets/Code/GameEditor/Tests/ObjectMoveSubtreeTests.cs`

## Steps

1. **`OpLevelObjectMove`: collect what a move carries.**
   Add `public static void CollectCarried(IObjectScope scope, ObjectId rootId, List<ObjectId> buffer)`.
   It fills `buffer` from `FrameSpanFitMath.GetSubtreeTopDown(scope, rootId)` minus every id that
   appears in some `PrefabObject.ObjectIds` of the scope (build that set once, in one pass over
   `scope.Objects`). Order is top-down and irrelevant — a translation commutes.

2. **`OpLevelObjectMove`: clamp over the subtree.**
   Add `public static int ClampDelta(IObjectScope scope, ObjectId rootId, int deltaFrame,
   int minStartFrame, int maxEndFrame)`. It walks the root plus everything `CollectCarried` returns,
   and shrinks `deltaFrame` until the earliest start is `>= minStartFrame` and the latest end is
   `<= maxEndFrame`. `int.MaxValue` for `maxEndFrame` means "no upper bound", which is what the level
   timeline passes (running past the level's own end is legal). The clamp is over the WHOLE subtree
   because the carry must preserve the internal offsets — a child hanging left of its parent is what
   stops the gesture, not the parent.

3. **`OpLevelObjectMove`: shift the carried spans.**
   In `Redo`, after the root's own span and layer are written, walk the carried ids and set
   `child.Span = child.Span.Shifted(DeltaFrame)`, remembering each previous span in a list field so
   `Undo` restores by value rather than by shifting back. When `syncsState`, each carried child also
   gets `SpanStateResync.SyncAuthored` — a child's keyframes are stored local to its authored span,
   so the cached `RectInstance` range has to move with it. The existing single
   `SpanStateResync.Resync(scope, ObjectId, ...)` at the end already covers the whole subtree's
   `Frame2Id`. `Undo` restores the remembered spans, re-syncs each authored range, and resyncs once.
   `Reset` clears the list. `DeltaLayer` is NOT cascaded: `Layer` is parent-relative already
   (`LayerMath.GetGlobalLayer`), so a child follows a lane change on its own.

4. **`LevelTimelineView.OnItemsDragged`: one operation per dragged ROOT.**
   Resolve `drag.ids` to object ids first. Skip an object that is a descendant of another dragged
   object (`HierarchyMath.GetDistanceToAncestor(scope, id, other) != 0`) — it is carried, and letting
   it keep its own operation would move it twice. Replace the hand-written start clamp with
   `OpLevelObjectMove.ClampDelta(scope, objectId, deltaFrame, FrameRules.MinFrame, int.MaxValue)`;
   the layer clamp stays as it is.

5. **`PrefabTimelineView.OnItemsDragged`: the same, template-bounded.**
   Same descendant skip, and `ClampDelta(prefab, objectId, deltaFrame, 0, prefabDuration)` in place
   of the two hand-written bounds. Objects in a template are in its own local space, so `0` and the
   root's duration stay the numbers.

6. **`TimelineItemsDrawer`: preview what will be committed.**
   Add `public Func<IReadOnlyList<int>> CollectCarriedItems` (null = nothing carried), called once
   when a move gesture starts and cached into a drawer-owned list. The move-preview loop iterates the
   selection and then that list, so a carried clip slides with its parent instead of jumping at
   commit. `LevelTimelineView` and `PrefabTimelineView` supply it by mapping carried object ids back
   through their own bindings. `LevelTimelineView.CollectSnapFrames` skips carried clips for the same
   reason it skips selected ones — a clip being dragged cannot be its own magnet.

7. **Tests** — `Assets/Code/GameEditor/Tests/ObjectMoveSubtreeTests.cs`, EditMode, three attributes per
   test (`.claude/rules/tests.md`), `Easy` for the pure-math cases and `Normal` for the ones that run
   the operation:
   - a child's authored span moves by the parent's delta, and a grandchild's with it;
   - `Undo` puts every span back exactly, including a child that was already overhanging;
   - `ClampDelta` is decided by the earliest start in the subtree, not by the root's;
   - `ClampDelta` respects `maxEndFrame` and returns `0` when there is no room at all;
   - `CollectCarried` returns nothing for a materialized child of a placement.

## Verification

- Pinpoint assemblies (`Docs/TESTING.md`): `run_tests` over `GameEditor.Tests` and
  `Services.GameEditor.Tests`, EditMode. Expected: the new fixture green and both assemblies' totals
  up by exactly the number of tests added, nothing else moved.
- By hand, in the editor: build parent → child → grandchild, note the three clips' frames, drag the
  parent 30 frames right on the level timeline. All three move together, the children stay visible in
  the viewport at the new time, one `Ctrl+Z` puts all three back. Repeat inside Prefab Mode. Then
  drag a PLACEMENT the same way and confirm its materialized children still follow exactly as before
  (they are recomputed, not shifted).

## Out of scope

- Typing a new start into the inspector's span block. That surface commits `OpLevelObjectSpan`, where
  a move and a resize are one edit and cannot be told apart; the item is about dragging.
- Edge-resize (trim) and slip. Trimming a parent still leaves children where they are — the overhang
  is legal authored data.
- Any change to how an overhanging child is validated or reported. `GraphRule.ChildSpanOutsideParent`
  is gone and stays gone.
