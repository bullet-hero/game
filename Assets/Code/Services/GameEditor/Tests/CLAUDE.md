# CLAUDE.md - Assets/Code/Services/GameEditor/Tests

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## Tests/

`Services.GameEditor.Tests.asmdef`, `Shared.Tests`-style EditMode tests for this
  assembly's non-Unity-touching types: `KeyIdTests`, `GizmosMathTests` (every
  `WorldDeltaTo*` conversion against rotated/scaled parents, plus the snap helpers),
  `PanelLayoutMathTests` (the panel frame's share math, including the left-panel rescale),
  `GroupBuilderTests` (the batch's degenerate counts - 0 executes nothing, 1 executes itself
  unwrapped - plus scope pinning and the release-on-abandon path), `EditorInputRolesTests` (every
  row of the input-ownership table: viewport roles, the secondary press, the hold, the selection
  click, the shortcut guards, Delete's priority chain and the clipboard's tab routing - it absorbed
  the old `ViewportPointerRolesTests`/`SelectionClickPolicyTests`),
  `MultiSelectModeServiceTests` (transitions only: `KeybindingsService` resolves its InputActions at
  field-init, so anything touching `AdditiveClick` or `Initialize` is out of reach in EditMode) and
  `KeySelectionGroupingTests` and `ClipboardDomainPolicyTests` (what a buffer HOLDS - content flags,
  counts, the modal's labels; the tab→domain routing moved to `EditorInputRolesTests` with the rule
  itself - `ClipboardService` is out of reach for the same `KeybindingsService` reason),
  `PingCycleTests` (the Ping walk: its order is independent of the order ids arrive in, it wraps,
  it skips what the frame filter rejects and still advances past it, and a rebuild sends the cursor
  back to the front),
  `GridMathTests` (the viewport grid's virtualization: the run stays inside the camera rect and IS
  the whole intersection, panning by whole cells changes which lines are drawn and never how many,
  and a grid too fine to read reports itself as not drawable instead of returning half of one - plus
  the decades: one decade of zoom moves the cell by exactly one, the fine level has faded to nothing
  BEFORE the step under it changes, and the count the caller allocates excludes the lines a coarse
  one already draws),
  `TimelineNavigationMathTests` (the arrow cones: what each of the four reaches, the shared
  diagonal, the lane height deciding which cone an item falls in, and the tie-breaks that keep one
  press from answering differently per call),
  `RawTouchedPathsTests` (the override dot's whole state - the ancestor half is the part worth pinning,
  since a change down a collapsed branch is otherwise invisible; `RawEditService` itself stays out of
  reach, being `GameData`/`LevelEditor`-bound exactly like `LevelRulesService`),
  `TimelineToolShortcutsTests` (the tool shortcuts' one rule: every tool on a timeline that has
  spans, Selection only on the points timeline, nothing at all with the panel closed - and that the
  mask it answers in is the one TimelineToolModeService.Resolve reads),
  `PrefabTintRulesTests` (the prefab tint, driven against a template holding a NESTED placement -
  the case where "the scope" is not the level: what `CollectPrefabSourced` tags, and that
  `IsTrackInherited` says yes while a track is still the template's and no the moment an override
  lands, for a materialized child AND for the placement itself),
  `TimelineCollapseRulesTests` (which rows a fold takes away, plus the colours and the label glyph:
  the ancestor rule rather than the object's own state, transitivity, an EXPANDED node under a
  folded one staying hidden, a folded placement hiding what it materialized, a template's root
  folding its whole content, a parent cycle terminating, and `ExpandAncestors` unfolding exactly the
  ancestors),
  `HistoryGraphLayoutTests` (the History tab's git-graph layout: newest-first order, which lanes
  cross a row, and the row that emits the bend where a branch rejoins its parent - the layout is a
  plain static class precisely so it is reachable at all, the rule `ShapeMeshGraph`'s header
  records) and `EditorReadOnlyServiceTests` (nesting by count, and that a refused `Execute` RELEASES
  the operation it was handed rather than leaking it out of the pool). `Models`/`Utils`
  stay the highest-value target here (`Docs/TESTING.md`) - `AngleUnits`, `KeyTrackModificationFields`,
  `LocalTracks`/`EventTracks` (`LocalTracksTests`, `EventTrackTablesTests`) and `TimelineRulerMath`
  already have their own tests.
