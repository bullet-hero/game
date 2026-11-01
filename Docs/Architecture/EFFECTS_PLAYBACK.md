# Effects playback: the VFX Graph pool

Split out of `Assets/Code/GamePlayer/AGENTS.md` and `Assets/Code/GamePlayer/Providers/AGENTS.md`,
which keep the summary and link here.

What was tried, measured and refuted on this subsystem - the device hang, the saturated GPU, the
empty graphs, the circle emitter, the one-shot spawn, the effect space - is
`Docs/Issues/EFFECTS_HISTORY.md`. This file is how the pool works now. The frame state it reads is
`FRAME_SIMULATION.md`.

## The two `.vfx` assets cost per frame whatever the simulation does

The numbers on them are load bearing. `UniversalVFX_Local`/`UniversalVFX_World` are the only two
graphs the pool instantiates, and their per-frame passes dispatch over the system's **capacity**, not
over its live particle count. Two settings therefore decide what a heavy scene costs before any
content does.

- **`capacity` is 1024.** It was **32 768** - exactly `EffectRules.ParticleCount_Max`, i.e. the graph
  was cut for the largest number the format allows rather than for anything authored. Real content
  asks far less: weathergirl's heaviest effect is **500** particles (median 172 over 173 authored
  values), volcano's is **130** (median 13), and `ParticleCount_Default` is **10**. At 32 768 the
  mobile pool's 32 recommended slots processed a million particle slots every frame to carry a few
  hundred.
- **`EffectRules.Core.ParticleCount_Max` is 1024 too**, so the format permits exactly what a graph
  holds. The two are one number in three files and `EffectGraphCapacityTests` is what fails if they
  drift; `RuleInRange` repairs itself by clamping, so a level authored above the old ceiling comes
  down through `ValidateAndFix` rather than breaking.
- **`m_CullingFlags` is 0 (`CullNone`) on both graphs**, pinned by
  `EffectGraphSpaceTests.Graph_NeverCullsItsSimulation`. VFX Graph's camera cull dropped the
  hand-driven `Simulate` of an off-screen emitter for good, so a level's effect never spawned unless
  the camera already saw it (`Docs/Issues/EFFECTS_HISTORY.md` §6 of EFFECT_SPACE_FIXES), and
  visibility is already decided upstream (`SetEffectsActive`), so a second cull only drops work the
  pool asked for.
- **What `CullNone` costs** (measured in the round that set both to 3, `EFFECTS_HISTORY.md` §5a): it
  means "always recompute bounds and simulate", regardless of visibility, which is why effects cost
  the same **while the game is paused**: `Construct` sets `effect.pause = true` so the level's own
  clock is the only thing that advances a graph, but pause stops only the update pass. The automatic
  bounds pass (`boundsMode: 2`) and the sort (`needsOwnSort: 1`) run per frame per instance over
  capacity and ignore it entirely. The graph editor raises exactly this warning and it is silenced -
  `m_UIIgnoredErrors` carries `CullingFlagAlwaysSimulate`.
- **Measured**: a Snapdragon realtime capture of the heavy weathergirl scene had the GPU at 99.96%
  utilization with `% Shaders Busy` 94.19% and **`% Time Compute` 86.86%** against 5.88% fragment and
  7.27% vertex - i.e. neither fill nor draw, and not the CPU either (`PostLateUpdate.VFXUpdate` was
  1.04 ms). Bandwidth was idle (`GPU % Bus Busy` 6.63%, `% Stalled on System Memory` 0.28%). Overdraw
  was ~2x, which is unremarkable. Anything measured on this subsystem should be read against those,
  not against a step count.
- **CAPACITY IS WHAT FIXED IT**, confirmed on device: the lag is gone. Culling shipped in the same
  build and its own contribution was never separated, so it stays unmeasured rather than proven.
- **AND IT WAS VERY NEARLY NOT TRIED.** `Docs/Issues/EFFECTS_HISTORY.md` §5 - "Hypotheses ruled out by
  measurement, do not re-test these" - carries "Particle capacity. 32 768 -> 512 changed nothing".
  That line is TRUE. It was ruled out against a device-level driver kill
  (`IOCTL_KGSL_GPU_COMMAND errno 71`, process death) whose cause was `EffectCoreState.render` wired
  into the `alive` attribute; capacity did not stop the device dying because capacity was not what
  killed it. A ruled-out hypothesis is only ruled out against THE FAILURE IT WAS TESTED ON, and this
  was a different failure - nothing crashed, the GPU was simply saturated.
