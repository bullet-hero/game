# Prefab Mode multiselect

Closes the `Docs/FIXES_3.md` item *"Multiselect does not work in Prefab Mode at all"*.

## Goal

Inside Prefab Mode, selecting objects works exactly as it does at level scope: `SelectionService`
holds a SET of the active scope's ids, the Prefab timeline gets Ctrl+click, sticky multi-select and
the Marquee, the inspector multi-edits, and Delete / Copy / Fold act on the whole selection instead
of on one highlighted row.

## Context

### What is there today, and why

Prefab Mode was built as a self-contained data editor that **never shares selection with the level**.
Two halves implement that:

- `SelectionService` has four early-returns on `_gameData.ActivePrefabId != null` — in
  `ToggleSelect`, `Select`, `SelectAll` and `Process`. `Deselect`/`DeselectAll` are deliberately NOT
  guarded, so a transition can always clear. Consequence: `SelectedCount` is permanently `0` inside a
  template, and every other surface leans on that.
- `PrefabTimelineView` replaces it with a single nullable field, `ObjectId? _highlightedId` +
  `HighlightedObjectId`. `Highlight(objectId)` clears the previous one, marks the clip and binds
  `InspectorView.BindPrefabObject` / `LocalTimelineView.BindPrefabObject` **directly**.
  `PrefabModeFrame.Highlight` persists that one id per stack frame so a `PopTo` restores it.

Four consumers are typed against that one-object model: `DeleteSelectionService`,
`ClipboardService`, `TimelineFoldService`, `InspectorView.BindPrefabObject`. The Marquee is excluded
in two places, `PrefabTimelineView.SupportedModes` and `TimelineToolShortcuts.SupportedBy`, and the
exclusion is pinned by `TimelineToolShortcutsTests`.

### The one fact that shapes the whole plan

**`ObjectId` is unique only inside its own object scope** — `Assets/Plugins/BulletHeroSDK/Models/
Primitives/ObjectId.cs`, the comment block under the constructor: *"Unique only inside each object
scope. Can be referred (as pid) only in scope."* A template's inner id can therefore numerically
equal an unrelated level object's id.

So the guards do not simply disappear. **They move from the producer to the consumers.** After this
plan, `SelectionService.SelectedIds` means "ids in `GameData.ActiveObjectScope`", and every consumer
that resolves a selected id against `LevelState` / `LevelFrameState` (level-only data) must ignore
the selection while `ActivePrefabId != null`. A consumer that already resolves through
`ActiveObjectScope` needs no change at all — `EditorPanelsService.TryGetSingleSelectedObject` is
already written that way and says so in its own comment, which is the shape to copy.

`PrefabModeService.Enter`/`PopTo` already call `_selection.DeselectAll()` + `_keySelection
.DeselectAll()` on every transition. **That is what keeps ids from one scope leaking into another,
and it must stay exactly as it is.**

### What must not break

- Level-scope selection behaviour is unchanged in every respect. No level surface may start
  reacting to a template id.
- Viewport picking, the selection border, the collider overlay and the gizmo handles stay
  level-only. The template is not materialized standalone in the viewport, so there is nothing for
  them to draw inside Prefab Mode — see Out of scope.
- Rule 11: nothing here touches the on-disk format. `PrefabModeFrame` is runtime-only editor state.
- Rule 5: no new `.asmdef`. Every file below lives in an assembly that already exists.

## Files

**Modified**

