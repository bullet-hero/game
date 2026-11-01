# Native collections: the decisions behind `Shared/Collections`

The per-type tour is the last section here ("Per-type tour"), split out of
`Assets/Code/Shared/Collections/AGENTS.md`, which keeps the summary and links here. This file keeps
the measurements and the reasons that the code comments deliberately do not carry.

## `NativeIntervalIndex`: why it is not the interval tree

`NativeQuickIntervalTree` is a centered tree built by recursive median partitioning: every `Add` marks
it dirty and the next `Query` rebuilds ALL of it. Measured on 20 000 intervals (the shape of a real
heavy level), in the Editor with Burst off, which is the configuration an author edits in:

| Operation | Cost |
|---|---|
| one rebuild | ~28 ms (~22 ms the node pass, ~6 ms the sort) |
| one `Remove` | ~0.8 ms (answers a removal by scanning every interval) |
| one `Query` | ~0.006 ms |

The timeline commits an operation per dragged FRAME, so trimming a clip on a heavy level paid ~23 ms
per drag frame for a query worth six microseconds. A batch structure was being asked to behave like a
mutable one.

What `NativeIntervalIndex` does instead:

- Entries are held sorted by `From`; a max-of-`To` segment tree over that array makes a point query
  output-sensitive. A subtree whose maximum `To` is below the frame, or whose leftmost `From` is above
  it, holds nothing that covers it, so a query descends only where an answer can be.
- **Two write modes.** `Add` APPENDS and marks the array unsorted, so loading a level is n appends and
  one sort. `Update` and `Remove` work in place (binary search, memmove, linear pass over the maxima)
  and keep everything valid. `Query` builds first if anything is pending.
- **`Update` refreshes only what moved.** The entry left one position and arrived at another, so every
  leaf outside the span between them is unchanged. Refreshing everything measured 3.3 ms per edit at
  20 000 entries.
- **A prefix max is wrong here.** "Sorted by start, keep a running maximum end, walk back until it
  drops below the frame" degenerates into a scan of the whole prefix as soon as one object spans the
  level (a background, which nearly every level has). The segment tree costs one extra array.
- **Teardown is a pair, and the pair stays.** The tree answered a removal by SCANNING every interval, so
  removing a whole level one object at a time was O(objects squared): ~4 s for 8000 objects, rising with
  the square, i.e. a level swap on a heavy level read as a hang. Removal here is a binary search, so the
  quadratic term is gone, but `IdsGroup` still drops every span in one call at teardown - strictly less
  work than n removals that each shift the array behind them. That is safe in one direction only: an
  INFRAME object never enters `Frame2Id` (`AddInframe` writes `Id2ParentId` and `InframeIds` alone), so
  clearing the index wholesale reaches level objects only, while `Id2ParentId` holds both kinds and is
  unlinked one id at a time. The span removal belongs to the CALLER (`LevelStateBuilder.RemoveObjectInstance` must
not call `Ids.RemoveDefault`): putting it back once made the split a no-op for a whole release, and a 19 341-object
level took as long to close as to open. For the same reason `Frame2Id` is not the roster of what has been added (an
  object alive on no frame is not in it): `LevelStateBuilder` tears a level down off `Instances.ObjectTypes`.
