# Prefab Mode and flattening, from the editor's side

**What an author sees is public: `DocsPublic/en/docs/2_editor/7_reference/12_prefab-mode.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

The editor half of the prefab system. The data model is in
`Assets/Plugins/BulletHeroSDK/Models/Resources/CLAUDE.md`; the operation layer is in
`Assets/Code/GameEditor/Base/CLAUDE.md`.

## `PrefabModeService`

enters/exits **Prefab Mode**: editing a `Prefab` template's content. Doesn't
  build a synthetic `Level` or an isolated undo
  stack — it just repoints `GameData.ActiveObjectScope`/`ActivePrefabId` at the `Prefab`
  (see `Services.Shared`'s `GameData` "Prefab Mode surface" and `GameEditor`'s "Prefab Mode /
  `TargetScope`" section), so every existing operation/view keeps working unmodified. The live
  selection is cleared on every transition, which is what keeps one scope's ids out of another.
  **SESSIONS NEST, through a `PrefabModeStack` of `PrefabModeFrame`s.** Entering pushes one,
  `ExitPrefabMode` pops ONE — back to the template that opened it, not to the level — and
  `ExitAllPrefabModes` pops the lot. That stack is the whole feature: nesting used to be refused
  outright precisely because `Exit` had nowhere to return to but the level, so a nested session would
  silently lose the outer context. `ActivePrefab`/`ActivePlacement` are the stack's TOP, which is why
  the twenty-odd surfaces reading them needed no change; `GameData.ActiveObjectScope`/`ActivePrefabId`
  are repointed on every push and pop, and `NotifyFoldScopeChanged` fires on both legs — without it a
  folding surface draws by a state it was not built with.
  **`ModeChanged` still carries a `bool` and still means "is a session active now"** — a pop from
  depth 2 to depth 1 emits `true`, which is what makes `PrefabTimelineView` rebuild at the new top
  instead of clearing itself; only a pop to depth 0 emits `false`.
  **SELECTION IS THE ORDINARY ONE HERE, and that is the change this document's earlier shape was
  built around.** `SelectionService` is scope-relative — inside a template `SelectedIds` holds that
  template's own ids — so click, ctrl-click, the Marquee, the inspector's multi-edit, Delete, Copy
  and Fold all behave exactly as they do at level scope. It used to be a deliberate no-op inside a
  template, with `PrefabTimelineView` keeping a single local highlight instead; multi-selection was
  impossible there as a direct consequence.
  **What guards the scopes is the CONSUMERS, not the producer.** An `ObjectId` is unique only inside
  its own scope, so a template's inner id can numerically equal a level object's. Every surface that
  resolves a selected id against `LevelState`/`LevelFrameState` ignores the selection while
  `ActivePrefabId` is set — `LevelTimelineView`, `FrameHierarchyView` (its rows come from the level's
  frame), `SelectionRevealService`, `PingSelectionService` and the three viewport overlays. A surface
  that resolves through `ActiveObjectScope` needs no such branch. The viewport keeps the one guard
  left in `SelectionService` itself (`Process`): a world click picks against `LevelFrameState`, and a
  template has no standalone materialization there to pick from.
  **The frame's own SELECTION is restored on a pop, and it is the one thing that is.**
  `ReportSelection` is the return leg of the `RequestSelection` bridge (the view cannot be referenced
  from the service — the same DI cycle), recording the whole SET on the frame that owns it; `PopTo`
  requests it back after `ModeChanged`, relying on that emission being synchronous exactly as
  `OpenAndHighlight` does. Reports made mid-transition are DROPPED, because entering and leaving both
  clear the selection, and that clear would erase the very frame the pop is about to restore from.
  **Two refusals remain, both in `PrefabModeStack.CanPush`**: a template already open further out —
  on legal data that is a navigation loop with no bottom, and illegal data is `GraphRule.PrefabCycle`'s
  business — and a descent past `PrefabRules.MaxInheritanceLevel`, the format's own bound, since a
  stack of open templates IS a chain of placements.
  **The two exits differ and neither call site says so alone:** the main toolbar's status indicator
  leaves entirely (it names the level it returns to), the Prefab tab's "Save & Close" leaves one
  level (it sits beside the template it closes).
  **A `PrefabId` is the whole entry condition; a placement is not part of it.** There are two ways
  in — through a placed `PrefabObject` (`InspectorPrefabView`'s "Edit Prefab"), which remembers it
  as `ActivePlacement` **for labelling only**, and
  `EnterPrefabMode(PrefabId)` straight off the resource list (`LevelPrefabsView`'s per-row "Edit"),
  which leaves `ActivePlacement` null. The second exists because a template referenced by ZERO
  placements is ordinary editable content — Prefab Mode derives its range from
  `Prefab.FrameDuration` and never reads a placement's `Span`. A template placed only INSIDE another
  template is reached by descending into the outer one now; the resource list's own "Edit" is the
  convenience that opens either kind with no placement to enter through, and it used to be the ONLY
  way in for that case.
  **Anything reading `ActivePlacement` must therefore null-check it while `IsActive` is true.** Two
  places do: `InspectorPrefabView`'s "am I the one being edited" comparison, and
  `Utils/EditorFrameUtils`, which answers the template's **first frame** rather than the level's
  playhead when there is no placement to convert through — the level's clock means nothing in a
  template's own time, and handing it over dropped created/pasted objects past the template's own
  `FrameDuration`.

## The template's root

`Prefab.Root` is a real object and Prefab Mode is where it is edited. **The template's timeline IS
`Root.Span`** — `Prefab` has no `FrameDuration` of its own, and no `IFrameScope` to declare one; the
span's duration is the authored half, its start is `FrameRules.MinFrame` and its anchors are none,
both pinned by `RulePrefabRootFixed`. The row for it in `PrefabTimelineView` is `PlacementRowId`, on
lane 0 at that span, labelled with the root's own `Name` (falling back to `[root]`). It starts on
frame one like every authored span — the timeline counts from one, and the literal `0` this row was
synthesized from hung its left edge one frame outside the ruler and stopped its right edge one frame
short.

- **It is selectable but not editable AS A CLIP, and that is the whole reason its span is not
  dragged.** It is mapped in `_objectIdToTimelineId`, which is what the highlight and arrow
  navigation read, and deliberately absent from `_bindings`, which is what every mutating gesture
  reads - so drag, edge-resize, slip and blade skip it by construction rather than by four guards.
  Keep that split if either map changes: the start is pinned and the length is typed as a number, so
  there is nothing on this row for a gesture to move.
- **The inspector SWAPS the span block for a Frame Length row.** The start is not the author's and an
  anchor means "this edge follows the parent's", which the root has none of — but "how long is this"
  is exactly what the root answers, so the block is replaced rather than hidden. The row writes the
  same `OpLevelUpdatePrefabResource` the Prefab tab's own Frame Length field does. `Active` and
  `Layer` are read-only at their pinned values instead.
- **A PLACEMENT HAS NO LENGTH OF ITS OWN.** `PrefabRootUtils.ApplyRoot` copies `Root.Span`'s duration
  onto every placement on every materialize and every load, keeping the placement's own start — so
  re-lengthening a template re-lengthens every placement of it, with no per-placement edit. There is
  no override for it either (`ModificationFields.Span` is not in `IsPrefabRootField`), and
  `OpLevelObjectSpan` refuses that half of the edit outright: the level timeline's resize gesture
  declines to build the operation at all, the inspector greys Duration and End
  (`FrameSpanView.SetLengthEditable`), and a shortcut or the command palette hits the operation's own
  refusal. Moving a placement still works — only the length is refused.
- **No brief-line status is computed for the root.** `Prefab.Root` is not an entry in
  `Objects`, so `FrameSpanFitMath.TryResolve` answers false for it and
  `BriefInfoFormatter.ForObjects` reported "does not play: outside the parent's span" on every root
  the author selected. It has no span to fall outside of and no parent to be hidden behind.
- **Delete and reparent are refused in the operations as well as greyed in the inspector**
  (`OpLevelDeleteObject`, `OpLevelObjectParent`, `EditorInputRoles`/`DeleteSelectionService`),
  because a disabled button says nothing to a shortcut or the command palette.
- **The root IS a legal drop target** inside a template (`HierarchyDropRules`), the mirror of
  `Camera`/`LocalPlayer` being legal only outside one.
- **Scissors cuts a PLACEMENT and refuses its materialized children** (`OpLevelObjectSplit.CanCut`). A
  materialized child is rebuilt from its template on the next resync and an override is keyed by the
  template-inner id, which a brand-new second half can never have - so cutting one piece of prefab
  content stays a template edit, made in Prefab Mode. A PLACEMENT is cuttable, and what makes it so
  is `PrefabObject.PlacementOffset`: the two halves are one template read from two in-points, so the
  cut needs no template edit and writes no per-child override. The rule is asked by the timelines
  BEFORE the gesture is offered, so a refusal never becomes an undo step that does nothing.
- **A create inside Prefab Mode parents to the SELECTED row**, the root included, and only when
  exactly one is selected — "parent this under what I am pointing at" has no answer for a selection
  of five, so those fall back to the template's top level. It asks `SelectionService` like everything
  else; it used to ask the Prefab timeline's own highlight, because the service was a no-op inside a
  template and answered "nothing selected" for every add.
- **Content created inside a template spans the root, anchored at both ends**, and lands on the
  first lane ABOVE it. Neither was true before: the span came from the playhead, so a create dropped
  the object in the middle of the template and both edges had to be dragged out by hand; and the
  layer search swept `Objects`, where the root is not, so the first object went onto lane zero — the
  root's own row. `CreateObjectOperation.ResolveNewSpan` resolves an unset parent to
  `ObjectId.PrefabRoot` before asking for a span, and `LayerMath` counts the root's lane like any
  other. Outside a template nothing changed: a root object in a level has no parent edge to follow
  and keeps `SecondsExists` from the playhead.
- **The prefab tint means INHERITED, and a nested placement loses it once overridden.** All three
  timelines ask `PrefabTintRules` now — `CollectPrefabSourced` for the clip tint (every placement
  plus everything it materialized, which inside a template is an ordinary entry in that template's
  `Objects`, so prefab-in-prefab needs no special case) and `IsTrackInherited` for the Local
  timeline's per-track one. That second rule is what changed: a placement's own seven tracks are
  written from `Prefab.Root` on every resync, so they are the template's until the author drags or
  keyframes it — and the view used to answer "it is a placement, therefore inherited" and go on
  tinting one the author had already taken over.
- **The root BOUNDS its children**, which is the one place "a root object is not bounded by its
  scope's timeline" does not apply: inside a template every other object hangs off the root, so it
  has a parent OBJECT like any other and `FrameSpanFitMath` clips and anchor-resolves against
  `Root.Span`. That resolution goes through `ObjectScopeExtensions.TryGetObject` rather than through
  `Objects` — the root is a field, so a plain dictionary probe read "no parent" and left a top-level
  object fitted against nothing, which drew an anchored child longer than the template it lives in.
  `PrefabTimelineView` draws what PLAYS for the same reason `LevelTimelineView` does.
- **The parent picker offers ONE row for two ids.** An unset `ParentObjectId` and `PrefabRoot`
  describe one arrangement inside a template, so the picker offers only "Prefab Root" there (writing
  `PrefabRoot`, reading as current for either) and the button says the same thing for both. No
  Parent and Camera are the pair OUTSIDE a template, where they are genuinely different.
- **The "Resolved" foldout is not shown at all** inside a template (`InspectorResolvedView`): a
  template plays no frames of its own, so every row read "unavailable" under a note explaining
  itself. The foldout is hidden and the note is gone.
- **The Local timeline takes its length from the scope**, through
  `FrameSpanContextService.GetShownSpan` - the one place "what span is this drawn at" is answered.
  For a root that is `ScopeSpan` rather than `obj.Span`, which keeps the pinned start out of the
  picture and skips an anchor resolve against a parent it does not have. Its marker/beat rebase
  reads the same answer. `LocalTimelineView.IsBound` has to admit `ObjectId.PrefabRoot` explicitly:
  `IsValid()` means "an id the level can mint", the root's is a reserved address, and the plain test
  left the whole timeline swapped out for its placeholder while the root was bound.
- **A placement and its materialized children cannot be packed** (`PrefabPackService.CanPack`) —
  wrapping a template in another template is never what "make a prefab of this" meant. Every surface
  that offers packing offers **Open in Prefab** in its place for exactly those objects, through
  `PrefabModeService.TryResolveOpenTarget` / `TryResolveSelectedOpenTarget`: the hierarchy row menu,
  the viewport menu and the command palette (`EditorCommandIds.OpenPrefab`). The two conditions are
  complementary, so no surface ever shows both. **It opens AND highlights** — `OpenAndHighlight`
  resolves the template-inner object the pointed-at one stands for (the root for a placement, the
  `ObjectIds` key for a materialized child) and requests it through the `RequestHighlight` bridge,
  because a session that opened on whatever was highlighted last would make the author find their
  object again in a scope they have never seen.
- **A pack rebases layers onto the root the way it rebases spans onto its timeline.** The lowest
  packed root lands on the root's own layer (zero) and the offset goes to the placement, so the
  template describes its content relative to itself and the effective draw order is preserved as the
  sum. A child is not rebased — its `Layer` is already a distance from its own parent.
- "Select Parent" on a top-level template object highlights the root, through
  `PrefabModeService.RequestHighlight` (the DI-cycle bridge beside `RequestClearHighlight`).
- **The root FOLDS like any other parent**, and folding it hides the whole template's content from
  the Prefab timeline. Everything in a template hangs off it, so it is an ordinary parent to the
  fold rule (`Services.GameEditor`'s `TimelineCollapseRules`) - and it is the one row whose object
  is a FIELD rather than an entry in `Objects`, which is why it is addressed through `TryResolveFoldId`
  and why parents resolve through `ObjectScopeExtensions.TryGetObject`. An UNSET `ParentObjectId` is
  deliberately NOT resolved to the root there, matching what `FrameSpanFitMath` does with one.
  `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md` carries the rest.

`Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record, and the thing to read before touching a
placement's transform: every template-owned field of a placement is rewritten from the root on every
resync, so an edit to one must record a `Modification` or be undone by the next resync.

