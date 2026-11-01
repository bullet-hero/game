# Object hierarchy math: layers, activity, depth and subtree copies

Split out of `Assets/Code/Core/Utils/AGENTS.md`, which keeps the summary and links here.

`Core`'s edit-time answers about the parent chain: `LayerMath`, `ActiveMath`, `HierarchyMath`,
`ObjectSubtreeUtils` and `NameIdSuffix`. The editor-side view of copy, paste and duplicate is
`Docs/Editor/CLIPBOARD_AND_MULTISELECT.md`; the prefab twins (`PrefabMaterializer`, `PrefabPackUtils`)
are `Docs/Editor/PREFAB_MODE.md`. Every walk here is bounded, since author data can be cyclic.

## Effective layer: `LayerMath.GetGlobalLayer`

- **`LayerMath.GetGlobalLayer(objectId|obj, IObjectScope)`** is the edit-time counterpart of what
  `RectTransform2D.Apply` already does at runtime (`layer += parent.layer`): `Layer` is local to an
  object's immediate parent *everywhere*, so anything that needs a real draw order must sum the
  parent chain rather than read `obj.Layer`.
- Both overloads tolerate an unresolvable id (`Null`/`Camera`/`LocalPlayer`/`PrefabRoot`/missing →
  contributes 0), and the `RectObject` overload works for an object not yet inserted into the scope
  (timeline rebuild loops, creation previews).
- It guards against parent cycles by object count and `BHLogger.LogWarning`s instead of hanging - a
  cycle is a graph invariant (`GraphRule.ParentCycle`), and the game's own load path skips validation
  entirely (`LevelLoaderService` defaults `LoadLevel` to `LevelValidation.Skip`).
- A third, **native** overload `(objectId, in NativeHashMap Id2ParentId, in NativeHashMap Layers)` is
  the per-frame twin used by `BuildInstancesJob` to key randomness (`RANDOMNESS.md`) - same result,
  bounded by `LevelRules.MaxObjectDepth` instead of by the object count, and silent rather than
  logging, since it runs inside a job.

## Where a new object goes: `FindFirstFreeLayer` / `FindFreeLayerOffset`

`LayerMath.FindFirstFreeLayer` / `FindFreeLayerOffset` answer "where does a new object go in draw
order". The first lives here rather than in `CreateObjectOperation` (still its thinnest caller)
because a paste needs the same answer without being an operation; the second is its multi-object form
and is deliberately **not** a loop over it - moving N objects one at a time lets each settle into the
nearest hole, which collapses the spacing the author gave them, so one shared offset moves the whole
set exactly like the paste's single frame offset does for time.

- **A layer is only TAKEN where something is on it.** A search that walks every object in the scope
  makes a level whose highest layer is 11 put a new object on 12 even with the playhead parked where
  nothing plays - the number grows forever as the level is authored and an empty stretch of timeline
  can never be started from zero. The span compared is the RESOLVED one, matching what the timeline
  draws, so an object clipped away by its parent occupies no frame and therefore no layer.
- **The two ask in different shapes, and that is the difference between them.** `FindFirstFreeLayer`
  takes ONE window, because a create places one object. `FindFreeLayerOffset` takes one
  `(globalLayer, span)` PER ROOT: the offset is still shared - letting each root settle into the
  nearest hole collapses the spacing the author gave them - but a root is blocked only by what overlaps
  ITS OWN frames. Merging them into one window covering the whole selection made two roots copied from
  opposite ends of a level count everything between them as occupied. Global rather than local layers,
  because a DUPLICATE's roots do not share a parent: it keeps each of them under the one it was copied
  from, and two roots under different parents reach different effective layers from the same local one.
