# The runtime data model: `LevelState`, its groups and its structs

Split out of `Assets/Code/Core/CLAUDE.md` and `Assets/Code/Core/Models/CLAUDE.md`, which keep the
summary and link here.

`Core.Models` is the runtime data model and `LevelState` (`Assets/Code/Core/LevelState.cs`) is its
root. How `PlayerService` drives a load frame by frame is `LEVEL_PLAYBACK.md`; how a random value
resolves is `RANDOMNESS.md`; what an empty keyframe collection means is `KEYFRAME_FALLBACKS.md`;
shapes and their two render paths are `SHAPE_RENDERING.md`; registries and loading are
`RESOURCES.md`.

## Two parallel data shapes

Almost everything in `Core` exists to convert between two shapes of the same data:

1. **SDK model** (`BH.SDK.Models.*`, from the `BH.SDK` submodule) - the serialized, managed-class,
   human-editable level format (`Level`, `RectObject`/`ShapeObject`/`EffectObject`/`TextObject`,
   `LevelTrack`, keyframe/value types like `FloatKey`, `Vector2Value`, `FloatMinMax`). Values can be
   constants, `RandomMinMax[Step]`, or `RandomCircle` (see `IFloat`/`IInt`/`IVector2` etc. in the
   SDK). `LevelStateValuesExtensions` converts them into runtime structs and **preserves the tag** -
   it does not resolve anything, and there is no `UnityEngine.Random`-based resolver beside it (see
   `RANDOMNESS.md`).
2. **Runtime state** (`Core.Models.*`) - flat, `unmanaged`, DOTS/Burst-friendly structs held in
   `NativeCollections` inside `LevelState`. Values keep their "random" tag alive as a `*KeyState`
   (`FloatKeyState`, `Float2KeyState`, ...) so `GamePlayer`'s per-frame jobs resolve them by key
   (`StateValuesExtensions.GetFloat/GetFloat2/...(in RandomKey)`) instead of freezing one roll at
   load - this is why `Core`'s conversion constructors (`FloatKeyState(FloatKey, framerate)`,
   `Float2KeyState(...)`, ...) exist per-field, not as one generic mapper.

## The build: `LevelStateBuilder`

`LevelStateBuilder` (`Assets/Code/Core/LevelStateBuilder.cs`) is the single place that walks a
freshly-loaded SDK `Level` and populates a `LevelState` with all of the above - read it first when
touching level load/save or the runtime data model, it is the map of which SDK type feeds which
`Core.Models.Groups.*` field, and the place to add support for a new object/data type.

**The build is STEPPED, and `AddLevel` is one call of the stepped form with the budget switched
off.** `BeginAddLevel` does the prologue (settings, the four event groups, the level's own themes,
shapes and effects) and hands back a `LevelBuildJob`; `StepAddLevel(job, ref state, budgetMs)` adds
objects until the budget runs out and returns false on the call that also rebuilds the interval
tree and adds the audio and composite shapes. With `NoBudget` the sweep runs to the end on the first
step, so `AddLevel` executes exactly the statements it always did - which is what makes having a
stepped form safe: there is only ONE implementation, and the editor's rebuild path and a player's
load both run it. `Services.Root`'s `PlayerService.BuildLevelAsync` is the frame-by-frame driver,
and it lives there rather than here because `ref LevelState` cannot cross an `await`. `Building` is
therefore cancellable and reports a fraction; **a cancelled build is FINISHED before it is undone**,
since half a level in `LevelState` is not a state `RemoveLevel` can walk.

## `LevelState` and the Groups pattern

`LevelState` is the root runtime struct - one instance lives for the whole app session (constructed
once in `RootScope`/wherever `LevelPlayer` is composed) and is mutated in place as levels
open/close. It is a flat bag of `Group` sub-structs, each an independent `IDisposable` wrapper
around one or more collections. It is short, but its constructor/`Dispose` pairing is the template
every Group and every future group addition must match exactly. Every `NativeCollection` capacity
used to construct `LevelState`, the registries and the pools lives in `ResourceSettings` - read it
before changing any group's initial capacity.

