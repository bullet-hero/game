# CLAUDE.md - Assets/Code/GameEditor/Tests

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Testing

- `Tests/KeyframeOperationTests.cs` - EditMode tests for `KeyframeOperation<,,>`'s protected static
  sorted-list helpers (`FindIndexByFrame`/`FindInsertIndex`/`FindNearest`), exercised through a
  minimal `PosKey`/`Float2KeyState` stand-in subclass. `GameEditor.Tests.asmdef` now exists (a
  structured test assembly alongside `Shared.Tests`/`Core.Tests` - see root CLAUDE.md's Testing
  section).
- `Tests/AudioTrackSpanFitTests.cs` - `OpLevelAudioTrackSpanFit.Fit`'s clip-seconds→level-frames
  math (Speed both ways, `OffsetTime`, round-up, the level-end cut, the degenerate one-frame cases).
- `Tests/OpGroupTests.cs` - the composite's order guarantees (forward Redo, REVERSE Undo, nesting)
  and that `Reset` clears the group without touching the children themselves, through minimal
  journalling stand-in operations. Note the stand-in must stay constructible with no arguments:
  `OperationPool`'s static constructor `Activator.CreateInstance`s every non-abstract
  `LevelEditorOperation` in the AppDomain, this fixture's included.
- `Tests/OperationPoolCompositeTests.cs` - that `Release` returns a group's children before
  resetting it, and recurses through nesting; the collaborators are constructed with null innards,
  since the pool only null-checks them.
- `Tests/MixedValueTests.cs` - `TryGetCommon`/`AllEqual`/`Mask`, including the case the mask exists
  for: a shared X beside a differing Y.
- `Tests/OperationGraphTests.cs` - the tree. The promise the ring buffers could not make is the one
  worth reading: an Add after an Undo KEEPS the abandoned branch and its operation. The rest pins
  what must NOT have changed (the undo/redo pointer, redo taking the branch most recently left),
  plus lane stability, `CountStepsTo`/`TryStepToward` in both directions, both eviction steps, and
  `IsDirty` across a branch switch that lands back at the save point's own depth.
- `Tests/OpLevelPasteObjectsTests.cs` - the paste's model half, driven against a `Prefab` as
  `TargetScope` so the `LevelState` writes are skipped and no native collections are needed:
  fresh ids, internal parent remap, root-only frame alignment, an Undo that removes exactly what it
  added, and the one that the cache exists for - redo-after-undo reusing the same `ObjectId`s.
- `Tests/CreateObjectOperationTests.cs` - `CreateObjectOperation`'s `FindFirstFreeLayer`, through a
  minimal `TestOp`/`TestScope` pair: an occupied layer under the same parent pushes the new object
  apart, two different parents can reuse the same *local* layer without colliding, and two different
  parents **can still** collide despite different local layers when their effective layers coincide.
- `Tests/OpLevelObjectSplitTests.cs` - the Scissors refusal, both ends of it: a placement and a
  materialized child are equally uncuttable, and an id the scope does not hold answers no rather than
  yes, since the caller is about to run an operation against it.
- `Tests/CreationSpanTests.cs` - where a new object lands on the TIME axis, which is the half
  `CreateObjectOperationTests` does not cover: with a parent object it spans that parent with both
  anchors ticked and the playhead is ignored (inside a template that is the root, even with the
  reference unset), without one it still starts at the frame handed in. Also pins the lane, since
  the root is not in `Objects` and used to read as free.
- `Tests/RawPathUtilsTests.cs` / `RawTreeBuilderTests.cs` / `RawCollectionOpsTests.cs` - the Raw tree
  driven against the real `Level`/`RectObject`/`ThemeData` rather than a stand-in, on purpose: the
  builder's whole claim is "what Raw shows is what the file holds", and a hand-written fixture would let
  that claim stay true about the fixture while quietly ceasing to be true about the format. Pins the
  member filter and its ordering, chunked expansion, the value-type-is-a-leaf rule, `Invalidate`, and
  the two collection decisions that look like details and are not (a dictionary entry must carry its own
  key; `ParentObjectId` must not be the property that receives it).
- `Tests/RawValueCodecTests.cs` / `RawWriterTests.cs` - the text half. Round trips run against real
  model types (an id wrapper, a `FrameSpan`, a polymorphic `IFloat`, a keyframe class) rather than
  stand-ins, since "every value in the format is reachable as text" is a claim about the FORMAT.
  **`GameEditor.Tests.asmdef` carries `Newtonsoft.Json.dll` in `precompiledReferences` for these two** -
  it sets `overrideReferences: true`, so without that line the fixtures cannot even name the
  `JsonSerializer` parameter the codec takes.
  Three of these are contracts rather than behaviour checks, and are the reason the files exist:
  a value outside its property's own `[RuleInRange]` is written **unchanged**, a failed parse leaves
  the model **untouched**, and editing the enum at the head of the `[typeEnum, payload]` wire form
  **swaps the concrete variant** (which is why no polymorphic value needs a picker of its own). If
  someone later "hardens" the write path with a clamp, the first of those is what says no.
- `Tests/RawVersionUtilsTests.cs` - the label's format, that an ordinary model has none, that it is
  **not inherited** from a base, and that the three nested envelopes under `Level` all report one.
- `Tests/OperationRefusalTests.cs` - `WasRefused` on the refusing operations: the Redo writes nothing,
  says so, and `Reset` clears it (what `LevelEditor.Execute` retracts on).
- `Tests/ModificationRecorderTests.cs` - `ModificationRecorder`'s `TryFind`/`Record`/`Revert` triad,
  including the scope-relative-id trap.
- Coverage priority per root CLAUDE.md: the sorted-list/native-collection helpers in `Base/` and any
  new plain math/data logic are the highest-value target here (no Unity dependency, pure logic) -
  concrete `OpXxx` leaves are mostly thin glue and lower priority unless they carry nontrivial logic
  of their own (`OpLevelObjectParent`'s depth check, `KeyframeOperation`'s Move-skip check).
