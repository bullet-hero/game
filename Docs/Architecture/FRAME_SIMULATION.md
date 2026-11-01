# Frame simulation: the `GamePlayer` engine

Split out of `Assets/Code/GamePlayer/AGENTS.md`, which keeps the summary and links here.

`GamePlayer` (asmdef, `allowUnsafeCode: true`) is the runtime level-playback/simulation engine:
Unity Jobs + Burst + DOTS (`Unity.Entities`) over `Core`, `Shared`, the SDK and the vendored
`vertoker.UnityIntervalTree`/`vertoker.CollisionDetection2D` packages. It is consumed by
`Services.Game` (playback) and `Services.GameEditor` (in-editor preview simulation) and depends on
neither; `GameEditor` (the editing-domain asmdef) depends only on `Core`/`Shared` and never on this.

The neighbouring documents: `SHAPE_RENDERING.md` (the opaque/transparent split, collision, picking,
Colliders Only), `EFFECTS_PLAYBACK.md`, `AUDIO_PLAYBACK.md`, `TEXT_RENDERING.md`. Who drives this
engine (load, trim, tick) is `LEVEL_PLAYBACK.md`.

## Composition root

- `LevelPlayer.cs` - the entry point of the assembly. Owns and wires `LevelFrameState`,
  `LevelFrameStateBuilder`, and every `Providers/*` (including a `UnityEngine.Rendering.Volume`
  constructor param feeding `PostProcessingProvider`, exposed as a `PostProcessingActive` get/set).
  Single per-frame API: `Simulate(ref LevelState state, FrameData data)`. `ClearLevel()` resets text
  cache + audio; `Dispose()` tears down every provider + `LevelFrameState`'s `Allocator.Persistent`
  native containers.