- **Result order is not part of the contract**, as with the tree. Whoever needs one imposes it
  (`Services.GameEditor`'s `FrameHierarchyOrder`).
- **Nothing derived lives in a plain field.** The struct is COPIED into a job (`LevelFrameStateBuilder`
  captures it, `BuildIdsJob` queries the copy); a copy shares the native containers while every
  ordinary field goes stale when the original is rebuilt. A stale cached leaf offset makes the query
  treat internal nodes as leaves: it reports objects on frames they never occupied, and some twice. So
  the leaf offset is derived from the shared array's own length, and the sorted flag lives in a
  `NativeReference`.

## `NativeListedHashMap` / `NativeFlattenedList`

- **`Remove` marks the sub-list dead.** Erasing it physically (`RemoveListAt`: a memmove of every later
  element plus an offset fixup per later sub-list) and then decrementing every key index above it cost
  O(keys + elements) per removal, so a frame dropping N entries cost O(N * keys) and mass inframe-object
  teardown (marching-ants dashes, generated objects) stalled for hundreds of milliseconds. Dead slots
  are compacted in one pass once they cross `AutoDefragmentRatio`. `Defragment` renumbers, but a
  slice read out of the map was already only valid until the next structural change.
- **`TrimExcess` is for a lifetime boundary, never a removal.** `Defragment` compacts what the
  sub-lists occupy but never touches what the backing lists reserve, and `NativeList` keeps its
  capacity when its length falls, so a structure that once held a hundred thousand elements keeps the
  allocation after they are gone. That is right while the structure is in use (a re-fill is free) and
  wrong when the level it was filled for is gone. `shrinkValidCapacities: true` is required: without
  it every surviving sub-list keeps the capacity it peaked at and `Data.Length` stays the sum of those
  peaks. The map's buckets are trimmed too.
- **`EnsureCapacity` is the other half.** Growth is by doubling, so filling from empty pays a
  reallocation and a copy per doubling; a caller that knows the final size (a level build) pays one.

## `TimelineSegmentTree`

- **`Build(items)` is how a rebuild fills it.** One sorted insert per item is quadratic: it shifts the
  lane's tail, and outgrowing that sub-list's capacity shifts every later lane too. An imported level
  puts the whole level into a few lanes. One `List.Sort`, then each lane filled in order at its exact
  final size, has no shift and no growth. The list is sorted IN PLACE, so it is expected to be the
  caller's own scratch buffer.
- **`Clear()` keeps the memory.** It replaced a `Dispose` + `new` in `BaseTimelineView
  .ClearTimeline`, which threw the whole index away and allocated it again for a level of the same
  size, after every applied operation.
- **`Query` can walk either the requested lanes or the existing ones**, whichever loop is shorter: a
  viewport asks for tens of lanes while `Lanes` holds every lane the level uses.
- **`Query` starts a lane's scan at `xMin - LaneMaxWidth[lane]`** instead of index 0, which walked the
  whole lane once the author scrolled to the end of a long level. `LaneMaxWidth` is only ever RAISED
  (a removal leaves it alone rather than recomputing), so it can over-estimate and widen a scan, never
  under-estimate and miss. The lower bound is `BinarySearchFirstAtLeast`, deliberately not the strict
  twin: an item starting exactly on the bound still ends on `xMin`, which counts as inside.

## Per-type tour

Custom collections, split between managed (`BiDictionary`, `CircularBuffer`, `TimelineElementPool`,
`PagedBufferManaged`) and native/Burst-friendly (`NativeBlockAllocator`, `NativeFlattenedList`,
`NativeListedHashMap`, `NativePool`, `NativeSortedList`, `TimelineSegmentTree`). Fixed-width
bitsets/handles live in `Primitives/`, not here.

- **`NativeSortedList<TKey, TValue>`** - flat native counterpart to
  `System.Collections.Generic.SortedList`: one `NativeList<Entry>` kept sorted ascending by binary
  search (`LowerBound`/`UpperBound`, O(log n) lookup, O(n) insert/remove). Intended use (per its own
  doc comment): level-global keyframe timelines where `TKey` is the frame and `TValue` the keyframe
  payload - this is the actual backing type for `Core`'s `CameraGroup`/`PlayerGroup`/`ThemesGroup`/
  `PostProcessingGroup` fields, not a plain `NativeList<TKeyState>`.
- **`NativeCollectionsValues`** - shared capacity constants (`MaxCapacity`,
  `DefaultListsCapacity`, `DefaultElementCapacity`) used by `NativeFlattenedList`/`NativeSortedList`.
- **`NativeArrayUtils.Resize<T>(ref NativeArray<T>, length, allocator)`** - reallocate-and-copy for a
  plain `NativeArray` (keeps the first `min(old, new)` elements, disposes the old allocation, no-ops
  when the length already matches). Exists for `GamePlayer`'s per-frame pools, which legitimately
  change size mid-level (`LevelFrameState.EnsureCapacity`) - it is *not* a per-frame operation, so
  don't reach for it inside a job or a `Simulate` path.
- **`NativeFlattenedList<T>`** - the foundational one; a "jagged list for Jobs" (one flat
  `NativeList<T>` + a `NativeList<SubList>` of offset/length/capacity per sub-list) that avoids
  nested native containers. `AddSubList`/`Resize`/`RemoveListAt` grow/shrink individual sub-lists in
  place; `Defragment()` compacts after enough invalid (removed) sub-lists accumulate - see
  `DefragmentRatio`/`DefragmentElementsRatio`. The root `AGENTS.md`'s "empty is valid data" rule
  reads this type through `TryGetSlice`.
- **`NativeListedHashMap<TKey, TValue>`** - `NativeHashMap<TKey, int> + NativeFlattenedList<TValue>`
  composed together: a key maps to one variable-length value list. This is the actual backing type
  for `RectInstancesGroup`'s per-field keyframe slices (`Positions`, `Rotations`, ...) named in the
  root `AGENTS.md`.
- **`PagedBufferManaged<T>`** + **`PagedSlotView<T>`** - a **managed** collection, and the name says
  so: it owns `T[]` pages and their pinning `GCHandle`s, so it is a `class` rather than a `struct` and
  is incompatible with DOTS in everything except the raw pointers `PagedSlotView` hands a job. Managed
  pages are the requirement, not a compromise - UniText's only zero-copy entry point
  (`SetText(char[], start, length)`) **retains** the array it is given. Fixed-size slots laid out
  across fixed-size pages; growth appends a page and **never moves, copies or frees an existing
  one**, which is what keeps a retained pointer (or a retained `ReadOnlyMemory`) valid for the
  buffer's whole life - the failure a flat reallocating array causes is exactly the "someone cached
  the old pointer" class of bug the per-frame buffers elsewhere need an explicit rebind to survive.
  `PagedSlotView<T>` is the blittable half: one pointer per *page* plus shift/mask constants, so
  `GetSlot(i)` is arithmetic and `Execute(i)` touching only slot `i` is disjoint by construction
  rather than by a safety attribute. Take a fresh `View` per schedule - growth rebuilds the page
  array. First consumer: `GamePlayer`'s `TextsProvider`/`TextComposeJob`.
- **`NativeBlockAllocator<T>`** - free-list allocator over one flat `NativeList<T>`
  (FirstFit/BestFit/WorstFit), hands back a `SegmentHandle` (never a raw pointer/slice) specifically
  so growing the backing list can't invalidate anything a caller is holding.
- **`SegmentHandle`** - bare `(Offset, Length)` struct, the currency `NativeBlockAllocator` deals in;
  dereference via the *owning* allocator's `GetSlice`/`Get`/`Set`, never store a pointer yourself.
- **`NativePool<T, TPolicy>`** - `UnityEngine.Pool.ObjectPool<T>`-equivalent for `unmanaged` types;
  takes a `struct TPolicy : INativePoolPolicy<T>` (Create/OnGet/OnRelease/OnDestroy) instead of 4
  delegates, since delegates can't live in Burst-compiled/native code. `DefaultPolicy<T>` is the
  no-op policy for plain recyclable values.
- **`TimelineSegmentTree`** - spatial index for timeline items (`(Id, StartX, Width, Lane)`), one
  sorted-by-`StartX` sub-list per lane inside a `NativeFlattenedList`. `Query(viewport, results)`
  does a lane-range scan + binary search per lane; the same `BinarySearchFirstGreater` is reused by
  both `Add` (insertion point) and `Query` (cutoff) to keep insert/search order-invariants in sync.
  Backs every timeline in `Services.GameEditor`. Its three decisions (`Build`, `Clear`, the `Query`
  lower bound) are all about a level with thousands of items on a handful of lanes - the usual shape
  of an imported community level, where the naive version of each shows; they are the section above.
- **`TimelineElementPool<T>`** (`VisualElement` pool) - UI Toolkit-specific pool where "release" is
  `display:none` and "rent" is `display:flex` rather than an `Add`/`Remove` (those are expensive
  layout/style operations in UI Toolkit) - the element is added to its parent once, in the factory
  passed to the constructor. **Up to `MaxAttachedFree` of them**: `display:none` keeps an element out
  of layout and out of drawing but NOT out of the panel, and UI Toolkit's per-frame `UpdatePanels`
  walk visits every element in it, so an uncapped pool turned one dense frame into a permanent cost
  (`Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md` measured 18 211 hidden elements at ~4 ms of main thread). Free
  elements past the cap are detached and re-`Add`ed on rent; `DetachAllFree()` sheds the rest, which
  is what a timeline calls when it stops being visible.
- **`BiDictionary<TFirst, TSecond>`** - strict 1:1 bidirectional dictionary (`Add` throws on either
  side already existing; `TryAdd` for the non-throwing form).
- **`CircularBuffer<T>`** - fixed-capacity ring buffer supporting *both* queue (`Enqueue` overwrites
  oldest on overflow) and stack (`Push`/`Pop`, `Assert`s instead of overwriting) semantics on the
  same backing array - pick whichever pair of methods matches your use case, don't mix them on one
  instance.