| Path | What changes |
|---|---|
| `Assets/Code/Services/GameEditor/Services/SelectionService.cs` | drop three of the four prefab guards, make `SelectAll` scope-relative, rewrite the class/`Select` doc |
| `Assets/Code/Services/GameEditor/Services/InframeSelectionService.cs` | ignore selection in Prefab Mode |
| `Assets/Code/Services/GameEditor/Services/GizmosOverlayService.cs` | ignore selection in Prefab Mode |
| `Assets/Code/Services/GameEditor/Services/SelectionColliderOverlayService.cs` | ignore selection in Prefab Mode |
| `Assets/Code/Services/GameEditor/Services/PingSelectionService.cs` | `CanPing` false in Prefab Mode |
| `Assets/Code/Services/GameEditor/Services/SelectionRevealService.cs` | drop reveals raised in Prefab Mode |
| `Assets/Code/Services/GameEditor/Services/PrefabPackService.cs` | explicit refusal inside Prefab Mode |
| `Assets/Code/Services/GameEditor/Services/PrefabFlattenService.cs` | explicit refusal inside Prefab Mode |
| `Assets/Code/Services/GameEditor/ViewsUnmanaged/FrameHierarchyView.cs` | rows are level-frame rows; its clicks/drag stay no-ops in Prefab Mode |
| `Assets/Code/Services/GameEditor/Timelines/LevelTimelineView.cs` | its `OnAdd`/`OnRemove`/`OnSceneSelected` handlers ignore Prefab Mode |
| `Assets/Code/Services/GameEditor/Timelines/PrefabTimelineView.cs` | `_highlightedId` → `SelectionService`; Ctrl+click; Marquee; multi-carry |
| `Assets/Code/Services/GameEditor/Models/PrefabModeFrame.cs` | `ObjectId? Highlight` → a set |
| `Assets/Code/Services/GameEditor/Services/PrefabModeService.cs` | the two highlight bridges take collections |
| `Assets/Code/Services/GameEditor/Inspector/InspectorView.cs` | `BindPrefabObject` takes a list |
| `Assets/Code/Services/GameEditor/Inspector/InspectorRectView.cs` | "Select Parent" bridge passes a one-element set |
| `Assets/Code/Services/GameEditor/Inspector/InspectorPrefabModeView.cs` | row click selects instead of highlighting |
| `Assets/Code/Services/GameEditor/Services/DeleteSelectionService.cs` | prefab branch collapses into the ordinary one |
| `Assets/Code/Services/GameEditor/Services/ClipboardService.cs` | same |
| `Assets/Code/Services/GameEditor/Services/TimelineFoldService.cs` | same |
| `Assets/Code/Services/GameEditor/Utils/EditorInputRoles.cs` | `ResolveDeleteTargets` loses `PrefabHighlightedObject` |
| `Assets/Code/Services/GameEditor/Utils/TimelineToolShortcuts.cs` | `BottomPanelTab.Prefab` gains `Marquee` |
| `Assets/Code/Services/GameEditor/Views/EditorView.cs` | stop exiting multi-select mode on a mode change |
| the Prefab tab's UXML (`timeline-buttons` row) | add the `timeline-tool-marquee` button |
| `Assets/Code/Services/GameEditor/Tests/TimelineToolShortcutsTests.cs` | flip the pinned assertion |

**Created**

| Path | What |
|---|---|
| `Assets/Code/Services/GameEditor/Tests/PrefabModeSelectionTests.cs` | the new behaviour, see Step 10 |

**Docs updated at the end (Step 11)** — `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md`,
`Assets/Code/Services/GameEditor/Services/CLAUDE.md`,
`Assets/Code/Services/GameEditor/Inspector/CLAUDE.md`, `Docs/Editor/PREFAB_MODE.md`,
`Docs/Editor/CLIPBOARD_AND_MULTISELECT.md`, `CHANGELOG.md`, `Docs/FIXES_3.md`.

## Steps

Order matters: Steps 1–2 together are one compiling commit-sized unit — Step 1 alone would let
template ids reach level-only surfaces, which is the bug this plan is most likely to introduce.

### Step 1 — `SelectionService` becomes scope-relative

