# CLAUDE.md - Assets/Code/Core/Models

Read `Assets/Code/Core/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Models/

the runtime data model (see below). Root-level files (no subfolder):
  `AudioLoadMode` (how a clip is held in memory - see `Utils/AudioLoadPlanner`; its ZERO member
  is `DecompressOnLoad`, so a context built without one reads samples and seeks exactly),
  `EffectPropertyType`, `FrameData`, `LevelMetaInfo`, `ResourceContext`, `ThemeMatrix` (the
  `[StructLayout(Explicit)]` fixed-buffer struct `ColorType.ThemeRef` resolves against, one per
  `ThemeId`, held in `ThemesGroup.Matrices`), `TimeData`.
  `ProtectedEnvelope` (`ProtectedLoadResult` - why reading a possibly-protected document ended the
  way it did; its `NeedsPassphrase` arm is the one refusal a host answers by ASKING rather than by
  reporting, since nobody is told they got a password wrong before they were asked for one).

## Models/Controls/

the platform half of the control system: `PlatformKind`,
  `InputPlatformRules`, `ControlDeviceMask`. `PlatformKind` is deliberately COARSER than a per-OS
  enum - what changes a control default is how the machine is HELD, not which kernel it runs, so a
  desktop and a laptop are one kind while a console and a handheld console are not (Console and XR
  are declared before anything ships on them, so the tables have somewhere to grow rather than a
  switch falling through to Desktop). `InputPlatformRules` is **the only place a per-platform input
  decision is written down**, and every member takes the platform as an ARGUMENT rather than reading
  `Application`/`SystemInfo` inside - the same shape as `LevelPlayerSettings.GetRenderScale(bool
  isMobile)`, and what makes the tables testable with no device attached. Two gates decide whether a
  device may drive the avatar and conflating them is the mistake to avoid: **Permitted** is static,
  per platform, and lives here; **Present** is runtime, per device, and lives in each driver's
  `IsPresent` (`Services.Shared`'s `Controls/`).

## Models/Groups/

the `LevelState` sub-structs, one per data domain (see "Groups" below).
  Most are `unmanaged` because a job takes them whole; `TextsGroup`/`CurvesGroup` are the two managed
  ones, holding the level data no job reads.

## Models/Instances/

small per-object runtime-only structs cached alongside keyframe data
  (`RectInstance`'s cached frame/time range, `AudioInstance`, `EffectInstance`'s spawn-time flag,
  `TextInstance`). Audio *effect* state is not an instance struct - it lives as one
  `NativeHashMap<AudioId, Audio*State>` per effect kind on `AudioGroup`.

## Models/KeyStates/

the `*KeyState` structs: SDK keyframe + resolved-but-still-tagged value,
  laid out by the compiler with no `[StructLayout]` of their own (see "Conventions" below)
  (`FloatKeyState`, `Float2/3/4KeyState`, `Color3KeyState`, `Color4KeyState`, `Color4X4KeyState`,
  `IntKeyState`, `BoolKeyState`, `ShakeState`, `ThemeKeyState`, `CheckpointKeyState`,
  `ScreenLimitKeyState`, plus `KeyStates/PostProcessing/*` - one per effect, see below). Every one
  carries `frame`/`time`/`ease` (via `IKeyframeState`) plus a `type` tag (`IFloatState`/
  `IVector2State`/... via `StateValuesExtensions` dispatch) so the same struct can represent `Value`,
  `RandomMinMax[Step]`, or `RandomCircle`. `CheckpointKeyState` (backing `PlayerGroup.Checkpoints`)
  is the one nothing reads: checkpoints ARE consumed now, but a respawn is one managed decision per
  death rather than per-frame work in a job, so `Utils/CheckpointMath` reads the authored
  `List<Checkpoint>` off the level instead. The mirror is kept in lockstep with the model anyway -
  see that struct's own header.

## Models/States/

non-keyframed value structs: `FloatState`/`IntState`/`Vector2-4State`
  (single-frame version of the KeyStates, used for inspector "current value" fields and effect
  configs), `Color3State`/`Color4State`/`Color4X4State` (opaque RGB / RGBA / 4-corner texture
  coloring; all three support `ColorType.ThemeRef`, reading the active `ThemeMatrix` by index -
  `Color3` has no `RandomMinMaxStep`/gradient variant and an implicit alpha of 1.0, see its own doc
  comment), `ScreenLimitState` (aspect
  clamp for the game camera), `TriangleShapeState` (one triangle of a shape, in local rect space), `AlignmentState`.

## Models/States/Effects/

the 7 `EffectXxxState` structs (`EffectConfigState`, `EffectCoreState`,
  `EffectForcesState`, `EffectShapeState`, `EffectAngleState`, `EffectScaleState`, `EffectColorState`,
  plus `EffectShapeSpreadState` as a sub-state of `EffectShapeState`) - together they mirror every
  VFX Graph exposed property in `EffectGameStatic.UserProperties`; changing one requires updating
  both sides (`GamePlayer`'s job that pushes them to the VFX graph reads `EffectGameStatic.Index_*`).
  `EffectState` (`Models/States/Effects/EffectState.cs`) bundles all 7 into one composite struct -
  read this first, it's the actual per-effect-instance payload the other 7 only exist to compose.

## Models/States/Audio/

one struct per FMOD-less Unity `AudioMixerGroup` effect type
  (`AudioLowpassState`, `AudioHighpassState`, `AudioEchoState`, `AudioReverbState`,
  `AudioChorusState`, `AudioPitchShifterState`, `AudioDistortionState`, `AudioFlangeState`,
  `AudioCompressorState`, `AudioNormalizeState`, `AudioParamEQState`) - field order/naming mirrors
  `AudioGameStatic`'s mixer parameter name constants.

## Models/States/PostProcessing/

one `<Effect>State` per URP volume effect (Bloom,
  ChromaticAberration, Vignette, LensDistortion, FilmGrain, MotionBlur, ColorCurves, LiftGammaGain,
  ShadowsMidtonesHighlights, WhiteBalance, AnalogGlitch, DigitalGlitch - the last two backed by the
  vendored `URPGlitch` plugin), mirrored by `Models/KeyStates/PostProcessing/*` and
  `Models/Interfaces/PostProcessing/*`. Together they back `PostProcessingGroup` (see below),
  `Extensions/PostProcessingStateValuesExtensions.cs`, and `GamePlayer`'s `BuildPostProcessingJob`/
  `PostProcessingProvider`. Unlike Effects/Audio there's no external shader-property index table -
  these map 1:1 onto Unity's own URP `VolumeComponent` types, so a new field only needs updating
  here, `PostProcessingMath` (`GamePlayer`), and `PostProcessingProvider`.
  **ColorCurves is the one that broke the 1:1 shape, and it had to**: its payload is eight
  `AnimationCurve`s, so there is no `ColorCurvesState` and no `IColorCurvesState` any more - the
  key state kept only `frame`/`time`/`ease`/`active`, and the curves live in the managed
  `Models/Groups/ColorCurvesGroup` below. `ColorCurvesFrameData` therefore carries an ADDRESS
  (which two keyframes bracket the playhead, and how far between) rather than values. See
  `Docs/Issues/COLOR_CURVES_HISTORY.md`.

## Models/Interfaces/

the `unmanaged`-constraint interfaces every `*KeyState`/`*State`
  implements (`IFloatState`, `IIntState`, `IVector2/3/4State`, `IColor3State`, `IColor4State`,
  `IColor4X4State`, `IAudioState`, `IScreenLimitState`, `IKeyframeState`, `IInstanceState`,
  `ICompositeShape`, plus `Interfaces/PostProcessing/*` - one per effect, e.g.
  `IBloomState`). Always constrain generic helpers as `where T : unmanaged, IXxxState` (see
  `StateValuesExtensions`) - this is what lets `GetFloat<T>`/`GetFloat2<T>`/... dispatch without
  boxing.

## Models/Primitives/

`ResourceId` (runtime-only load-session id, `0` = null/undefined, not
  persisted - distinct from the SDK's persisted `TypedResourceId`), `FrameIndex` (a *render-buffer*
  index, not a stable id; index `0` is reserved for the camera slot on rect instances only).

## Models/Components/

`IComponentData` ECS value components for
  `Entities.Graphics` (`ShapeInstanceIndexComponent`, `URPMaterialPropertyColorBL/BR/TL/TR`,
  `URPMaterialPropertyBaseMapUV`) - construct these via `Utils/ComponentUtils.CreateXxx`, don't
  build them inline in jobs.

## Models/Scriptables/

author-configured `ScriptableObject` presets consumed by `GameResources`:
  `FontResourceScriptable`/`AudioResourceScriptable`/`AudioResourceGroupScriptable` (game-defined
  resource + its `*ResourceId`. **Those ids are FROZEN and authored by hand - there is no generator
  and no setter.** A positive `AudioResourceId`/`FontResourceId` is written into level files and
  covered by a `GameResourceMetaScriptable` id RANGE, so renumbering one changes what an old level
  plays and who it credits; the assets used to be emitted by a tool that cleared the folder and
  renumbered from 1 in list order, which is the 78-shape defect all over again. `Core.Tests`'
  `GamePresetCatalog` is the frozen record - id, asset, target, pack - and `GamePresetCatalogTests`
  is what makes a renumbering, an unlisted asset, a null reference or a licence gap loud. Adding a
  preset means a new asset, a new row at the next unused id, and never reusing a retired one), `ShapePresetLibraryScriptable` (**one asset for all 497 built-in
  shapes**: a list of `ShapePresetEntry`, each carrying its `ShapeId`, its catalogue name, the
  geometry in **indexed** form - `float2 Vertices` + `int Indices` - and its own baked `Mesh` as a
  sub-asset of the same file, plus the union `Bounds` every render prototype gets. It replaced 78
  loose `CompositeShapeScriptable` assets AND a separate `ShapeMeshLibraryScriptable` that had to
  stay index-aligned with them; the mesh living inside the entry is what makes that alignment
  unrepresentable rather than merely documented. Generated output, never authored - see
  `Editor/Shapes/ShapePresetGenerator`. The contiguous `Triangles` soup collision wants is expanded
  on read, so the collision layout stays byte-for-byte what `vertoker.CollisionDetection2D` always
  got, and `TryGet` answers by dictionary rather than by scanning 497 entries),
  `EasePresetScriptable` (one baked preview curve per `EaseType`, regenerated via its
  `[Button("Regenerate")]` whenever `Utils/Easings.Get` changes - see its own doc comment),
  `EffectDataPresetScriptable`, `ThemeMatrixPresetScriptable` (game-defined `ThemeId → ThemeMatrix`
  preset, edited via `Services.UnityEditor`'s `ThemeMatrixPresetScriptableEditor`; consumed by
  `ThemesGroup.AddGameDefined`), `GameResourceMetaScriptable` (licensing/attribution for the
  resources shipped with the game - **one asset per license**, covering id *ranges*, living in
  `Assets/Settings/Licensing/`. Which resource family an asset applies to is decided by which
  `GameResources` array holds it (`TextureMetas`/`AudioMetas`/`FontMetas`), not by a field on the
  asset - so it cannot claim one family while listed under another. Read through
  `Services/GameResourceMetaRegistry`, never off `GameResources` directly).

## `LevelState` and the Groups pattern

`LevelState` (`Assets/Code/Core/LevelState.cs`) is the root runtime struct - one instance lives for
the whole app session (constructed once in `RootScope`/wherever `LevelPlayer` is composed) and is
mutated in place as levels open/close. It's a flat bag of `Group` sub-structs, each an independent
`IDisposable` wrapper around one or more collections.

**`LevelState` is deliberately NOT `unmanaged`, and nothing needs it to be.** It is a field on
`GameData` that everything takes as `ref LevelState`, and no job ever receives it - jobs take the
individual groups (`BuildInstancesJob`'s `RectInstancesGroup`/`ShapeInstancesGroup`/
`EffectInstancesGroup`/`TextInstancesGroup`, `BuildAudioJob`'s `AudioGroup`, …). So **those** groups
must stay unmanaged, and the level's managed data lives in managed groups *beside* them rather than
as fields on the groups it belongs to. That is the whole reason `Texts`/`Curves` exist as separate
groups; it is a job-boundary constraint, not a statement about where the data belongs.

- `Settings` (`SettingsGroup`) - `Framerate` + the level's resolved random `Seed` (see
  "Determinism" below; never zero once resolved).
- `Ids` (`IdsGroup`) - **`Frame2Id` holds the RESOLVED span** (`Utils/FrameSpanFitMath.TryResolve`:
  the authored span clipped by every ancestor), while `Instances`' `RectInstance.startFrame` holds
  the **authored** one, because keyframes are stored local to it - see `LevelStateBuilder.AddObject`,
  swapping the two is silent. An object authored entirely outside its parent resolves to nothing and
  never enters `Frame2Id` at all, which is why a level is torn down off `Instances.ObjectTypes`
  rather than off the interval tree. `Frame2Id`/`Audio2Id` (`NativeQuickIntervalTree`, from the vendored
  `vertoker.UnityIntervalTree` package, keyed by frame range for spawn/despawn queries),
  `Id2ParentId` (hierarchy), `InframeIds` (objects created live in the editor, not from the level
  file - see below).
- `Instances`/`ShapeInstances`/`EffectInstances`/`TextInstances` - one group per `ObjectType`,
  each holding that type's keyframed fields as `NativeListedHashMap<ObjectId, TKeyState>` (from
  `BH.Shared.Collections` - a hashmap of *variable-length* keyframe lists per id) plus non-keyframed
  per-object fields as plain `NativeHashMap<ObjectId, T>`. `RectInstancesGroup` is the base set every
  object type shares (Position/Rotation/Scale/Size/Anchors/Pivot); the other three groups hold only
  their type's *extra* fields (`ShapeInstancesGroup` = texture/collider/color/UV + the resolved
  opaque verdict, see "Shapes: geometry and the two render paths",
  `EffectInstancesGroup` = the 7 `EffectXxxState`s, `TextInstancesGroup` = text/color/font size).
  **`EffectInstancesGroup` additionally versions its `States`** (`StateVersions`) - a version is the
  state's **content**, `xxHash3`-hashed, not a count of writes, which is what lets `GamePlayer`'s
  `EffectsProvider` catch "the data was edited" and "the object was pointed at another `EffectId`" by
  comparing a single `uint`. Content addressing is load bearing, not tidiness: the avatar re-applies
  its authored init data and skin **every frame** under `#if DEBUG`, and a monotonic counter turned
  each of those into a fresh edit, so the provider `Reinit`ed and replayed the graph at frame rate and
  the walk trail collapsed to one `MaxScrubTime` window. A 32-bit collision costs one edit its
  refresh until the object leaves and re-enters the frame; nothing is corrupted, and `ForceRefreshAll`
  repairs it. The two write methods are a real distinction on top of that: `SetState` is a content
  edit; `SetStatePerFrame` is for a state re-derived every frame (`Services.Shared`'s
  `AvatarData.SetRun`) whose pose genuinely differs every frame, so no hash would save it - it leaves
  the version alone entirely, since moving it would `Reinit` the graph every frame and leave the
  avatar with no particles at all, and those states reach the graph through
  `EffectInstance.UpdateMask` instead. Never index `States` to write.
- `Camera`/`Player`/`Themes`/`PostProcessing` - level-global (not per-object) keyframe timelines,
  each field a `NativeSortedList<int, TKeyState>` keyed by frame (not a plain `NativeList<TKeyState>`)
  since there's only one camera/player/theme/post-processing-set per level. `CameraGroup`
  additionally holds `ScreenLimit` (non-keyframed aspect clamp) and a keyframed `Backgrounds`
  (`Color3KeyState`, the themeable level background color). `ThemesGroup` additionally holds
  `Matrices` (`NativeHashMap<ThemeId, ThemeMatrix>`) - the actual per-theme color lookup table
  `ColorType.ThemeRef` resolves against; `Keyframes` only tracks *which* `ThemeId` is active when.
  `PostProcessingGroup` holds one `NativeSortedList<int, TKeyState>` per effect (Bloom/
  ChromaticAberration/Vignette/LensDistortion/FilmGrain/MotionBlur/ColorCurves/LiftGammaGain/
  ShadowsMidtonesHighlights/WhiteBalance/AnalogGlitch/DigitalGlitch) plus a non-keyframed `Active`
  on/off switch; `GamePlayer`'s `BuildPostProcessingJob`/`PostProcessingProvider` are the only
  consumers.
- `Audio` (`AudioGroup`) - one `AudioInstance` + optional per-effect `Audio*State` maps per `AudioId`, plus
  keyframed volume/stereo-pan.
- `Texts` (`TextsGroup`), `Curves` (`CurvesGroup`) and `ColorCurves` (`ColorCurvesGroup`) - the
  **managed** groups, holding the level
  data that cannot be `unmanaged`: a text object's display string and appearing mask
  (`Dictionary<ObjectId, Entry>`), an effect's curves/gradient (`Dictionary<EffectId, Entry>`), and a
  ColorCurves keyframe's eight colour grading curves (`Dictionary<int, AnimationCurve[]>`, keyed by
  the keyframe's own FRAME - legal because the track is `RuleCollectionUnique(Frame)` and the
  unmanaged mirror is keyed the same way, which is also why a keyframe MOVE has to re-key this one;
  see `GameEditor`'s `LevelKeyframeOperation.AddManaged`/`RemoveManaged`). A null curve is resolved
  to one of two SHARED neutrals on the way IN, so nothing downstream branches on null and a level
  with no grading allocates nothing per keyframe.
  They are groups of their own rather than fields on `TextInstances`/`EffectInstances` **because of
  the job boundary, not the data**: those groups are handed to `BuildInstancesJob` as whole fields,
  so they must stay unmanaged, while `LevelState` itself never enters a job and is therefore free to
  hold managed groups beside them. Both are threaded into the owning group's write methods as a
  parameter (`TextInstances.AddDefault(obj, framerate, texts)`, `EffectInstances.AddState(..., curves,
  ...)`) so "keep the two in sync" is enforced by the signature rather than by a rule; passing them by
  value is safe, since every piece of their state is behind a reference.
  - **A `TextsGroup` entry's version is a content hash of `(Text, Mask)`, never a counter** - the same
    call `EffectInstancesGroup` makes for its states, and here it is what makes the by-value copies
    safe (a counter field would diverge per copy). Retyping the same string is deliberately not an
    edit; a reused `ObjectId` across level loads matches a cached slot only when the text matches too.
    `TextsGroup.NullVersion` (0) is `TextsProvider`'s "slot never written" sentinel, so
    `GetContentHash` folds a zero hash to 1 - an entry hashing to 0 would make an unwritten slot look
    current and leave it holding the previous string forever.
  - An entry holds the **authored `IString`** beside the resolved string, which is what makes a
    language switch free: `RefreshLanguage()` re-resolves in place, the hash moves, and the player's
    slots recopy themselves because a moved version is already how they detect an edit. `Source` is
    null for text handed over already resolved (the avatar's, rewritten every frame) - those are
    skipped rather than wrapped in a `StringValue`, which would allocate one per text per frame for a
    value no language can change.
  - `CurvesGroup` replaced `CurveState`/`GradientState`, 128-byte unmanaged mirrors whose fixed size
    was the only thing capping a curve at 4 keys and a gradient at 4 stops, and whose 512 bytes rode
    through `EffectProperties` into the per-frame buffer for content that can only change through a
    version bump. Every entry holds **both** forms - the SDK `CurveValue`/`GradientValue` the editor
    edits and a save writes, and the `AnimationCurve`/`Gradient` the VFX graph is handed, converted
    once on write. `EffectState.curvesHash` is the load-bearing companion: a version is a hash of the
    state's bytes, so without folding the curve content back in, editing a curve would move no version
    and the graph would keep playing the old one.
  - Jobs never see either type. `GamePlayer`'s `TextsProvider`/`EffectsProvider` copy the group in at
    the top of every `Apply` (rather than taking one at construction, which would outlive the
    dictionary across a level load) and read it on the main thread only.
- `CompositeShapes` (`CompositeShapeGroup`) - `NativeListedHashMap<ShapeId, TriangleShapeState>`,
  shared by both game-defined (`GameResources.ShapePresets`) and level-defined
  (`srcLevel.Resources.CompositeShapes`) shapes - see `LevelStateBuilder.AddCompositeShapes`. Only
  collision reads it; a mesh is an engine object and lives in `ShapeMeshRegistry` instead.

**Every Group follows the same shape**: a constructor taking capacities that allocates every
collection (`Allocator.Persistent` for the unmanaged ones), an `Add`/`AddDefault` (+ `AddInframe`
where applicable) that populates it from an SDK source object, a `Remove`/`Clear`, and a `Dispose`
that disposes every field. Copy this shape exactly for any new group - don't add a group-specific
disposal pattern. A **managed** group (`TextsGroup`, `CurvesGroup`) follows it too, with `Dispose()`
clearing its dictionaries; what it must additionally guarantee is that it stays safe to copy by
value, i.e. it holds no mutable value-type state of its own - the reason `TextsGroup` versions by
content hash rather than by counter.

**"Inframe" objects** are objects created live by the in-game level editor (not loaded from the
level file) - see `AddInframeXxx`/`RemoveInframeXxx` on `LevelStateBuilder` and the matching
`AddInframe` overloads on each Group. Their ids come from `Services/Pools/InframeObjectIdPool`/
`InframeEffectIdPool` (`ObjectId.MaxInframeValue` downward) so they never collide with
file-persisted ids, and they get exactly one keyframe per field (on their own first frame) instead of a full
keyframe list - see `ObjectId.IsInframe()`. Their `ColliderId` is stated by the caller and has no
default: an inframe level needs a real hitbox, every overlay in the project passes `ShapeId.Null`.

**Anything about an inframe object that has to CHANGE over time is driven from the outside, one frame
at a time**, and that is the direct consequence of the single keyframe: there is no track to
interpolate. `ShapeInstancesGroup` has three setters for it - `SetInframeShape`, `SetInframeCollider`
and `SetInframeColor` - all writing element zero, beside `RectInstancesGroup.SetInframe` for the
transform. The menu arena's hazards are the worked example: they move, grow and fade in and out
entirely through those, and the same property is why a built FUTURE frame shows an inframe object
exactly where it is now (see `Assets/Code/Services/Menu/CLAUDE.md`, "The background is a choice, and the default plays itself").

## Determinism: how a random value is resolved

Every `RandomMinMax[Step]`/`RandomRect[Step]`/`RandomCircle`/`Color*MinMax` in a level resolves to a
number **addressed by what the author typed**, not drawn from a stream. Nothing advances, so order,
threading and frame skipping change nothing:

```
value = HashRandom.Hash(seed, frame, layer, startFrame, track, channel)
```

- **`RandomSource`** (`Models/RandomSource.cs`) is the constant half - `Seed` plus the object's
  **effective** `Layer` (its own plus every ancestor's) and its span's `StartFrame` (`ForObject`), an
  audio track's `AudioLayer` plus its span start (`ForTrack`), or neither for level-global event
  tracks (`Global`). Deliberately **not** `ObjectId`: an id is invisible in the editor and unstable
  across copy/paste, so an author could never reproduce a roll by reproducing the layout. The
  effective layer is what an author reads an object's depth as, so two children of different parents
  differ even when both carry the same local number - and reparenting a subtree rerolls it, which is
  consistent with a reparent moving the whole thing in draw order. The trade-off is real and
  intended - two objects sharing an effective layer *and* a start frame draw the same numbers, which
  one keystroke separates.
  - At runtime it comes from **`Utils/LayerMath.GetGlobalLayer(objectId, id2ParentId, layers)`**, the
    native twin of the managed `IObjectScope` overloads. It walks the **model** chain
    (`LevelState.Ids.Id2ParentId`), not the frame's `ParentFrameIndexes` the way
    `BuildInstancesParentingJob` does, so an ancestor that isn't alive this frame still contributes
    and a value can't change just because a parent scrolled out of frame.
- **`RandomKey`** (`Models/RandomKey.cs`) adds the track and the **keyframe's** frame. A random value
  is drawn once per keyframe and then interpolated like any other keyframe pair, so it reads as a
  value the author placed rather than as per-frame noise. `GetShake` is the deliberate exception.
- **`Utils/RandomTracks.cs`** holds the track ids, banded per family (object / camera /
  post-processing / audio / effect). **Append, never renumber** - a track id is part of what a level
  looks like. The effect band is the one exception, and a deliberate one: it is computed from
  `EffectGameStatic.Index_*` rather than restated, and those constants are grouped for readability
  and may be renumbered by the author (`Index_ParticleMesh` was inserted at 3, next to
  `Index_ParticleCount`, shifting everything after it). That reshuffles the random values of effect
  resource fields - and only those - in levels authored before the change.
- **Seed resolution has three tiers**, highest first: the launch override
  (`LevelPlayerInfo.Seed`, threaded through `LevelStateBuilder.AddLevel(..., seedOverride)`), the
  level's own `LevelSettings.Seed`, then a freshly generated number. `LevelRules.NullSeed` (0)
  means "not set" at both authored tiers and is the default everywhere, so an ordinary level still
  rerolls on every load. `SettingsGroup.Set`/`ResolveSeed` own that ladder, and both authored tiers
  are `LevelRules.AssertSeedInput`ed rather than clamped - folding an out-of-range number to 0 would
  turn a pinned run into an unpinned one, which is the failure the ladder exists to prevent.
- **`SettingsGroup.GenerateSeed()` is the only place a seed is DRAWN.** Every "Randomize" button and
  the generated tier alike go through it, so the `[LevelRules.MinValidSeed, MaxValidSeed]` guarantee
  holds in one place instead of at each call site (a second `Random.Range` spelled out inline is how
  one of them ends up able to produce `NullSeed`). It is also the **only** `UnityEngine.Random` call
  left on the playback path, and it runs once per level load. `PlayerService.RegenerateSeed` is the
  editor-only extra caller: it rerolls `LevelState`'s seed **without** touching the model, so it is
  not undoable and a reload resolves the ladder from scratch again.

`Shared`'s `HashRandom` is the hash itself (xxHash32 mixing, stateless, Burst-friendly). It replaced
`FastNoise` white noise, which was a hash underneath but took float coordinates and forced callers to
separate channels by argument position - hence the deleted `Utils/NoiseUtils.cs`.

The one-paragraph invariant - that randomness is ADDRESSED rather than drawn - is restated in
the repo-root `CLAUDE.md`, because `GamePlayer`, the editor and the SDK all key off the same hash.
