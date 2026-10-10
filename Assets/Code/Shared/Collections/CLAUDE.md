# CLAUDE.md - Assets/Code/Shared/Collections

Read `Assets/Code/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local. Measurements and rejected alternatives for the native
collections: `Docs/Architecture/NATIVE_COLLECTIONS.md`.


## `Collections/`

Custom collections, split between managed (`BiDictionary`, `CircularBuffer`, `TimelineElementPool`)
and native/Burst-friendly (`NativeBlockAllocator`, `NativeFlattenedList`, `NativeListedHashMap`,
`NativePool`, `NativeSortedList`, `TimelineSegmentTree`). Fixed-width bitsets/handles used to live
here too but have moved to `Primitives/` (see below).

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
  `DefragmentRatio`/`DefragmentElementsRatio` (root CLAUDE.md references this type's
  "empty is valid data" pattern via `TryGetSlice`).
- **`NativeListedHashMap<TKey, TValue>`** - `NativeHashMap<TKey, int> + NativeFlattenedList<TValue>`
  composed together: a key maps to one variable-length value list. This is the actual backing type
  for `RectInstancesGroup`'s per-field keyframe slices (`Positions`, `Rotations`, ...) mentioned in
  root CLAUDE.md.
- **`PagedBufferManaged<T>`** + **`PagedSlotView<T>`** - the one **managed** collection in this
  folder, and the name says so: it owns `T[]` pages and their pinning `GCHandle`s, so it is a `class`
  rather than a `struct` and is incompatible with DOTS in everything except the raw pointers
  `PagedSlotView` hands a job. Managed pages are the requirement, not a compromise - UniText's only
  zero-copy entry point (`SetText(char[], start, length)`) **retains** the array it is given.
  Fixed-size slots laid out across fixed-size pages; growth appends a page and **never moves,
  copies or frees an existing one**, which is what keeps a retained pointer (or a retained
  `ReadOnlyMemory`) valid for the buffer's whole life - the failure a flat reallocating array causes
  is exactly the "someone cached the old pointer" class of bug the per-frame buffers elsewhere need
  an explicit rebind to survive. `PagedSlotView<T>` is the blittable half: one pointer per *page*
  plus shift/mask constants, so `GetSlot(i)` is arithmetic and `Execute(i)` touching only slot `i` is
  disjoint by construction rather than by a safety attribute. Take a fresh `View` per schedule -
  growth rebuilds the page array. First consumer: `GamePlayer`'s `TextsProvider`/`TextComposeJob`.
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
  Backs every timeline in `Services.GameEditor`. Three things about it are decisions rather than
  defaults, all of them about a level with thousands of items on a handful of lanes (the usual
  shape of an imported community level), which is where the naive version of each shows:
  - **`Build(items)` is how a rebuild fills it**, not `Add` per item. One `List.Sort` by lane then
    start, then each lane is filled in order into a sub-list allocated at exactly its final size -
    no tail shift per insert, and no capacity growth (which shifts every lane after it as well).
    The list is sorted IN PLACE, so it is expected to be the caller's own scratch buffer.
  - **`Clear()` keeps the memory.** It replaced a `Dispose` + `new` in `BaseTimelineView
    .ClearTimeline`, which threw the whole index away and allocated it again for a level of the
    same size, after every applied operation.
  - **`Query` starts its scan at `xMin - LaneMaxWidth[lane]`**, not at index 0 - it used to walk
    every item in the lane starting left of the viewport, i.e. the whole lane once the author had
    scrolled to the end of a long level. `LaneMaxWidth` is only ever RAISED (a removal leaves it
    alone rather than recomputing), so it can over-estimate and widen a scan, never under-estimate
    and miss. The lower bound is `BinarySearchFirstAtLeast`, deliberately not the strict twin: an
    item starting exactly on the bound still ends on `xMin`, which counts as inside.
- **`TimelineElementPool<T>`** (`VisualElement` pool) - UI Toolkit-specific pool where "release" is
  `display:none` and "rent" is `display:flex` rather than an `Add`/`Remove` (those are expensive
  layout/style operations in UI Toolkit) - the element is added to its parent once, in the factory
  passed to the constructor. **Up to `MaxAttachedFree` of them**: `display:none` keeps an element out
  of layout and out of drawing but NOT out of the panel, and UI Toolkit's per-frame `UpdatePanels`
  walk visits every element in it, so an uncapped pool turned one dense frame into a permanent cost
  (`Docs/Plans/UI_PANEL_COST_PLAN.md` measured 18 211 hidden elements at ~4 ms of main thread). Free
  elements past the cap are detached and re-`Add`ed on rent; `DetachAllFree()` sheds the rest, which
  is what a timeline calls when it stops being visible.
- **`BiDictionary<TFirst, TSecond>`** - strict 1:1 bidirectional dictionary (`Add` throws on either
  side already existing; `TryAdd` for the non-throwing form).
- **`CircularBuffer<T>`** - fixed-capacity ring buffer supporting *both* queue (`Enqueue` overwrites
  oldest on overflow) and stack (`Push`/`Pop`, `Assert`s instead of overwriting) semantics on the
  same backing array - pick whichever pair of methods matches your use case, don't mix them on one
  instance.
