# CLAUDE.md - Assets/Code/GamePlayer/Tests

Read `Assets/Code/GamePlayer/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Tests/

`GamePlayer.Tests.asmdef`, EditMode/NUnit, ~55 fixtures. The core four:
  `TrackTimeControlTests` (the audio sync decision struct - see `AudioProvider` below),
  `LevelPlayerMathTests` (`LevelPlayerMath.FindBoundIndexes`/`FindBoundIndexesSorted`, including
  the regression case below),
  `FrameCapacitiesTests` (the whole `FrameCapacities` algebra - `Max`/`Clamp`/`Scale`/`AnyGreater`/
  `Plus`/`GetTotalBytes`, `FromHint`/`ToHint` round-trip, and `LevelCapacityProfile`'s
  memory-derived `Maximum` fallbacks) and `LevelFrameStateCapacityTests` (`EnsureCapacity` grows only
  the requested family and never lowers one, `FrameIds` always reallocates since it spans every
  family, `Resize` is the only path that shrinks, `HasOverflow`).
  **"Jobs are untested at this layer" stopped being true.** A job whose inputs are arrays rather than
  a `LevelState` is tested by calling `Execute` directly instead of scheduling it - what needs
  pinning is the arithmetic, not Unity's scheduler, and nothing then has to build a level. That
  covers the shape index/batch/material jobs (`ShapeIndexPartitionTests`, `ShapeIndexAssignmentTests`,
  `ShapeBatchOrderTests`, `ShapeMaterialSelectionTests`, `ShapeCollisionRangeTests`),
  `TextComposeJobTests`, `PickObjectsTests`, and four of the reflex bot's five jobs
  (`ClearanceGridTests` for rasterize + collapse, `RouteClearanceGridTests`, `ReflexSteeringTests`
  for the pick, plus `ReflexMathTests`/`ReflexRingKeyTests` for the pure halves - the exact-collision
  probe is shipped off and untested). **Providers stay untested**: they own real `AudioSource`/
  `VisualEffect`/entity objects and need PlayMode. Per root CLAUDE.md's Testing priority, new
  plain-data/math additions to `Models/`/`Utils/` should get tests here first.