- `LevelPlayerSettings.cs` - `ScriptableObject` tunables: two `Models/LevelCapacityProfile` blocks
  (Desktop/Mobile, picked by `Application.isMobilePlatform`) plus `MaxChildInherit` (16, parent-chain
  depth cap for `BuildInstancesParentingJob`'s `stackalloc`). **Its assertion message stays a
  literal** - an interpolated one allocated a string per chain step per frame, a gen0 GC every few
  seconds, a periodic multi-10ms stall. `Recommended` is the startup size, `Maximum` the per-device
  hard ceiling **derived** from the profile's parameters + `SystemInfo.systemMemorySize` (see "Frame
  capacities" below), `Resolve(requested)` clamps into that range.

## Frame capacities

Per-frame buffers are **not** one number. `Models/FrameCapacities.cs` is a six-field struct
(`Instances`/`ShapesOpaque`/`ShapesTransparent`/`Effects`/`Texts`/`Tracks`, plus the derived
`ShapesTotal`), each family sized independently: an instance slot is a few hundred bytes of native
memory, but an effect or text slot also owns a real GameObject (VFX graph instance /
`UniTextWorld`), so growing them in lockstep with the object count would instantiate thousands of
objects nobody needs.

**The two shape families cannot borrow from each other** - they are separate entity archetypes
(`SHAPE_RENDERING.md`), so a level that fits in `ShapesTotal` can still overflow one of them. Both
are sized from `LevelHints.Limits.ShapesOpaque`/`ShapesTransparent`, both get their own `Required*`
counter, and their sum should exceed what the single old `Textures` number was.

Capacity changes at three points, all of them going through `LevelPlayer`:

1. **Preallocation** - `PlayerService.InitLevel` measures the level's heaviest frame
   (`BH.SDK.Utils.LevelCapacityUtils.GetPeakUsage`, raised by the level's own advisory
   `LevelHints.Limits` hint and a reserve for inframe objects) and calls
   `LevelPlayer.EnsureCapacity`.
2. **Emergency growth** - `Simulate` checks `FrameIds.HasOverflow` right after `Build`; if the frame
   didn't fit it grows by `LevelCapacityProfile.GrowthFactor` and **rebuilds the same frame once**,
   so the frame still renders in full. Reported as a warning during playback, as a plain log inside
   the editor (`LevelPlayer.RoutineCapacityGrowth`, set by `Services.GameEditor`'s `EditorService`).
   At the ceiling it reports once (`CapacityLimitReached`, surfaced to the player by `PlayerService`
   through `UserLogger`) and keeps playing with the excess objects dropped - it must never crash.
3. **Reset** - `PlayerService.DisposeLevel` calls `ResetCapacity()`, the only path that shrinks.

**Overflow is always handled, never assumed away.** `BuildIdsJob` queries the interval indices
(`NativeIntervalIndex.Query`, which only writes into a `NativeList`) into self-growing scratch lists
(`IdsFrameGroup.QueryScratch`/`AudioQueryScratch`) instead of straight into `Ids` - the vendored tree
it replaced had a `NativeArray` overload with no bounds check at all - then copies only what fits and
records the exact demand into `Counts`' `Required*` slots. Each dense per-type index space is clamped
separately; an object that doesn't fit gets `FrameIndex.Invalid` written into its `Index2XIndex`
slot, and `BuildInstancesJob`/`BuildInstancesParentingJob` skip those. Any new consumer of
`Index2ShapeIndex`/`Index2EffectIndex`/`Index2TextIndex` must check for `FrameIndex.Invalid` too.

## The by-value render cache, and its four ends

**`RenderInstancesSystem` caches `IdsFrameGroup`/`ShapeInstancesFrameGroup` by value** (the only
place in the codebase that does), and that cache has **four** ends, all of them `ShapesProvider`'s.
Keep all four if you add another by-value holder.

- **Rebind on reallocation.** After any realloc the cached handles point at freed memory, so
  `ShapesProvider.EnsureCapacity` rebinds unconditionally whenever anything changed
  (`FrameCapacityChange.Any`).
- **Unbind on teardown.** Without a counterpart to `Init`, nothing sets `_initialized` back to false:
  once a level had been played, the system went on scheduling `RenderShapeInstancesChunkJob` over
  the disposed frame state on **every** `PresentationSystemGroup` tick for the rest of the session.
  `RenderInstancesSystem.Shutdown` is that counterpart, called from `ShapesProvider.Dispose` (before
  `DestroyEntity`, which is a structural change and therefore syncs any job already in flight) and
  from `OnDestroy` (a world can go away without the provider). It is idempotent.
- **`LevelPlayer.Dispose` disposes every provider BEFORE `LevelFrameState`.** The other order tears
  every provider down against freed buffers; the by-value cache is only what made the general rule's
  violation visible.
- **Complete before the free.** The three above cover the HANDLES; none of them covers the job
  already **in flight**. `RenderShapeInstancesChunkJob` is the only thing in this assembly that is
  scheduled and never `.Complete()`d - `PresentationSystemGroup` owns its completion - and it holds
  `ShapeMatrices`/`ShapeVisibles`/`MaterialIds`/`MeshIds` by value, so a reallocation frees exactly
  what a running job is reading. The free happens inside `LevelFrameState.Resize`/`EnsureCapacity`,
  *before* `ShapesProvider` is called at all, so the sync cannot live in `EnsureCapacity` - by then
  the memory is gone. `ShapesProvider.CompleteRenderJobs` is the counterpart and **`LevelPlayer`
  calls it first in both capacity paths**. It resolves only this system's `Dependency`, not every
  tracked job in the world. `Dispose` does not need it: it unbinds, then `DestroyEntity` (a
  structural change, therefore a sync point), all before `LevelFrameState` goes.
  **It is invisible without Burst.** The Editor has `ENABLE_UNITY_COLLECTIONS_CHECKS`, so the safety
  system either throws or forces the sync itself; a player has neither, and the first build ever to
  define `BH_USE_BURST` (see root `AGENTS.md`; it was once a hand-flipped rename that was always
  forgotten) turned the missing sync into a hard crash on loading a level while another was playing.

## Per-frame pipeline

`LevelPlayer.Simulate` does two steps.

**Step 1 - Build** (`LevelFrameStateBuilder.Build`, all on `Unity.Jobs`, `.Complete()`d before
returning):

1. Phase A, four independent jobs combined via `JobHandle.CombineDependencies`: `BuildIdsJob` (which
   ids are alive this frame, from the `Frame2Id`/`Audio2Id` interval trees), `BuildThemeJob`
   (resolves the active theme into `FrameTheme`, a `ThemeMatrix` - see "Theme-referenced colors"
   below), `BuildCameraJob`, `BuildPlayerJob`.
2. Phase B, gated by `FrameIds.HasIds`/`HasAudioIds`: `BuildCameraColorJob` (theme-aware level
   background color → `FrameBackground`) and `BuildPostProcessingJob` (→ `FramePostProcessing`)
   always run together whenever *either* id set is present, alongside `BuildAudioJob` (only if
   `HasAudioIds`) and/or `BuildInstancesJob` (only if `HasIds`) - 4 jobs combined when both id sets
   are present, 3 when only one is. **If neither id set is present, none of these four jobs run** -
   `FrameBackground`/`FramePostProcessing` silently keep last frame's stale value on a fully-empty
   frame (e.g. before any level content has started).
3. Phase C: `BuildInstancesParentingJob` runs after `BuildInstancesJob` (needs its local transforms,
   so only when `HasIds`) - walks each instance's parent chain and writes global
   transforms/visibility, and as a phone-perf special case also writes `ShapeMatrices`/`ShapeVisibles`
   inline. This is intentionally conservative sequencing - don't reorder without re-checking the data
   dependencies above.

**Step 2 - Apply** (main thread, against the now-populated `LevelFrameState`):
`_effectsProvider.Apply` → `_textsProvider.Apply` → `_postProcessingProvider.Apply` →
`_audioProvider.Apply` (only when time/speed/play actually changed) →
`OverlapDetectionProvider.ForceUpdateData` (only when `FramePlayerData.Collision` is set).

**The audio half can follow a second clock**: while `LevelPlayer.StartAudioClock` runs, the audio id
query (`BuildIdsJob.AudioFrame`), `BuildAudioJob` and `AudioProvider` see a `FrameData` at real time
read off `dspTime` (one sample shared with `AudioProvider.Apply`), speed 1, playing - whatever the
caller simulates. Only the editor's video export uses it. Cost: the clock is sampled once per
`Simulate`, so keyframed volume, pan and effect parameters move at the simulation's own frame rate,
and a track entering its span starts up to one simulated frame late (position right, first moments
missing).

**Shapes have no apply call here** - shape rendering is driven separately every
`PresentationSystemGroup` tick by the DOTS `RenderInstancesSystem`, which reads
`LevelFrameState.FrameShapeInstances`/`FrameIds` directly via a reference stashed by `ShapesProvider`.

- `LevelFrameState.cs` - the per-frame "blackboard": native containers sized from a
  `FrameCapacities` and reused every frame (no per-frame allocation; they are only ever resized
  through `EnsureCapacity`/`Resize`). Composed of the six `Models/Groups/*FrameGroup` structs plus
  `FramePlayerData`/`FrameTheme`/`FrameBackground`/`FramePostProcessing` (the latter two
  `NativeReference<T>`, one value per frame, not per-object). Every Build job writes into it; every
  Provider reads from it.
- `LevelFrameStateBuilder.cs` - the scheduler above; not a job itself.

## Theme-referenced colors (`ThemeMatrix`)

`BuildThemeJob` resolves the level's currently-active theme into `FrameTheme`
(`NativeReference<ThemeMatrix>`), which `BuildInstancesJob`, `BuildCameraColorJob`, and
`BuildPostProcessingJob` all take as a `[ReadOnly]` dependency and pass into `FrameMath.GetColor3`/
`GetColor4`/`GetColor4X4` (both Local and Global families) or `PostProcessingMath.Get*` - any
`Color3KeyState`/`Color4KeyState`/`Color4X4KeyState` field can carry `ColorType.ThemeRef` instead of
a literal value, resolved against this matrix by index. This is why all three jobs schedule after
`BuildThemeJob` (Phase A) despite living in Phase B/C.

## Post-processing

- **`PostProcessingProvider`** - main-thread bridge from `FramePostProcessing` into a real
  `UnityEngine.Rendering.Volume`/`VolumeProfile` (Bloom, ChromaticAberration, Vignette,
  LensDistortion, FilmGrain, MotionBlur, ColorCurves, LiftGammaGain, ShadowsMidtonesHighlights,
  WhiteBalance, plus `AnalogGlitchVolume`/`DigitalGlitchVolume` from the vendored `URPGlitch`
  package). Force-overrides every parameter once at construction, then only writes `.value` per frame
  thereafter. `Enabled` drives `Volume.weight`; `ForceDisabled` mirrors `AudioProvider`'s mute flag /
  `LevelPlayer.PostProcessingActive`. The `FilmGrainType` → `FilmGrainLookup` off-by-one shim and
  `ColorCurves`' lazy `TextureCurve` rebuild-on-change are easy to miss.
- **`Enabled` also mirrors onto the camera's `UniversalAdditionalCameraData.renderPostProcessing`**,
  because a weight-0 volume only silences the *effects* - URP still schedules its color-grading LUT
  and UberPost passes, and every `ScriptableRendererFeature` gated on `postProcessEnabled` (both
  `URPGlitch` ones) still runs, so the menu paid several full-screen passes per frame for a stack that
  resolved to defaults. That flag also owns FXAA/SMAA, dithering and Stop NaN - all off on this
  project's camera, which is the only reason the mirroring is visually free.
- `Utils/PostProcessingMath.cs` + `Models/PostProcessing/*FrameData.cs` - parallel structure to
  `EffectMath`/`EffectProperties`, one `Get*`/`Lerp` pair per effect; any new PostProcessing effect
  touches both plus `PostProcessingProvider`.
- **`PostProcessing/`** (the top-level folder of the assembly) holds just the original `README.md`
  design spec (PA→URP volume parameter mapping notes). The implementation lives elsewhere in this
  assembly: `Models/PostProcessing/`, `Utils/PostProcessingMath.cs`,
  `Jobs/BuildPostProcessingJob.cs`, `Providers/PostProcessingProvider.cs`. Don't take the folder's
  near-emptiness as "not implemented."

## Conventions

- **Empty keyframe collections are valid data** (`KEYFRAME_FALLBACKS.md`) - every `FrameMath.Get*`/
  `GetGlobal*` starts with `if (states.Length == 0)`/`if (slice.Length == 0) return fallbackValue;`,
  falling back to `defaults.*` (`BH.Core.Utils`). Any new code reading a keyframe slice directly must
  replicate this, not assume ≥1 keyframe.
- **`FrameMath`** has two parallel families: "Local" (`GetBool/GetFloat/GetFloat2/.../GetTheme`)
  evaluates a `NativeList<TKeyState>` against absolute frame/time - used for camera/player/theme.
  "Global" (`GetGlobalInt/Float/.../GetGlobalUV`) evaluates a `NativeSlice<TKeyState>` (a
  per-instance slice of a shared array) against the instance's **local** frame/time via
  `FrameUtils.ToLocalFrameClamped`/`ToGlobalFrame` - used for every per-`ObjectId` component track in
  `BuildInstancesJob`. Both families share the same shape: `LevelPlayerMath.FindBoundIndexes` →
  single-keyframe evaluate vs. two-keyframe `GetLerpT` + `lerp`. A new keyframe-typed property needs a
  new `Get*`/`GetGlobal*` pair added there.
- **Every resolver takes `(in RandomSource src, int track)`**, not a shared RNG - `src` is what the
  object/track *is* (seed + effective layer, via `Core`'s native `LayerMath.GetGlobalLayer` over
  `Id2ParentId`/`Layers`, + span start), `track` is which field is being read, and a value is drawn at
  the **keyframe's** frame and then interpolated. Build jobs construct `src` once per object
  (`BuildInstancesJob`) or per level (`RandomSource.Global`, camera/post-processing) and pick the
  `track` from `Core`'s `RandomTracks`. Read `RANDOMNESS.md` (and `Core`'s "Determinism") before
  adding a resolver or a track id - drop the track and two fields sharing a range draw the same
  number, drop the source and every object on screen does. `GetShake` is the one per-frame exception.
- **`LevelPlayerMath.FindBoundIndexes`** is the one index-resolution primitive every `FrameMath.Get*`
  builds on - a linear scan over a slice, with `FindBoundIndexesSorted` as its `NativeSortedList`
  binary-search twin (`FrameMathTests.GetFloat_ListAndSortedOverloads_AgreeOnEveryFrame` is what
  fails if the two drift). **The bracket is `[last keyframe at or before the frame, first keyframe
  after it]`, and an exact match is the LOWER bound, never both.** Answering an exact match with the
  same index twice reads downstream as "one keyframe" and returns its value unchanged - which froze
  every object for the whole cell its keyframe sits on and then snapped it to wherever the time-based
  interpolation had reached, a quarter of the motion on a four-cell gap. The value AT a keyframe is
  identical either way (`t` is zero at the cell's own start); only the rest of that cell moves.
  **`frame` picks WHICH pair, `time` decides HOW FAR** - the two arguments are not redundant. Two
  keyframes on one frame resolve to the LATER of them, at their own frame and past it alike. Two
  regression tests are worth reading before touching this:
  `LevelPlayerMathTests.FindMatchIndexes_FrameBeforeAllKeyframes_TwoElements_ClampsToClosestUpper`
  (a past bug where the exact-match branch overwrote both indexes) and
  `FindBoundIndexesSorted_RandomQueries_MatchesLinearScanReference`.
- **`[StructLayout(LayoutKind.Explicit)]` + `[FieldOffset]` + unsafe `GetData<T>`** packs
  heterogeneous per-effect/per-audio-slot properties into one fixed-size blittable struct addressable
  by a runtime property index (`AudioProperties`, `EffectProperties`) - this is how
  `AudioMath.SetMixer`/`EffectMath.SetEffect` push arbitrary property types onto
  `AudioMixer`/`VisualEffect` without per-property boilerplate. `EffectProperties` additionally needs
  `Data2Property`/`Property2Data` indirection because field declaration order is packed by size
  (128/16/8/4/1-byte groups) while the logical property index order (from the SDK's
  `EffectGameStatic`) differs. Adding an effect property touches six places:
  `EFFECTS_PLAYBACK.md`, "Adding an effect property".
- **`FixedBitArray64` dirty/active mask pattern** recurs in `AudioProvider`/`EffectsProvider`:
  `disableMask = prevMask & ~nextMask`, reset those, then `SetOverrides` for `nextMask` - always
  reset-before-set, and skip entirely when `enableMask.None()`. `AudioMath`/`EffectMath`'s
  `GetAudioX`/`GetEffectX` helpers compute these masks via an approximately-equal "is this
  non-default" check per sub-property, so only overridden params get pushed downstream.
- **Count-driven pool pattern** (not id-driven) repeats verbatim across `AudioProvider`,
  `EffectsProvider`, `TextsProvider`, `TextCharacterCache`: pre-instantiate a pool of that family's
  `FrameCapacities` GameObjects under one root `Transform` (resized only via its own
  `EnsureCapacity`), then each frame `SetXActive(count)` grows/shrinks by enabling from the low end /
  disabling from the high end (never mid-pool holes).
- **Native allocator convention**: `Allocator.Persistent` for anything living across frames (all
  `Groups/*`, provider-owned arrays), `Allocator.TempJob` for short-lived per-call scratch
  (`OverlapDetectionProvider`'s result references), `Allocator.Temp` only inside tests /
  `CollisionUtils.GetAABB`'s 4-corner scratch. `[NativeDisableParallelForRestriction]` appears
  wherever a job writes into a type-local dense index different from its `Execute(int index)` loop
  index (e.g. `BuildInstancesJob` writing `ColliderIds[shapeIndex]` while looping `index`).
- **`struct` vs `class`**: `struct` for anything crossing into Burst/job land or stored in a
  `NativeArray` (models, groups, jobs); `class` reserved for main-thread-only orchestration/provider
  code (`LevelPlayer`, `LevelFrameStateBuilder`, all of `Providers/*` except `RenderInstancesSystem`).

## Files that punch above their size

- `Utils/FrameMath.cs` - the keyframe-evaluation engine every Build job depends on; understand the
  Local/Global split and the empty-collection fallback before touching any Build job.
- `LevelFrameStateBuilder.cs` + `LevelFrameState.cs` - the entire per-frame dependency graph; read
  together (see the pipeline above).
- `Models/Effects/EffectProperties.cs` + `Utils/EffectMath.cs` - the packed-struct/property-index/
  mask machinery; any new effect parameter touches both (plus the SDK's `EffectGameStatic`).
- `Jobs/BuildInstancesJob.cs` - the single largest Build job (transform resolution + all three
  `ObjectType` branches). Its header is worth reading for one reason that is not about this job at
  all: the VFX bug its TODO once blamed is long fixed, and `BH_USE_BURST` is off in `ProjectSettings`
  for DEBUGGING, not because of it.
- `Jobs/BuildInstancesParentingJob.cs` - small file, but the `stackalloc` parent-chain walk plus the
  inlined texture-matrix phone-perf optimization is easy to misread as dead code if skimmed.
- `Providers/EffectsProvider.cs` - five-step `Apply` mixing jobs and main-thread VFX calls; the
  "effect identity changed" vs. "dirty mask only" distinction in `UpdateProperties` is easy to miss
  (`EFFECTS_PLAYBACK.md`).
- `Models/Effects/EffectTimeData.cs` - how a scrub is turned into `Simulate` calls, and the one place
  where playback quality is traded against step count (`EFFECTS_PLAYBACK.md`, "Replay").
- `Providers/ShapesProvider.cs` + `Providers/RenderInstancesSystem.cs` - the job-based-simulation →
  DOTS-presentation bridge; read as a pair (`SHAPE_RENDERING.md`).
- `Providers/PostProcessingProvider.cs` - Volume/VolumeProfile bridge (see "Post-processing" above).
- `Bots/Reflex/ReflexLookahead.cs` + `Bots/Reflex/Jobs/PickReflexTargetJob.cs` - the two biggest
  files in the assembly's bot folder and the whole of the bot's decision. The lookahead owns the
  ring, the scratch frame state and the build budget; the pick job owns every tie-break, the
  hysteresis and both reasons to spend a dash. Read `Docs/Bots/REFLEX_BOT.md` before changing a
  number in either.
