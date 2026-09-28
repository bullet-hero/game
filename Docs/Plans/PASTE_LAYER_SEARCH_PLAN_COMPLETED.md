# Paste layer search: look inside a collapsed subtree, ask per root span, stop where it must

**Status: completed** (2026-09-20). From `Docs/Plans/FIXES_4_PLAN.md`, Hard item 1.

## Goal

A paste lands on the first lane that is free *as the author sees the timeline* - folded content does
not push it, a root only competes with what shares its own frames, and the search stops at the
level's own highest occupied layer instead of scanning to `ValueRules.MaxLayer`.

## Context

The item, verbatim:

> **Paste picks a layer without looking inside a collapsed subtree.** It now accounts for folded
> objects, but only finds the topmost object at the level it looks at and pastes above it - it has to
> search *inside* for a free lane, and preferably check the frames there too. This is an algorithm
> change: it must stay efficient and must not throw the pasted object straight out to layer 100.

Three separate causes produce that one symptom, all on the path
`ClipboardService.PasteObjects` → `OpLevelPasteObjects` → `ObjectSubtreeUtils.Materialize` →
`LayerMath.FindFreeLayerOffset`:

1. **A fold is invisible to the paste.** `FindFreeLayerOffset` calls `CollectUsedGlobalLayers(scope,
   window, used, ignored: null)`. The create path already hands over the timeline's `_hiddenIds`
   (`LevelTimelineView` → `CreateObjectOperation`) so a folded lane reads as free; the paste does
   not, so a folded prefab of thirty objects is thirty occupied lanes the author cannot see, and the
   paste climbs over all of them.
2. **One window for the whole selection.** `ObjectSubtreeUtils.GetRootWindow` merges every root's
   span into a single `FrameSpan`, so a root living at frames 1-10 competes with content at frame
   500 it never shares a frame with. The wider the selection is in time, the more of the level reads
   as occupied.
3. **A linear scan to the ceiling with a silent fallback.** `for (var offset = 0; offset <=
   ValueRules.MaxLayer; offset++)`, and `return 0` on exhaustion - which drops the copy on top of
   what is already there without saying so.

Two decisions were the author's and are settled:

- **A lane hidden by a fold counts as FREE for a paste and a duplicate**, exactly as it already does
  for a create. This reverses the sentence currently in `LayerMath` and `Core/Utils/CLAUDE.md` - *"a
  paste, a duplicate and a split all answer about the whole scope"* - for the paste and the duplicate
  only. **A split keeps answering about the whole scope**: it is not a gesture aimed at a lane, it
  re-inserts the second half where the first one already is (`MaterializePreserving`, no layer hunt
  at all).
- **Only ROOTS are tested for collision**, as today. Children ride the root's offset and may land on
  an occupied lane; widening the test to every copied object is what would push a paste in a dense
  level far up, which is the thing this item exists to stop.

What must not break: a paste keeps the author's spacing (one shared offset for the whole set, never
per-root settling), `Prefab.Root` still occupies a lane although it is a field rather than an
`Objects` entry, the resolved span is still what a layer is measured over, and the split is
untouched.

## The algorithm

One occupancy structure built per call, two searches over it.

**Build** (replaces `CollectUsedGlobalLayers`): one sweep of `scope.Objects`, skipping `ignored`,
resolving each object's span through `FrameSpanFitMath.TryResolve` with the existing per-call cache,
bucketing the resolved span under `LayerMath.GetGlobalLayer(obj, scope)`:

```
effectiveLayer -> List<FrameSpan>      (+ prefab.Root.Span under prefab.Root.Layer)
```

plus one scalar, the highest occupied layer. Same `O(objects x depth)` as the sweep it replaces -
there is no window filter any more, because the window is per root and is not known at build time.

**Query**: `IsFree(layer, span)` - a bucket miss is free, otherwise the existing half-open `Overlaps`
test over that bucket's list. Lists are short (objects sharing one effective layer), so no sorting.

**`FindFreeLayerOffset`**: for each candidate offset every root is tested at `rootGlobalLayer +
offset` against **its own** shifted span. On a collision the offset advances past the run blocking
that root and the whole set is re-tested from the first root. It terminates the moment
`minRootGlobalLayer + offset` is above the highest occupied layer, which is free by construction - so
the bound is the level's own content, never `ValueRules.MaxLayer`, and the "walked to the ceiling,
return 0" arm is gone.

**Clamp**: if the winning offset would put the highest root above `ValueRules.MaxLayer`, it is
reduced so that root sits exactly on `MaxLayer`. That is the only case where a paste knowingly
overlaps, and it is a level that has run out of draw order rather than a search failure.

