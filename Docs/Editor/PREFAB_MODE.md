# Prefab Mode and flattening, from the editor's side

**What an author sees is public: `DocsPublic/en/docs/2_editor/7_reference/12_prefab-mode.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

The editor half of the prefab system. The data model is in
`Assets/Plugins/BH.SDK/Docs/PREFAB_PLACEMENT.md`; the operation layer is in
`Docs/Architecture/LEVEL_OPERATIONS.md`.

## `PrefabModeService`

enters/exits **Prefab Mode**: editing a `Prefab` template's content. Doesn't
  build a synthetic `Level` or an isolated undo
  stack - it just repoints `GameData.ActiveObjectScope`/`ActivePrefabId` at the `Prefab`
  (see `Services.Shared`'s `GameData` "Prefab Mode surface" and `GameEditor`'s "Prefab Mode /
  `TargetScope`" section), so every existing operation/view keeps working unmodified. The live
  selection is cleared on every transition, which is what keeps one scope's ids out of another.
  **SESSIONS NEST, through a `PrefabModeStack` of `PrefabModeFrame`s.** Entering pushes one,
  `ExitPrefabMode` pops ONE - back to the template that opened it, not to the level - and
  `ExitAllPrefabModes` pops the lot. That stack is the whole feature: nesting used to be refused
  outright precisely because `Exit` had nowhere to return to but the level, so a nested session would
  silently lose the outer context. `ActivePrefab`/`ActivePlacement` are the stack's TOP, which is why
  the twenty-odd surfaces reading them needed no change; `GameData.ActiveObjectScope`/`ActivePrefabId`
  are repointed on every push and pop, and `NotifyFoldScopeChanged` fires on both legs - without it a
  folding surface draws by a state it was not built with.
  **`ModeChanged` still carries a `bool` and still means "is a session active now"** - a pop from
  depth 2 to depth 1 emits `true`, which is what makes `PrefabTimelineView` rebuild at the new top
  instead of clearing itself; only a pop to depth 0 emits `false`.
  **SELECTION IS THE ORDINARY ONE HERE, and that is the change this document's earlier shape was
  built around.** `SelectionService` is scope-relative - inside a template `SelectedIds` holds that
  template's own ids - so click, ctrl-click, the Marquee, the inspector's multi-edit, Delete, Copy
  and Fold all behave exactly as they do at level scope. It used to be a deliberate no-op inside a
  template, with `PrefabTimelineView` keeping a single local highlight instead; multi-selection was
  impossible there as a direct consequence.
  **What guards the scopes is the CONSUMERS, not the producer.** An `ObjectId` is unique only inside
  its own scope, so a template's inner id can numerically equal a level object's. Every surface that
  resolves a selected id against `LevelState`/`LevelFrameState` ignores the selection while
  `ActivePrefabId` is set - `LevelTimelineView`, `FrameHierarchyView` (its rows come from the level's
  frame), `SelectionRevealService`, `PingSelectionService` and the three viewport overlays. A surface
  that resolves through `ActiveObjectScope` needs no such branch. The viewport keeps the one guard
  left in `SelectionService` itself (`Process`): a world click picks against `LevelFrameState`, and a
  template has no standalone materialization there to pick from.
  **The frame's own SELECTION is restored on a pop, and it is the one thing that is.**
  `ReportSelection` is the return leg of the `RequestSelection` bridge (the view cannot be referenced
  from the service - the same DI cycle), recording the whole SET on the frame that owns it; `PopTo`
  requests it back after `ModeChanged`, relying on that emission being synchronous exactly as
  `OpenAndHighlight` does. Reports made mid-transition are DROPPED, because entering and leaving both
  clear the selection, and that clear would erase the very frame the pop is about to restore from.
  **Two refusals remain, both in `PrefabModeStack.CanPush`**: a template already open further out -
  on legal data that is a navigation loop with no bottom, and illegal data is `GraphRule.PrefabCycle`'s
  business - and a descent past `PrefabRules.MaxInheritanceLevel`, the format's own bound, since a
  stack of open templates IS a chain of placements.
  **The two exits differ and neither call site says so alone:** the main toolbar's status indicator
  leaves entirely (it names the level it returns to), the Prefab tab's "Save & Close" leaves one
  level (it sits beside the template it closes).
  **A `PrefabId` is the whole entry condition; a placement is not part of it.** There are two ways
  in - through a placed `PrefabObject` (`InspectorPrefabView`'s "Edit Prefab"), which remembers it
  as `ActivePlacement` **for labelling only**, and
  `EnterPrefabMode(PrefabId)` straight off the resource list (`LevelPrefabsView`'s per-row "Edit"),
  which leaves `ActivePlacement` null. The second exists because a template referenced by ZERO
  placements is ordinary editable content - Prefab Mode derives its range from
  `Prefab.FrameDuration` and never reads a placement's `Span`. A template placed only INSIDE another
  template is reached by descending into the outer one now; the resource list's own "Edit" is the
  convenience that opens either kind with no placement to enter through, and it used to be the ONLY
  way in for that case.
  **Anything reading `ActivePlacement` must therefore null-check it while `IsActive` is true.** Two
  places do: `InspectorPrefabView`'s "am I the one being edited" comparison, and
  `Utils/EditorFrameUtils`, which answers the template's **first frame** rather than the level's
  playhead when there is no placement to convert through - the level's clock means nothing in a
  template's own time, and handing it over dropped created/pasted objects past the template's own
  `FrameDuration`.

- **Reports made while a transition is in flight are dropped** (`_transitioning`): entering and
  leaving both clear the selection, and that clear arrives at `ReportSelection` as an ordinary report -
  erasing the very frame a pop is about to restore from. The restore itself hands over a COPY of the
  frame's set, since it reports back through `ReportSelection` while the receiver enumerates, and one
  emission per pop (carrying `IsActive`: a pop to another template is still a session) keeps the
  timeline rebuilding at the new top. The selection is restored LAST, after the synchronous `ModeChanged`.
- **A session ends with its level**, off `PlayerService.LevelDisposed` rather than
  `EditorService.LevelOpened`: it fires while the old level is going away, so no surface rebuilds against
  a dead template in between, and the dependency points toward a Root service where `EditorService`
  would close a cycle through `EditorPanelsService`. Without it opening another level from inside the
  editor left the breadcrumb naming a template of the previous one.
- **`CanPack` refuses inside a template, on purpose**: a nested pack has to be reasoned against
  `PrefabRules.MaxInheritanceLevel` and `HierarchyMath`'s depth budget first (it was merely unreachable
  until Prefab Mode got a selection). `WouldExceedDepth` measures the deepest subtree from its own
  parent plus the one level the placement adds - the sum `HierarchyMath.WouldExceedDepth` makes for a
  reparenting. A pack also refuses a copy some other placement owns (its owner's next resync would
  write it straight back), and a placement itself: wrapping one template in another adds nesting
  around content that already has an editable template one click away.
- **The flatten confirmation counts OBJECTS, and the whole chain whatever the switch says**: a
  placement standing for two hundred copies and one standing for two read identically otherwise, and
  the sentence is written before the author answers, so a number that moved as they ticked the box
  would read as the cost of ticking it rather than the ceiling. The message is three localization keys,
  not one format string - only the placement count has a singular, and another language's plural
  agreement needs the count in a sentence of its own.

## The Prefab timeline

`PrefabTimelineView` is a data editor over the active template's own `Objects`, with **no live
preview**: it registers no `TimeArrowDrawer` and does no `PlayData` sync (placements elsewhere still
update live through `PrefabMaterializer.Resync`), and Prefab Mode does not know which placement it
was entered through. Frames are template-local (`FrameUtils.ToLocalFrame`), a template's spans being
stored that way, and its range is `Root.Span` rather than any placement's. `Layer` resolves through
`LayerMath` over the active template, so a top-level object's effective layer is its own. Creating
and moving objects uses the Level operations unchanged: `TargetScope` redirects them at
`GameData.ActiveObjectScope`.

## The template's root

`Prefab.Root` is a real object and Prefab Mode is where it is edited. **The template's timeline IS
`Root.Span`** - `Prefab` has no `FrameDuration` of its own, and no `IFrameScope` to declare one; the
span's duration is the authored half, its start is `FrameRules.MinFrame` and its anchors are none,
both pinned by `RulePrefabRootFixed`. The row for it in `PrefabTimelineView` is `PlacementRowId`, on
lane 0 at that span, labelled with the root's own `Name` (falling back to `[root]`). It starts on
frame one like every authored span - the timeline counts from one, and the literal `0` this row was
synthesized from hung its left edge one frame outside the ruler and stopped its right edge one frame
short.

- **It is selectable but not editable AS A CLIP, and that is the whole reason its span is not
  dragged.** It is mapped in `_objectIdToTimelineId`, which is what the highlight and arrow
  navigation read, and deliberately absent from `_bindings`, which is what every mutating gesture
  reads - so drag, edge-resize, slip and blade skip it by construction rather than by four guards.
  Keep that split if either map changes: the start is pinned and the length is typed as a number, so
  there is nothing on this row for a gesture to move.
- **The inspector SWAPS the span block for a Frame Length row.** The start is not the author's and an
  anchor means "this edge follows the parent's", which the root has none of - but "how long is this"
  is exactly what the root answers, so the block is replaced rather than hidden. The row writes the
  same `OpLevelUpdatePrefabResource` the Prefab tab's own Frame Length field does. `Active` and
  `Layer` are read-only at their pinned values instead.
- **A PLACEMENT HAS NO LENGTH OF ITS OWN.** `PrefabRootUtils.ApplyRoot` copies `Root.Span`'s duration
  onto every placement on every materialize and every load, keeping the placement's own start - so
  re-lengthening a template re-lengthens every placement of it, with no per-placement edit. There is
  no override for it either (`ModificationFields.Span` is not in `IsPrefabRootField`), and
  `OpLevelObjectSpan` refuses that half of the edit outright: the level timeline's resize gesture
  declines to build the operation at all, the inspector greys Duration and End
  (`FrameSpanView.SetLengthEditable`), and a shortcut or the command palette hits the operation's own
  refusal. Moving a placement still works - only the length is refused.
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
  exactly one is selected - "parent this under what I am pointing at" has no answer for a selection
  of five, so those fall back to the template's top level. It asks `SelectionService` like everything
  else; it used to ask the Prefab timeline's own highlight, because the service was a no-op inside a
  template and answered "nothing selected" for every add.
- **Content created inside a template spans the root, anchored at both ends**, and lands on the
  first lane ABOVE it. Neither was true before: the span came from the playhead, so a create dropped
  the object in the middle of the template and both edges had to be dragged out by hand; and the
  layer search swept `Objects`, where the root is not, so the first object went onto lane zero - the
  root's own row. `CreateObjectOperation.ResolveNewSpan` resolves an unset parent to
  `ObjectId.PrefabRoot` before asking for a span, and `LayerMath` counts the root's lane like any
  other. Outside a template nothing changed: a root object in a level has no parent edge to follow
  and keeps `SecondsExists` from the playhead.
- **The prefab tint means INHERITED, and a nested placement loses it once overridden.** All three
  timelines ask `PrefabTintRules` now - `CollectPrefabSourced` for the clip tint (every placement
  plus everything it materialized, which inside a template is an ordinary entry in that template's
  `Objects`, so prefab-in-prefab needs no special case) and `IsTrackInherited` for the Local
  timeline's per-track one. That second rule is what changed: a placement's own seven tracks are
  written from `Prefab.Root` on every resync, so they are the template's until the author drags or
  keyframes it - and the view used to answer "it is a placement, therefore inherited" and go on
  tinting one the author had already taken over.
- **The root BOUNDS its children**, which is the one place "a root object is not bounded by its
  scope's timeline" does not apply: inside a template every other object hangs off the root, so it
  has a parent OBJECT like any other and `FrameSpanFitMath` clips and anchor-resolves against
  `Root.Span`. That resolution goes through `ObjectScopeExtensions.TryGetObject` rather than through
  `Objects` - the root is a field, so a plain dictionary probe read "no parent" and left a top-level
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
- **A placement and its materialized children cannot be packed** (`PrefabPackService.CanPack`) -
  wrapping a template in another template is never what "make a prefab of this" meant. Every surface
  that offers packing offers **Open in Prefab** in its place for exactly those objects, through
  `PrefabModeService.TryResolveOpenTarget` / `TryResolveSelectedOpenTarget`: the hierarchy row menu,
  the viewport menu and the command palette (`EditorCommandIds.OpenPrefab`). The two conditions are
  complementary, so no surface ever shows both. **It opens AND highlights** - `OpenAndHighlight`
  resolves the template-inner object the pointed-at one stands for (the root for a placement, the
  `ObjectIds` key for a materialized child) and requests it through the `RequestSelection` bridge,
  because a session that opened on whatever was highlighted last would make the author find their
  object again in a scope they have never seen.
- **A pack rebases layers onto the root the way it rebases spans onto its timeline.** The lowest
  packed root lands on `FirstContentLayer` (one above the root's own zero: on zero it would read as being the
  root), floored at `ValueRules.MinLayer` for a selection already sitting there, and the offset goes to the placement, so the
  template describes its content relative to itself and the effective draw order is preserved as the
  sum. A child is not rebased - its `Layer` is already a distance from its own parent.
- "Select Parent" on a top-level template object highlights the root, through
  `PrefabModeService.RequestSelection` (the DI-cycle bridge beside `RequestClearSelection`).
- **The root FOLDS like any other parent**, and folding it hides the whole template's content from
  the Prefab timeline. Everything in a template hangs off it, so it is an ordinary parent to the
  fold rule (`Services.GameEditor`'s `TimelineCollapseRules`) - and it is the one row whose object
  is a FIELD rather than an entry in `Objects`, which is why it is addressed through `TryResolveFoldId`
  and why parents resolve through `ObjectScopeExtensions.TryGetObject`. An UNSET `ParentObjectId` is
  deliberately NOT resolved to the root there, matching what `FrameSpanFitMath` does with one.
  `Docs/Editor/TIMELINES.md`, "Folding a subtree out of the timeline", carries the rest.

`Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record, and the thing to read before touching a
placement's transform: every template-owned field of a placement is rewritten from the root on every
resync, so an edit to one must record a `Modification` or be undone by the next resync.