**`LevelState` is deliberately NOT `unmanaged`, and nothing needs it to be.** It is a field on
`GameData` that everything takes as `ref LevelState`, and no job ever receives it - jobs take the
individual groups (`BuildInstancesJob`'s `RectInstancesGroup`/`ShapeInstancesGroup`/
`EffectInstancesGroup`/`TextInstancesGroup`, `BuildAudioJob`'s `AudioGroup`, …). So **those** groups
must stay unmanaged, and the level's managed data lives in managed groups *beside* them rather than
as fields on the groups it belongs to. That is the whole reason `Texts`/`Curves` exist as separate
groups; it is a job-boundary constraint, not a statement about where the data belongs.

- `Settings` (`SettingsGroup`) - `Framerate` + the level's resolved random `Seed` (see
  `RANDOMNESS.md`; never zero once resolved).
- `Ids` (`IdsGroup`) - **`Frame2Id` holds the RESOLVED span** (`Utils/FrameSpanFitMath.TryResolve`:
  the authored span clipped by every ancestor), while `Instances`' `RectInstance.startFrame` holds
  the **authored** one, because keyframes are stored local to it - see `LevelStateBuilder.AddObject`,
  swapping the two is silent. An object authored entirely outside its parent resolves to nothing and
  never enters `Frame2Id` at all, which is why a level is torn down off `Instances.ObjectTypes`
  rather than off the interval tree. `Frame2Id`/`Audio2Id` (`NativeQuickIntervalTree`, from the
  vendored `vertoker.UnityIntervalTree` package, keyed by frame range for spawn/despawn queries),
  `Id2ParentId` (hierarchy), `InframeIds` (objects created live in the editor, not from the level
  file - see "Inframe objects" below).
- `Instances`/`ShapeInstances`/`EffectInstances`/`TextInstances` - one group per `ObjectType`, each
  holding that type's keyframed fields as `NativeListedHashMap<ObjectId, TKeyState>` (from
  `BH.Shared.Collections` - a hashmap of *variable-length* keyframe lists per id) plus non-keyframed
  per-object fields as plain `NativeHashMap<ObjectId, T>`. `RectInstancesGroup` is the base set
  every object type shares (Position/Rotation/Scale/Size/Anchors/Pivot); the other three groups hold
  only their type's *extra* fields (`ShapeInstancesGroup` = texture/collider/color/UV + the resolved
  opaque verdict, see `SHAPE_RENDERING.md`, `EffectInstancesGroup` = the 7 `EffectXxxState`s,
  `TextInstancesGroup` = text/color/font size).