- **`boundsMode: 2` (Automatic) is the next lever** if one is needed: the bounds pass runs for every
  visible effect, while this assembly already computes every effect's transform itself
  (`RenderEffectTransformsJob`) and could supply bounds without asking the GPU. **The editor READS
  that pass** - `EffectsProvider.CollectBounds` hands `Renderer.bounds` to the picker so an effect is
  clicked by its particles rather than by its rect (`SHAPE_RENDERING.md`) - so switching it off is not
  free: Manual or Recorded bounds report a constant box wherever the particles actually are, and the
  pick would follow the box.
- **AN EFFECT'S TRANSFORM DOES NOT TAKE ITS RECT.** `RenderEffectTransformsJob` writes through
  `RectTransform2D.ApplyToNoSize`, so `localScale` is the object's `scale` alone and its `size`
  reaches nothing but the anchoring of its children and the editor's own hit-testing. A quad IS its
  rect; a particle system is not, and an empty `Sizes` track reads as zero (`KEYFRAME_FALLBACKS.md`),
  which through the ordinary `ApplyTo` would collapse every effect authored so far into a point.

## `EffectsProvider`

The VFX Graph analog of `ShapesProvider`: pool of `FrameCapacities.Effects` VFX GameObjects. `Apply`
pipeline: `SetEffectsActive` → `SyncRender` → schedule `RenderEffectTransformsJob` over the active
`TransformAccessArray` → `UpdateProperties` (push changed `EffectProperties`; only re-pushes *all*
properties when the pool slot's effect identity changed, otherwise only the incremental
`EffectUpdateMasks` dirty bits - an important perf invariant) → schedule `RenderEffectSimulateJob`
(builds an `EffectCommandBuffer` per effect) → `Simulate` (main-thread
`VisualEffect.Simulate`/`Reinit`/`SendEvent` playback).

- **Three slot operations, not two, and conflating them is a real regression**: `AcquireSlot`/
  `ReleaseSlot` are the pool's own count changing (seed, `Reinit`, identity and clock reset), while
  `SetSlotVisible` is the authored `Render` flag and touches nothing but the enabled bit. A paused,
  disabled graph stands where it was left, so a slot coming back needs no rewind - and
  `RenderEffectSimulateJob` skips hidden slots entirely so their `EffectTimeData.CurrentTime` stays
  in step with the graph across the gap. Folding hiding into `Acquire`/`Release` made a strobing
  `Render` flag cost two `Reinit`s and a replay from zero every frame.
- **Nothing but the frame step budget (`_frameStepBudget`, from `EffectsGraphicsSettings
  .FrameStepBudget`) bounds a frame's total dispatch count** - `EffectTimeData.MaxStepsPerSegment`
  bounds one segment, and the pool multiplies it by the active count. Over budget, `Simulate`
  compresses every segment by one frame-wide factor: same duration, fewer steps. It cannot skip
  commands - `CurrentTime` has already moved, so an unplayed command desyncs the graph permanently.
