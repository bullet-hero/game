# AGENTS.md - `Assets/Code/GamePlayer`

Read root `AGENTS.md` first for project-wide rules - this file only adds folder-local context.

`GamePlayer` (asmdef, `allowUnsafeCode: true`) is the runtime **level-playback/simulation engine**:
Jobs + Burst + DOTS (`Unity.Entities`) over `Core`, `Shared`, the SDK and the vendored
`vertoker.UnityIntervalTree`/`vertoker.CollisionDetection2D`. Consumed by `Services.Game` and
`Services.GameEditor`, depends on neither; `GameEditor` never depends on it. The full description is
`Docs/Architecture/FRAME_SIMULATION.md`.

**This layer's documentation is per-subfolder.** The index below names every folder and the file that
describes it; read the relevant file before editing a file in that folder.

## Folder index

| Folder | What is in it | Its own file |
|---|---|---|
| `Jobs/` | the Build chain (see pipeline above) plus render/collision jobs. Every job struct is… | `Jobs/AGENTS.md` |
| `Models/` | plain data types: root-level (`AABB2D`, `CircleCollisionData`, `CollisionResult`,… | `Models/AGENTS.md` |
| `Providers/` | main-thread-owned pools/bridges that turn `LevelFrameState` into actual Unity objects… | `Providers/AGENTS.md` |
| `Utils/` | static math/helpers consumed by the Jobs (`FrameMath`, `LevelPlayerMath`, `AudioMath`,… | `Utils/AGENTS.md` |
| `Bots/` | `Reflex/` (the lookahead, its five jobs, its tunables and the pure math they share) and… | `Bots/AGENTS.md` |
| `Tests/` | `GamePlayer.Tests.asmdef`, EditMode/NUnit. The core four:… | `Tests/AGENTS.md` |
| `PostProcessing/` | (top-level folder) - just the original `README.md` design spec (PA→URP volume parameter… | - |

`PostProcessing/` holds no implementation - that lives in `Models/PostProcessing/`,
`Utils/PostProcessingMath.cs`, `Jobs/BuildPostProcessingJob.cs`,
`Providers/PostProcessingProvider.cs`.

## Mental model

`LevelPlayer` is the composition root; `Simulate(ref LevelState state, FrameData data)` is the one
per-frame API. **Build** (`LevelFrameStateBuilder`, Phases A/B/C, all `.Complete()`d) fills
`LevelFrameState`; **Apply** pushes it through the providers (effects → texts → post-processing →
audio → `OverlapDetectionProvider.ForceUpdateData`). Shapes have no apply call:
`RenderInstancesSystem` reads the frame state every `PresentationSystemGroup` tick.
`FRAME_SIMULATION.md`, "Per-frame pipeline".

## Invariants and traps

- **Phase order is data-driven; don't reorder.** With neither id set present, Phase B does not run
  and `FrameBackground`/`FramePostProcessing` keep last frame's value. `ThemeMatrix` users schedule
  after `BuildThemeJob`. `FRAME_SIMULATION.md`.
- **Capacities are six independent families** (`FrameCapacities`); they change only through
  `LevelPlayer` (preallocate, emergency growth that rebuilds the frame once, reset). At the ceiling it
  reports `CapacityLimitReached` and drops objects - never crashes. `FRAME_SIMULATION.md`.
- **Overflow is always handled**: an object that does not fit gets `FrameIndex.Invalid` in its
  `Index2XIndex` slot - any new consumer of `Index2ShapeIndex`/`Index2EffectIndex`/`Index2TextIndex`
  must check it.
- **The by-value render cache has four ends** - rebind on realloc, `RenderInstancesSystem.Shutdown`
  on teardown, providers disposed BEFORE `LevelFrameState`, and `ShapesProvider.CompleteRenderJobs`
  called first in both capacity paths. Keep all four for any new by-value holder.
  `FRAME_SIMULATION.md`, "The by-value render cache".
- **Two shape pools, one partitioned index space.** Never loop `[0, count)` over shapes - use
  `FrameIds.ShapeSpace`, or collision stops seeing transparent objects. Pool (`BuildIdsJob`) and
  material (`BuildInstancesJob.GetMaterialId`) must agree; preallocation measures with the same
  verdicts. `SHAPE_RENDERING.md`, "The opaque/transparent split".
- **`GetLayerZOffset` is keyed on `ObjectId`, on both paths, inframe exempt, and never reaches the
  randomness key.** Dense opaque indices are sorted by (material, mesh) - no dense shape index is
  stable between frames. `SHAPE_RENDERING.md`.
- **A shape with no mesh still takes a slot** (invisible hitbox); **an orphan is not a root**
  (`BuildInstancesJob` clears its Active); **collision reads `GlobalActiveMasks`**; collider and mesh
  share one mapping (`ColliderMappingTests`). `SHAPE_RENDERING.md`.
- **Colliders Only substitutes data in place in the Build jobs**, inframe objects exempt; both jobs
  ask `Utils/CollidersOnlyMath`. `SHAPE_RENDERING.md`, "Colliders Only".
- **`MaxChildInherit`'s assertion message stays a literal** - interpolated, it stalls multi-10ms.

## Conventions

- Empty keyframe collections are valid: every `FrameMath.Get*`/`GetGlobal*` falls back to
  `defaults.*`; direct slice readers must too. Local vs Global `FrameMath` families.
- Every resolver takes `(in RandomSource src, int track)`; draws at the keyframe's frame;
  `GetShake` is the one per-frame exception. `RANDOMNESS.md`.
- `LevelPlayerMath.FindBoundIndexes`: an exact match is the LOWER bound, never both; `frame` picks
  the pair, `time` how far. Keep `FindBoundIndexesSorted` in step.
- Packed `[FieldOffset]` property structs; a new effect property touches six places
  (`EFFECTS_PLAYBACK.md`, "Adding an effect property").
- `FixedBitArray64` masks: reset-before-set. Count-driven pools: no mid-pool holes.
  `Allocator.Persistent` across frames, `TempJob` per call. `struct` for jobs/data, `class` for
  main-thread orchestration. All in full: `FRAME_SIMULATION.md`, "Conventions".

## Docs

- `Docs/Architecture/FRAME_SIMULATION.md` - composition root, capacities, pipeline, theme,
  post-processing, conventions, the files worth reading first.
- `Docs/Architecture/SHAPE_RENDERING.md` - the two shape pools, Z offset, batching, collision,
  picking, Colliders Only.
- `Docs/Architecture/EFFECTS_PLAYBACK.md` / `AUDIO_PLAYBACK.md` / `TEXT_RENDERING.md` - the VFX pool
  and replay (`EffectTimeData`); the audio sync loop; the text pool.
- `Docs/Architecture/LEVEL_PLAYBACK.md` - who drives this engine; `Docs/Bots/` - the bots.