- **Both walk the level's own content and stop there.** One pass builds an effective-layer →
  occupied-spans map (plus the highest occupied layer) and both searches query it; everything above
  that layer is free by construction, so nothing walks to `ValueRules.MaxLayer`. (An offset loop that
  did ran a thousand iterations per root and answered `0` - "overlap in place" - when it ran out.)
  What survives of the ceiling is a CLAMP: a level with no draw order left puts the highest root on
  `MaxLayer` and overlaps, which is a content limit rather than a search failure.
- **A TEMPLATE'S ROOT OCCUPIES A LANE AND IS NOT IN `Objects`** - it is a field (`Prefab.Root`), so the
  sweep, which walks the dictionary by design, would count its lane free; the Prefab timeline draws the
  root on exactly that lane, so every object created inside a template was stacked onto the root's own
  row. It is added by hand, with the same overlap test as everything else.
- **Both take an IGNORE SET, and its callers are the author's own gestures at the timeline** - a create
  and a paste, a duplicate through the same paste. A subtree the author has FOLDED away is not drawn,
  so a lane it occupies reads as empty, and climbing over it dropped a new object thirty lanes below a
  folded prefab in what looks like blank space; the paste climbed over the whole invisible block the
  same way. Overlapping hidden content is legal authored data and is the trade the fold already makes.
  The set is collected view-side (`Services.GameEditor`'s `TimelineCollapseRules.CollectHidden`) and
  travels as ids - `Core` cannot see a `HierarchyExpansion`.
- **A SPLIT still answers about the whole scope** and passes nothing, because it runs no search at
  all: the second half IS the object it was cut from and keeps its layer (`MaterializePreserving`).
  Null is also what a caller with no view of the timeline passes - a generator run, an import, a test.

## Inherited activity: `ActiveMath`

The `Active` counterpart of `LayerMath`: the flag is INHERITED down the hierarchy exactly as layers are
summed, so an object whose own checkbox is ticked can still be wholly absent from the level. Two
questions kept apart on purpose - `IsActiveInHierarchy` is what the level does with the flag,
`IsAncestryActive` is the ancestors alone, which is the one the editor's brief line reports (an object
switched off by hand is already shown by the Active toggle beside it). Bounded by the object count
against cyclic author data, like every walk here.

## Parent depth: `HierarchyMath`

**`HierarchyMath` is a FORWARDING FACADE** - every member calls `BH.SDK.Utils.ObjectDepthUtils`, which
is where the math and its reasoning live. It moved because the load-time prefab expansion has to refuse
the same chains the editor refuses, it is SDK code, and the SDK cannot reference `Core`; this stays as
the name the edit-time callers read and as the place the IL2CPP options belong (the SDK assembly is
`noEngineReferences` and cannot express them). **Nothing here may grow a body of its own** - a new rule
goes into the SDK class.

- It remains `LayerMath`'s depth counterpart and the single owner of the parent-depth budget:
  `GetDepth` (chain length **including the object itself** - so an object parented under X has exactly
  `GetDepth(X)` ancestors), `GetSubtreeHeight`, `GetTemplateDepth`, and the two `WouldExceedDepth`
  overloads used by `GameEditor`'s `OpLevelObjectParent` (reparent), `PrefabMaterializer`
  (materialize/resync) and `PrefabVirtualizationUtils` (expand at load).
- The cap is `LevelRules.MaxObjectDepth` = 15, one below the player's
  `LevelPlayerSettings.MaxChildInherit` (16, the `stackalloc` in `BuildInstancesParentingJob`) - the
  spare level is what the editor's own selection/gizmo overlays occupy, and
  `GamePlayer.Tests/ParentDepthBudgetTests` pins the two constants together.

## Subtree copies: `ObjectSubtreeUtils`

The copy/paste counterpart of `PrefabMaterializer`.

