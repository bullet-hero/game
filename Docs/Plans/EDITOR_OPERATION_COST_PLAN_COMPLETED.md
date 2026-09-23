# Editor operation cost

**Status:** COMPLETED (written and executed 2026-09-23). **Verification outstanding:** nothing here
has been measured - the plan was executed without Play mode on the author's call, so the manual
checks and the Profiler comparison at the end are still the author's. Every code step landed and the
suite is green: EditMode `Core.Tests` + `GameEditor.Tests` + `Services.GameEditor.Tests`,
`1_very_easy` … `4_hard`: **2212 passed, 0 failed, 33.0 s**; the 11 new or touched tests re-run by
name: 11 passed.

## What landed, and where it differs from the steps below

- **Steps 1-5 landed in full.** Owner index (`Core/Utils/PlacementOwnerIndex`,
  `LevelEditor.GetPlacementOwners`), the O(N + S) `GetSubtreeTopDown`, deferred rebuilds
  (`BaseTimelineView.RebuildOrDefer`/`EnsureDataFresh`, `Utils/HiddenRefreshGate`) and
  `SelectionService.OnReaffirm`.
- **`PollVisibility` also repays a debt WITHOUT a visibility transition.** A detached window (the Beat
  window detaches when hidden) re-attaches without the latch ever reading it as hidden, so
  `EnsureDataFresh` runs on every poll that finds the view visible, not only on the hidden -> visible
  edge. `RebuildOrDefer` and `HiddenRefreshGate` treat `panel == null` as hidden for the same reason.
- **The object inspectors share one helper**, `BaseInspectorObjectView.RefreshOnEveryEdit`, which
  creates the gate per binding and disposes it with `BindDisposables`.
- **`KeySelectionService` needed no edit**: it stops dropping the event/audio key selection on every
  edit simply because it no longer hears the replay.
- **One contract moved, deliberately**: in a parent CYCLE, `GetSubtreeTopDown` no longer lists the
  root among its own descendants (the old sweep did). Pinned by
  `FrameSpanFitMathTests.GetSubtreeTopDown_ParentCycle_TerminatesWithoutListingTheRoot`.
- Comments that described `ReaffirmSelection` as re-emitting `OnAdd` were corrected across
  `InspectorView`, `InspectorEffectView`, `InspectorRectView`, `DeleteSelectionService`,
  `EditorPanelsService`, `SelectionRevealService`, `PrefabTimelineView`.


**Goal:** a single edit in the in-game level editor stops costing several full passes over the
level per selected object; hidden panels stop rebuilding on every edit.

## Context

Every edit goes through `GameEditor`'s `LevelEditor.Execute/Undo/Redo`, which synchronously fires
`AnyApplied` (and `RedoApplied`/`UndoApplied`) to ~28 subscribers. A static read of the code (no
profiler run yet) found four mechanisms that scale with N = objects in the scope and multiply by
K = selected objects:

1. **`PrefabMaterializer.TryFindOwningPlacement`** (`Core/Services/PrefabMaterializer.cs:225`) is a
   linear scan over every object and every placement's `ObjectIds`. Its doc comment says "not called
   from any hot path" — no longer true: `ModificationRecorder.TryFind` calls it, and the UI calls
   `TryFind` from `OverrideToggle.Refresh` (per id × per field × 5 toggles per inspector) and from
   `PrefabTintRules.IsTrackInherited` (once per lane, ~12 lanes, in `LocalTimelineView.RecomputeLaneTints`).
   An ordinary (non-prefab) object never matches, so it always pays the full scan.
2. **`FrameSpanFitMath.GetSubtreeTopDown`** (`Core/Utils/FrameSpanFitMath.cs:211`) scans the whole
   scope once per depth level with `List.Contains` on the frontier and on the result — ~O(N·S).
   Called from `SpanStateResync.Resync`, `OpLevelObjectMove.CollectCarried`, `OpLevelObjectSplit`,
   `OpLevelObjectSpan`, `OpLevelObjectParent` — i.e. every move/span/parent/split, K times per group.
