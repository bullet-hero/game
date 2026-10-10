# Native collections: the decisions behind `Shared/Collections`

The per-type tour is `Assets/Code/Shared/Collections/CLAUDE.md`. This file keeps the measurements and
the reasons that the code comments deliberately do not carry.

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
  final size, has no shift and no growth.
- **`Query` can walk either the requested lanes or the existing ones**, whichever loop is shorter: a
  viewport asks for tens of lanes while `Lanes` holds every lane the level uses.
- **`Query` starts a lane's scan at `xMin - LaneMaxWidth[lane]`** instead of index 0, which walked the
  whole lane once the author scrolled to the end of a long level.
