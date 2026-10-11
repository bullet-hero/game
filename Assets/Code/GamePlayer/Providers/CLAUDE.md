# CLAUDE.md - `Assets/Code/GamePlayer/Providers`

Read `Assets/Code/GamePlayer/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

Main-thread-owned pools/bridges that turn `LevelFrameState` into actual Unity objects
(`AudioSource`, `VisualEffect`, `UniTextWorld`, ECS entities). `RenderInstancesSystem` is the only
`ISystem` here; everything else schedules `Unity.Jobs` by hand and `.Complete()`s synchronously.

## Invariants and traps

- **`ShapesProvider` overwrites each prototype's `RenderBounds` with the library's union bounds** -
  nothing recomputes them when `MaterialMeshInfo.Mesh` changes per entity; wrong bounds read as a
  culling bug. Its four by-value-cache ends: `FRAME_SIMULATION.md`. `SHAPE_RENDERING.md`.
- **`CollideShapes` walks `FrameIds.ShapeSpace`, never `[0, ShapeInstanceCount)`** - a count loop
  silently makes every transparent object non-collidable. `SHAPE_RENDERING.md`.
- **`PickAll` (`PickObjectsJob`, `PickResult`) is the editor's picker, a different question**: every
  instance, skips inactive, sorted front to back; a shape answers with drawn shape OR collider, an
  effect with `EffectsProvider.CollectBounds`. `SHAPE_RENDERING.md`, "Collision and the editor's
  picker".
- **The two `.vfx` graphs cost per frame over CAPACITY** - `capacity` 1024 =
  `EffectRules.Core.ParticleCount_Max` (`EffectGraphCapacityTests`), `m_CullingFlags` 0
  (`EffectGraphSpaceTests.Graph_NeverCullsItsSimulation`); the editor reads `boundsMode: 2`. A
  ruled-out hypothesis is only ruled out against the failure it was tested on. `EFFECTS_PLAYBACK.md`.
- **An effect's transform does not take its rect** (`RectTransform2D.ApplyToNoSize`).
- **Three slot operations**: `AcquireSlot`/`ReleaseSlot` (seed, `Reinit`, identity, clock) vs
  `SetSlotVisible` (enabled bit only). Folding them makes a strobing `Render` flag replay every frame.
- **Only `_frameStepBudget` bounds a frame's dispatches**; over it, compress, never skip commands.
- **Slot identity is `ObjectId` + `EffectControlData.StateVersion`**; a changed version re-pushes and
  sets `EffectTimeData.ForceResimulate`. The graph seed (`startSeed`) is written in
  `UpdateProperties` on an identity change, not in `AcquireSlot`.
- **The world graph is the game's, not a level's** (`EffectCoreState.isLocal`, `GetAssetIndex`): a
  world-space slot cannot be replayed. Whoever writes `isLocal = false` owns that.
- **`ParticleMesh` is a `ShapeId` until `EffectMath.SetEffect`**: Square pushes nothing, Null pushes
  `ShapeMeshRegistry.EmptyMesh` (`VisualEffect.SetMesh` throws on null); in `GpuResourceMask`.
  `EffectPropertyPool<T>` is gone - curves live in `LevelState.Curves`. `EFFECTS_PLAYBACK.md`.
- **Track volume is a product** (`Audio.VolumeStates` × `AudioInstance.Volume`) resolved in
  `BuildAudioJob`; `AudioProvider` reads `FrameAudio.Volumes` only. `AUDIO_PLAYBACK.md`.
- **`AudioSource.time` is never read** - position is integrated from `AudioSettings.dspTime` in
  `Models/Audio/TrackTimeControl`; hard seek past `ResyncJumpTime`, `PitchCorrection` otherwise.
  Write a position only AFTER `Play()`, and `Play()` only a stopped source (`SeekPlaying`); slots
  keyed by `FrameIds.AudioIds[i]`; never `UnPause`. `AUDIO_PLAYBACK.md`.
- **`PostProcessingProvider.Enabled` also mirrors onto `renderPostProcessing`** - a weight-0 volume
  still pays the LUT, UberPost and `URPGlitch` passes. `FRAME_SIMULATION.md`, "Post-processing".
- **`TextsProvider` (per frame) is not `TextCharacterCache` (glyph warm-up, by `LevelPlayer`).** Two
  `PagedBufferManaged<char>` (`_source`/`_output`); paged because UniText *retains* the array.
  `TextComposeJob` walks characters over code-unit counts, draws keyed at `FrameRules.NoFrame`, and
  is scheduled and completed inside `Apply` - never later. `TEXT_RENDERING.md`.

## Docs

- `Docs/Architecture/SHAPE_RENDERING.md` - the DOTS bridge, the two pools, collision, the picker.
- `Docs/Architecture/EFFECTS_PLAYBACK.md` - the VFX pool, graph cost, slots, replay, new properties.
- `Docs/Architecture/AUDIO_PLAYBACK.md` - track volume and the `AudioSource` sync loop.
- `Docs/Architecture/TEXT_RENDERING.md` - the text pool, its buffers and `TextComposeJob`.
- `Docs/Architecture/FRAME_SIMULATION.md` - the frame state every provider reads; post-processing.
- `Docs/Issues/EFFECTS_HISTORY.md` - what was tried and refuted on effects.