3. **Hidden panels rebuild on every edit.** All six timelines (`Level`, `Prefab`, `Local`, `Events`,
   `Audio`, `Beat`) rebuild their data synchronously on `AnyApplied` even when not displayed (only the
   DRAW is skipped when hidden, `BaseTimelineView.Redraw:2087`). Same for the object inspectors,
   `InspectorKeyView`, `InspectorEffectView`, `InspectorAudioView`, `BeatWindowView`,
   `LevelEffectsView`, `LevelMetadataView`, `LevelCoreView`, `InspectorPrefabModeView`.
4. **`SelectionService.ReaffirmSelection`** (`Services/GameEditor/Services/SelectionService.cs:232`)
   runs on every `AnyApplied` (line 94) and re-emits `OnAdd` for every selected id. It exists only to
   restore focus-driven visual highlights, but `OnAdd` also reaches data listeners:
   `LocalTimelineView.OnObjectSelected → BindObjectImpl` (its guard at `:320` only works for K=1, so
   with K≥2 every edit does K full rebinds, each with ~12 scans from item 1, and wipes the keyframe
   selection), and `KeySelectionService.cs:66-71` (deselects event/audio keys on every edit).

Must not break: undo/redo correctness, prefab override recording (ops keep their current linear
path — see Step 1), the "parents before children" order of `GetSubtreeTopDown`, keyframe/audio
selection semantics on a REAL selection change.

Deliberately NOT in this plan (see "Out of scope"): `NativeIntervalIndex` O(N) remove, whole-prefab
resync on a placement move, `LevelTimelineView` rebuild internals, per-op-type filtering.

## Files

Created:
- `Assets/Code/Core/Utils/PlacementOwnerIndex.cs`
- `Assets/Code/Services/GameEditor/Utils/HiddenRefreshGate.cs`
- tests: `Assets/Code/Core/Tests/PlacementOwnerIndexTests.cs`, additions to
  `Assets/Code/Core/Tests/FrameSpanFitMathTests.cs`, `Assets/Code/GameEditor/Tests/ModificationRecorderTests.cs`

