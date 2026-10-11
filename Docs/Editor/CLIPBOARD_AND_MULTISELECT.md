# Clipboard and multi-select

**What an author sees is public: `DocsPublic/en/docs/2_editor/5_workflow/2_reuse.md` and `docs/2_editor/7_reference/4_hierarchy-and-clipboard.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

Copy/paste of level content, and the mode where one gesture edits many objects.

## `ClipboardService`

Ctrl+C/Ctrl+V/Ctrl+D plus the toolbar's own Copy/Paste buttons.
  **A PASTE is routed by the ACTIVE TIMELINE, a COPY by the SELECTION**, and the asymmetry is the
  design rather than an oversight: a paste has to land *somewhere* and the only honest answer is the
  timeline the author is looking at, while a copy has a source, so it takes a Delete-style
  most-specific answer (`EditorInputRoles.ResolveCopyDomain` - the active tab wins whenever it has
  something of its own, and the chain answers only when it does not; inside Prefab Mode the object
  selection fills `PrefabObjects` rather than `Objects`, since the selection is scope-relative and a
  template's objects paste back into a template). Reading the tab for BOTH is what made
  `Ctrl+C` on an object selected while the Local tab was open copy nothing at all. `Ctrl+D` resolves
  the same way, since its source is the selection too.
  Five tabs, five independent buffers - copied clips can never be pasted over keyframes, because a
  paste never leaves its own domain (the paste routing itself is
  `EditorInputRoles.ResolveClipboardDomain`; `Utils/ClipboardDomainPolicy` keeps everything about
  what a buffer HOLDS, and is extracted for the same reason the table is: `KeybindingsService`
  resolves its `InputAction`s at field-init, so the service itself is out of reach in EditMode). All five buffers live in ONE
  `BH.SDK.Models.Clipboard.ClipboardData`, which is also exactly what the modal serializes.
  Four things worth knowing before touching it:
  - **Buffers are session state, cleared on `PlayerService.LevelInitialized`** - every id, resource
    reference and frame number in them is answered by the level that was open when they were filled.
  - **`Ctrl+D` writes to no buffer**: it is a copy and a paste of the same snapshot, and clobbering
    what the author copied earlier is the surprise every other editor avoids by keeping the two apart.
  - **A DUPLICATE keeps the parent, a PASTE does not**, and that is the one place the two snapshots
    differ (`CollectSelectedObjects(keepParents:)` → `Core`'s
    `ObjectSubtreeUtils.CollectKeepingParents`). A paste has to survive landing anywhere - another
    scope, a template, an imported clipboard whose ids belong to a level that is not even open - so
    its roots go in parentless and land at the top level. A duplicate is the same object beside
    itself: torn out to the top level the copy reads a different transform, a different effective
    layer and a different lifetime than the original, which is not what "duplicate" says. A kept id
    that does not resolve in the destination scope falls back to parentless, so nothing about a paste
    changed - except for one thing a paste now keeps, below. Two consequences worth knowing: the free-layer hunt runs on the EFFECTIVE layer per root
    (`LayerMath.FindFreeLayerOffset` takes the sums already resolved, which is the only form it has
    now), and "root of this paste" is now "its parent
    is not also in this paste" rather than "it has no parent" - the old test selected nothing at all
    for a duplicate.
  - **A RESERVED parent survives a PASTE too**, and it is the only reference one keeps.
    `Camera` and `LocalPlayer` are fixed addresses of runtime objects every level has rather
    than ids a scope minted, so the reason a paste drops an ordinary parent - it may land in a
    scope where that id means something else, or nothing - does not apply to them. Copying an
    object parented to the camera and pasting it used to hand back one at the top level, which
    reads a different transform and a different effective layer than the thing it was copied
    from. `PrefabRoot` is NOT kept: it means "the template I am inside", which a copy leaving
    that template is not, and `RuleParentObjectIdValid` rejects it at level scope outright -
    `ObjectSubtreeUtils.ResolveRootParent` checks every reserved id against the destination now.
  - **The free-layer hunt is scoped to the frames the copies land on**, like every other one
    (`LayerMath`, "a layer is only taken where something is on it" - `Docs/Architecture/OBJECT_HIERARCHY.md`), and EACH ROOT answers for its
    own span rather than for one window covering the whole selection - two objects copied from
    opposite ends of a level used to make everything between them count as occupied. A paste onto an
    empty stretch of timeline collides with nothing and keeps the layers it was authored with.
  - **A lane hidden by a FOLD counts as free to a paste**, exactly as it does to a create.
    `ClipboardService` collects what the fold took away (`TimelineCollapseRules.CollectHidden`, off
    `ExpansionService.Timeline`, so Prefab Mode answers about the template) and hands it to
    `OpLevelPasteObjects`, which passes it down into the hunt. Without it a folded prefab of thirty
    objects is thirty occupied lanes the author cannot see and the copy climbed over all of them.
    Overlapping hidden content is the trade the fold already makes - it removes rows, it never moves
    one. Ctrl+D is the same path. A SPLIT is the exception and passes nothing, because it runs no
    hunt at all: the second half keeps the layer of the object it was cut from.
  - **A copy's name is renumbered, not carried over.** A trailing `_<digits>` is the object's own id
    (`CreateObjectOperation` writes `Shape_12`, an unnamed audio track lists as `Track_3`), so
    `Core`'s `NameIdSuffix.Rewrite` puts the NEW id there - otherwise two objects both claim to be
    Shape_12. It never invents a suffix for a name that has none, and never touches one that is not
    purely digits (`Wave_2b` survives). Objects and audio tracks both, and the split gets it too,
    since its second half is a new object as well.
  - **A keyframe's `Frame` is local to its owner's span**, so a keyframe paste converts the playhead
    per owner; whole objects and audio tracks take one shared offset instead, which is what keeps
    their authored spacing. Layers move the same way (`Core`'s `LayerMath.FindFreeLayerOffset`).
  - **There is no "paste every buffer at once", deliberately.** An import used to apply itself as
    well, which wrote into the level at whatever moment a button in a settings-shaped modal was
    pressed - and inside Prefab Mode half the sections could not legally land anyway, since one
    group pins one `IObjectScope` (`EditorExtensions.PinScope`). `ReplaceAll` fills the buffers and
    stops; a paste always goes through the active timeline. Don't reintroduce a `PasteAll`.
  - A keyframe whose owner is gone, or whose target frame is out of range or already taken, is
    skipped and counted, with **one** message at the end - `RuleCollectionUnique(Frame)` is why the
    taken-frame case cannot just overwrite. The out-of-range refusal is THIS SURFACE's rule, not the
    format's: `RuleLevelFrame` bounds a frame on the left only (a level's end moves, so content past it
    is legal), but keys scattered beyond the timeline the author is looking at would be a paste they
    cannot see - landing them is the editor's decision, validating them is not.
  - **A copied keyframe travels inside a STRIPPED COPY of its owner**, because the format names a track
    only by which property of which object the list hangs off; the carrier keeps the owner's id so a
    paste knows where to put the keys back. Several owners each align their earliest key onto the
    playhead rather than keeping the offsets between owners (the usual case is one owner).
  - **A paste's roots take the fallback parent `Null`, never the current selection** (the same call a
    generator run makes): a copy silently inheriting a transform, layer and lifetime from an unrelated
    object reads as the paste producing the wrong thing. A duplicate's roots carry their own parent.
  - The set of fold-hidden lane owners is rebuilt per paste rather than borrowed from
    `LevelTimelineView`: a paste is reachable from a shortcut with the timeline tab never drawn.
  - **Every outcome goes through one `Report`**, which emits a `ClipboardReport` (`Models/`) on
    `Reported` and additionally writes to `UserLogger` **only for problems** - an ordinary Ctrl+C
    succeeding is not console-worthy, but it is exactly what the modal exists to show. Within one
    operation a problem outranks the summary that follows it (`BeginOperation`/`ReportOutcome`): a
    paste that placed most of its keyframes and skipped three is a partial success, and "Pasted into
    Local." arriving last would bury the only half the author can act on.

## `MultiSelectModeService`

the multi-selection mode. **Ctrl is the only modifier**, everywhere:
  entered by Ctrl-clicking, or by pressing the one selection control with nothing selected
  (`SelectionSummaryService`, reachable from the toolbar and from every context menu), and
  every click policy asks its `AdditiveClick` rather than reading an `InputAction` itself (see
  `EditorInputRoles.ResolveSelectionClick`). Shift is
  deliberately not a second way in - UI Toolkit's `TreeView` already owns shift-click as RANGE
  select, and a modifier meaning "toggle this one" in five places and "take everything between" in
  a sixth is worse than one that means the same thing everywhere. The timelines used to read
  `ShiftAction` directly for this and no longer hold a `KeybindingsService` field at all.
  **Entering is part of every entry point, not just the touch one**: a modifier-click that only made
  itself additive without entering the mode built a multi-selection the toolbar never learned about,
  which was the one way the status button could disagree with what was actually selected.
  **`IsActive` and `IsMultiSelectNow` are different questions and must not be conflated.** `IsActive`
  is the mode itself; `IsMultiSelectNow` is whether it applies to the click happening *right now*,
  which under `GameEditorSettings.Selection.MultiRequiresHold` (default **on**) additionally needs Ctrl
  held at that instant. Releasing Ctrl turns the second false **without leaving the mode or clearing
  anything** - what was picked stays picked, only the next plain click replaces it; turning the
  setting OFF makes the mode apply on its own, so an ordinary click adds instead of replacing.
  **That setting lives in `UserSettings` (SDK's `GameEditorSettings`), not on the `EditorSettings`
  asset**, and is read live off `GameData` per query - it is a preference of the person editing, and
  it moved specifically so the author can find it (Settings > Game Editor) and change it without a
  rebuild. Don't reintroduce a `SerializeField` copy. A mode entered
  from the menu is `sticky` and ignores that option outright: a finger has no key to hold, so gating
  it there would leave touch entering a mode that never applies.
  **A hold no longer enters the mode by itself** - it opens the context menu (see that section
  below), whose one selection control starts the mode when nothing is selected. **Timeline items lost
  their hold entirely**: a finger resting on a clip is the beginning of a drag, and the hold fought
  it. What is left is the hierarchy's own (`Services.Shared`'s `Elements/LongPressGesture`, one per recycled row - a row is
  not draggable), and it carries the rule that makes a hold work on touch at all, in that helper's
  own header: **PointerLeave is never a cancel**, since an ancestor taking pointer capture makes a
  perfectly still finger produce one, which silently killed every hold.
  **It deliberately depends on nothing that can reach a selection service**: the chain runs
  `MultiSelectModeService` → `EditorInputCameraView` → `SelectionService` → `PrefabModeService`, so
  taking one here would close a VContainer cycle. The rule that needs selection state - leave the
  mode when nothing is selected - is wired from `EditorView`, which already holds every piece
  involved. **There was a second rule, "leave it when Prefab Mode opens", and it is gone**: the mode
  was pointless inside a template while nothing there could be multi-selected, and re-adding it now
  would kill the feature on entry. The first rule covers the transition by itself, since
  `PrefabModeService` clears the selection on every push and pop.

## `SelectionService`: traps that are not visible in the call sites

`SelectionService` is the single source of truth for "which objects are selected"
(`NativeHashSet<ObjectId>`), driven by raw-world-space clicks (`Process`, cycling through overlapping
hits via `SelectionData`) or programmatically (`Select`/`Deselect`/`SelectAll`).

- **The picker itself is `GamePlayer`'s `OverlapDetectionProvider.PickAll`** - a shape answers with its
  own drawn shape OR its collider, an effect with the box its particles occupy, everything else (and a
  shape carrying neither) answers with its rect, skipping inactive objects, and handing back the stack
  already sorted front to back. `Process` fills the effect-bounds map itself
  (`LevelPlayer.Effects.CollectBounds`, one `TempJob` map per click, thrown away after) - bounds are a
  property of the simulation, so one kept between clicks would answer for where the particles WERE.
- **A bare rect and a prefab placement have no rect to answer with at all** and are selected from the
  hierarchy or a timeline. `PickInvisibleAABB` does not change that: picking was whole-rect for
  everything until the shape library made a rect mostly padding, and the author can ask for that back
  with `GameEditorSettings.Selection.PickInvisibleAABB` (off by default), which
  `SelectionService.Process` reads per click.
- **`SelectionData` owns only the WALK through that stack**: a second click at the same point steps
  one deeper, and it steps only when the point AND the set of objects under it are both unchanged - a
  click elsewhere, or a stack that moved on under a still cursor, starts from the front again, and the
  index is bounded by the CURRENT result count rather than the one it was built against. Covered by
  `Tests/SelectionDataTests`.
- **Three event channels, and picking the wrong one is a real bug.** `OnAdd`/`OnRemove` (UniRx
  `Subject`s) fire per id on a real addition/removal. `OnChanged` fires ONCE per real mutation of the
  set - once for the whole of `SelectAll`/`DeselectAll` - and is what every multi-bind inspector
  rebuilds off. `OnReaffirm` is the VISUAL replay `ReaffirmSelection()` emits for the existing
  selection after every edit, without changing it - needed because some listeners drive visuals off
  literal UI Toolkit panel focus, which unrelated UI interactions can silently steal. Only the three
  highlight listeners hear it (`LevelTimelineView`, `PrefabTimelineView`, `FrameHierarchyView`);
  **nothing that binds data may**, since it fires once per selected object on every edit - when it was
  `OnAdd`, the Local timeline rebound K times per edit. `KeySelectionService`/`AudioSelectionService`
  carry the `OnAdd`/`OnRemove`/`OnChanged` trio.

- **The set holds ids of `GameData.ActiveObjectScope`, not of the level.** An `ObjectId` is unique
  only within its scope, so a template's inner id can equal an unrelated `Level.Game` id.
  `PrefabModeService` clears the set on EVERY transition, and every consumer that resolves a selected
  id against level-only data (`LevelState`, `LevelFrameState`) ignores the selection while
  `ActivePrefabId` is set; a consumer that resolves through `ActiveObjectScope` needs no such branch
  and must not grow one. The one guard left in the service itself is `Process`: a world click resolves
  to LEVEL ids through `PickAll` against `LevelFrameState`, and a template has no standalone
  materialization in the viewport to pick from.
- **`ObjectId.PrefabRoot` is not `IsValid()` and is still a selectable object** - a reserved address
  rather than an id the level can mint (as `LocalTimelineView.IsObjectBound`). A plain `IsValid()`
  guard dropped every attempt to select it: the Prefab timeline's root row, the inspector's "select
  the root" button and arrow navigation all called `Select` and nothing happened.
- **Select All never takes the root and filters the level's frame.** Inside Prefab Mode it reads the
  scope's own dictionary and skips `PrefabRoot` (selectable by click, but not a clip - a Select All
  that handed Delete the root of the thing being edited is a trap). At level scope a frame holds more
  than authored objects: the camera, the local player, every particle an effect spawned and every dash
  of the selection border itself have ids of their own, and taking them all selected ids nothing else
  can name - the border then drew a border around each, its own dashes included, until a lookup came
  back `-1` and threw.
- **`DeselectAll` clears the set BEFORE firing `OnRemove`**, so a listener that checks `SelectedCount`
  inside its handler (`InspectorView.OnRemove`'s "show the placeholder once nothing is left") already
  sees 0.
- **A single click on a different, unselected object REPLACES the selection**, like
  `LevelTimelineView`'s click: adding it left a bound `Inspector*View` without `OnRemove` for the old
  object, so its `Bind()` no-op'd and showed stale data. Bounds for effects are asked at each click and
  thrown away - they belong to the simulation and move under a paused playhead.
- **Any Inspector edit moves real UI Toolkit focus off the timeline clip**, and some listeners draw
  "selected" from that focus (`TimelineItemsDrawer.SetItemSelected`); `ReaffirmSelection` replays the
  selection after every operation on `OnReaffirm`, which only those visual listeners hear. It used to
  re-emit `OnAdd`, and the Local timeline rebound once per selected object per edit and
  `KeySelectionService` dropped the event/audio key selection.
