# CLAUDE.md - Assets/Code/GamePlayer/Providers

Read `Assets/Code/GamePlayer/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Providers/

main-thread-owned pools/bridges that turn `LevelFrameState` into actual
  Unity objects (`AudioSource`, `VisualEffect`, `UniTextWorld`, ECS entities). See "Central
  services" below.

## Central services (Providers/ - read these before touching the Apply step)

- **`ShapesProvider`** - sets up the DOTS side: instantiates `FrameCapacities.ShapesTotal` render
  entities from **two** prototype entities (opaque / transparent, see "The opaque/transparent split"
  below), tags each with a `ShapeInstanceIndexComponent` (dense index), then hands the entity array
  + a `LevelFrameState` reference to `RenderInstancesSystem.Init`. It also overwrites `RenderBounds`
  on each prototype with the shape library's **union** bounds, because `RenderMeshUtility
  .AddComponents` writes those once from the prototype's own mesh and nothing recomputes them when
  `MaterialMeshInfo.Mesh` changes per entity every frame - wrong bounds make objects vanish near the
  frustum edge and read as a culling bug. Read this together with `RenderInstancesSystem` - it's the
  bridge from job-based simulation into DOTS presentation.
- **`RenderInstancesSystem`** - the only `ISystem` in the folder
  (`[UpdateInGroup(typeof(PresentationSystemGroup))]`); everything else in this folder schedules
  `Unity.Jobs` by hand and `.Complete()`s synchronously, this one runs automatically every ECS frame
  once `Init` has been called. Silently no-ops until then. Owns an `EntityQuery` over
  `ShapeInstanceIndexComponent` and schedules `RenderShapeInstancesChunkJob` each tick - the
  only `RenderShapeInstances*Job` left in `Jobs/`.
- **THE TWO `.vfx` ASSETS COST PER FRAME WHATEVER THE SIMULATION DOES**, and the numbers on them are
  load bearing. `UniversalVFX_Local`/`UniversalVFX_World` are the only two graphs the pool
  instantiates, and their per-frame passes dispatch over the system's **capacity**, not over its live
  particle count. Two settings therefore decide what a heavy scene costs before any content does:
  - **`capacity` is 1024.** It was **32 768** - exactly `EffectRules.ParticleCount_Max`, i.e. the
    graph was cut for the largest number the format allows rather than for anything authored. Real
    content asks far less: weathergirl's heaviest effect is **500** particles (median 172 over 173
    authored values), volcano's is **130** (median 13), and `ParticleCount_Default` is **10**. At 32
    768 the mobile pool's 32 recommended slots processed a million particle slots every frame to
    carry a few hundred.
  - **`m_CullingFlags` is 0 (`CullNone`) on both graphs**, pinned by
    `EffectGraphSpaceTests.Graph_NeverCullsItsSimulation`. VFX Graph's camera cull dropped the
    hand-driven `Simulate` of an off-screen emitter for good, so a level's effect never spawned unless
    the camera already saw it (`Docs/Issues/EFFECTS_HISTORY.md` §6), and visibility is already decided
    upstream (`SetEffectsActive`), so a second cull only drops work the pool asked for. The rest of
    this bullet is the earlier round that set both to 3 and what it measured - read it as the cost of
    `CullNone`, not as the current value. It was **0** (`CullNone`) - "always recompute bounds
    and simulate", regardless of visibility, which is why effects cost the same **while the game was
    paused**: `Construct` sets `effect.pause = true` so the level's own clock is the only thing that
    advances a graph, but pause stops only the update pass. The automatic bounds pass
    (`boundsMode: 2`) and the sort (`needsOwnSort: 1`) run per frame per instance over capacity and
    ignore it entirely. The graph editor had raised exactly this warning and it had been silenced -
    `m_UIIgnoredErrors` still carries `CullingFlagAlwaysSimulate`.
  - **Measured**: a Snapdragon realtime capture of the heavy weathergirl scene had the GPU at 99.96%
    utilization with `% Shaders Busy` 94.19% and **`% Time Compute` 86.86%** against 5.88% fragment
    and 7.27% vertex - i.e. neither fill nor draw, and not the CPU either (`PostLateUpdate.VFXUpdate`
    was 1.04 ms). Bandwidth was idle (`GPU % Bus Busy` 6.63%, `% Stalled on System Memory` 0.28%).
    Overdraw was ~2x, which is unremarkable. Anything measured on this subsystem should be read
    against those, not against a step count.
  - **`boundsMode: 2` (Automatic) is still that**, and it is the next lever if one is needed: the
    bounds pass is now culled when the effect is invisible but still runs for every visible one,
    while this assembly already computes every effect's transform itself
    (`RenderEffectTransformsJob`) and could supply bounds without asking the GPU. **The editor now
    READS that pass** - `EffectsProvider.CollectBounds` hands `Renderer.bounds` to the picker so an
    effect is clicked by its particles rather than by its rect - so switching it off is no longer
    free: Manual or Recorded bounds report a constant box wherever the particles actually are, and
    the pick would follow the box.
  - **AN EFFECT'S TRANSFORM DOES NOT TAKE ITS RECT.** `RenderEffectTransformsJob` writes through
    `RectTransform2D.ApplyToNoSize`, so `localScale` is the object's `scale` alone and its `size`
    reaches nothing but the anchoring of its children and the editor's own hit-testing. A quad IS
    its rect; a particle system is not, and an empty `Sizes` track reads as zero now (see root
    `CLAUDE.md`), which through the ordinary `ApplyTo` would collapse every effect authored so far
    into a point.
  - **`EffectRules.Core.ParticleCount_Max` moved to 1024 with them**, so the format permits exactly
    what a graph holds. The two are one number in three files and `EffectGraphCapacityTests` is what
    fails if they drift; `RuleInRange` repairs itself by clamping, so a level authored above the old
    ceiling comes down through `ValidateAndFix` rather than breaking.
  - **CAPACITY IS WHAT FIXED IT**, confirmed on device: the lag is gone. Culling shipped in the same
    build and its own contribution was never separated, so it stays unmeasured rather than proven.
  - **AND IT WAS VERY NEARLY NOT TRIED**, which is the part worth remembering.
    `Docs/Issues/EFFECTS_HISTORY.md` §5 - "Hypotheses ruled out by measurement, do not re-test
    these" - carries "Particle capacity. 32 768 -> 512 changed nothing". That line is TRUE. It was
    ruled out against a device-level driver kill (`IOCTL_KGSL_GPU_COMMAND errno 71`, process death)
    whose cause was `EffectCoreState.render` wired into the `alive` attribute; capacity did not stop
    the device dying because capacity was not what killed it. A ruled-out hypothesis is only ruled
    out against THE FAILURE IT WAS TESTED ON, and this was a different failure - nothing crashed,
    the GPU was simply saturated.

- **`EffectsProvider`** - the VFX Graph analog of `ShapesProvider`: pool of
  `FrameCapacities.Effects` VFX GameObjects. `Apply` pipeline: `SetEffectsActive` → `SyncRender` →
  schedule `RenderEffectTransformsJob` over the active `TransformAccessArray` → `UpdateProperties`
  (push changed `EffectProperties`; only re-pushes *all* properties when the pool slot's effect
  identity changed, otherwise only the incremental `EffectUpdateMasks` dirty bits - an important
  perf invariant) → schedule `RenderEffectSimulateJob` (builds an `EffectCommandBuffer` per effect)
  → `Simulate` (main-thread `VisualEffect.Simulate`/`Reinit`/`SendEvent` playback).
  **Three slot operations, not two, and conflating them is a real regression**: `AcquireSlot`/
  `ReleaseSlot` are the pool's own count changing (seed, `Reinit`, identity and clock reset), while
  `SetSlotVisible` is the authored `Render` flag and touches nothing but the enabled bit. A paused,
  disabled graph stands where it was left, so a slot coming back needs no rewind - and
  `RenderEffectSimulateJob` skips hidden slots entirely so their `EffectTimeData.CurrentTime` stays
  in step with the graph across the gap. Folding hiding into `Acquire`/`Release` made a strobing
  `Render` flag cost two `Reinit`s and a replay from zero every frame.
  **Nothing but the frame step budget (`_frameStepBudget`, from `EffectsGraphicsSettings
  .FrameStepBudget`) bounds a frame's total dispatch count** -
  `EffectTimeData.MaxStepsPerSegment` bounds one segment, and the pool multiplies it by the active
  count. Over budget, `Simulate` compresses every segment by one frame-wide factor: same duration,
  fewer steps. It cannot skip commands - `CurrentTime` has already moved, so an unplayed command
  desyncs the graph permanently.
  **THE WORLD GRAPH IS THE GAME'S, NOT A LEVEL'S, and that is a scope decision the format
  enforces.** `EffectCoreState.isLocal` picks which of the two assets a slot runs
  (`GetAssetIndex`), and nothing authored writes it: `EffectObjectCore` has no such field, so a
  level's particles are always local and ride their object's transform. `UniversalVFX_World.vfx`
  exists for debug work and the game's own in-world effects. The reason to keep it there is
  mechanical rather than tidy: **a world-space slot cannot be replayed.**
  `RenderEffectTransformsJob` writes a slot's transform once per frame and
  `EffectCommandBuffer.Playback` then issues every `Simulate` step of the replay under that one
  transform, so a moving world-space effect emits its whole window from where it stands NOW - a
  trail collapses into a burst. Local particles follow the transform, so they are unaffected. Every
  replay path is involved (a backward scrub, an edit's `ForceResimulate`, a long forward jump, a
  fresh slot's catch-up), and fixing it would need the historical transform per step, which the
  frame state does not carry. Anything that starts writing `isLocal = false` owns that problem.
  **Whether the graph exposes a property is cached per ASSET** (`EffectMath.GetSupportedMask`, two
  assets), and `_masks` stores the EFFECTIVE mask - what was really pushed - so the curve/gradient
  pool never sees a return without a matching get.
  **Slot identity is `ObjectId` *plus* `EffectControlData.StateVersion`** (`Core`'s
  `EffectInstancesGroup.StateVersions`, a content hash of the state - read that entry before assuming
  a write moves it) - an `ObjectId` alone never changes while the object stays
  in frame, so an edit of the effect's own data used to reach the graph only after the object left
  and re-entered the frame. A changed version re-pushes every property **and** sets
  `EffectTimeData.ForceResimulate`, since pushing properties into a graph that already played
  changes nothing on screen; the replay from zero is what makes the edit visible under a paused
  playhead. `ForceRefreshAll` (editor refresh, Undo/Redo) does the same thing by hand.
  **A graph's own particle randomness is seeded in `UpdateProperties`, on an identity change** -
  deliberately not in `AcquireSlot`. `resetSeedOnPlay` goes off once per pooled instance in
  `Construct`, and `startSeed` is written from `EffectControlData.RandomSeed` whenever a slot's
  `ObjectId` moves, so the `Reinit` that same branch queues latches it. Seeding on the way up instead
  missed every slot that changes hands **with the count unchanged** (one object leaves the frame as
  another enters, which is the ordinary case), leaving the newcomer replaying with its predecessor's
  seed. The seed itself is derived in `BuildInstancesJob` (which has the effect object's layer/start
  frame; the pool slot doesn't) and carried through as plain data.
  **Particle geometry (`ParticleMesh`) is a shape, not a mesh, until the last moment.**
  `EffectObjectCore.ParticleShapeId` (SDK) → `EffectCoreState.particleShapeId` (`Core`) →
  `EffectProperties.Core_ParticleShapeId`; only `EffectMath.SetEffect` resolves it, through
  `ShapeMeshRegistry.TryGetMesh`, because a `Mesh` is an engine object and cannot ride in a frame
  buffer. **`ShapeId.Square` - the quad - is the default and pushes NOTHING**, since the quad is
  what the graph is authored with; **`ShapeId.Null` is pushed and draws nothing**, the same verdict
  `MeshIds[i] == 0` reaches on the object path, and an id resolving to no mesh is deliberately
  indistinguishable from it. Null used to reset the override instead, which handed the slot back to
  the graph's quad and made "None" in the picker unreachable. What is pushed is
  `ShapeMeshRegistry.EmptyMesh` - one degenerate triangle, session-lived, registered under no id -
  because **`VisualEffect.SetMesh` throws `ArgumentNullException` on null**: a graph cannot be told
  "no mesh" the way an ECS slot can. The **texture** case next
  to it still resets, because there the graph's own default (a white map) *is* the neutral value.
  Two consequences of Null meaning something: `EffectDataPresetScriptable` seeds its own
  `_particleShapeGuid` with Square rather than `Empty`, and an `EffectState` deserialized out of a
  Unity asset arrives with `particleShapeId` at Null whatever the author set (the field is
  `[NonSerialized]` - a `Guid` cannot live in a struct jobs read), which is why `Services.Shared`'s
  `AvatarData.Idle` restores the default explicitly for all three avatar effects.
  It is in `GpuResourceMask` alongside
  texture/curve/gradient: `SetMesh` rebinds a vertex/index buffer, so it must never ride the
  per-frame dirty path. The mesh's UV channel is what makes the texture land on a particle the way
  it lands on an object - see `Core`'s CLAUDE.md on `ShapeMeshUtils.CreateMesh`.
- **A track's volume is a PRODUCT, resolved in `BuildAudioJob`**: its keyframed curve
  (`Audio.VolumeStates`, randomizable like any other value track) times the track's own constant
  fader (`AudioInstance.Volume`, from the SDK's `LevelTrack.Volume`). Both live in `[0, 1]`, so the
  result does too and nothing clamps afterwards. `AudioProvider` reads only the product
  (`FrameAudio.Volumes`) and knows nothing about either half - its own `Muted` override is the third,
  editor-only tier and deliberately bypasses the array rather than writing into it.
- **`AudioProvider`** - mirrors `FrameAudio` onto a fixed pool of `AudioSource`s +
  `AudioMixer`/`AudioMixerGroup`. Sync is **two-tier**, decided per track by `Models/Audio/
  TrackTimeControl` (a pure struct, no `AudioSource` in it, covered by `Tests/TrackTimeControlTests`).
  **`AudioSource.time` is never read** - it updates once per audio buffer (~21ms) and reports the
  START of that buffer, so per frame it is a staircase offset from the truth, and comparing it to a
  smooth game clock yields a sawtooth that periodically crosses any threshold and fires a hard seek
  (heard as the audio stuttering every few frames; two rewrites chased that number before the signal
  itself turned out to be the problem). Instead the source's position is INTEGRATED from
  `AudioSettings.dspTime` - the same clock playback advances on - by re-anchoring
  `(dspTime, clipTime, pitch)` every frame. Drift is `predicted - estimate`: past
  `AudioGraphicsSettings.ResyncJumpTime` on the RAW value it hard-seeks (a scrub or loop wrap must
  not be averaged away), and a smoothed value rides a `PitchCorrection` multiplier on the source's
  pitch otherwise - smoothed because `dspTime` is itself buffer-quantized, and feeding that jitter
  into the rate would wobble the pitch at frame rate. Those three (plus `SyncDeadZone`) reach the
  struct as one `TrackSyncSettings`; the loop's own gain (`DriftSmoothing`) stays a private const,
  since a wrong value there makes it oscillate rather than makes it tighter. **The dead zone
  defaults wide (20ms)**: any pitch other than exactly 1 puts Unity's resampler in the signal path,
  so under a healthy level clock the correction never engages and the resampler stays out of it -
  and `PitchCorrection = 0` disables it outright, leaving the hard reseek as the only correction. When it *did* engage continuously, the cause was
  never in this folder - `Services.GameEditor`'s timeline cursor was writing `PlayData.timeLevel`
  back snapped to the frame grid ~30×/s (see `TimeArrowDrawer.SetFrameWithoutNotify`), which made the
  level clock itself run ~15% slow. **While paused it compares against the last position
  IT applied**, not against the source - a paused source's `time` is buffer-quantized, so a one-frame
  scrub is invisible in it, and on the pause frame itself nothing moved, which is what keeps pausing
  from firing an audible scrub burst. Effective pitch is `data.Speed * FrameAudio.Speeds[i] *
  correction`, so it legitimately reaches past ±4 (Unity's own ±3 is an inspector slider, not an API
  bound). **`FrameAudio.AudioLocalTimes` is not a clip position** - it is how far the track has
  travelled into its clip from its own starting edge, and `ToClipTime` finishes the conversion here
  because a reversed track (`LevelTrack.Speed < 0`) starts at the clip's END, which only the provider
  can know (`clip.length` is a resource property; a job never sees one). Four invariants that each
  fix a real bug, the first of them silently: **a position is only ever written AFTER `Play()`, and
  `Play()` is only called on a source that isn't already running** (`SeekPlaying`) - `AudioSource
  .Play()` restarts a playing source from zero and throws away a `time` written just before it, so
  the write-then-play order left the source replaying its first audio buffer forever while the level
  clock ran off, which then read as an ever-growing desync and re-seeked it every single frame.
  Beyond that: pool slots are keyed by `FrameIds.AudioIds[i]`
  and not by `AudioResourceId` alone (the dense index is reassigned as tracks enter/leave a frame),
  `AudioSource.isPlaying` is only trusted as a self-stop signal when `_played[i]` says it should be
  running (`isPlaying` is false for a PAUSED source too), and `UnPause` is never used - a start is
  always `time = predicted; Play()`. Scrub bursts carry a version stamp plus the provider's
  `CancellationTokenSource`, so one can never pause a track that has legitimately resumed or touch a
  destroyed source.
- **`PostProcessingProvider`** - main-thread bridge from `FramePostProcessing` into a real
  `UnityEngine.Rendering.Volume`/`VolumeProfile` (Bloom, ChromaticAberration, Vignette,
  LensDistortion, FilmGrain, MotionBlur, ColorCurves, LiftGammaGain, ShadowsMidtonesHighlights,
  WhiteBalance, plus `AnalogGlitchVolume`/`DigitalGlitchVolume` from the vendored `URPGlitch`
  package - a plugin dependency not otherwise mentioned in this file). Force-overrides every
  parameter once at construction, then only writes `.value` per frame thereafter. `Enabled` drives
  `Volume.weight`; `ForceDisabled` mirrors `AudioProvider`'s mute flag / `LevelPlayer.PostProcessingActive`.
  **`Enabled` also mirrors onto the camera's `UniversalAdditionalCameraData.renderPostProcessing`**,
  because a weight-0 volume only silences the *effects* - URP still schedules its color-grading LUT
  and UberPost passes, and every `ScriptableRendererFeature` gated on `postProcessEnabled` (both
  `URPGlitch` ones) still runs, so the menu paid several full-screen passes per frame for a stack
  that resolved to defaults. That flag also owns FXAA/SMAA, dithering and Stop NaN - all off on this
  project's camera, which is the only reason the mirroring is visually free.
- **`OverlapDetectionProvider`** - player-vs-shape collision entry point,
  `IObservable<CollisionResult> IsCollided`. Also exposes three **static** helpers used elsewhere in
  the codebase for ad-hoc queries outside the per-frame gameplay path: `CollideShapes(point,
  radius, ...)`, `CollideShapes(point, ...)` (no radius), `PickAll(point, ...)`. The two
  `CollideShapes` schedule over `FrameIds.ShapeSpace`, **not** over `[0, ShapeInstanceCount)` - the
  shape index space is partitioned, and a plain count loop would walk the opaque range only, silently
  making every transparent object non-collidable (see below).
- **`PickAll` is the editor's picker and is a different question**, which is why it has its own job
  (`PickObjectsJob`) and its own result type (`PickResult`, id + layer) rather than sharing the
  damage path's. It walks every INSTANCE, not the shape space; it skips inactive objects, reading the
  same `GlobalActiveMasks` the damage jobs do; and it returns its results **sorted front to back**,
  since that order is a property of the answer rather than of whoever asked. It **was** AABB-only by
  decision, and real geometry reversed that: a library that is mostly slices and rings means a rect
  is mostly padding, so a click landed on whatever object's empty corner sat in front. A ShapeObject
  now answers with its **drawn shape OR its collider** - neither derives from the other, so a
  telegraph beam and an invisible wall are both clicked by what they are - everything else answers
  with its rect, and so does a shape whose two ids resolve to no triangles at all (Null, or dangling:
  nothing is drawn for it either, and selectability is not lethality). **An EFFECT answers with the
  box its particles occupy**, handed in per click by `EffectsProvider.CollectBounds`: its rect went to
  zero when an empty `Sizes` track stopped meaning a unit square, and it was never what an author aims
  at there anyway. That one branch is also the only picking rule that is not a pure function of the
  model - bounds come from the simulation's current state. The AABB stays the broadphase
  in every branch, which is exact rather than conservative since geometry is fitted to its own
  bounding box. `GameEditorSettings.Selection.PickInvisibleAABB` (off) restores the old whole-rect behaviour.
- **`TextsProvider`** vs **`TextCharacterCache`** - easy to conflate. `TextsProvider` renders
  per-frame `TextObject` instances (pool sized `FrameCapacities.Texts`), driven every `Simulate`.
  `TextCharacterCache` is the font **glyph atlas warm-up cache** (keyed by `FontResourceId`), driven
  directly by `LevelPlayer` at construction/`ClearLevel` - not part of the per-frame pipeline. It
  reads the level's own `LevelHints.FontCharacters` and never computes anything: an absent or
  empty set means "warm nothing for this font", and text renders identically without it.
  - **`TextsProvider` holds two `PagedBufferManaged<char>`** (`Shared.Collections`), one slot per
    pool index, slot length `ValueRules.MaxGameString`: `_source` is what the author typed, `_output`
    is what is drawn. They cannot be one buffer - the per-frame string operations are lossy, so
    composing in place would consume the source the next frame still reads. **Paged is load
    bearing**: `UniTextBase.SetText(char[], start, length)` *retains* the array, so a flat buffer
    reallocated on growth would leave every live `UniTextWorld` reading a dropped one.
  - **A string is copied only when a slot changes hands or its text version changes**
    (`_slotOwners`/`_slotVersions` against `LevelState.Texts`, copied in at the top of every `Apply`) -
    a settled frame copies nothing, and so does retyping a string into the same characters, since a
    version is that entry's content hash.
    `BuildInstancesJob` writes only the owning `ObjectId` into `TextInstancesFrameGroup
    .TextObjectIds`; a job cannot touch a managed string.
  - **A third buffer holds the appearing masks** (slot `TextRules.MaxAppearingMask`), refreshed by
    the same trigger - the mask is a string, so it cannot live on the unmanaged `TextInstance` and
    rides in `TextsGroup`'s entry beside the text.
  - **`TextComposeJob`** (`IJobParallelFor`, Burst) turns each `_source` slot into its `_output` slot
    and reports the drawn length - an *output*, since a fill operation shortens the text. It applies
    **appearing then fillment**, and both predicates are asked about the ORIGINAL index and length,
    so moving the fill can never reshuffle which characters are masked.
    **It walks CHARACTERS while both counts count CODE UNITS**, and the split is deliberate: a
    surrogate pair is decided by its LEAD unit's index and written whole (`SurrogateUtils`), so no
    effect can emit half a character - but `keep`/`hidden` stay a fraction of the code-unit length,
    because re-basing them would change what an authored 0.5 shows. A new `TextFillDirection` or
    `TextAppearingMode` inherits that guarantee for free, since the predicates never see the
    continuation unit. The same walk runs over the MASK, so a hidden character costs one whole mask
    character and an astral mask works; that is also the one path that can make the output LONGER
    than the source, which is why the writes are bounded by `Output.SlotLength`. Combining marks are
    still split - `Docs/Issues/PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §7 prices that out. Its per-character random
    draws (`RandomTracks.Object_TextAppearingOrder`/`Glyph`) are keyed at **`FrameRules.NoFrame`** -
    deliberately no frame at all - not at the
    playhead - that is what makes the hidden set a property of the object, so raising the value
    resolves the text instead of reshuffling it every frame. `GetShake` is the engine's one
    deliberately frame-dependent draw; this is the opposite case. The `RandomSource` reaches the job
    through `TextFrameData`, because only `BuildInstancesJob` can compute an effective layer.
    Scheduled and completed inside `Apply`, and that placement is a requirement: UniText retains the
    output pages and meshes them later in the frame, so the next frame's job must not start first.
    Never move it into `LateUpdate` or defer it past `Apply`.
- **`EffectPropertyPool<T>` is gone.** It existed to materialize a managed `AnimationCurve`/
  `Gradient` per slot out of unmanaged state; curves now live in `LevelState.Curves` as
  real objects keyed by `EffectId`, shared by every slot playing that effect, so there is nothing to
  pool and nothing to hand back. `EffectMath.SetEffect` takes the registry and an `EffectId`
  (carried on `EffectControlData`) instead.