1. Delete the `if (_gameData.ActivePrefabId != null) return;` guard from `ToggleSelect` and from
   `Select`. Replace `Select`'s comment block above it — it currently explains the isolation — with a
   note stating the new contract: `SelectedIds` holds ids of `GameData.ActiveObjectScope`, ids are
   unique only within a scope (`ObjectId`'s own doc comment), and `PrefabModeService.Enter`/`PopTo`
   clearing the selection on every transition is what keeps the two scopes from mixing. Put that
   block **above** the `/// <summary>` per Rule 3.
2. `SelectAll` — remove the guard and make the sweep scope-relative. It currently walks
   `_player.LevelFrameState.FrameIds`, which is level-only data. New shape:
   - `ActivePrefabId == null` → the existing frame sweep, unchanged.
   - otherwise → iterate `_gameData.ActiveObjectScope.Objects` keys and `Select` each, **skipping
     `ObjectId.PrefabRoot`**: the root is selectable by click but is not a deletable/movable clip
     (it is absent from `PrefabTimelineView._bindings` by construction), and a Select-All that
     handed Delete the template's own root would be a trap.
   - Keep the existing "fire `_onChanged` once for the whole sweep" behaviour in both branches.
3. **`Process` keeps its guard**, and its comment is rewritten to say why it is now the only one: it
   resolves a world click against `LevelFrameState` through `OverlapDetectionProvider.PickAll`, which
   answers with LEVEL ids, and the template has no standalone materialization in the viewport. This
   is the Out-of-scope line expressed in code.

Verifiable: the project compiles; `SelectionService` contains exactly one `ActivePrefabId` guard.

### Step 2 — move the guard into the level-only consumers

Each of these resolves a selected id against `LevelState` / `LevelFrameState`. Add an early return
on `_gameData.ActivePrefabId != null` (inject `GameData` where a service does not already hold it —
all of these already do, via their `EditorLevelStateService` base or directly) at the point named:

1. `InframeSelectionService.Reconcile` — the whole method. Before returning, release what is already
   built, the same call the deselect path uses, so borders from before the transition do not persist.
   In practice `PrefabModeService.Enter` clears the selection first and `OnRemove` already tears them
   down, so this is belt-and-braces; state it in a short trailing comment rather than a block.
2. `GizmosOverlayService` — same, in its `Update` before the reconcile loop.
3. `SelectionColliderOverlayService.Reconcile` — same.
4. `PingSelectionService.CanPing` — add `&& _gameData.ActivePrefabId == null`. Ping resolves through
   `_player.LevelFrameState.FrameIds.Id2Index`, so a coinciding id would fly the camera to an
   unrelated level object.
5. `SelectionRevealService` — its `OnAdd` handler returns early in Prefab Mode. Its two consumers
   (`LevelTimelineView` clips, `FrameHierarchyView` rows) are both level surfaces.
6. `LevelTimelineView` — `OnSelectionAdd`, `OnSelectionRemove` and `OnSceneObjectSelected` return
   early in Prefab Mode. Its `_bindings` map level ids; a template id colliding with one would
   highlight the wrong clip in a timeline the author cannot even see right now.
7. `FrameHierarchyView` — its rows come from `_player.LevelFrameState.FrameIds` (see
   `ComputeFrameSignature` / `UpdateFramePrePass`), i.e. it is a LEVEL view that happens to read
   names through `ActiveObjectScope`. Guard the click/drag paths that call into selection
   (`ToggleSelect` / `Select` / `Deselect` in the row-click handler, and the multi-drag block that
   reads `SelectedIds`) plus its `OnAdd`/`OnRemove` row-visual handlers, so the hierarchy stays inert
   inside Prefab Mode exactly as it is today. **Leave the existing prefab branches alone** — the row
   menu's `TryResolveOpenTarget`/`OpenAndHighlight` and `HierarchyDropRules.Resolve(..., prefabMode)`
   are unrelated to this change.
8. `PrefabPackService` and `PrefabFlattenService` — both read `SelectedIds` and were unreachable
   inside a template only because the selection was always empty. Add an explicit
   `_gameData.ActivePrefabId != null → false` to each one's "can I do this" predicate, with a short
   trailing comment saying packing/flattening inside a template is a separate decision (see Out of
   scope). Without this they silently become reachable as a side effect of Step 1.

Verifiable: Step 10's `LevelSurfacesIgnorePrefabScope` cases; by hand, entering Prefab Mode and
selecting template objects draws no border, no gizmo and no collider overlay in the viewport.

### Step 3 — `PrefabModeFrame` and the two bridges carry a set

1. `PrefabModeFrame.Highlight` (`ObjectId?`) → `public HashSet<ObjectId> Selection { get; }`,
   allocated with the frame and mutated in place. Rename because it stops being a highlight; the
   field is runtime editor state, so nothing serialized moves.
2. `PrefabModeService.ReportHighlight(ObjectId?)` → `ReportSelection(IReadOnlyCollection<ObjectId>)`,
   writing into `frame.Selection`. **Keep the `_transitioning` drop** — entering and leaving both
   make the view clear while rebuilding, and that clear would erase the frame the pop is about to
   restore from. Its existing comment explains this; keep it.
3. `HighlightRequested`/`RequestHighlight(ObjectId)` → `SelectionRequested` /
   `RequestSelection(IReadOnlyCollection<ObjectId>)`. `RequestClearHighlight` keeps its shape and its
   name may stay (`RequestClearSelection` reads better; rename it for symmetry).
4. `PopTo`'s restore reads `_stack.Top?.Selection` and pushes the whole set through the bridge.
5. `OpenAndHighlight` passes a one-element collection. Its contract is unchanged: a session that
   opened on whatever was selected last would make the author hunt for their object.
6. `TryResolveSelectedOpenTarget`'s `SelectedCount != 1` check stays as it is — opening a template
   is a single-target action by nature, and now that a selection exists inside a template this is
   also what makes nested opening well-defined.

Verifiable: `PrefabModeStackTests` still passes; Step 10 adds a push/pop restore case.

### Step 4 — `PrefabTimelineView` holds no selection of its own

1. Inject `SelectionService` and `MultiSelectModeService`. Delete `_highlightedId` and
   `HighlightedObjectId`.
2. `Highlight(ObjectId)` / `ClearHighlight()` become thin wrappers over `SelectionService`
   (`DeselectAll` + `Select`, and `DeselectAll`). Keep the public `HighlightObject(ObjectId)` entry
   point used by `InspectorPrefabModeView` and by the `RequestSelection` bridge — retarget it at the
   set.
3. Drive clip visuals from `SelectionService.OnAdd`/`OnRemove` instead of from the direct call, the
   same wiring `LevelTimelineView` uses (`_itemsDrawer.SetItemSelected`). `TimelineItemsDrawer`
   already keys off a `HashSet<int>` and already emits `int[]` for drag/slip — **no drawer change is
   needed anywhere in this plan.**
4. `OnTimelineItemClicked` takes `LevelTimelineView`'s branch structure: `EditorInputRoles
   .ResolveSelectionClick` / `_multiSelectMode`, toggle on additive, replace-then-select on plain.
5. `_itemsDrawer.EmptyAreaClicked → _selection.DeselectAll()`, as `LevelTimelineView` does.
6. Bind the inspector and the Local timeline from `SelectionService.OnChanged` rather than from the
   click handler, so a marquee, a bridge request and a pop all bind identically. The Local timeline
   shows one object's tracks: bind it to the single selected object and clear it when the count is
   not exactly 1.
7. `CollectCarriedItems` — replace the single-highlight early return with a loop over `SelectedIds`,
   mirroring `LevelTimelineView`'s carried-items block. Skip ids absent from `_bindings` (the root).
8. The create-parent rule (`parentId = _highlightedId ?? ObjectId.Null`) becomes "the single
   selected object, or `ObjectId.Null` when the count is not 1". Note `Docs/Editor/PREFAB_MODE.md`
   records that a create inside Prefab Mode parents to the pointed-at row, root included — that
   stays true for a one-object selection, which is the only case it was defined for.
9. Report the selection up on every change: `SelectionService.OnChanged` →
   `_prefabModeService.ReportSelection(...)`.
10. Two comments in the file already anticipate this change ("*this only triggers once multiselect
    lands here*", "*there is no multi-selection here to enter*") — delete them along with the
    conditions they guard, do not leave them describing the past.

Verifiable: compiles; by hand, Ctrl+clicking two clips in the Prefab tab keeps both highlighted.

### Step 5 — the Marquee on the Prefab timeline

1. `PrefabTimelineView.SupportedModes` gains `TimelineToolModeMask.Marquee` (it can become
   `TimelineToolModeMask.All`; prefer spelling all four out only if the file's neighbours do).
   Replace the comment block above it — it currently argues the exclusion — with nothing; the mask
   no longer needs a justification.
2. Build a `TimelineMarqueeDrawer` from `settings.Timeline.Marquee` and call `RegisterMarquee(...)`
   **last** in `SetupInteraction`, copying `LevelTimelineView`'s ordering.
3. Override `OnMarqueeSelected(IReadOnlyList<int> ids)` and `ClearMarqueeSelection()` with
   `LevelTimelineView`'s bodies verbatim (`_bindings.TryGet` → `Select`; `SelectedCount > 1 →
   _multiSelectMode.Enter()`; `DeselectAll`).
4. `TimelineToolShortcuts.SupportedBy` — `BottomPanelTab.Prefab` gains `Marquee`. Update the header
   comment: the Local timeline's exclusion reasoning stays, the Prefab sentence goes.
5. Add the `timeline-tool-marquee` button to the Prefab tab's `timeline-buttons` row in UXML. Rule 6
   applies — `.claude/rules/ui-toolkit.md` loads with the file; copy the Level tab's button markup
   exactly, including its USS classes and its localization key.
6. Flip `TimelineToolShortcutsTests`'s pinned assertion to `IsTrue`, and keep a case pinning that
   Local still refuses `Scissors`/`Edges` so the test does not become vacuous.

Verifiable: `run_tests` on `TimelineToolShortcutsTests`; by hand, the Prefab tab shows four tool
buttons and a box-drag selects every clip it touches.

### Step 6 — sticky multi-select survives the mode

`EditorView`'s `_prefabModeService.ModeChanged.Subscribe(_ => _multiSelectMode.Exit())` currently
kills the mode on entry and exit. It existed because the mode could not apply to anything inside a
template. Delete the subscription and leave the other rule (`leave the mode when nothing is selected
any more`) untouched — that one now covers the transition by itself, since `Enter`/`PopTo` clear the
selection. Say that in a trailing comment where the subscription used to be, so the next reader does
not re-add it.

### Step 7 — the inspector binds a set

1. `InspectorView.BindPrefabObject(RectObject)` → `BindPrefabObjects(IReadOnlyList<RectObject>)`:
   clear `_selectedIds`, add every id, then the existing `SelectionBuckets.Split(_gameData
   .ActiveObjectScope, ...)` + `BindBuckets()`. Keep the `_pendingRebind?.Pause()` line and its
   comment.
2. Better: since selection now lives in `SelectionService`, check whether the prefab path can be
   deleted outright and `Rebind()` used for both scopes — `Rebind` already copies `SelectedIds` and
   already splits against `ActiveObjectScope`. **Prefer that.** Keep `BindPrefabObjects` only if the
   `OnChanged` timing genuinely differs; if you delete the path, the `_pendingRebind` comment about
   "SelectionService is empty in Prefab Mode" must go with it.
3. `BaseInspectorObjectView`, `InspectorRectView`'s `ExecuteForAll` / `MixedValue` machinery and
   `InspectorPrefabView`'s `IsMulti` branches need **no change** — they are already multi-target.
4. `InspectorRectView`'s "Select Parent" bridge (`RequestHighlight(ObjectId.PrefabRoot)`) passes a
   one-element collection to the renamed bridge. `RefreshRootLength`'s `!IsMulti` stays: a template's
   length is single-target by nature.
5. `InspectorPrefabModeView`'s row click calls the retargeted `HighlightObject`, which now replaces
   the selection. Give it the additive branch too if the row already has a click policy; otherwise
   leave it single, and say so in a trailing comment.

Verifiable: by hand, select two template objects and change Position — both move, and a differing
field shows the mixed-value dash.

### Step 8 — Delete / Clipboard / Fold lose their second source

All three carry the same shape today: "two sources of what is pointed at — `SelectionService` at
level scope and `PrefabTimelineView`'s highlight inside Prefab Mode". After Step 4 there is one
source, and the branch is dead weight.

1. `DeleteSelectionService` — delete `hasPrefabHighlight` and `TryDeletePrefabHighlightedObject`; the
   ordinary selection path already ends in `DeleteSubtrees(ids)`.
2. `EditorInputRoles.ResolveDeleteTargets` — remove the `DeleteTargets.PrefabHighlightedObject` arm
   and the enum member if nothing else names it.
3. `ClipboardService` — delete `CollectHighlightedPrefabObject`; the ordinary `Collect(ids, ...)`
   path covers it. Verify the paste side already targets `ActiveObjectScope` (operations redirect at
   `LevelEditorOperation.TargetScope`, so it should); if it reads `GameData.Level` directly, point it
   at `ActiveObjectScope` and note it here.
4. `TimelineFoldService` — delete the `HighlightedObjectId` arm. Keep the "a mixed selection is
   driven to ONE state rather than flipped per object" rule; it now simply applies in both scopes.
5. `SelectionSummaryService` needs no change — it sums the selection services, so the toolbar's
   `Select (N)` starts reporting the template selection for free. Confirm that by hand.

Verifiable: Step 10's delete/fold cases; by hand, marquee three template clips and press Delete —
all three go in ONE undo step, and Ctrl+Z restores all three.

### Step 9 — sweep for leftovers

`grep` for `HighlightedObjectId`, `ReportHighlight`, `RequestHighlight`, `PrefabHighlightedObject`
and `BindPrefabObject` across `Assets/Code`. Every hit is either renamed by this plan or a caller
that has to move with it. There must be no remaining reference to a single prefab-mode highlight.

### Step 10 — tests

New file `Assets/Code/Services/GameEditor/Tests/PrefabModeSelectionTests.cs`, in the existing
`Assets/Code/Services/GameEditor/Tests` assembly (no new `.asmdef`, Rule 5 does not trigger).
Rule 8 applies — `[Author]` plus the two `[Category]`s on every test, and the folder's `Metadata.cs`
already exists. `.claude/rules/tests.md` loads with the file; follow its difficulty scale.

Cases, all of them EditMode over models and services (no Play mode):

1. `SelectInPrefabScope_AddsToSelection` — with `ActivePrefabId` set, `Select` adds and
   `SelectedCount` becomes 1. Pins the guard removal.
2. `SelectAll_InPrefabScope_TakesTemplateObjects_ExceptRoot` — every template object is selected and
   `ObjectId.PrefabRoot` is not.
3. `Process_InPrefabScope_StillDoesNothing` — the viewport guard survives.
4. `EnterAndPop_ClearsThenRestoresSelection` — push a nested template with two objects selected in
   the outer one, pop, and the outer selection comes back as a SET.
5. `LevelSurfacesIgnorePrefabScope` — a table-driven case per Step 2 consumer where one can be
   exercised without an Editor; for those that cannot (the three inframe overlays), pin the
   predicate they now branch on rather than the drawing.
6. `DeleteInPrefabScope_RemovesEverySelectedSubtree_InOneStep` — three selected objects, one
   `OpLevelDeleteObject` batch, one undo restores all three.
7. `TimelineToolShortcutsTests` — the flipped assertion from Step 5.

Test mode for the run: **Pinpoint assemblies** (`Docs/TESTING.md`) — the assemblies this session
touched, minus `5_extreme`.

### Step 11 — documentation

Every one of these states the decision this plan reverses. A stale one is worse than none:

1. `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md` — the "Timeline tools" section says
   *"**Prefab does not get it**: that timeline highlights ONE object"* and the tool-count sentence
   says *"Prefab three"*. Both become: Prefab carries all four; Local's two-button exclusion is
   unchanged and keeps its reasoning.
2. `Assets/Code/Services/GameEditor/Services/CLAUDE.md` — the `TimelineFoldService` entry's "two
   sources of what is pointed at" becomes one source; the `SelectionRevealService` section's closing
   line (*"Prefab Mode has its own highlight rather than a `SelectionService` selection"*) becomes
   the new rule: the reveal channel is level-only because its two consumers are level surfaces, not
   because Prefab Mode has no selection.
3. `Assets/Code/Services/GameEditor/Inspector/CLAUDE.md` — `InspectorPrefabModeView`'s row click no
   longer names "the single owner of Prefab Mode's local highlight state".
4. `Docs/Editor/PREFAB_MODE.md` — the highlight/restore paragraph (the "*it is the one thing that
   is*" claim), the "a create inside Prefab Mode parents to the HIGHLIGHTED row" paragraph, and the
   line saying `SelectionService` is a no-op inside a template.
5. `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md` — the restatement of the same decision.
6. `Utils/TimelineToolShortcuts.cs`'s header comment (done in Step 5, listed here so the sweep is
   complete).
7. `CHANGELOG.md` — one client entry. The `changelog` skill carries the format; the SDK changelog is
   not touched, nothing in `Assets/Plugins/BulletHeroSDK` changes.
8. `Docs/FIXES_3.md` — tick the item and note what it did NOT cover (viewport, packing/flattening
   inside a template), so the next reader does not assume those landed.

**Do not rewrite these as history.** Each file states what is true now; the record of why the
isolation existed and what replaced it is this plan, which gets `_COMPLETED` and stays.


## What execution changed (2026-09-20)

Three things the plan did not have right. None of them changed what was built; all three are
recorded because the reasoning behind them is not recoverable from the diff.

1. **Step 2 under-specified `LevelTimelineView`.** The plan guarded only its `OnAdd`/`OnRemove`
   visual handlers. `PrefabModeService.Enter` moves the bottom panel to the Prefab tab but does not
   LOCK it there, so the level timeline stays reachable inside Prefab Mode and a click on one of its
   clips would have put a LEVEL id into a set that means template ids. Its click, arrow-navigation,
   marquee, carried-drag, snap-candidate and parent-resolution paths all carry the same
   `SelectionApplies` gate now. `FrameHierarchyView` got the same treatment for the same reason -
   its rows come from `LevelFrameState`, so it is a level surface whatever scope is active.

2. **Step 7 took its own preferred branch.** `InspectorView.BindPrefabObject` was DELETED rather
   than widened to a list: `Rebind()` already copies `SelectionService` and splits against
   `ActiveObjectScope`, and `SelectionBuckets.Split` already resolves `ObjectId.PrefabRoot` through
   `TryGetObject`, so both scopes are one path with no branch. `LocalTimelineView`'s pair went the
   same way; its `OnObjectSelected` moved from `Objects[..]` to `TryGetObject` so the template's
   root binds like any other object.

   **Step 4.6's "clear the Local timeline when the count is not exactly 1" was NOT implemented**,
   deliberately: at level scope a multi-selection binds whichever object was added last, and making
   Prefab Mode behave differently would have been a new rule rather than the consistency this plan
   is about.

3. **Step 10's test list was not buildable as written.** `SelectionService` takes `LevelPlayer`,
   `PlayerService` and `EditorInputCameraView`, none of which an EditMode test can construct - the
   file passes nulls and never calls `Initialize`, which is `MultiSelectModeServiceTests`' existing
   pattern. That leaves the delete path's `PrefabRoot` filter untested (private, behind those same
   dependencies) and the pop-restore covered at the `PrefabModeStack` level rather than through the
   service. Seven cases shipped; the manual checks below carry the rest.

**Delete gained a rule the plan did not name**: `TryDeleteSelectedObjects` filters `ObjectId
.PrefabRoot` out of the selection rather than refusing the press, so "the root plus three objects"
deletes the three. The old prefab-only branch refused the root outright, and with one shared path
that refusal would have made a mixed selection undeletable. `ClipboardService` filters it the same
way.

**Results.** Pinpoint assemblies (`Services.GameEditor.Tests`, `Core.Tests`, `GameEditor.Tests`,
`Services.Shared.Tests`, minus `5_extreme`): **2875 / 2875 passed, 0 failed, 47.2 s**. The new
`PrefabModeSelectionTests` ran as its own job to prove the count moved: **7 / 7 passed, 0.56 s**.

## Verification

Run after Step 10, from an Editor with the project loaded:

- `run_tests` — **Pinpoint assemblies**, `Docs/TESTING.md`'s spelling. Expect
  `PrefabModeSelectionTests` (7 cases) green, `TimelineToolShortcutsTests` green with the flipped
  assertion, `PrefabModeStackTests`, `ObjectMoveSubtreeTests` and `HierarchyMathTests` unchanged.
  **Report the actual numbers.** If the total did not move after adding a file, the assembly did not
  recompile — `refresh_unity`, wait for the domain reload, run again.
- Compile check: an empty console with `total: 0` means the assembly never compiled; the real
  `error CS` lines are in `Library/Bee/tundra.log.json`.

By hand, in the editor (the suite cannot answer any of these):

1. Open a level with a prefab placement → right panel → open the template. In the **Prefab** tab:
   click one clip (it highlights, the inspector binds), Ctrl+click a second → **both** stay
   highlighted, the inspector shows two targets with mixed values dashed.
2. Press the **Marquee** button in the Prefab tab's tool row (it must be there — four buttons now).
   Drag a box over three clips → three selected. Escape clears; a click on empty space clears.
3. With three selected, drag one clip → all three move together, in one undo step. Ctrl+Z restores
   all three.
4. With three selected, press Delete → all three go, one undo step, Ctrl+Z brings all three back.
5. Ctrl+C / Ctrl+V a multi-selection inside the template → every copied object lands in the
   template, not in the level.
6. Ctrl+E (fold) with a mixed selection → everything ends in the same fold state.
7. The toolbar reads `Select (3)` instead of `No Selection`.
8. **Look at the viewport while all this happens**: no selection border, no gizmo handles, no
   collider overlay appear for template objects, and nothing highlights in the Level tab or the
   frame hierarchy. This is the check for Step 2 and the most likely place for this plan to have
   introduced a bug.
9. Open a nested template from inside one (the object menu's open action), select two objects there,
   go back → the outer template's **two-object** selection is restored, not one object and not none.
10. Leave Prefab Mode entirely → the level selection is empty, the Level tab and the hierarchy behave
    exactly as before, and the viewport picks level objects normally again.

## Out of scope

- **The viewport inside Prefab Mode.** Clicking the scene stays a no-op, gizmo handles and the
  selection border stay level-only. The template is not materialized standalone in the viewport, so
  there is nothing for a pick to hit; giving Prefab Mode a viewport is a separate decision with its
  own plan.
- **Packing and flattening inside a template.** Step 2.8 keeps both explicitly refused. They became
  reachable only as a side effect of the selection existing, and nesting rules
  (`PrefabRules.MaxInheritanceLevel`, `HierarchyMath`'s depth budget) would have to be re-reasoned
  first.
- **The frame hierarchy inside Prefab Mode.** Its rows come from `LevelFrameState`, so it is a level
  view. Making it show the template's objects is a real feature and not this one.
- **Key selection.** `KeySelectionService` keeps its current relationship with object selection
  (mutually exclusive); nothing here changes the Local timeline's own selection model.
- **`SelectionRevealService` for the Prefab timeline.** Reveal stays level-only; the Prefab timeline
  has no second surface to scroll in step with.