## `PrefabFlattenService`

**the only place a placement is flattened from**, and the reason is that
  three surfaces offer it: the inspector's "Flatten Prefab" button, the hierarchy row's context menu
  and the command palette's `cmd_editor_flatten-prefab`. Each asks the same three questions - is this
  a placement the author may flatten, how many objects lose the link, did they confirm - and three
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
  survives, and the SDK's `Docs/PREFAB_PLACEMENT.md` (Flatten) carries the rest.
  **The confirmation is not because flattening is destructive** - it deletes nothing, keeps the
  template and is one undo step - **but because it is invisible**: the level looks pixel-identical
  afterwards, so an accidental press is discovered much later, when a template edit stops reaching a
  placement that no longer exists. It goes through the app-wide `DangerousActionView`, which must
  never be `AddChild`ed (`Docs/Editor/EDITOR_VIEWS.md`, "Adoption of unmanaged views"). A multi-selection is ONE confirmation and
  one `ExecuteForEach` group, which is why the inspector button does not use `ExecuteForAll` like
  every other button on that view.
  **The question itself is localized** (`editor_prefab-flatten_confirm-one` / `-many` / `-body`) -
  three keys rather than one format string, because the two halves answer different questions (how
  many placements the author pointed at, and how many objects that costs) and only the first has a
  singular form worth writing out. `DangerousActionView` takes a finished sentence, so the caller is
  what has to resolve them.