- **`EffectInstancesGroup` additionally versions its `States`** (`StateVersions`) - a version is the
  state's **content**, `xxHash3`-hashed, not a count of writes, which is what lets `GamePlayer`'s
  `EffectsProvider` catch "the data was edited" and "the object was pointed at another `EffectId`"
  by comparing a single `uint`. Content addressing is load bearing, not tidiness: the avatar
  re-applies its authored init data and skin **every frame** under `#if DEBUG`, and a monotonic
  counter turned each of those into a fresh edit, so the provider `Reinit`ed and replayed the graph
  at frame rate and the walk trail collapsed to one `MaxScrubTime` window. A 32-bit collision costs
  one edit its refresh until the object leaves and re-enters the frame; nothing is corrupted, and
  `ForceRefreshAll` repairs it. The two write methods are a real distinction on top of that:
  `SetState` is a content edit; `SetStatePerFrame` is for a state re-derived every frame
  (`Services.Shared`'s `AvatarData.SetRun`) whose pose genuinely differs every frame, so no hash
  would save it - it leaves the version alone entirely, since moving it would `Reinit` the graph
  every frame and leave the avatar with no particles at all, and those states reach the graph
  through `EffectInstance.UpdateMask` instead. Never index `States` to write.
- `Camera`/`Player`/`Themes`/`PostProcessing` - level-global (not per-object) keyframe timelines,
  each field a `NativeSortedList<int, TKeyState>` keyed by frame (not a plain
  `NativeList<TKeyState>`) since there is only one camera/player/theme/post-processing-set per
  level. `CameraGroup` additionally holds `ScreenLimit` (non-keyframed aspect clamp) and a keyframed
  `Backgrounds` (`Color3KeyState`, the themeable level background color). `ThemesGroup` additionally
  holds `Matrices` (`NativeHashMap<ThemeId, ThemeMatrix>`) - the actual per-theme color lookup table
  `ColorType.ThemeRef` resolves against; `Keyframes` only tracks *which* `ThemeId` is active when.
  `PostProcessingGroup` holds one `NativeSortedList<int, TKeyState>` per effect (Bloom/
  ChromaticAberration/Vignette/LensDistortion/FilmGrain/MotionBlur/ColorCurves/LiftGammaGain/
  ShadowsMidtonesHighlights/WhiteBalance/AnalogGlitch/DigitalGlitch) plus a non-keyframed `Active`
  on/off switch; `GamePlayer`'s `BuildPostProcessingJob`/`PostProcessingProvider` are the only
  consumers.
- `Audio` (`AudioGroup`) - one `AudioInstance` + optional per-effect `Audio*State` maps per
  `AudioId`, plus keyframed volume/stereo-pan.
- `Texts` (`TextsGroup`), `Curves` (`CurvesGroup`) and `ColorCurves` (`ColorCurvesGroup`) - the
  **managed** groups, holding the level data that cannot be `unmanaged`: a text object's display
  string and appearing mask (`Dictionary<ObjectId, Entry>`), an effect's curves/gradient
  (`Dictionary<EffectId, Entry>`), and a ColorCurves keyframe's eight colour grading curves
  (`Dictionary<int, AnimationCurve[]>`, keyed by the keyframe's own FRAME - legal because the track
  is `RuleCollectionUnique(Frame)` and the unmanaged mirror is keyed the same way, which is also why
  a keyframe MOVE has to re-key this one; see `GameEditor`'s
  `LevelKeyframeOperation.AddManaged`/`RemoveManaged`). A null curve is resolved to one of two
  SHARED neutrals on the way IN, so nothing downstream branches on null and a level with no grading
  allocates nothing per keyframe (`Docs/Issues/COLOR_CURVES_HISTORY.md`, section 5).
  They are groups of their own rather than fields on `TextInstances`/`EffectInstances` **because of
  the job boundary, not the data**: those groups are handed to `BuildInstancesJob` as whole fields,
  so they must stay unmanaged, while `LevelState` itself never enters a job and is therefore free to
  hold managed groups beside them. Both are threaded into the owning group's write methods as a
  parameter (`TextInstances.AddDefault(obj, framerate, texts)`, `EffectInstances.AddState(...,
  curves, ...)`) so "keep the two in sync" is enforced by the signature rather than by a rule;
  passing them by value is safe, since every piece of their state is behind a reference.
  - **A `TextsGroup` entry's version is a content hash of `(Text, Mask)`, never a counter** - the
    same call `EffectInstancesGroup` makes for its states, and here it is what makes the by-value
    copies safe (a counter field would diverge per copy). Retyping the same string is deliberately
    not an edit; a reused `ObjectId` across level loads matches a cached slot only when the text
    matches too. `TextsGroup.NullVersion` (0) is `TextsProvider`'s "slot never written" sentinel, so
    `GetContentHash` folds a zero hash to 1 - an entry hashing to 0 would make an unwritten slot
    look current and leave it holding the previous string forever.
  - An entry holds the **authored `IString`** beside the resolved string, which is what makes a
    language switch free: `RefreshLanguage()` re-resolves in place, the hash moves, and the player's
    slots recopy themselves because a moved version is already how they detect an edit. `Source` is
    null for text handed over already resolved (the avatar's, rewritten every frame) - those are
    skipped rather than wrapped in a `StringValue`, which would allocate one per text per frame for
    a value no language can change.
  - `CurvesGroup` replaced `CurveState`/`GradientState`, 128-byte unmanaged mirrors whose fixed size
    was the only thing capping a curve at 4 keys and a gradient at 4 stops, and whose 512 bytes rode
    through `EffectProperties` into the per-frame buffer for content that can only change through a
    version bump. Every entry holds **both** forms - the SDK `CurveValue`/`GradientValue` the editor
    edits and a save writes, and the `AnimationCurve`/`Gradient` the VFX graph is handed, converted
    once on write. `EffectState.curvesHash` is the load-bearing companion: a version is a hash of
    the state's bytes, so without folding the curve content back in, editing a curve would move no
    version and the graph would keep playing the old one.
  - Jobs never see either type. `GamePlayer`'s `TextsProvider`/`EffectsProvider` copy the group in
    at the top of every `Apply` (rather than taking one at construction, which would outlive the
    dictionary across a level load) and read it on the main thread only.
- `CompositeShapes` (`CompositeShapeGroup`) - `NativeListedHashMap<ShapeId, TriangleShapeState>`,
  shared by both game-defined (`GameResources.ShapePresets`) and level-defined
  (`srcLevel.Resources.CompositeShapes`) shapes - see `LevelStateBuilder.AddCompositeShapes`. Only
  collision reads it; a mesh is an engine object and lives in `ShapeMeshRegistry` instead.

**Every Group follows the same shape**: a constructor taking capacities that allocates every
collection (`Allocator.Persistent` for the unmanaged ones - never `Allocator.Temp`/`TempJob`, they
outlive single frames/jobs), an `Add`/`AddDefault` (+ `AddInframe` where applicable) that populates
it from an SDK source object, a `Remove`/`Clear`, and a `Dispose` that disposes every field. Copy
this shape exactly for any new group - do not add a group-specific disposal pattern. A **managed**
group (`TextsGroup`, `CurvesGroup`) follows it too, with `Dispose()` clearing its dictionaries; what
it must additionally guarantee is that it stays safe to copy by value, i.e. it holds no mutable
value-type state of its own - the reason `TextsGroup` versions by content hash rather than by
counter.

## Registries vs. Groups

A Registry maps an id to a *live engine object/handle* (`Texture`, `AudioClip`, `BatchMaterialID`)
loaded from outside the level model and rebuilt on load; a Group holds the level's own data. Do not
put engine object references inside a Group's `NativeCollections` (those must stay
`unmanaged`/Burst-compatible) - route through the appropriate Registry instead. **"Managed" is not
the dividing line**: a group whose data no job reads may be managed (`TextsGroup`, `CurvesGroup`,
which do hold `AnimationCurve`/`Gradient`). The line is *whose data it is* - if it belongs to the
level, it belongs in `LevelState`.

**`ResourceId` (runtime, `Core.Models.Primitives`) is not the SDK's `TypedResourceId`
(persisted).** `ResourceId` is a load-session-scoped cheap lookup key minted by `ResourceRegistry`,
reset every app run, `0` = null/undefined; never serialize it or compare it across sessions. The
`TextureResourceId`/`FontResourceId`/`AudioResourceId` (SDK, persisted) are what levels actually
reference - `RegistryManager`'s `_textureId2Id`/`_fontId2Id`/`_audioId2Id` maps are the bridge
between the two. `FrameIndex` (also `Primitives`) is a *render-buffer* index, not a stable id;
index `0` is reserved for the camera slot on rect instances only.

## Inframe objects

**"Inframe" objects** are objects created live by the in-game level editor (not loaded from the
level file) - see `AddInframeXxx`/`RemoveInframeXxx` on `LevelStateBuilder` and the matching
`AddInframe` overloads on each Group. Their ids come from `Services/Pools/InframeObjectIdPool`/
`InframeEffectIdPool` (`ObjectId.MaxInframeValue` downward) so they never collide with
file-persisted ids, and they get exactly one keyframe per field (on their own first frame) instead
of a full keyframe list - see `ObjectId.IsInframe()`. Their `ColliderId` is stated by the caller and
has no default: an inframe level needs a real hitbox, every overlay in the project passes
`ShapeId.Null`.

**Anything about an inframe object that has to CHANGE over time is driven from the outside, one
frame at a time**, and that is the direct consequence of the single keyframe: there is no track to
interpolate. `ShapeInstancesGroup` has three setters for it - `SetInframeShape`,
`SetInframeCollider` and `SetInframeColor` - all writing element zero, beside
`RectInstancesGroup.SetInframe` for the transform. The menu arena's hazards are the worked example:
they move, grow and fade in and out entirely through those, and the same property is why a built
FUTURE frame shows an inframe object exactly where it is now (see
`Docs/Issues/MENU_BACKGROUND_HISTORY.md`, section 10).

## Keyframe and value structs

- **`*KeyState` vs `*State`**: a `KeyState` carries `frame`/`time`/`ease` (`IKeyframeState`) and
  lives in a `NativeListedHashMap` (one *list* per object, for animated fields); a plain `State` has
  no frame/time and lives in a `NativeHashMap` (one *value* per object/id, for non-animated config
  like `EffectCoreState` or `ScreenLimitState`). Do not reach for a `KeyState` where a `State` will
  do.
- **`Models/KeyStates/`** - SDK keyframe + resolved-but-still-tagged value (`FloatKeyState`,
  `Float2/3/4KeyState`, `Color3KeyState`, `Color4KeyState`, `Color4X4KeyState`, `IntKeyState`,
  `BoolKeyState`, `ShakeState`, `ThemeKeyState`, `CheckpointKeyState`, `ScreenLimitKeyState`, plus
  `KeyStates/PostProcessing/*` - one per effect). Every one carries `frame`/`time`/`ease` (via
  `IKeyframeState`) plus a `type` tag (`IFloatState`/`IVector2State`/... via
  `StateValuesExtensions` dispatch) so the same struct can represent `Value`, `RandomMinMax[Step]`,
  or `RandomCircle`.
- **`CheckpointKeyState` (backing `PlayerGroup.Checkpoints`) is the one nothing reads**: checkpoints
  ARE consumed, but a respawn is one managed decision per death rather than per-frame work in a job,
  so `Utils/CheckpointMath` reads the authored `List<Checkpoint>` off the level instead. The mirror
  is kept in lockstep with the model anyway - see that struct's own header.
- **`Models/States/`** - non-keyframed value structs: `FloatState`/`IntState`/`Vector2-4State`
  (single-frame version of the KeyStates, used for inspector "current value" fields and effect
  configs), `Color3State`/`Color4State`/`Color4X4State` (opaque RGB / RGBA / 4-corner texture
  coloring; all three support `ColorType.ThemeRef`, reading the active `ThemeMatrix` by index -
  `Color3` has no `RandomMinMaxStep`/gradient variant and an implicit alpha of 1.0, see its own doc
  comment), `ScreenLimitState` (aspect clamp for the game camera), `TriangleShapeState` (one
  triangle of a shape, in local rect space), `AlignmentState`.
- **`Models/Instances/`** - small per-object runtime-only structs cached alongside keyframe data
  (`RectInstance`'s cached frame/time range, `AudioInstance`, `EffectInstance`'s spawn-time flag,
  `TextInstance`). Audio *effect* state is not an instance struct - it lives as one
  `NativeHashMap<AudioId, Audio*State>` per effect kind on `AudioGroup`.
- **`Models/Interfaces/`** - the `unmanaged`-constraint interfaces every `*KeyState`/`*State`
  implements (`IFloatState`, `IIntState`, `IVector2/3/4State`, `IColor3State`, `IColor4State`,
  `IColor4X4State`, `IAudioState`, `IScreenLimitState`, `IKeyframeState`, `IInstanceState`,
  `ICompositeShape`, plus `Interfaces/PostProcessing/*` - one per effect, e.g. `IBloomState`). Always
  constrain generic helpers as `where T : unmanaged, IXxxState` (see `StateValuesExtensions`) - this
  is what lets `GetFloat<T>`/`GetFloat2<T>`/... dispatch without boxing.
- **`Models/Components/`** - `IComponentData` ECS value components for `Entities.Graphics`
  (`ShapeInstanceIndexComponent`, `URPMaterialPropertyColorBL/BR/TL/TR`,
  `URPMaterialPropertyBaseMapUV`) - construct these via `Utils/ComponentUtils.CreateXxx`, do not
  build them inline in jobs.
- **`StateValuesExtensions.Get*(in RandomKey)` is the ONLY resolver**
  (`Extensions/StateValuesExtensions.cs`, the one file that defines what "resolving a keyframe"
  means at runtime for every tagged value type `Value`/`RandomMinMax[Step]`/`RandomCircle`). There
  is no second way to turn a tagged value into a number - see `RANDOMNESS.md` for the key and where
  it comes from.
- **`StateValuesEquatable` (`Extensions/StateValuesEquatable.cs`) provides matching
  `EqualsXxx`/`GetHashCodeXxx<T>`** - use these instead of hand-rolling equality for any `*State`
  used as a dictionary key or dirty-check (undo/redo diffing, inspector change detection).
  `EqualsColor4X4`/`GetHashCodeColor4X4` compare all four corners element-by-element - an 8-corner
  gradient rect that is visually identical but stored with two different valid `ColorType` encodings
  per corner (e.g. `Value` vs. a degenerate `RandomMinMax` with equal min/max) is correctly treated
  as unequal.

### Layout: no `[StructLayout]`, no `ByteSize`

**`*KeyState`/`*State` structs carry no `[StructLayout]` and no `ByteSize`** - the compiler lays
them out. It used to be the norm (`Size = ByteSize` plus a hand-maintained byte-accounting comment
on every field), and the reason it is not is that the constant is a second source of truth nothing
checks: `ThemeKeyState` kept `ByteSize = 16` after `ThemeId` became a `Guid`, which C# ignores
silently (an explicit size *below* the natural one is dropped) and Burst does not - it computed 25,
the CLR reported 28, and every job in the project failed to compile with `BC0101`. Do not
reintroduce either half; they are one thing, not two.

**One struct is exempt, and only because something maps it at hardcoded offsets.** `ThemeMatrix`
(a root-level model: the `[StructLayout(Explicit)]` fixed-buffer struct `ColorType.ThemeRef`
resolves against, one per `ThemeId`, held in `ThemesGroup.Matrices`) is `LayoutKind.Explicit` with
real `[FieldOffset]`s, so its own size is load-bearing. An explicit layout anywhere is a claim that
some *other* type depends on these exact bytes; if that is not true, it does not belong. That is
what emptied this list: `CurveState`/`GradientState` were removed outright rather than shrunk (the
only thing depending on their bytes was `EffectProperties`, and a curve had no business being in a
per-frame buffer), and `CurveKeyState`/`GradientColorKeyState`/`GradientAlphaKeyState` went with
them - their whole reason for a hand-packed layout was being slotted four at a time at fixed
offsets inside those two containers.

### Static state a job can reach

- **A static field a job reads must be `readonly`** - Burst refuses a mutable one outright
  (`BC1040`), and a `cctor` holding both kinds reports as mixing managed and unmanaged code
  (`BC1360`) while naming a line that looks innocent. `EffectState.Default` read three
  `*State.Default`s that had lost the keyword (`EffectConfigState`, `EffectCoreState`,
  `EffectForcesState`); every `Default` here is a constant in practice, so the keyword costs
  nothing and is what keeps it usable from a job.
- **`EffectGameStatic` is main-thread only, and `Utils/EffectDefaults.cs` exists because of it**:
  reading one static field runs the whole declaring type's static constructor, and Burst executes
  that constructor at compile time - so the `Shader.PropertyToID` table failed EVERY job in
  `GamePlayer` with `BC1091`, naming a member the job never touched (`EffectMath` reads the value
  defaults from inside `BuildInstancesJob`). The `Index_*` constants stay put: a `const` is a
  literal and triggers no constructor. Nothing job-reachable may be added to `EffectGameStatic`,
  and nothing needing an engine handle may be added to `EffectDefaults`.

## Effect, audio and post-processing states mirror external tables

- **Effect/Audio `*State` structs mirror an external index table 1:1** -
  `EffectGameStatic.UserProperties` (VFX Graph exposed properties) and `AudioGameStatic.Properties`
  (`AudioMixerGroup` exposed parameters) are the ground truth for field order/naming in
  `Models/States/Effects/*` and `Models/States/Audio/*` respectively; if you add/reorder a field in
  one, the matching `Index_*` constant and `GamePlayer` job that pushes it to the mixer/VFX graph
  must move in lockstep. `Utils/EffectGameStatic.cs` / `Utils/AudioGameStatic.cs` are those
  shader-property-ID / mixer-parameter index tables.
- **`Models/States/Effects/`** - the 7 `EffectXxxState` structs (`EffectConfigState`,
  `EffectCoreState`, `EffectForcesState`, `EffectShapeState`, `EffectAngleState`,
  `EffectScaleState`, `EffectColorState`, plus `EffectShapeSpreadState` as a sub-state of
  `EffectShapeState`) - together they mirror every VFX Graph exposed property in
  `EffectGameStatic.UserProperties`; changing one requires updating both sides (`GamePlayer`'s job
  that pushes them to the VFX graph reads `EffectGameStatic.Index_*`). `EffectState`
  (`Models/States/Effects/EffectState.cs`) bundles all 7 into one composite struct - read it first,
  it is the actual per-effect-instance payload the other 7 only exist to compose.
- **`EffectShapeState` is a bag of GENERIC slots, deliberately shared between shape variants** -
  `value1`/`value2`/`arc`/`height`/`vector1`/`vector2` are relabelled per `EffectShapeType`
  (Circle's Radius, Cone's Top Radius and Torus's Radius Minor are one slot), and `height` carries a
  Cone's `Height` and a Circle's `Aspect` alike. So a new shape field costs **no** new `Index_*`
  while a free slot exists - which matters, because `RandomTracks.Effect` is computed from
  `EffectGameStatic.Index_*` and inserting one reshuffles the random draws of effect fields in every
  level authored before the change. What a shared slot does demand: its variants' SDK defaults must
  agree (the override mask compares one float against one default), the exposed VFX property gets a
  shape-neutral name (`ShapeArc`, `ShapeHeight`), and every branch of `EffectMath.GetEffectShape`
  writes it - a branch that forgets inherits whatever the previous shape left there.
- **`Models/States/Audio/`** - one struct per FMOD-less Unity `AudioMixerGroup` effect type
  (`AudioLowpassState`, `AudioHighpassState`, `AudioEchoState`, `AudioReverbState`,
  `AudioChorusState`, `AudioPitchShifterState`, `AudioDistortionState`, `AudioFlangeState`,
  `AudioCompressorState`, `AudioNormalizeState`, `AudioParamEQState`) - field order/naming mirrors
  `AudioGameStatic`'s mixer parameter name constants.
- **`Models/States/PostProcessing/`** - one `<Effect>State` per URP volume effect (Bloom,
  ChromaticAberration, Vignette, LensDistortion, FilmGrain, MotionBlur, ColorCurves, LiftGammaGain,
  ShadowsMidtonesHighlights, WhiteBalance, AnalogGlitch, DigitalGlitch - the last two backed by the
  vendored `URPGlitch` plugin), mirrored by `Models/KeyStates/PostProcessing/*` and
  `Models/Interfaces/PostProcessing/*`. Together they back `PostProcessingGroup`,
  `Extensions/PostProcessingStateValuesExtensions.cs`, and `GamePlayer`'s `BuildPostProcessingJob`/
  `PostProcessingProvider`. Unlike Effects/Audio there is no external shader-property index table -
  these map 1:1 onto Unity's own URP `VolumeComponent` types, so a new field only needs updating
  here, `PostProcessingMath` (`GamePlayer`), and `PostProcessingProvider`.
- **ColorCurves is the one that broke the 1:1 shape, and it had to**: its payload is eight
  `AnimationCurve`s, so there is no `ColorCurvesState` and no `IColorCurvesState` - the key state
  keeps only `frame`/`time`/`ease`/`active`, and the curves live in the managed
  `Models/Groups/ColorCurvesGroup`. `ColorCurvesFrameData` therefore carries an ADDRESS (which two
  keyframes bracket the playhead, and how far between) rather than values. See
  `Docs/Issues/COLOR_CURVES_HISTORY.md`.
- **The reverse converters** - `Extensions/EffectStateValuesExtensions.cs` /
  `Extensions/PostProcessingStateValuesExtensions.cs` turn `*State` back into SDK values for the
  in-game editor's Effect/PostProcessing inspectors; mirror-image of `LevelStateValuesExtensions`,
  same "keep every field in lockstep" caveat.

## Platform input rules (`Models/Controls`)

The platform half of the control system: `PlatformKind`, `InputPlatformRules`, `ControlDeviceMask`.
`PlatformKind` is deliberately COARSER than a per-OS enum - what changes a control default is how
the machine is HELD, not which kernel it runs, so a desktop and a laptop are one kind while a
console and a handheld console are not (Console and XR are declared before anything ships on them,
so the tables have somewhere to grow rather than a switch falling through to Desktop).
`InputPlatformRules` is **the only place a per-platform input decision is written down**, and every
member takes the platform as an ARGUMENT rather than reading `Application`/`SystemInfo` inside - the
same shape as `LevelPlayerSettings.GetRenderScale(bool isMobile)`, and what makes the tables
testable with no device attached. Two gates decide whether a device may drive the avatar and
conflating them is the mistake to avoid: **Permitted** is static, per platform, and lives here;
**Present** is runtime, per device, and lives in each driver's `IsPresent` (`Services.Shared`'s
`Controls/`). The design record is `Docs/Issues/CONTROLS_HISTORY.md`.

## Game-defined presets (`Models/Scriptables`)

Author-configured `ScriptableObject` presets consumed by `GameResources`:

- `FontResourceScriptable`/`AudioResourceScriptable`/`AudioResourceGroupScriptable` - a game-defined
  resource + its `*ResourceId`. **Those ids are FROZEN and authored by hand - there is no generator
  and no setter.** A positive `AudioResourceId`/`FontResourceId` is written into level files and
  covered by a `GameResourceMetaScriptable` id RANGE, so renumbering one changes what an old level
  plays and who it credits; the assets used to be emitted by a tool that cleared the folder and
  renumbered from 1 in list order, which is the 78-shape defect all over again. `Core.Tests`'
  `GamePresetCatalog` is the frozen record - id, asset, target, pack - and `GamePresetCatalogTests`
  is what makes a renumbering, an unlisted asset, a null reference or a licence gap loud. Adding a
  preset means a new asset, a new row at the next unused id, and never reusing a retired one
  (`Assets/Plugins/BH.SDK/Docs/IDENTIFIERS.md` states the same table from the format's side).
- `ShapePresetLibraryScriptable` - **one asset for all 497 built-in shapes**: a list of
  `ShapePresetEntry`, each carrying its `ShapeId`, its catalogue name, the geometry in **indexed**
  form - `float2 Vertices` + `int Indices` - and its own baked `Mesh` as a sub-asset of the same
  file, plus the union `Bounds` every render prototype gets. It replaced 78 loose
  `CompositeShapeScriptable` assets AND a separate `ShapeMeshLibraryScriptable` that had to stay
  index-aligned with them; the mesh living inside the entry is what makes that alignment
  unrepresentable rather than merely documented. Generated output, never authored - see
  `Editor/Shapes/ShapePresetGenerator`. The contiguous `Triangles` soup collision wants is expanded
  on read, so the collision layout stays byte-for-byte what `vertoker.CollisionDetection2D` always
  got, and `TryGet` answers by dictionary rather than by scanning every entry. `GameResources` holds
  it as `ShapePresets` (geometry and baked meshes in ONE asset).
- `EasePresetScriptable` - one baked preview curve per `EaseType`, regenerated via its
  `[Button("Regenerate")]` whenever `Utils/Easings.Get` changes - see its own doc comment.
- `EffectDataPresetScriptable`.
- `ThemeMatrixPresetScriptable` - game-defined `ThemeId → ThemeMatrix` preset, edited via
  `Services.UnityEditor`'s `ThemeMatrixPresetScriptableEditor`; consumed by
  `ThemesGroup.AddGameDefined`.
- `GameResourceMetaScriptable` - licensing/attribution for the resources shipped with the game -
  **one asset per license**, covering id *ranges*, living in `Assets/Settings/Licensing/`. Which
  resource family an asset applies to is decided by which `GameResources` array holds it
  (`TextureMetas`/`AudioMetas`/`FontMetas`), not by a field on the asset - so it cannot claim one
  family while listed under another. Read through `Services/GameResourceMetaRegistry`, never off
  `GameResources` directly.

## Root-level models

- `AudioLoadMode` - how a clip is held in memory (see `Utils/AudioLoadPlanner`); its ZERO member is
  `DecompressOnLoad`, so a context built without one reads samples and seeks exactly.
- `ProtectedEnvelope` (`ProtectedLoadResult`) - why reading a possibly-protected document ended the
  way it did; its `NeedsPassphrase` arm is the one refusal a host answers by ASKING rather than by
  reporting, since nobody is told they got a password wrong before they were asked for one.
- `ThemeMatrix` - see "Layout" above.
