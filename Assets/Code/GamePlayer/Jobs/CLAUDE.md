# CLAUDE.md - Assets/Code/GamePlayer/Jobs

Read `Assets/Code/GamePlayer/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Jobs/

the Build chain (see pipeline above) plus render/collision jobs. Every job struct is
  wrapped `#if BH_USE_BURST [BurstCompile(FloatPrecision.Low, FloatMode.Fast,
  OptimizeFor.Performance)] #endif` - copy this attribute verbatim for any new job. **No job is
  exempt any more**: the two that once carried the attribute commented out are gated like the rest,
  and `BuildInstancesJob`'s TODO blaming a VFX bug outlived the fix by long enough to mislead (its
  header now says so). The define being off in `ProjectSettings` is a DEBUGGING choice - see root
  CLAUDE.md - so anything measured with Burst off measures that configuration, not the game.