## `PrefabPackService`

**the only place a selection becomes a template**, and the mirror image of the service above - the
  surfaces that offer it are the hierarchy row's "Create Prefab From This" (the inspector has no such
  button: it would be the one row there that is not a property of the object), the viewport menu's selection block, and the command palette's `cmd_editor_pack-prefab`,
  bound to Ctrl+G. `CanPack` refuses an object some other placement owns, exactly as `CanFlatten`
  does and for the same reason: the owner's next resync writes it straight back, so packing it
  would leave the level holding both it and the pack.
  **It refuses a selection that would nest too deep BEFORE anything is written**: the placement adds
  one level above every root it swallows, and past `LevelRules.MaxObjectDepth` the materializer
  refuses to materialize at all - by which point the originals are already gone, so the author would
  watch the selection vanish into an empty placement.
  **There is no confirmation**, which is the one place the two services differ in shape. A flatten
  needs one because it is invisible; a pack announces itself in the hierarchy, the inspector and the
  timeline, and is one undo step either way.
  The template is named after the packed object when there is exactly one, and `Prefab` otherwise -
  never through a modal, since renaming already lives in Level Settings' Prefabs tab, which also
  carries a "From Selection" button beside its own Create. **A selection of exactly one plain
  `RectObject` is the shaped case**: that node becomes the template's ROOT, keeping its own name and
  its own keys, so the name above is the fallback rather than the rule. The new placement is selected as part of
  the same undo step (`ExecuteAndSelect`), because the objects the author had selected no longer
  exist.

