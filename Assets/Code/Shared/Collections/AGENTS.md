# AGENTS.md - `Assets/Code/Shared/Collections`

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local. The per-type tour, the measurements and the
rejected alternatives: `Docs/Architecture/NATIVE_COLLECTIONS.md`.

## Mental model

`NativeFlattenedList<T>` is the foundation - a "jagged list for Jobs" (one flat `NativeList<T>` plus
an offset/length/capacity per sub-list) that avoids nested native containers. `NativeListedHashMap`
(key -> one variable-length list) backs `RectInstancesGroup`'s per-field keyframe slices;
`NativeSortedList` (sorted by frame) backs `Core`'s `CameraGroup`/`PlayerGroup`/`ThemesGroup`/
`PostProcessingGroup`. `TimelineSegmentTree` backs every timeline in `Services.GameEditor`.

## Invariants

- **An empty sub-list is valid data** - `TryGetSlice` can hand back zero keyframes; read the
  `defaults.xxx` fallback (root `AGENTS.md`).
- **`Remove` marks a sub-list dead; `Defragment` renumbers**, so a slice is valid only until the next
  structural change. `TrimExcess` is for a lifetime boundary, never a removal.
- **Never hold a raw pointer into a growing native list.** `NativeBlockAllocator` hands out a
  `SegmentHandle` - dereference through the owning allocator's `GetSlice`/`Get`/`Set`.
- **`PagedBufferManaged<T>` never moves, copies or frees a page** - that is the contract UniText's
  zero-copy `SetText(char[], start, length)` needs, since it RETAINS the array. It is a managed
  `class`; take a fresh `PagedSlotView<T>` per schedule, because growth rebuilds the page array.
- **`NativeArrayUtils.Resize` is not per-frame** - for `LevelFrameState.EnsureCapacity`, never inside a
  job or a `Simulate` path.
- **`NativePool` takes a `struct TPolicy : INativePoolPolicy<T>`**, not delegates, which cannot live
  in Burst-compiled code.
- **`TimelineSegmentTree`**: a rebuild fills it with `Build(items)` (sorts the caller's list IN
  PLACE), `Clear()` keeps the memory, and `LaneMaxWidth` is only ever raised - over-estimating widens
  a scan, under-estimating would miss items. `Add` and `Query` share `BinarySearchFirstGreater`.
- **`TimelineElementPool<T>` keeps at most `MaxAttachedFree` hidden elements attached** - `display:none`
  still costs UI Toolkit's per-frame panel walk; call `DetachAllFree()` when the timeline hides.
- **`CircularBuffer<T>`**: use either the queue pair or the stack pair on one instance, never both.

## Docs

- `Docs/Architecture/NATIVE_COLLECTIONS.md` - every type here, `NativeIntervalIndex` vs the interval
  tree, why `Remove` marks dead, `TrimExcess`/`EnsureCapacity`, and the timeline index's decisions.