Modified (main ones):
- `Assets/Code/Core/Services/PrefabMaterializer.cs`, `Assets/Code/Core/Utils/FrameSpanFitMath.cs`
- `Assets/Code/GameEditor/Base/ModificationRecorder.cs`, `Assets/Code/GameEditor/LevelEditor.cs`
- `Assets/Code/Services/GameEditor/Models/OverrideToggle.cs`, `.../Utils/PrefabTintRules.cs`
- `Assets/Code/Services/GameEditor/Timelines/BaseTimelineView.cs` + the six timeline views
- inspectors listed in Step 3b, `BeatWindowView`, `LevelEffectsView`, `LevelMetadataView`, `LevelCoreView`
- `Assets/Code/Services/GameEditor/Services/SelectionService.cs` + the three visual listeners (Step 4)
- `Assets/Code/Services/GameEditor/Services/KeySelectionService.cs`, `.../Inspector/InspectorRectView.cs`
- docs: `Assets/Code/Services/GameEditor/CLAUDE.md` (and the per-subfolder files that state "full
  rebuild on every AnyApplied"), `Assets/Code/GameEditor/Base/CLAUDE.md` (ModificationRecorder section)

Rules that apply: English only in the repo; `/// <summary>` directly on the member, long `//`
blocks above it (root `CLAUDE.md` rule 3); no `.asmdef` changes; no commit; every new test carries
`[Author(Metadata.Author.Vertoker)]` + `[Category(Metadata.Category.Self)]` + a difficulty
category (`.claude/rules/tests.md`, example `Core/Tests/PrefabPackUtilsTests.cs:84-88`).

## Steps

### Step 1 — owner index for prefab copies (item 1)

1a. Create `Core/Utils/PlacementOwnerIndex.cs`, namespace matching sibling files in `Core/Utils`:
```csharp
public sealed class PlacementOwnerIndex
{
    private readonly Dictionary<ObjectId, PrefabObject> _ownerByCopyId = new();
    public IObjectScope Scope { get; private set; }

    public void Build(IObjectScope scope)   // clears, then one pass:
    // foreach obj in scope.Objects.Values: if obj is PrefabObject p:
    //     foreach outerId in p.ObjectIds.Values: _ownerByCopyId.TryAdd(outerId, p);
    // TryAdd = first match wins, which is exactly TryFindOwningPlacement's current semantics.

    public bool TryGetOwner(ObjectId copyId, out PrefabObject placement);
}
```
Tolerate `scope == null` / `scope.Objects == null` (empty index).

1b. `PrefabMaterializer.TryFindOwningPlacement`: add an overload
`TryFindOwningPlacement(IObjectScope scope, ObjectId childId, PlacementOwnerIndex owners, out PrefabObject placement)`
— when `owners != null && owners.Scope == scope` answer from the index, else fall through to the
existing linear scan. Keep the old signature delegating with `owners: null`. Rewrite its doc comment:
remove "not called from any hot path"; say the linear path is what operations use (the index can go
stale mid-operation), the index path is for read-only UI passes.

1c. `ModificationRecorder`: add an overload
`TryFind(IObjectScope scope, ObjectId objectId, int field, PlacementOwnerIndex owners, out ..., out ..., out ...)`;
the existing `TryFind` delegates with `null`. Thread `owners` through the private `TryResolveTarget`
into the new `TryFindOwningPlacement` overload. `Record` keeps calling with `null` —
**operations never use the index**, because an operation mutates `Objects`/`ObjectIds` mid-Redo.

1d. `LevelEditor`: add the shared, lazily built UI index.
- `private long _appliedCount;` incremented in `Execute`, `Redo`, `Undo` and `TryStepJump` right
  after the operation is applied and resynced, BEFORE any Subject fires (so every subscriber sees
  the new epoch). In `TryStepJump` increment even when `notify` is false.
- `private readonly PlacementOwnerIndex _owners = new(); private long _ownersEpoch = -1;
  private IObjectScope _ownersScope; private int _ownersCount = -1;`
- `public PlacementOwnerIndex GetPlacementOwners(IObjectScope scope)`: if `scope == null` return
  null; rebuild when `_ownersEpoch != _appliedCount || !ReferenceEquals(_ownersScope, scope) ||
  _ownersCount != scope.Objects.Count`; store the three keys after rebuilding; return `_owners`.
  Also increment `_appliedCount` in `Clear()` (a level reload clears the editor).
  Put a `//` block above the method's summary explaining: epoch + scope + count is the validity key;
  every writer of `ObjectIds`/`Objects` during a session runs inside an operation (verified: ops,
  `PrefabMaterializer`, generators via `OpRunGenerator`) or at level load (new scope instance).

1e. UI callers pass the index:
- `OverrideToggle.Refresh(IReadOnlyList<ObjectId>)` (`Models/OverrideToggle.cs:80`): fetch
  `var owners = <LevelEditor>.GetPlacementOwners(_gameData.ActiveObjectScope);` ONCE before the loop,
  pass it to `TryFind`. `OverrideToggle` is constructed with `editor` (check the field it stores it in;
  it is the `LevelEditor`).
- `PrefabTintRules.IsTrackInherited`: add a `PlacementOwnerIndex owners = null` trailing parameter,
  pass it to `TryFind`. `LocalTimelineView.RecomputeLaneTints` fetches the index once
  (`_levelEditor.GetPlacementOwners(_gameData.ActiveObjectScope)`) and passes it for every lane
  (change `ComputeLaneIsPrefabRelated` to take it).
- grep `ModificationRecorder.TryFind(` and `IsTrackInherited(` under `Assets/Code/Services` for any
  other UI caller (e.g. `InspectorKey/Tracks/*`) and apply the same pattern.

1f. Tests:
- `Core/Tests/PlacementOwnerIndexTests.cs` (`Normal`): build a scope with plain objects, two
  placements with `ObjectIds`, one nested placement copy; assert `TryGetOwner` agrees with the linear
  `TryFindOwningPlacement(scope, id, null, out _)` for every id in the scope plus one absent id.
- `GameEditor/Tests/ModificationRecorderTests.cs` (`Normal`): for the existing fixture(s), the
  index overload returns the same `(found, placement, key)` as the null overload.
- One test that `LevelEditor.GetPlacementOwners` returns an index reflecting a placement created by
  an `Execute` issued after a first `GetPlacementOwners` call (look at existing tests constructing a
  `LevelEditor`, e.g. `OperationGraphTests`/`OpLevelCreatePrefabObjectTests`, for the fixture).

### Step 2 — `GetSubtreeTopDown` in O(N + S) (item 2)

Rewrite `FrameSpanFitMath.GetSubtreeTopDown` body, same signature and same contract (every
descendant, parents before children, root itself NOT included, depth capped at
`LevelRules.MaxObjectDepth`, cycle-safe):
1. One pass over `scope.Objects` building `Dictionary<ObjectId, List<ObjectId>> childrenByParent`
   keyed by `ParentObjectId` **without** an `IsValid()` filter — children of `ObjectId.PrefabRoot`
   must be found (this is why `ObjectSubtreeUtils.BuildChildrenIndex`, which filters, is NOT reused).
   Skip null values like the current code.
2. Breadth-first from `rootId` level by level up to `MaxObjectDepth` levels, with a
   `HashSet<ObjectId> visited` seeded with `rootId`; append each unvisited child to `result`.
Order inside one depth level changes from dictionary order to frontier order; only
"parents before children" is contracted. Check callers (`SpanStateResync.cs:36`,
`OpLevelObjectSplit.cs:234`, `OpLevelObjectMove.cs:179`) rely on nothing more.
Tests in `Core/Tests/FrameSpanFitMathTests.cs` (existing `GetSubtreeTopDown_ListsParentsBeforeChildren`
must still pass), add (`Easy`): children of `ObjectId.PrefabRoot` are returned when rooted there;
a parent cycle terminates and does not include the root; a leaf returns an empty list; a
`MaxObjectDepth + 2` chain returns exactly `MaxObjectDepth` levels (same as before).

### Step 3 — hidden panels defer their rebuild (item 3)

Principle: when the panel is not displayed (`VisualElement.IsDisplayedInHierarchy()`,
`Shared/Extensions/UIElementsExtensions.cs:155`), an `AnyApplied` only marks the data stale; the
rebuild runs once when it becomes displayed. When displayed, behaviour is unchanged (still
synchronous — do NOT introduce next-frame coalescing, it creates ordering hazards with
`InspectorKeyView`'s synchronous neighbour lookups and Level's reveal path).

3a. Timelines — `BaseTimelineView`:
- add `private bool _dataStale;`, `protected virtual void RebuildData() { }`,
  `protected void RebuildOrDefer()` (if `!Root.IsDisplayedInHierarchy()` → `_dataStale = true`,
  return; else `_dataStale = false; RebuildData();`) and
  `protected void EnsureDataFresh()` (if `_dataStale` → `_dataStale = false; RebuildData();`).
- in `PollVisibility` (2141-2169), in the became-visible branch, call `EnsureDataFresh()` FIRST,
  before the `_hasPendingReveal` block (the pending reveal must scroll against fresh `_items`).
- each view overrides `RebuildData()` with exactly what its `AnyApplied` handler does today,
  conditions included, and its `AnyApplied` subscription becomes `_ => RebuildOrDefer()`:
  `LevelTimelineView:250` → `RebuildFromLevelState()`; `PrefabTimelineView:280` →
  `if (IsActive) Rebuild()`; `LocalTimelineView:280` → `if (IsBound) RebuildTracks()` (plus Step 4c);
  `EventsTimelineView:259` → `RebuildAll()`; `AudioTimelineView:192` → `RebuildFromLevelState()`;
  `BeatTimelineView:213` → `RebuildAll()`. Leave every OTHER trigger (LevelInitialized, expansions,
  ModeChanged, selection binding) calling its rebuild directly; the cost is at most one redundant
  rebuild on the next show.
- readers reachable while the timeline is hidden get `EnsureDataFresh()` as their first line:
  `LocalTimelineView.TryGetNeighborKey` (~1020) and `EventsTimelineView.TryGetNeighborKey` (~1081)
  (called by `InspectorKeyView` 618/619/638), and every other member of an interface a view
  implements for OUTSIDE callers that reads `_items`/`_bindings` (grep the interfaces each view
  implements; `ITimelineItemsSource` members are called by the view's own drawer only while
  displayed and need nothing). Selection handlers (`SetItemSelected`) are safe on stale data — they
  keep an id set.

3b. Other panels — create `Services/GameEditor/Utils/HiddenRefreshGate.cs`, generalising the
pattern already in `Inspector/InspectorResolvedView.cs:244-277`:
```csharp
public sealed class HiddenRefreshGate : IDisposable
{
    public HiddenRefreshGate(VisualElement root, Action refresh);
    public void Request();   // displayed → refresh() now; else mark missed and start
                             // root.schedule.Execute(Check).Every(200) (once) which, once
                             // IsDisplayedInHierarchy(), pauses itself and runs refresh().
    public void Dispose();   // pauses the poll
}
```
Apply: replace the body of each `AnyApplied` handler with `_gate.Request()` where the gate's
`refresh` is the old body. Gate root = the view's own `Root`. Dispose with the view's disposables.
- `Inspector/InspectorRectView.cs:180` (`OnOperationApplied`), `InspectorShapeView.cs:144`,
  `InspectorTextView.cs:108`, `InspectorObjectEffectView.cs:137`, `InspectorPrefabView.cs:88`,
  `InspectorPrefabModeView.cs:91`
- `InspectorKey/InspectorKeyView.cs:330` (handler 441-445), `InspectorEffect/InspectorEffectView.cs:110`
  (216-220), `InspectorAudio/InspectorAudioView.cs:190` (303-307)
- `ViewsUnmanaged/BeatWindowView.cs:224` — also remove the duplicate `RefreshList/RefreshPreview/
  RefreshButtons` calls in `RefreshAll` (492-515) that `Rebind` already makes
- `ViewsUnmanaged/Resources/LevelEffectsView.cs:84`, `LevelMetadataView.cs:119`, `LevelCoreView.cs:170`
Do NOT gate `InspectorResolvedView` (already gated) or anything under "Cheap or already fine":
`LevelRulesService`, `EditorStatisticsService`, `EditorSearchInvalidator`, `RawEditService`,
`LevelLogoService`, `LevelHistoryView`, `FrameHierarchyView` (already skips when hidden).
Caveat: for inspectors `View.IsVisible` means "bound", not "displayed" — use
`IsDisplayedInHierarchy()` only.

### Step 4 — `ReaffirmSelection` stops rebinding data (item 4)

4a. `SelectionService`: add `private readonly Subject<ObjectId> _onReaffirm = new();`
`public IObservable<ObjectId> OnReaffirm => _onReaffirm;` (dispose with the other subjects).
`ReaffirmSelection` emits to `_onReaffirm` instead of `_onAdd`. Update its doc comment and the
comment at 89-93: visual-only channel; data listeners subscribe to `OnAdd`/`OnChanged`, which fire
only on a real selection change.

4b. Subscribe the visual listeners to `OnReaffirm` with the SAME handler they use for `OnAdd`:
`LevelTimelineView.cs:370` (handler at 607), `PrefabTimelineView.cs:277` (730),
`FrameHierarchyView.cs:650` (1132). Nothing else subscribes to `OnReaffirm` — this is what stops
`LocalTimelineView` K-fold rebinds and `KeySelectionService`'s per-edit key deselection.

4c. `LocalTimelineView`: its `RebuildData()` (Step 3a) must also refresh the bound object, since it
no longer gets re-emitted ids: if `_boundObjectId` is set, re-fetch via
`_gameData.ActiveObjectScope.TryGetObject(_boundObjectId, out var obj)`; if missing → same as
`OnObjectDeselected(_boundObjectId)`; if `!ReferenceEquals(obj, _boundObject)` (e.g. after
`OpLevelChangeObjectType` replaced it) → set `_boundObject`/`_boundBounds`, recompute
`_activeTracks = GetTracksFor(obj)` and `SetLaneRange(0, _activeTracks.Length)` before
`RebuildTracks()`. Rewrite the comment above the `_boundObjectId == objectId` guard in
`BindObjectImpl` (313-320): the guard stays, but the reason is now "a real re-add of the bound id".

4d. `InspectorRectView.cs:362-364`: delete the `_selection.ReaffirmSelection()` call and its
comment (the edit already reaffirms through `AnyApplied`; the rebind it claimed to drive is
Step 4c now).

### Step 5 — docs

- `Assets/Code/Services/GameEditor/CLAUDE.md` and any per-subfolder `CLAUDE.md` stating "a full
  rebuild, not a diff, on every AnyApplied": add that a hidden timeline/panel defers it
  (`RebuildOrDefer` / `HiddenRefreshGate`) and that readers callable from outside while hidden call
  `EnsureDataFresh()`; that `ReaffirmSelection` is `OnReaffirm`, visual only.
- `Assets/Code/GameEditor/Base/CLAUDE.md`, ModificationRecorder section: the index overload,
  "operations never pass an index".
- Facts only, no chronology.

## Verification (no Play mode — the author checks by hand)

1. Before running tests: `refresh_unity`, wait for the domain reload to finish (starting a run
   immediately kills it). Check the connected instance is this project (`mcpforunity://instances`).
2. Run EditMode, **Pinpoint assemblies** mode (`Docs/TESTING.md`): `Core.Tests`, `GameEditor.Tests`,
   `Services.GameEditor.Tests`, categories `1_very_easy` … `4_hard`. Expected: 0 failed, and the
   total count GREW by the number of tests added (a total that did not move = stale assembly; a
   total of 0 = compile error → `Library/Bee/tundra.log.json`; a new `.cs` showing `assetType
   Unknown` never joined its asmdef — rename it once).
3. Report the actual numbers. Known unrelated flake: `RuleAnalyzerPoolTests` StackOverflow after many
   runs in one Editor session.

Manual checks for the author (Play mode, level with ~1000+ objects, some prefab placements):
- select 5+ objects, change a field in the inspector repeatedly → response noticeably faster; the
  Local timeline stays on the same object and its keyframe selection is not wiped;
- drag a group of clips in the Level timeline, undo/redo → children follow, spans correct;
- with the Beat window / Events / Audio tabs closed, edit objects, then open them → contents are
  current immediately (≤200 ms);
- prefab placement child: override toggles and Local timeline prefab tint still correct after an
  edit, after undo, after creating a new placement;
- change a Shape into a Text (object type change) with it selected → Local timeline shows the new
  type's tracks.
- Profiler (optional, the real number): one inspector edit before/after on the same level.

## Out of scope

- `NativeIntervalIndex` O(N) `Remove` and full re-sort after `Add` (`Shared/Collections`).
- `PrefabMaterializer.Resync` rebuilding every placement of a prefab when one placement moves.
- `LevelTimelineView.RebuildFromLevelState` internals (uncached parent-chain walks, per-object
  binding `OnNext`), drawer restyling every visible element, `TimelineOcclusion` insert.
- Filtering subscribers by operation type; next-frame coalescing of visible rebuilds.
- Using the owner index inside operations; `ObjectDepthUtils.GetSubtreeHeight`.
- The two bugs found alongside: `Execute` firing `RedoApplied` (undo/redo tick sound on every edit,
  `ForceUpdate` → all VFX restart) and `BufferUpdated` firing before `Redo`
  (`LevelDurationSyncService` one edit behind).
  **Both fixed right after this plan closed**, outside it: `Execute` fires `AnyApplied` alone
  (`EditorService` re-simulates off `AnyApplied` now), and `BufferUpdated` fires from
  `OperationBuffer.NotifyApplied` after the operation ran. `ForceUpdate` restarting every active VFX
  on each edit is NOT changed by that - it follows every edit either way.