- **THE WORLD GRAPH IS THE GAME'S, NOT A LEVEL'S, and that is a scope decision the format enforces.**
  `EffectCoreState.isLocal` picks which of the two assets a slot runs (`GetAssetIndex`), and nothing
  authored writes it: `EffectObjectCore` has no such field, so a level's particles are always local
  and ride their object's transform. `UniversalVFX_World.vfx` exists for debug work and the game's
  own in-world effects. The reason to keep it there is mechanical rather than tidy: **a world-space
  slot cannot be replayed.** `RenderEffectTransformsJob` writes a slot's transform once per frame and
  `EffectCommandBuffer.Playback` then issues every `Simulate` step of the replay under that one
  transform, so a moving world-space effect emits its whole window from where it stands NOW - a
  trail collapses into a burst. Local particles follow the transform, so they are unaffected. Every
  replay path is involved (a backward scrub, an edit's `ForceResimulate`, a long forward jump, a
  fresh slot's catch-up), and fixing it would need the historical transform per step, which the
  frame state does not carry. Anything that starts writing `isLocal = false` owns that problem.
- **Whether the graph exposes a property is cached per ASSET** (`EffectMath.GetSupportedMask`, two
  assets), and `_masks` stores the EFFECTIVE mask - what was really pushed - so the curve/gradient
  pool never sees a return without a matching get.
- **Slot identity is `ObjectId` *plus* `EffectControlData.StateVersion`** (`Core`'s
  `EffectInstancesGroup.StateVersions`, a content hash of the state - read that entry before assuming
  a write moves it). An `ObjectId` alone never changes while the object stays in frame, so keyed on
  it alone an edit of the effect's own data reaches the graph only after the object leaves and
  re-enters the frame. A changed version re-pushes every property **and** sets
  `EffectTimeData.ForceResimulate`, since pushing properties into a graph that already played changes
  nothing on screen; the replay from zero is what makes the edit visible under a paused playhead.
  `ForceRefreshAll` (editor refresh, Undo/Redo) does the same thing by hand.
- **A graph's own particle randomness is seeded in `UpdateProperties`, on an identity change** -
  deliberately not in `AcquireSlot`. `resetSeedOnPlay` goes off once per pooled instance in
  `Construct`, and `startSeed` is written from `EffectControlData.RandomSeed` whenever a slot's
  `ObjectId` moves, so the `Reinit` that same branch queues latches it. Seeding on the way up instead
  missed every slot that changes hands **with the count unchanged** (one object leaves the frame as
  another enters, which is the ordinary case), leaving the newcomer replaying with its predecessor's
  seed. The seed itself is derived in `BuildInstancesJob` (which has the effect object's layer/start
  frame; the pool slot doesn't) and carried through as plain data.
- **`EffectPropertyPool<T>` is gone.** It existed to materialize a managed `AnimationCurve`/
  `Gradient` per slot out of unmanaged state; curves live in `LevelState.Curves` as real objects
  keyed by `EffectId`, shared by every slot playing that effect, so there is nothing to pool and
  nothing to hand back. `EffectMath.SetEffect` takes the registry and an `EffectId` (carried on
  `EffectControlData`) instead.

## Particle geometry (`ParticleMesh`) is a shape, not a mesh, until the last moment

`EffectObjectCore.ParticleShapeId` (SDK) → `EffectCoreState.particleShapeId` (`Core`) →
`EffectProperties.Core_ParticleShapeId`; only `EffectMath.SetEffect` resolves it, through
`ShapeMeshRegistry.TryGetMesh`, because a `Mesh` is an engine object and cannot ride in a frame
buffer.

- **`ShapeId.Square` - the quad - is the default and pushes NOTHING**, since the quad is what the
  graph is authored with; **`ShapeId.Null` is pushed and draws nothing**, the same verdict
  `MeshIds[i] == 0` reaches on the object path, and an id resolving to no mesh is deliberately
  indistinguishable from it. Resetting the override on Null instead hands the slot back to the
  graph's quad and makes "None" in the picker unreachable.
- What is pushed is `ShapeMeshRegistry.EmptyMesh` - one degenerate triangle, session-lived,
  registered under no id - because **`VisualEffect.SetMesh` throws `ArgumentNullException` on null**:
  a graph cannot be told "no mesh" the way an ECS slot can. The **texture** case next to it still
  resets, because there the graph's own default (a white map) *is* the neutral value.
- Two consequences of Null meaning something: `EffectDataPresetScriptable` seeds its own
  `_particleShapeGuid` with Square rather than `Empty`, and an `EffectState` deserialized out of a
  Unity asset arrives with `particleShapeId` at Null whatever the author set (the field is
  `[NonSerialized]` - a `Guid` cannot live in a struct jobs read), which is why `Services.Shared`'s
  `AvatarData.Idle` restores the default explicitly for all three avatar effects.
- It is in `GpuResourceMask` alongside texture/curve/gradient: `SetMesh` rebinds a vertex/index
  buffer, so it must never ride the per-frame dirty path. The mesh's UV channel is what makes the
  texture land on a particle the way it lands on an object - see `Core`'s notes on
  `ShapeMeshUtils.CreateMesh`.

## Replay: `EffectTimeData`

`Models/Effects/EffectTimeData.cs` is how a scrub is turned into `Simulate` calls, and the one place
where playback quality is traded against step count.

- **A replay covers the last `LifetimeMax` seconds, not the whole history**
  (`GetReplayWindow`/`GetReplayStart`): a particle older than its own lifetime is gone, and
  `Core_Loop` gates both of the graph's spawners (constant rate when set, one burst at zero when
  not; see the asset's `Loop` parameter), so a looping effect's window is stationary and a one-shot
  past its lifetime replays *nothing at all*. Replaying the whole history made the distance
  simulated grow with the playhead, and since VFX Graph spawns one `Simulate` step's worth of
  particles at a single age, the resulting coarse step collapsed a spawn stream into same-age
  packets - read on screen as the effect losing its randomness, though the graph's own
  per-particle draws (all 8
  `Operator.Random` nodes are PerParticle, non-constant, and feed only `Initialize`) were never
  involved. `LifetimeMax = 0` means "unknown" and keeps the full replay. The same window turns a long
  forward jump into a replay too - everything alive dies inside such a jump anyway.
- **The step budget is split by what a coarse step COSTS, not by how often the path runs.**
  `EffectTimeData.ReplayStepBudget` (from `EffectsGraphicsSettings.ReplayStepBudget`, 32 by default,
  reaching the pool through `LevelPlayer.ApplyGraphicsSettings`) covers every replay - an edit's, a
  backward scrub's, a long forward jump's, and a catch-up on a slot sitting at `CurrentTime == 0`
  (freshly acquired, or scrubbed out of its span and back in): all of those rebuild the graph from
  empty, so every step is a spawn cohort and quantizing them returns the whole stream as that many
  visible packets. `MaxStepsPerSegment` (10) is left to a catch-up on a graph that is genuinely
  mid-flight, where a coarse step costs one gap in an otherwise intact stream - that is also the path
  the GPU feedback-spiral cap was written for, and the reason it stays a constant while the replay
  budget is a setting.
- **The pool's per-frame ceiling is a setting too** (`EffectsGraphicsSettings.FrameStepBudget`, 256
  by default, held as `EffectsProvider._frameStepBudget` and passed to `EffectCommandBuffer
  .GetCompression`): the replay budget decides how one effect LOOKS, this one decides what the worst
  frame COSTS, and a device that cannot afford the accuracy lowers either.
- **Head and tail.** Whatever the budget, that path splits into a coarse `head` (step quantized to
  `TargetDeltaTime * 2^k`, aligned to zero, capped by a step budget derived from
  `MaxScrubTime / TargetDeltaTime`) and an exact `tail` (the last `MaxScrubTime` seconds, always at
  the real step). Both properties are load bearing: the quantized head is what makes two
  neighbouring scrub targets share their commands (an unquantized step made every frame of a
  backward scrub a different simulation, so the particles reshuffled at random), and the exact tail
  is what keeps what's actually on screen matching normal forward playback. `MaxScrubTime` therefore
  means "length of the exact zone", not "far/close threshold" - `EffectCommandBuffer` holds up to
  `MaxSegments` of them, since a stop event splits the path in two and each half carries its own head
  and tail.

## Adding an effect property

The packed-struct machinery (`EffectProperties`, `Data2Property`/`Property2Data`) is
`FRAME_SIMULATION.md`, "Conventions". **A new effect property must be added in six places**:

1. this struct (a field plus its offset);
2. `EffectProperties.SetElements`' `Add(dataIndex, offset, index)` row;
3. `EffectMath.GetEffect*` (population **in every branch** - a shape branch that skips a field
   inherits whatever the previous shape left in it);
4. the `Mask.Set` line beside it;
5. `Core`'s `EffectGameStatic` (shader id + `Index_*` + table row) plus `Core`'s `EffectDefaults` if
   the property needs a non-scalar default (a job may read THAT type and never `EffectGameStatic`,
   whose static constructor calls `Shader.PropertyToID` and is therefore Burst-poison - see `Core`'s
   notes);
6. **both** `.vfx` assets, which are matched by NAME rather than by index.

Before adding one, check whether an existing generic slot in the matching `*State` is free for the
variant you are extending - `EffectShapeState`'s are shared on purpose (see `Core`'s notes), and
reusing one costs no index at all, which also keeps `RandomTracks.Effect` stable for existing levels.