**`FindFirstFreeLayer`** (create) is rebuilt on the same structure - one window, one root - so the
file keeps one occupancy builder rather than two. Its behaviour is unchanged.

## Steps

1. **`Assets/Code/Core/Utils/LayerMath.cs`** - the whole algorithm change.
   - Replace `CollectUsedGlobalLayers` with the layer-to-spans builder and its `IsFree` query. Keep
     the `Prefab.Root` special case and its comment: it is a field, not an `Objects` entry.
   - `FindFreeLayerOffset` takes per-root `(globalLayer, span)` pairs and an optional ignore set; the
     single `window` parameter goes.
   - `FindFirstFreeLayer` keeps its signature, reimplemented over the new structure.
   - Rewrite the three comment blocks stating the old contracts: the ignore-set block ("every other
     caller passes null" is now wrong), the multi-object block (`MaxLayer` is no longer the bound)
     and the per-frame block (one window became one window per root).
2. **`Assets/Code/Core/Utils/ObjectSubtreeUtils.cs`**
   - `Materialize` takes `ICollection<ObjectId> ignoredLayerOwners = null` and passes it down.
   - `CollectRootGlobalLayers` + `GetRootWindow` collapse into one `CollectRoots` emitting
     `(globalLayer, shifted span)` per root; the union window disappears with it.
   - Clamp `copy.Layer` to `ValueRules.[Min|Max]Layer` where the offset is applied - it is currently
     unclamped.
   - `MaterializePreserving` (the split) is untouched and keeps passing nothing.
3. **`Assets/Code/GameEditor/Operations/OpLevelPasteObjects.cs`** - `Init` takes the ignore set, a
   field holds it, `Reset` clears it, `Redo` forwards it. Mirror `CreateObjectOperation`'s own field
   name and header comment rather than inventing a second vocabulary. The set is read on the first
   `Redo` only; a redo-after-undo replays the cached copies and never re-hunts.
4. **`Assets/Code/Services/GameEditor/Services/ClipboardService.cs`** - inject `ExpansionService`,
   hold a reusable `HashSet<ObjectId>`, and fill it in `PasteObjects` through
   `TimelineCollapseRules.CollectHidden(_gameData.ActiveObjectScope, _expansions.Timeline, ...)`.
   `ExpansionService.Timeline` already resolves off `GameData.ActivePrefabId`, so Prefab Mode gets
   the template's own fold state with no branch here. Collected here rather than borrowed from
   `LevelTimelineView._hiddenIds`: a service reaching into a view's private rebuild state breaks the
   moment a paste happens with the timeline tab closed. This covers Duplicate too - `DuplicateImpl`
   goes through the same method.
5. **Tests** - extend `Core.Tests/LayerMathTests`, `Core.Tests/ObjectSubtreeUtilsTests` and
   `GameEditor.Tests/OpLevelPasteObjectsTests`. Both assemblies exist, so no `.asmdef` question
   arises; every new test carries `[Author]` and its two `[Category]` attributes.
   - A folded subtree's lanes are free to a paste (occupancy on 0-5, all ignored, offset 0).
   - A root that shares no frames with anything lands at offset 0 although another root collides.
   - A dense level stops where content stops (layers 0-9 occupied, offset 10 exactly).
   - The ceiling clamps instead of overlapping silently.
   - Spacing survives: roots 4 apart stay 4 apart.
   - A split still answers about the whole scope.
6. **Documentation** - `Assets/Code/Core/Utils/CLAUDE.md` states the old rules verbatim and moves
   with the comments. Check `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md` for a statement about where a
   paste lands. Tick the item in `Docs/Plans/FIXES_4_PLAN.md`.

## Verification

Automated, via `unity-mcp`: `Core.Tests`, `GameEditor.Tests`, `Services.GameEditor.Tests`. Refresh,
wait for the domain reload, then run and report the real numbers.

By hand, in the editor:

1. Open a level, build a parent with several children, fold it in the level timeline (Ctrl+E).
2. Copy an unrelated object, park the playhead where the folded subtree lives, paste. Expect the copy
   on a lane that looks free, not a dozen lanes below the fold in blank space. Unfold and confirm it
   overlaps hidden content - that is the trade the fold already makes.
3. Copy two objects far apart in time, paste onto an empty stretch. Expect both to keep the layers
   they were authored with and their gap.
4. Fill layers 0-9 over one stretch, paste there. Expect layer 10, read off the Inspector's Layer
   field rather than the lane label.
5. Ctrl+D on a selection inside a folded subtree - same rule as the paste.
6. Undo each of the above once; the level returns to exactly what it was.