- `Collect` deep-copies a selection plus everything under it (an object whose parent stayed behind
  becomes a root, a placement's materialized children are skipped since the copy re-materializes them).
- `Materialize` writes it into a scope with fresh ids, remapped parents, a frame offset applied to EVERY
  copy and a layer offset applied to the roots alone - a layer is parent-relative and a span is not, and
  folding the two into one root-only branch drops a pasted subtree's children off the timeline.
- **`CollectKeepingParents` is the DUPLICATE's entry point, and the one thing it changes is what a
  root's parent reference means.** A paste has to survive landing anywhere - another scope, a template,
  an imported clipboard whose ids belong to a level that is not open - so `Collect` drops the reference
  and the copy lands at the top level. A duplicate is the same object beside itself: dropping it tears
  the copy out of the hierarchy the author is looking at, and the copy then reads a different
  transform, layer and lifetime than the thing it was copied from.
- `Materialize` is what decides whether a kept id is honoured (`ResolveRootParent`): an ordinary id has
  to still resolve in the HOST scope, and anything else falls back to the `parentId` the caller asked
  for. **A RESERVED parent is checked against the DESTINATION rather than waved through**, mirroring
  `RuleParentObjectIdValid`: `Camera`/`LocalPlayer` are level-runtime objects an object inside a
  template cannot reach, and `PrefabRoot` means "the template I am inside", which is meaningless at
  level scope.
- **A PASTE keeps `Camera`/`LocalPlayer` too**, where it drops every ordinary parent that did not come
  along: they are fixed addresses rather than ids a scope minted, so "does this still resolve where the
  copy is going" has one answer everywhere - and a copy of a camera-parented object landing at the top
  level reads a different transform and a different effective layer than the thing it was copied from.
  `PrefabRoot` is deliberately not kept by `Collect`, only honoured by `Materialize` inside a template.
  That is also why the layer hunt takes global layers (`FindFreeLayerOffset` above).
- **`Materialize` also rewrites the name's id suffix** (`NameIdSuffix`), for every caller: a copy
  carries a new id, and keeping the old number leaves two objects claiming to be the same one. That
  reaches the split as well as the clipboard, which is the intended reading - a split's second half IS
  a new object.
- It is kept separate from `PrefabMaterializer` because that service owns a placement's own identity
  (`ObjectIds`/`Modifications`/resync/cycle checks) and an authored selection has none - but the two
  share the Copy → mint → remap → shift shape, so read `MaterializePlacement`/`RemapParents` alongside
  it if either changes.
- Free of `LevelState` and every Unity type on purpose (`Tests/ObjectSubtreeUtilsTests`); writing the
  result into `LevelState` and re-materializing any copied placement are `GameEditor`'s
  `OpLevelPasteObjects`' job. Its `Collect` takes an `includeMaterialized` flag for the one caller that
  disagrees with a paste - `PrefabPackUtils` (`PREFAB_MODE.md`).
- **`ObjectSubtreeUtils.CollectIds`** is the same walk as `Collect` answering in ids instead of copies,
  and its caller is a DELETE. Deleting a parent and leaving its children behind writes an ORPHAN into
  the file: the runtime declines to draw it (`BuildInstancesJob` clears an orphan's Active), the
  hierarchy has no row to put it under, and the only thing that still reports it is the rules
  analyzer - naming an object the author cannot find. A placement's materialized children are walked THROUGH
  but not returned, since destroying the placement is what removes those.

## The id in a name: `NameIdSuffix`

The one place that knows the digits after a name's LAST underscore are the object's own id rather than
part of what the author called it (`CreateObjectOperation` writes `"<Kind>_<id>"`, and an unnamed audio
track LISTS as `"Track_<id>"`). `Rewrite(name, id)` is used by everything that mints a fresh id for a
copy - `ObjectSubtreeUtils.Materialize` and `OpLevelPasteAudioTrack`. It never ADDS a suffix (a copy of
`intro` stays `intro`) and only touches one that is entirely digits (`Wave_2b`, `Boss_v2_intro` and
`Shape_-1` are all left alone); `Tests/NameIdSuffixTests` is mostly the list of what must not be
rewritten.