## `PrefabFlattenService`

**the only place a placement is flattened from**, and the reason is that
  three surfaces offer it: the inspector's "Flatten Prefab" button, the hierarchy row's context menu
  and the command palette's `cmd_editor_flatten-prefab`. Each asks the same three questions — is this
  a placement the author may flatten, how many objects lose the link, did they confirm — and three
  copies of that answer is three chances for one to offer a flatten `OpLevelObjectPrefabFlatten` then
  refuses. `CanFlatten` excludes a placement that is itself another placement's materialized copy
  (`PrefabMaterializer.TryFindOwningPlacement`), matching the operation's own refusal.
  **It flattens the TOP placement alone unless the author asks otherwise.** The confirmation carries
  one switch, `Recursive`, and it opens OFF every time - ticking it is the old behaviour, where one
  press also unlinked every template nested inside the one pointed at. What makes the default legal
  is the REBASE: a nested copy's `ObjectIds` names ids in the outer TEMPLATE's scope, so it is
  rewritten through the outer placement's own table into host ids before that table is dropped, and
  the copy becomes a genuine placement of its own template. A copy the outer table cannot name is
  flattened along with its chain instead - a half-rebased table is the one state neither answer
  survives, and the SDK's `PrefabFlattenUtils` header carries the rest.
  **The confirmation is not because flattening is destructive** — it deletes nothing, keeps the
  template and is one undo step — **but because it is invisible**: the level looks pixel-identical
  afterwards, so an accidental press is discovered much later, when a template edit stops reaching a
  placement that no longer exists. It goes through the app-wide `DangerousActionView`, which must
  never be `AddChild`ed (see `EditorView`'s own header). A multi-selection is ONE confirmation and
  one `ExecuteForEach` group, which is why the inspector button does not use `ExecuteForAll` like
  every other button on that view.
  **The question itself is localized** (`editor_prefab-flatten_confirm-one` / `-many` / `-body`) —
  three keys rather than one format string, because the two halves answer different questions (how
  many placements the author pointed at, and how many objects that costs) and only the first has a
  singular form worth writing out. `DangerousActionView` takes a finished sentence, so the caller is
  what has to resolve them.

## `PrefabPackService`

**the only place a selection becomes a template**, and the mirror image of the service above — four
  surfaces offer it: the inspector's "Create Prefab" button (on the base fields, since every object
  type is packable and only what it becomes is a prefab), the hierarchy row's "Create Prefab From
  This", the viewport menu's selection block, and the command palette's `cmd_editor_pack-prefab`,
  bound to Ctrl+G. `CanPack` refuses an object some other placement owns, exactly as `CanFlatten`
  does and for the same reason: the owner's next resync writes it straight back, so packing it
  would leave the level holding both it and the pack.
  **It refuses a selection that would nest too deep BEFORE anything is written**: the placement adds
  one level above every root it swallows, and past `LevelRules.MaxObjectDepth` the materializer
  refuses to materialize at all — by which point the originals are already gone, so the author would
  watch the selection vanish into an empty placement.
  **There is no confirmation**, which is the one place the two services differ in shape. A flatten
  needs one because it is invisible; a pack announces itself in the hierarchy, the inspector and the
  timeline, and is one undo step either way.
  The template is named after the packed object when there is exactly one, and `Prefab` otherwise —
  never through a modal, since renaming already lives in Level Settings' Prefabs tab, which also
  carries a "From Selection" button beside its own Create. **A selection of exactly one plain
  `RectObject` is the shaped case**: that node becomes the template's ROOT, keeping its own name and
  its own keys, so the name above is the fallback rather than the rule. The new placement is selected as part of
  the same undo step (`ExecuteAndSelect`), because the objects the author had selected no longer
  exist.