## Adding, placing and packing: three gestures

Stated in short in `Assets/Code/Services/GameEditor/CLAUDE.md`; the full rules are here.

- **Placing a prefab and adding one are two different gestures, and both exist.** `Add Prefab`
  (toolbar `+`, the timeline's own add menu, `cmd_editor_add-prefab`) creates an EMPTY placement and
  leaves the template to the Inspector. `Place Prefab…` (`cmd_editor_place-prefab`, and the viewport
  context menu's own row, which REPLACED `Create Prefab Here`) asks for the template first and
  creates the placement already pointing at it - which is what a device-library prefab needs, since
  its template is not in the level until the pick imports it. Picking **None** in that picker
  produces exactly what Add Prefab produces, which is why replacing the viewport row lost nothing.
  It is ONE undo step covering up to three writes (the resource, the placement, the materialized
  subtree), and that is only possible because the seed lives on `OpLevelCreatePrefabObject` itself:
  a placement's `ObjectId` is minted inside its own `Redo`, so `OpLevelObjectPrefabId` cannot be
  `Init`ed for it beforehand and no `GroupBuilder` can compose the two.
- **Packing a selection into a template is the third gesture, and `Flatten Prefab`'s inverse.**
  `Create Prefab From Selection` (`cmd_editor_pack-prefab`, Ctrl+G, the hierarchy row menu and the
  viewport menu's selection block) moves the selected objects into a new `Prefab` resource and leaves
  one placement standing where they were, in one undo step - the level looks and plays identically
  afterwards. **The inspector's own button is GONE**: it sat between the object's name and its span
  and was the one row there that is not a property of the object. `PrefabPackService` is the only
  thing that answers what may be packed, on every surface, and unlike its flatten counterpart it asks
  for no confirmation: a pack says what it did, a flatten does not.
- **The placement carries no name and no transform of its own**: a template owns its root
  (`Prefab.Root`), the placement IS that root's materialization, and `PrefabRootUtils.ApplyRoot`
  writes the template-owned half onto it at materialize time. **Packing a single plain `RectObject`
  makes that node the template's ROOT** - under its own name and with its own keys, rather than one
  level inside an empty placement, which was the known rough edge. Two roots or any other object
  type gets a fresh root beside it instead. `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record. Why
  it is one operation (`OpLevelObjectPrefabPack`) rather than a `GroupBuilder` over the three that
  already exist is in `Docs/Architecture/LEVEL_OPERATIONS.md`, "Packing a selection".

## `PrefabMaterializer` (Core)

The edit-time engine behind placements: it writes real, permanent, positively-id'd copies of a template's
objects into the hosting scope (a level, or another template when the placement is nested), minting ids
from that scope's own `IObjectIdCounter`. Called only from `GameEditor` operations, never from
`LevelStateBuilder`. A materialized child is an ordinary object to selection, hierarchy, timeline and
`LevelState`. Since the copies stopped reaching the file, `PrefabVirtualizationUtils` (SDK) rebuilds them
on every read: the materializer MINTS outer ids because that is when they are born; the expander only
reads them from `placement.ObjectIds` and refuses rather than inventing one.

- **Three refusals, each "materialize nothing"** (visibly wrong and easy to act on, not subtly wrong):
  - `RefuseTooDeep` - a template's internal depth stacks on the placement's, and past
    `LevelRules.MaxObjectDepth` the runtime composes an object against a mid-chain ancestor: drawn in the
    wrong place with nothing thrown. Reparenting is the other edit that deepens a chain.
  - `RefuseCycle` - the backstop under `OpLevelObjectPrefabId`'s edge check. A paste, a duplicate and a
    library import carry a placement into a template without assigning it, so the edge check never sees
    them; materializing one inside a template that transitively contains it would be an infinite subtree.
    A level-hosted placement can never be in a cycle (`WouldCreateCycle`'s null host).
  - `RefuseNoIds` - the whole placement is reserved from the host counter (`ObjectIdBudget`) before the
    first copy is written, so a half-minted subtree cannot happen.
- **Resync** is a pure function of the template's current content, so an operation's own Undo reverts
  every placement for free. Too deep after an edit tears the copies down (leaving them would render a
  subtree the runtime cannot compose); out of ids leaves the placement STALE (still plays, nothing
  structurally wrong). A resync mints only for inner objects the placement has never seen, so the id
  count is known up front.
- A Modification keyed to a removed inner object is deleted too, or it stays dead weight in
  `placement.Modifications`. Removing a stale outer id tolerates a missing `LevelState` entry (load order,
  an earlier partial failure).
- **Genuine placements only.** A scope can hold `PrefabObject` entries that are materialized CHILDREN of
  another placement (a nested placement flattens into the outer copy); their `ObjectIds` point into the
  INNER template's scope and must never be resynced as independent. Test: the id appears as a VALUE in
  another placement's `ObjectIds` in the same scope. The owner scan is linear and hot (`ModificationRecorder`
  per edit, the inspector per object, field and lane); operations use it because they mutate while they
  run, read-only UI passes use a `PlacementOwnerIndex` (`LevelEditor.GetPlacementOwners`).
- **Frames.** A template's spans are LOCAL to its timeline; materialization resolves them against the
  placement's span start with `ToGlobalFrame` (start + local - `MinFrame`), NOT `Shifted`: adding them
  outright counts the origin twice and puts every copy one frame late. Only the start moves. The
  placement offset is subtracted here and the placement's own instance origin moved by the same number
  in `LevelStateBuilder` - one statement in two places (`PREFAB_VIRTUALIZATION_HISTORY.md`).
- **Parenting.** An inner object with unset parent OR `ObjectId.PrefabRoot` parents to the placement
  (`PrefabRoot` is a reference to `Prefab.Root`, which the placement materializes AS). An explicit inner
  parent is remapped through the placement's `ObjectIds`; a dangling one stays unremapped, an authoring
  error for the rules to flag, not fixed up here.
- `ApplyModifications` runs LAST, so a direct edit on a materialized child (a Modification recorded by
  `EditObjectOperation.RecordModification`) keeps winning over the next full-replace resync.
- Cycle detection walks to the FORMAT's bound, not `ResourceSettings.PrefabsMaxInheritanceLevel`: that
  setting lets a device nest less deeply when materializing, but a cycle is a property of the file and a
  lower device bound would stop seeing cycles every other consumer still has.

### Where it is called, and what it writes

Split out of `Assets/Code/Core/Services/CLAUDE.md`, which keeps the summary and links here.

- **The copies go into the hosting scope's own `Objects` dictionary** - a level's `GameLevel`, or
  another `Prefab`'s own template if the placement is nested. A materialized child is therefore an
  entirely ordinary object to every other system (`LevelStateBuilder` never calls this service).
- **The load-time step is not this class**: `BH.SDK.Utils.PrefabVirtualizationUtils` drops the copies
  before a write and rebuilds them after a read (`FileLoaderService.SerializePayload` /
  `LevelLoaderService`). The division that matters - **this class MINTS outer ids, the expander only
  reads them back out of `placement.ObjectIds` and refuses rather than inventing one**; ids are born at
  edit time, which is what makes the table in the file authoritative.
  `Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md` is the record.
- `MaterializePlacement`/`DestroyPlacement` are called by `GameEditor`'s `OpLevelObjectPrefabId` when a
  placement's `PrefabId` changes; `Resync` is called after any edit lands inside a prefab template (see
  `Services.GameEditor`'s `EditorExtensions` hook) and recursively propagates the change to every
  placement of that template anywhere in the level, including nested inside other prefab templates,
  up to `ResourceSettings.PrefabsMaxInheritanceLevel`.
- `TryFindOwningPlacement(IObjectScope, ObjectId, out PrefabObject)` is the reverse lookup (a linear
  scan; the overload taking a `Utils/PlacementOwnerIndex` answers from a one-pass index instead, for
  read-only UI passes only) - given a materialized child's outer id, find which placement owns it.
  Used by the in-game editor's "jump to owning placement" inspector action and, more importantly, by
  `GameEditor`'s `ModificationRecorder` to decide whether a direct edit on some object should become a
  per-instance override.
- **`PrefabRootUtils.ApplyRoot` runs FIRST, outside the loop, onto the placement itself.** A template
  owns its root (`Prefab.Root`) and the placement IS that root's materialization, so the template-owned
  half - `Name`, the seven positional tracks and the span's LENGTH (see "The template's root") - is
  written onto the placement on every materialize and every resync, while the span's start and
  anchors, `Active` and `Layer` stay the placement's own. It is outside the loop because the root is a
  FIELD and never an entry in `Objects`: one in that dictionary would be minted as an ordinary object
  UNDER the placement, costing a transform and a level of depth per placement. **No frame offset is
  applied to it** - the root has no span anybody reads and the placement's own span is the anchor being
  added, so shifting it would count the origin twice. The consequence for the editor is the one to
  remember: every template-owned field of a placement is rewritten on every resync, so a dragged
  placement keeps its position only through a `Modification` keyed to `ObjectId.PrefabRoot`
  (`GameEditor`'s `ModificationRecorder`). `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record.
- **`ApplyModifications` (private, but the reason per-instance overrides survive at all)** re-applies
  every `placement.Modifications` entry (`outerObj.Apply(modification)`) on top of the freshly-copied
  template objects at the end of *both* `MaterializePlacement` and each `Resync`ed placement - the
  pipeline is always "discard the copy, re-copy from template, re-apply overrides", never an in-place
  patch. **Any new code path that rebuilds a placement's materialized subtree must end the same way or
  every override on that placement silently disappears.** Entries whose template-inner id or outer id
  no longer resolves are skipped, and `Resync` additionally garbage-collects `Modifications` keyed on a
  template object that no longer exists - otherwise deleting an object from a template would strand an
  unreachable, never-cleaned-up override.
- **Materialization is depth-checked** (`RefuseTooDeep` → `Utils/HierarchyMath.WouldExceedDepth`): a
  template's own internal nesting stacks onto the placement's depth, and nested templates stack again,
  so this is one of the two edits that can push a chain past `LevelRules.MaxObjectDepth`. A refused
  `MaterializePlacement` materializes **nothing**; a refused `ResyncPlacement` additionally
  **destroys** the copies it already had, since keeping them would keep rendering the shape being
  refused.
- **`WouldCreateCycle(hostPrefabId, candidatePrefabId, level)`** is checked once per edge as it is added
  (`OpLevelObjectPrefabId`), not by re-validating the whole graph - the existing graph is assumed
  already acyclic. A level-hosted placement (`hostPrefabId == null`) can never create a prefab cycle.

## `PrefabPackUtils` (Core)

Split out of `Assets/Code/Core/Utils/CLAUDE.md`, which keeps the summary and links here.

The inverse of `BH.SDK.Utils.PrefabFlattenUtils`, and the `Core` half of `PrefabPackService`: `Collect`
+ `Pack` turn a selection into the `Prefab` template a placement will materialize back. Every rule in it
is the mirror of one in `PrefabMaterializer`:

- spans are made local to the template's own timeline and the offset is reported back (the
  materializer adds it again);
- roots parent to `ObjectId.PrefabRoot` (`RemapParents` resolves that to the placement);
- EVERY span moves (a span is absolute - only a keyframe's `Frame` is local);
- authored layers stay as they are, because the placement is created on the layer `Pack` reports back.

**A template owns its ROOT** (`Prefab.Root`), so `Pack` fills that too: a selection whose single root is
a plain `RectObject` makes that node the root - its name and its seven positional tracks move onto
`Prefab.Root`, its layer and its span onto the placement, and its children parent to
`ObjectId.PrefabRoot`. Anything else gets a fresh root beside it, and an ordinary root's ANCHORS are
cleared while a promoted node's children keep theirs (the promotion changes which object a child hangs
off from the node to itself, i.e. not at all). `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record.

**It keeps a placement's materialized copies where a copy drops them** (`ObjectSubtreeUtils.Collect`'s
`includeMaterialized` flag) - a template stores its nested placements already materialized - and remaps
their `ObjectIds` values while leaving the keys, which name the nested template's own inner ids, alone.
Free of `Level`/`LevelState`/Unity like its neighbour (`Tests/PrefabPackUtilsTests`); writing the
template into `Level.Resources` and creating the placement are `GameEditor`'s
`OpLevelObjectPrefabPack`' job.
