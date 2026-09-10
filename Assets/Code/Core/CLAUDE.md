# CLAUDE.md — Assets/Code/Core

This file is scoped to `Core` (asmdef), the engine-agnostic domain layer: level runtime state,
resource loading, and math/data helpers shared by `GamePlayer` and every `Services.*` assembly.
Depends only on `Shared` (no dependents below it in the layer stack besides `Shared` itself, and
the `BulletHeroSDK` submodule for save-format models). `GamePlayer`, `GameEditor`, and all
`Services.*` assemblies depend on `Core` — nothing in `Core` may depend upward on them.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) — this file only adds folder-local context.

## Mental model: two parallel data shapes

Almost everything in `Core` exists to convert between two shapes of the same data:

1. **SDK model** (`BH.SDK.Models.*`, from the `BulletHeroSDK` submodule) — the serialized,
   managed-class, human-editable level format (`Level`, `RectObject`/`ShapeObject`/`EffectObject`/
   `TextObject`, `LevelTrack`, keyframe/value types like `FloatKey`, `Vector2Value`, `FloatMinMax`).
   Values can be constants, `RandomMinMax[Step]`, or `RandomCircle` (see `IFloat`/`IInt`/`IVector2`
   etc. in the SDK). `LevelStateValuesExtensions` converts them into runtime structs and **preserves
   the tag** — it does not resolve anything; the parallel `UnityEngine.Random`-based resolvers that
   used to live there are gone (see "Determinism" below).
2. **Runtime state** (`Core.Models.*`) — flat, `unmanaged`, DOTS/Burst-friendly structs held in
   `NativeCollections` inside `LevelState`. Values keep their "random" tag alive as a `*KeyState`
   (`FloatKeyState`, `Float2KeyState`, ...) so `GamePlayer`'s per-frame jobs resolve them by key
   (`StateValuesExtensions.GetFloat/GetFloat2/...(in RandomKey)`) instead of freezing one roll at
   load — this is why `Core`'s conversion constructors (`FloatKeyState(FloatKey, framerate)`,
   `Float2KeyState(...)`, ...) exist per-field, not as one generic mapper.

`LevelStateBuilder` (`Assets/Code/Core/LevelStateBuilder.cs`) is the single place that walks a
freshly-loaded SDK `Level` and populates a `LevelState` with all of the above — read it first when
touching level load/save or the runtime data model, it's the map of which SDK type feeds which
`Core.Models.Groups.*` field.

**The build is STEPPED, and `AddLevel` is one call of the stepped form with the budget switched
off.** `BeginAddLevel` does the prologue (settings, the four event groups, the level's own themes,
shapes and effects) and hands back a `LevelBuildJob`; `StepAddLevel(job, ref state, budgetMs)` adds
objects until the budget runs out and returns false on the call that also rebuilds the interval
tree and adds the audio and composite shapes. With `NoBudget` the sweep runs to the end on the first
step, so `AddLevel` executes exactly the statements it always did — which is what makes having a
stepped form safe: there is only ONE implementation, and the editor's rebuild path and a player's
load both run it. `Services.Root`'s `PlayerService.BuildLevelAsync` is the frame-by-frame driver,
and it lives there rather than here because `ref LevelState` cannot cross an `await`. `Building` is
therefore cancellable and reports a fraction; **a cancelled build is FINISHED before it is undone**,
since half a level in `LevelState` is not a state `RemoveLevel` can walk.

## Layer map (folders)

- **(root)** — `GameResources` (ScriptableObject: fallback quad mesh, the **two** shape materials
  (`ShapeMaterialOpaque`/`ShapeMaterialTransparent`), VFX/audio/text prefabs, `ShapePresets` (the
  generated `ShapePresetLibraryScriptable`, geometry and baked meshes in ONE asset), per-category
  preset arrays — **no texture presets and no atlas any more**, see "The texture preset tier is
  gone" below),
  `ResourceSettings` (ScriptableObject: every
  `NativeCollection` capacity used to construct `LevelState`/registries/pools — read this before
  changing any group's initial capacity), `LevelState` (the root runtime struct, see below),
  `LevelStateBuilder` (SDK `Level` → `LevelState` conversion, see above).
- **Services/** — DI singletons doing IO, resource lifecycle, and prefab resolution (see "Central
  services" below).
- **Services/Pools/** — `BaseIdPool<TId>` (abstract `Get`/`Return`/`CreateNew`) backing the in-game
  editor's "inframe" object ids (see "Inframe objects" below): `InframeObjectIdPool` (int-counter-
  backed, negative range) and `InframeEffectIdPool` (Guid-backed — its own doc comment explains a
  real bug it fixes, duplicate `Guid.Empty` collisions in `EffectInstancesGroup` on a second avatar
  effect). Replaces the older single `LevelStateInframePool` class.
- **Services/Loaders/** — `IResourceLoader` implementations, **two** of them
  (`FileResourceLoader` = local disk/`file://`/a `jar:` URI inside an APK, `WebResourceLoader` =
  `http(s)://`). There is no Addressables loader: `ResourceUriType.AddressableKey` was removed from
  the format outright, because a key into a Unity content catalogue is the one location a level can
  name that no other tool can open - see `Docs/Issues/BUILTIN_LEVELS_HISTORY.md`. Both return
  `object` (boxed
  `Texture2D`/`AudioClip`/`UniTextFont`/`byte[]`/`string`) so `ResourceManager` can stay
  type-erased; `ResourceManager.Get*` unboxes.
- **Services/Registries/** — in-memory id ↔ engine-object lookup tables (see "Registries" below).
- **Editor/** — the layer's own Unity Editor tooling, in its **own assembly** (`Core.Editor.asmdef`,
  `includePlatforms: Editor`): `Shapes/ShapePresetGenerator` (walks
  `BH.SDK.Services.Shapes.ShapeCatalogService.EnumerateCatalog()` once and writes every built-in
  shape AND its render mesh into `ShapePresetLibraryScriptable`), `Shapes/ShapeIdCodeEmitter` (the
  `ShapeId.g.cs` text) and `Shapes/ShapeGeneratorSettingsScriptable` + its inspector (the asset that
  holds the output path and the Generate/Audit buttons — Editor-only, and the output path is a
  setting because the file it writes lands inside the SDK submodule). It is the only Editor-only
  code that lives inside a runtime layer's folder — everything else Editor-shaped sits in
  `Services/UnityEditor`.
- **Models/** — the runtime data model (see below). Root-level files (no subfolder):
  `EffectPropertyType`, `FrameData`, `LevelMetaInfo`, `ResourceContext`, `ThemeMatrix` (the
  `[StructLayout(Explicit)]` fixed-buffer struct `ColorType.ThemeRef` resolves against, one per
  `ThemeId`, held in `ThemesGroup.Matrices`), `TimeData`.
  `ProtectedEnvelope` (`ProtectedLoadResult` — why reading a possibly-protected document ended the
  way it did; its `NeedsPassphrase` arm is the one refusal a host answers by ASKING rather than by
  reporting, since nobody is told they got a password wrong before they were asked for one).
- **Models/Controls/** — the platform half of the control system: `PlatformKind`,
  `InputPlatformRules`, `ControlDeviceMask`. `PlatformKind` is deliberately COARSER than a per-OS
  enum — what changes a control default is how the machine is HELD, not which kernel it runs, so a
  desktop and a laptop are one kind while a console and a handheld console are not (Console and XR
  are declared before anything ships on them, so the tables have somewhere to grow rather than a
  switch falling through to Desktop). `InputPlatformRules` is **the only place a per-platform input
  decision is written down**, and every member takes the platform as an ARGUMENT rather than reading
  `Application`/`SystemInfo` inside — the same shape as `LevelPlayerSettings.GetRenderScale(bool
  isMobile)`, and what makes the tables testable with no device attached. Two gates decide whether a
  device may drive the avatar and conflating them is the mistake to avoid: **Permitted** is static,
  per platform, and lives here; **Present** is runtime, per device, and lives in each driver's
  `IsPresent` (`Services.Shared`'s `Controls/`).
- **Models/Groups/** — the `LevelState` sub-structs, one per data domain (see "Groups" below).
  Most are `unmanaged` because a job takes them whole; `TextsGroup`/`CurvesGroup` are the two managed
  ones, holding the level data no job reads.
- **Models/Instances/** — small per-object runtime-only structs cached alongside keyframe data
  (`RectInstance`'s cached frame/time range, `AudioInstance`, `EffectInstance`'s spawn-time flag,
  `TextInstance`). Audio *effect* state is not an instance struct — it lives as one
  `NativeHashMap<AudioId, Audio*State>` per effect kind on `AudioGroup`.
- **Models/KeyStates/** — the `*KeyState` structs: SDK keyframe + resolved-but-still-tagged value,
  laid out by the compiler with no `[StructLayout]` of their own (see "Conventions" below)
  (`FloatKeyState`, `Float2/3/4KeyState`, `Color3KeyState`, `Color4KeyState`, `Color4X4KeyState`,
  `IntKeyState`, `BoolKeyState`, `ShakeState`, `ThemeKeyState`, `CheckpointKeyState`,
  `ScreenLimitKeyState`, plus `KeyStates/PostProcessing/*` — one per effect, see below). Every one
  carries `frame`/`time`/`ease` (via `IKeyframeState`) plus a `type` tag (`IFloatState`/
  `IVector2State`/... via `StateValuesExtensions` dispatch) so the same struct can represent `Value`,
  `RandomMinMax[Step]`, or `RandomCircle`. `CheckpointKeyState` (backing `PlayerGroup.Checkpoints`)
  is the one nothing reads: checkpoints ARE consumed now, but a respawn is one managed decision per
  death rather than per-frame work in a job, so `Utils/CheckpointMath` reads the authored
  `List<Checkpoint>` off the level instead. The mirror is kept in lockstep with the model anyway —
  see that struct's own header.
- **Models/States/** — non-keyframed value structs: `FloatState`/`IntState`/`Vector2-4State`
  (single-frame version of the KeyStates, used for inspector "current value" fields and effect
  configs), `Color3State`/`Color4State`/`Color4X4State` (opaque RGB / RGBA / 4-corner texture
  coloring; all three support `ColorType.ThemeRef`, reading the active `ThemeMatrix` by index —
  `Color3` has no `RandomMinMaxStep`/gradient variant and an implicit alpha of 1.0, see its own doc
  comment), `ScreenLimitState` (aspect
  clamp for the game camera), `TriangleColliderState` (one collision triangle), `AlignmentState`.
- **Models/States/Effects/** — the 7 `EffectXxxState` structs (`EffectConfigState`, `EffectCoreState`,
  `EffectForcesState`, `EffectShapeState`, `EffectAngleState`, `EffectScaleState`, `EffectColorState`,
  plus `EffectShapeSpreadState` as a sub-state of `EffectShapeState`) — together they mirror every
  VFX Graph exposed property in `EffectGameStatic.UserProperties`; changing one requires updating
  both sides (`GamePlayer`'s job that pushes them to the VFX graph reads `EffectGameStatic.Index_*`).
  `EffectState` (`Models/States/Effects/EffectState.cs`) bundles all 7 into one composite struct —
  read this first, it's the actual per-effect-instance payload the other 7 only exist to compose.
- **Models/States/Audio/** — one struct per FMOD-less Unity `AudioMixerGroup` effect type
  (`AudioLowpassState`, `AudioHighpassState`, `AudioEchoState`, `AudioReverbState`,
  `AudioChorusState`, `AudioPitchShifterState`, `AudioDistortionState`, `AudioFlangeState`,
  `AudioCompressorState`, `AudioNormalizeState`, `AudioParamEQState`) — field order/naming mirrors
  `AudioGameStatic`'s mixer parameter name constants.
- **Models/States/PostProcessing/** — one `<Effect>State` per URP volume effect (Bloom,
  ChromaticAberration, Vignette, LensDistortion, FilmGrain, MotionBlur, ColorCurves, LiftGammaGain,
  ShadowsMidtonesHighlights, WhiteBalance, AnalogGlitch, DigitalGlitch — the last two backed by the
  vendored `URPGlitch` plugin), mirrored by `Models/KeyStates/PostProcessing/*` and
  `Models/Interfaces/PostProcessing/*`. Together they back `PostProcessingGroup` (see below),
  `Extensions/PostProcessingStateValuesExtensions.cs`, and `GamePlayer`'s `BuildPostProcessingJob`/
  `PostProcessingProvider`. Unlike Effects/Audio there's no external shader-property index table —
  these map 1:1 onto Unity's own URP `VolumeComponent` types, so a new field only needs updating
  here, `PostProcessingMath` (`GamePlayer`), and `PostProcessingProvider`.
  **ColorCurves is the one that broke the 1:1 shape, and it had to**: its payload is eight
  `AnimationCurve`s, so there is no `ColorCurvesState` and no `IColorCurvesState` any more — the
  key state kept only `frame`/`time`/`ease`/`active`, and the curves live in the managed
  `Models/Groups/ColorCurvesGroup` below. `ColorCurvesFrameData` therefore carries an ADDRESS
  (which two keyframes bracket the playhead, and how far between) rather than values. See
  `Docs/Issues/COLOR_CURVES_HISTORY.md`.
- **Models/Interfaces/** — the `unmanaged`-constraint interfaces every `*KeyState`/`*State`
  implements (`IFloatState`, `IIntState`, `IVector2/3/4State`, `IColor3State`, `IColor4State`,
  `IColor4X4State`, `IAudioState`, `IScreenLimitState`, `IKeyframeState`, `IInstanceState`,
  `ICompositeColliderShape`, plus `Interfaces/PostProcessing/*` — one per effect, e.g.
  `IBloomState`). Always constrain generic helpers as `where T : unmanaged, IXxxState` (see
  `StateValuesExtensions`) — this is what lets `GetFloat<T>`/`GetFloat2<T>`/... dispatch without
  boxing.
- **Models/Primitives/** — `ResourceId` (runtime-only load-session id, `0` = null/undefined, not
  persisted — distinct from the SDK's persisted `TypedResourceId`), `FrameIndex` (a *render-buffer*
  index, not a stable id; index `0` is reserved for the camera slot on rect instances only).
- **Models/Components/** — `IComponentData`/`IEnableableComponent` ECS tag/value components for
  `Entities.Graphics` (`ShapeInstanceIndexComponent`, `URPMaterialPropertyColorBL/BR/TL/TR`,
  `URPMaterialPropertyBaseMapUV`) — construct these via `Utils/ComponentUtils.CreateXxx`, don't
  build them inline in jobs.
- **Models/Scriptables/** — author-configured `ScriptableObject` presets consumed by `GameResources`:
  `FontResourceScriptable`/`AudioResourceScriptable`/`AudioResourceGroupScriptable` (game-defined
  resource + its `*ResourceId`. **Those ids are FROZEN and authored by hand — there is no generator
  and no setter.** A positive `AudioResourceId`/`FontResourceId` is written into level files and
  covered by a `GameResourceMetaScriptable` id RANGE, so renumbering one changes what an old level
  plays and who it credits; the assets used to be emitted by a tool that cleared the folder and
  renumbered from 1 in list order, which is the 78-shape defect all over again. `Core.Tests`'
  `GamePresetCatalog` is the frozen record — id, asset, target, pack — and `GamePresetCatalogTests`
  is what makes a renumbering, an unlisted asset, a null reference or a licence gap loud. Adding a
  preset means a new asset, a new row at the next unused id, and never reusing a retired one), `ShapePresetLibraryScriptable` (**one asset for all 497 built-in
  shapes**: a list of `ShapePresetEntry`, each carrying its `ShapeId`, its catalogue name, the
  geometry in **indexed** form — `float2 Vertices` + `int Indices` — and its own baked `Mesh` as a
  sub-asset of the same file, plus the union `Bounds` every render prototype gets. It replaced 78
  loose `CompositeShapeScriptable` assets AND a separate `ShapeMeshLibraryScriptable` that had to
  stay index-aligned with them; the mesh living inside the entry is what makes that alignment
  unrepresentable rather than merely documented. Generated output, never authored — see
  `Editor/Shapes/ShapePresetGenerator`. The contiguous `Triangles` soup collision wants is expanded
  on read, so the collision layout stays byte-for-byte what `vertoker.CollisionDetection2D` always
  got, and `TryGet` answers by dictionary rather than by scanning 497 entries),
  `EasePresetScriptable` (one baked preview curve per `EaseType`, regenerated via its
  `[Button("Regenerate")]` whenever `Utils/Easings.Get` changes — see its own doc comment),
  `EffectDataPresetScriptable`, `ThemeMatrixPresetScriptable` (game-defined `ThemeId → ThemeMatrix`
  preset, edited via `Services.UnityEditor`'s `ThemeMatrixPresetScriptableEditor`; consumed by
  `ThemesGroup.AddGameDefined`), `GameResourceMetaScriptable` (licensing/attribution for the
  resources shipped with the game — **one asset per license**, covering id *ranges*, living in
  `Assets/Settings/Licensing/`. Which resource family an asset applies to is decided by which
  `GameResources` array holds it (`TextureMetas`/`AudioMetas`/`FontMetas`), not by a field on the
  asset — so it cannot claim one family while listed under another. Read through
  `Services/GameResourceMetaRegistry`, never off `GameResources` directly).
- **Utils/** — static math/helper classes: `EffectGameStatic`/`AudioGameStatic` (shader-property/
  mixer-parameter index tables, see "Files that punch above their size"), `EffectDefaults` (the
  effect property default VALUES, split out of `EffectGameStatic` because Burst runs a type's
  static constructor at compile time — see below), `CameraMath`,
  `ComponentUtils`, `CompositeShapeUtils`, `Easings`, `LayerMath` (see below), `RandomTracks`
  (see "Determinism"), `ShapeMeshUtils`/`ShapeShaderResolver` (see "Shapes: geometry and the two
  render paths"), `PathUtils`, `ResourceUtils`, `SerializationModeUtils`, `UIMath`,
  `WebRequestUtils`, plus the four that own image loading — `ImageHeaderReader` (what a PNG's or
  JPEG's header states, read without decoding), `TextureLoadPlanner` (author's `TextureAuthoring`
  x player's `TexturesGraphicsSettings` x device -> one `TextureLoadPlan`), `TextureDecoder`
  (executes it: decode, repack, resize, mips, compress, wrap, drop the CPU copy) and
  `TextureLoadReport` (what one image actually became, DERIVED from the file's header plus the live
  texture, never stored — see the root CLAUDE.md's "Loading a level's images").
  - **`TextureDecoder` is the only place in this project that writes a wrap mode**, which is why the
    editor's `SetTextureWrap` reimports rather than poking `Texture2D.wrapModeU` on the registry's
    live texture: a second writer could disagree with the first, and a reload would silently revert
    it. It writes the two axes SEPARATELY (`wrapModeU`/`wrapModeV`, authored per axis since a strip
    that tiles along one axis is ordinary content) — never `wrapMode`, which sets all three at once
    and would flatten the pair into whatever U said.
  - **`TextureLoadPlan` carries `Filter` AND `Resample`**, and they are two questions rather than
    one member: how the finished texture is DRAWN is the player's `Filtering` overruled by the
    author's `Sampling` (sharp against soft is a look and costs the same either way), while how it is
    filtered while being RESIZED answers to `Kind == PixelArt` and to nothing else. `Repack` reads
    `Resample`; reading `Filter` there would let a player who chose Point globally — or an author who
    asked for hard pixels — turn every downscale into a nearest-neighbour one.
  - **`CursorResolver`** turns one frame of device input into a WORLD-space cursor target, as pure
    math with no engine state — which is what lets the whole device x mode matrix be tested with
    nothing attached. Two spaces meet here and mixing them up is the mistake to avoid: a sample is
    NORMALIZED to the camera rect (so a mouse, a stick and a tilt arrive comparable and a level plays
    the same on any screen), a target is in WORLD units rotated and scaled by the camera. Nothing in
    between is ever stored in pixels. Clamping the result into the camera is deliberately NOT done
    here — the project already has one place for that.
  - **`FrameDurationMath`** answers "how long is this level, really". `FrameDuration` is a COUNT, so
    the last legal frame is `FrameDuration - 1`, and a `FrameSpan`'s `EndFrame` is already the
    boundary after its last frame — which is why fitting content takes the largest `EndFrame`
    as-is while level-global keyframes still need the `+1` (a keyframe IS a frame, not a boundary).
    Per-object keyframes are deliberately not scanned: their `Frame` is LOCAL to the owning object,
    so the object's own span already bounds them.
  - **`ObjectSplitMath`** — where an object sits relative to a cut frame (`SplitSide`), for the
    editor's blade.
  - **`ActiveMath`** — the `Active` counterpart of `LayerMath`: the flag is INHERITED down the
    hierarchy exactly as layers are summed, so an object whose own checkbox is ticked can still be
    wholly absent from the level. Two questions kept apart on purpose — `IsActiveInHierarchy` is
    what the level does with the flag, `IsAncestryActive` is the ancestors alone, which is the one
    the editor's brief line reports (an object switched off by hand is already shown by the Active
    toggle beside it). Bounded by the object count against cyclic author data, like every walk here.
  - **`AntiAliasingModeUtils`** — the enum-to-URP mapping behind `UserSettings.Graphics
    .AntiAliasing`; see root CLAUDE.md's anti-aliasing entry for why the offered set is MSAA and
    FXAA and nothing else.

  - **`OrientationMath`** — the whole orientation ladder, and it answers TWO questions that must not
    be conflated: `ResolveLock` is what a phone is TOLD (level beats player setting, editor beats
    both, reached on mobile alone), `ResolvePortrait` is what every platform MEASURES from its own
    aspect, with a hysteresis band around 1:1 because a class flip relayouts the whole panel.
    `ResolveDisplayed` is the third: on a desktop the settings row is an instrument reporting the
    window's shape, not a control. Every member takes `PlatformKind` as an argument and reads no
    `Application`/`Screen` — the contract `InputPlatformRules` keeps, which is why this lives here
    rather than beside it (orientation is not input, and that file's header says so about itself).
  - **`DisplayModeUtils`** — the one place the SDK's `WindowMode` becomes `UnityEngine
    .FullScreenMode`. Written as a switch rather than a cast even though the values line up, because
    a cast is a silent dependency on an enum this project does not own.

  - **`LayerMath.GetGlobalLayer(objectId|obj, IObjectScope)`** is the edit-time counterpart of what
    `RectTransform2D.Apply` already does at runtime (`layer += parent.layer`): `Layer` is local to an
    object's immediate parent *everywhere*, so anything that needs a real draw order must sum the
    parent chain rather than read `obj.Layer`. Both overloads tolerate an unresolvable id (`Null`/
    `Camera`/`LocalPlayer`/`PrefabRoot`/missing → contributes 0), and the `RectObject` overload works
    for an object not yet inserted into the scope (timeline rebuild loops, creation previews). It
    guards against parent cycles by object count and `BHLogger.LogWarning`s instead of hanging —
    a cycle is a graph invariant (`GraphRule.ParentCycle`), and the game's own load path skips
    validation entirely (`LevelLoaderService` defaults `LoadLevel` to `LevelValidation.Skip`).
    A third, **native** overload `(objectId, in NativeHashMap Id2ParentId, in NativeHashMap Layers)`
    is the per-frame twin used by `BuildInstancesJob` to key randomness (see "Determinism") — same
    result, bounded by `LevelRules.MaxObjectDepth` instead of by the object count, and silent rather
    than logging, since it runs inside a job.
  - **`LayerMath.FindFirstFreeLayer` / `FindFreeLayerOffset`** answer "where does a new object go in
    draw order". The first moved here from `CreateObjectOperation` (still its thinnest caller) once a
    paste needed the same answer without being an operation; the second is its multi-object form and
    is deliberately **not** a loop over it — moving N objects one at a time lets each settle into the
    nearest hole, which collapses the spacing the author gave them, so one shared offset moves the
    whole set exactly like the paste's single frame offset does for time.
  - **`ObjectSubtreeUtils`** is the copy/paste counterpart of `PrefabMaterializer` — `Collect` deep-
    copies a selection plus everything under it (an object whose parent stayed behind becomes a root,
    a placement's materialized children are skipped since the copy re-materializes them),
    `Materialize` writes it into a scope with fresh ids, remapped parents and root-only frame/layer
    offsets. It is kept separate from `PrefabMaterializer` because that service owns a placement's own
    identity (`ObjectIds`/`Modifications`/resync/cycle checks) and an authored selection has none —
    but the two share the Copy → mint → remap → shift shape, so read `MaterializePlacement`/
    `RemapParents` alongside it if either changes. Free of `LevelState` and every Unity type on
    purpose (`Tests/ObjectSubtreeUtilsTests`); writing the result into `LevelState` and
    re-materializing any copied placement are `GameEditor`'s `OpLevelPasteObjects`' job.
  - **`HierarchyMath`** is `LayerMath`'s depth counterpart and the single owner of the parent-depth
    budget: `GetDepth` (chain length **including the object itself** — so an object parented under X
    has exactly `GetDepth(X)` ancestors), `GetSubtreeHeight`, `GetTemplateDepth`, and the two
    `WouldExceedDepth` overloads used by `GameEditor`'s `OpLevelObjectParent` (reparent) and
    `PrefabMaterializer` (materialize/resync). The cap is `LevelRules.MaxObjectDepth` = 15, one below
    the player's `LevelPlayerSettings.MaxChildInherit` (16, the `stackalloc` in
    `BuildInstancesParentingJob`) — the spare level is what the editor's own selection/gizmo overlays
    occupy, and `GamePlayer.Tests/ParentDepthBudgetTests` pins the two constants together. Every walk
    is bounded, since author data can be cyclic.
- **Extensions/** — static extension methods operating across the two data shapes (see "Mental
  model" above): `LevelValuesExtensions`/`LevelStateValuesExtensions` (SDK value → `*State`,
  tag-preserving conversion only), `StateValuesExtensions` (the key-addressed resolver, see
  "Determinism"),
  `StateValuesEquatable` (generic `Equals`/`GetHashCode` per `*State`), `EffectStateValuesExtensions`/
  `PostProcessingStateValuesExtensions` (the reverse `*State` → SDK round-trip, used by the in-game
  editor's Effect/PostProcessing inspectors).
- **Tests/** — `Core.Tests.asmdef`, EditMode/NUnit (`FileLoaderServiceEnvelopeTests`,
  `SerializationModeUtilsTests`,
  `LayerMathTests`, `PathUtilsTests`, `RandomResolveTests`/`SettingsGroupSeedTests` — the two that
  pin "Determinism" below).

## `LevelState` and the Groups pattern

`LevelState` (`Assets/Code/Core/LevelState.cs`) is the root runtime struct — one instance lives for
the whole app session (constructed once in `RootScope`/wherever `LevelPlayer` is composed) and is
mutated in place as levels open/close. It's a flat bag of `Group` sub-structs, each an independent
`IDisposable` wrapper around one or more collections.

**`LevelState` is deliberately NOT `unmanaged`, and nothing needs it to be.** It is a field on
`GameData` that everything takes as `ref LevelState`, and no job ever receives it — jobs take the
individual groups (`BuildInstancesJob`'s `RectInstancesGroup`/`ShapeInstancesGroup`/
`EffectInstancesGroup`/`TextInstancesGroup`, `BuildAudioJob`'s `AudioGroup`, …). So **those** groups
must stay unmanaged, and the level's managed data lives in managed groups *beside* them rather than
as fields on the groups it belongs to. That is the whole reason `Texts`/`Curves` exist as separate
groups; it is a job-boundary constraint, not a statement about where the data belongs.

- `Settings` (`SettingsGroup`) — `Framerate` + the level's resolved random `Seed` (see
  "Determinism" below; never zero once resolved).
- `Ids` (`IdsGroup`) — **`Frame2Id` holds the RESOLVED span** (`Utils/FrameSpanFitMath.TryResolve`:
  the authored span clipped by every ancestor), while `Instances`' `RectInstance.startFrame` holds
  the **authored** one, because keyframes are stored local to it — see `LevelStateBuilder.AddObject`,
  swapping the two is silent. An object authored entirely outside its parent resolves to nothing and
  never enters `Frame2Id` at all, which is why a level is torn down off `Instances.ObjectTypes`
  rather than off the interval tree. `Frame2Id`/`Audio2Id` (`NativeQuickIntervalTree`, from the vendored
  `vertoker.UnityIntervalTree` package, keyed by frame range for spawn/despawn queries),
  `Id2ParentId` (hierarchy), `InframeIds` (objects created live in the editor, not from the level
  file — see below).
- `Instances`/`ShapeInstances`/`EffectInstances`/`TextInstances` — one group per `ObjectType`,
  each holding that type's keyframed fields as `NativeListedHashMap<ObjectId, TKeyState>` (from
  `BH.Shared.Collections` — a hashmap of *variable-length* keyframe lists per id) plus non-keyframed
  per-object fields as plain `NativeHashMap<ObjectId, T>`. `RectInstancesGroup` is the base set every
  object type shares (Position/Rotation/Scale/Size/Anchors/Pivot); the other three groups hold only
  their type's *extra* fields (`ShapeInstancesGroup` = texture/collider/color/UV + the resolved
  opaque verdict, see "Shapes: geometry and the two render paths",
  `EffectInstancesGroup` = the 7 `EffectXxxState`s, `TextInstancesGroup` = text/color/font size).
  **`EffectInstancesGroup` additionally versions its `States`** (`StateVersions`) — a version is the
  state's **content**, `xxHash3`-hashed, not a count of writes, which is what lets `GamePlayer`'s
  `EffectsProvider` catch "the data was edited" and "the object was pointed at another `EffectId`" by
  comparing a single `uint`. Content addressing is load bearing, not tidiness: the avatar re-applies
  its authored init data and skin **every frame** under `#if DEBUG`, and a monotonic counter turned
  each of those into a fresh edit, so the provider `Reinit`ed and replayed the graph at frame rate and
  the walk trail collapsed to one `MaxScrubTime` window. A 32-bit collision costs one edit its
  refresh until the object leaves and re-enters the frame; nothing is corrupted, and `ForceRefreshAll`
  repairs it. The two write methods are a real distinction on top of that: `SetState` is a content
  edit; `SetStatePerFrame` is for a state re-derived every frame (`Services.Shared`'s
  `AvatarData.SetRun`) whose pose genuinely differs every frame, so no hash would save it — it leaves
  the version alone entirely, since moving it would `Reinit` the graph every frame and leave the
  avatar with no particles at all, and those states reach the graph through
  `EffectInstance.UpdateMask` instead. Never index `States` to write.
- `Camera`/`Player`/`Themes`/`PostProcessing` — level-global (not per-object) keyframe timelines,
  each field a `NativeSortedList<int, TKeyState>` keyed by frame (not a plain `NativeList<TKeyState>`)
  since there's only one camera/player/theme/post-processing-set per level. `CameraGroup`
  additionally holds `ScreenLimit` (non-keyframed aspect clamp) and a keyframed `Backgrounds`
  (`Color3KeyState`, the themeable level background color). `ThemesGroup` additionally holds
  `Matrices` (`NativeHashMap<ThemeId, ThemeMatrix>`) — the actual per-theme color lookup table
  `ColorType.ThemeRef` resolves against; `Keyframes` only tracks *which* `ThemeId` is active when.
  `PostProcessingGroup` holds one `NativeSortedList<int, TKeyState>` per effect (Bloom/
  ChromaticAberration/Vignette/LensDistortion/FilmGrain/MotionBlur/ColorCurves/LiftGammaGain/
  ShadowsMidtonesHighlights/WhiteBalance/AnalogGlitch/DigitalGlitch) plus a non-keyframed `Active`
  on/off switch; `GamePlayer`'s `BuildPostProcessingJob`/`PostProcessingProvider` are the only
  consumers.
- `Audio` (`AudioGroup`) — one `AudioInstance` + optional `AudioEffectsInstance` per `AudioId`, plus
  keyframed volume/stereo-pan.
- `Texts` (`TextsGroup`), `Curves` (`CurvesGroup`) and `ColorCurves` (`ColorCurvesGroup`) — the
  **managed** groups, holding the level
  data that cannot be `unmanaged`: a text object's display string and appearing mask
  (`Dictionary<ObjectId, Entry>`), an effect's curves/gradient (`Dictionary<EffectId, Entry>`), and a
  ColorCurves keyframe's eight colour grading curves (`Dictionary<int, AnimationCurve[]>`, keyed by
  the keyframe's own FRAME — legal because the track is `RuleCollectionUnique(Frame)` and the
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
  - **A `TextsGroup` entry's version is a content hash of `(Text, Mask)`, never a counter** — the same
    call `EffectInstancesGroup` makes for its states, and here it is what makes the by-value copies
    safe (a counter field would diverge per copy). Retyping the same string is deliberately not an
    edit; a reused `ObjectId` across level loads matches a cached slot only when the text matches too.
    `TextsGroup.NullVersion` (0) is `TextsProvider`'s "slot never written" sentinel, so
    `GetContentHash` folds a zero hash to 1 — an entry hashing to 0 would make an unwritten slot look
    current and leave it holding the previous string forever.
  - An entry holds the **authored `IString`** beside the resolved string, which is what makes a
    language switch free: `RefreshLanguage()` re-resolves in place, the hash moves, and the player's
    slots recopy themselves because a moved version is already how they detect an edit. `Source` is
    null for text handed over already resolved (the avatar's, rewritten every frame) — those are
    skipped rather than wrapped in a `StringValue`, which would allocate one per text per frame for a
    value no language can change.
  - `CurvesGroup` replaced `CurveState`/`GradientState`, 128-byte unmanaged mirrors whose fixed size
    was the only thing capping a curve at 4 keys and a gradient at 4 stops, and whose 512 bytes rode
    through `EffectProperties` into the per-frame buffer for content that can only change through a
    version bump. Every entry holds **both** forms — the SDK `CurveValue`/`GradientValue` the editor
    edits and a save writes, and the `AnimationCurve`/`Gradient` the VFX graph is handed, converted
    once on write. `EffectState.curvesHash` is the load-bearing companion: a version is a hash of the
    state's bytes, so without folding the curve content back in, editing a curve would move no version
    and the graph would keep playing the old one.
  - Jobs never see either type. `GamePlayer`'s `TextsProvider`/`EffectsProvider` copy the group in at
    the top of every `Apply` (rather than taking one at construction, which would outlive the
    dictionary across a level load) and read it on the main thread only.
- `CompositeShapes` (`CompositeShapeGroup`) — `NativeListedHashMap<ShapeId, TriangleShapeState>`,
  shared by both game-defined (`GameResources.CompositeShapes`) and level-defined
  (`srcLevel.Resources.CompositeShapes`) shapes — see `LevelStateBuilder.AddCompositeShapes`. Only
  collision reads it; a mesh is an engine object and lives in `ShapeMeshRegistry` instead.

**Every Group follows the same shape**: a constructor taking capacities that allocates every
collection (`Allocator.Persistent` for the unmanaged ones), an `Add`/`AddDefault` (+ `AddInframe`
where applicable) that populates it from an SDK source object, a `Remove`/`Clear`, and a `Dispose`
that disposes every field. Copy this shape exactly for any new group — don't add a group-specific
disposal pattern. A **managed** group (`TextsGroup`, `CurvesGroup`) follows it too, with `Dispose()`
clearing its dictionaries; what it must additionally guarantee is that it stays safe to copy by
value, i.e. it holds no mutable value-type state of its own — the reason `TextsGroup` versions by
content hash rather than by counter.

**"Inframe" objects** are objects created live by the in-game level editor (not loaded from the
level file) — see `AddInframeXxx`/`RemoveInframeXxx` on `LevelStateBuilder` and the matching
`AddInframe` overloads on each Group. Their ids come from `Services/Pools/InframeObjectIdPool`/
`InframeEffectIdPool` (`ObjectId.MaxInframeValue` downward) so they never collide with
file-persisted ids, and they get exactly one keyframe per field (frame 0) instead of a full
keyframe list — see `ObjectId.IsInframe()`. Their `ColliderId` is stated by the caller and has no
default: an inframe level needs a real hitbox, every overlay in the project passes `ShapeId.Null`.

**Anything about an inframe object that has to CHANGE over time is driven from the outside, one frame
at a time**, and that is the direct consequence of the single keyframe: there is no track to
interpolate. `ShapeInstancesGroup` has three setters for it — `SetInframeShape`, `SetInframeCollider`
and `SetInframeColor` — all writing element zero, beside `RectInstancesGroup.SetInframe` for the
transform. The menu arena's hazards are the worked example: they move, grow and fade in and out
entirely through those, and the same property is why a built FUTURE frame shows an inframe object
exactly where it is now (see the root `CLAUDE.md`, "The menu background").

## Shapes: geometry and the two render paths

A `ShapeObject` is no longer a textured quad. Each of the 497 built-in shapes carries **real
geometry**, and the render path it takes is a per-object decision made once, at load.

- **The shapes are GENERATED, and the generator is not here.**
  `BH.SDK.Services.Shapes.ShapeCatalogService` decides which shapes exist (form × sector × thickness
  × invert, minus seven degenerate combinations) and builds each one's geometry in pure C# — no
  Unity, no boolean solver, testable on its own. `Core/Editor/Shapes/ShapePresetGenerator` is the
  Unity half: it walks that catalogue once and writes the entry and its baked mesh side by side into
  `ShapePresetLibraryScriptable`, then emits the `ShapeId` constants. Nothing in `Core` builds shape
  geometry at edit time any more; `CompositeShapeUtils` and `ShapeComposerReference` survive only as
  what `Core.Tests`' `ShapeCatalogPhysicsParityTests` rebuilds the same shapes through for a second
  opinion — and that oracle is **coarse, by measurement rather than by assumption**. Its circle is an
  inscribed polygon covering 96.0% of the true disc, which is constant across radii only at
  `CurveStride = 0.5`; at the 0.06 the shapes were once hand-authored with, the same circle lands
  anywhere between 99% and 63% depending on radius alone, and below about 0.02 the composer returns
  no polygons at all. So the stride is not the chord length its name suggests, smaller is not finer,
  and the parity test's 15% window is what that coarseness costs — see its header before tightening
  it. A real structural error (a ring built inside out, a sector cut on the wrong side of an axis,
  an inverted shape that is not the complement of what it inverts) is 30% or worse.
- **One entry, two consumers.** `ShapePresetEntry` stores the shape **indexed** (`Vertices` +
  `Indices`). Rendering wants that form directly; collision wants contiguous triples, so
  `CompositeShapeGroup` expands it through `ShapeMeshUtils.ExpandTriangles` at load and the vendored
  collision package sees exactly the layout it always did.
- **Geometry is centred on its BOUNDING BOX, and every point is inside `[-0.5, 0.5]`.** This is the
  one thing that reversed. The old library centred each polygon on its CIRCUMCENTRE, which for an
  odd side count is not the centre of its bounding box — so 31 of 78 presets reached out to 0.577,
  the editor's collider overlay carried a 1.25 margin to compensate, and the object's rect was not
  what it drew. Fitting a form by its bounds instead costs nothing (each one still measures exactly
  1 across its longer axis) and makes the rect honest, which is what `PickObjectsJob`, every
  gizmo and every overlay already assumed. `VisualPivot` is gone: the offset it carried is now the
  pivot that rotates a shape about its CENTRE OF MASS — same numbers, opposite role — and lives in
  `BH.Shared.alignment` as `equilateral3/5/7/9/11` and `rightTriangle`, offered on the Pivot field
  by `Services.GameEditor`'s `ShapePivotPresetFactory`. Only six forms need one; every even-sided
  polygon and the circle balance on their box centre exactly.
- **A form's offset is shared by every shape built from it.** A slice, a ring or an inversion of a
  hexagon lives in the hexagon's frame, not its own — which is what makes switching an object from
  `Hexagon` to `Hexagon_S4` truncate the shape where it stands instead of moving and rescaling it,
  and what keeps a ring concentric with the disc it belongs to.
- **Geometry is keyed by SHAPE, appearance by TEXTURE.** `ShapeInstancesGroup.ShapeId2MeshId` holds
  the mesh per `ShapeId` (built-ins from the generated library, level shapes built at load by
  `ShapeMeshRegistry.RegisterUserDefined`); the `ResourceId2*` maps stay keyed by texture. The mesh
  used to be implied by the texture, which is what made "a triangle painted with my own PNG"
  inexpressible. An unresolvable `ShapeId` draws NOTHING rather than falling back to a quad — a
  substitute square would hide the bug behind plausible output. `ShapeMeshUtils` is the whole conversion surface and is pure/testable:
  `BuildIndexed` (soup → indexed, used by the baker), `ExpandTriangles` (indexed → soup),
  `CreateMesh`, `CountBackFacing` (how many triangles disagree with the authored winding — the
  source does not agree with itself, see `BuildIndexed`), `GetNormalization`, `SignedDoubleArea`.
- **The texture preset tier is gone, and with it every game-defined texture.** The built-in shapes
  used to exist twice — once as geometry, once as cells of a 2048 atlas — so the second copy was
  deleted: `GameResources` no longer carries `_texturePresetsCount`/`_texturePresetsAtlas`/
  `_splitCount`/`CalculateAtlasUV`/`GetTextureResourceId`, `TextureResourceId` no longer declares its
  78 named ids (`Square`, `Circle_T32`, …), `RegistryManager.RegisterGameDefined` registers only
  `TextureResourceId.Null`, and no bake reads the atlas back off the GPU to measure per-cell
  opacity any more. **The atlas and its `.psd` sources are untouched on disk** — and nothing
  references them at last: `AlignmentPresetsView.uxml` held the final four references, as the icons
  of its shape-pivot buttons, until that column started drawing real shapes instead.
  Consequences worth knowing: every texture in `TextureRegistry` is now either a level's own or the
  `Null` entry; `ResourceId2TextureOpaque` answers from `IsFormatOpaque` alone, so a shape is opaque
  only with no texture or an alpha-less one; a level authored against an old build keeps its
  game-defined `TextureResourceId` in the file, resolves to nothing and draws its shape untextured;
  and `TextureSelectorView`'s Game-defined group hides itself while empty. The int RANGE stays a
  format contract (`IsGameDefined`, `MinGameDefinedValue`) — a future build may ship images again.
- **The render mesh carries three channels and a winding the authored data does not**, all of them
  for consumers other than this game's own shader:
  - **UV** is the shader's own formula materialized, `positionOS.xy + 0.5` — and now that every
    built-in shape is inside `[-0.5, 0.5]`, it lands inside `[0, 1]` for all of them, which the 31
    circumcentre-fitted presets did not. `Unlit2D_*.shader` never reads it
    (it computes the same value in the vertex stage, so ECS rendering is unchanged); a mesh without
    it draws a particle sampling a single texel.
  - **Triangles are flipped to clockwise** (`BuildFrontFacingIndices`, by measured sign per
    triangle, not blindly). Authored geometry is counter-clockwise and Unity's front face is
    clockwise, so every one of these meshes was back-face-first — invisible to this game only
    because **both shape materials set `_Cull Off`** (the shader's own default of `Back` is
    overridden in `ReleaseOpaque.mat`/`ReleaseTransparent.mat`). A plain `MeshRenderer` and a VFX
    mesh output both cull back faces and drew nothing at all. The flip lives here rather than in
    `BuildIndexed` because collision reads those same indices, and they are what a level file and
    every shape preset already store.
  - **Normal `-Z` and tangent `(1,0,0,-1)`** — the face the flipped winding presents, matching
    Unity's own Quad. Nothing in this game reads either, which is why only `Core.Tests`'
    `ShapeMeshChannelTests` can notice them going missing.

  See `GamePlayer`'s "Particle geometry" for the consumer that forced all four.
- **`ShaderType` (SDK) is authored, the verdict is derived.** `Auto`/`Opaque`/`Transparent` on the
  object; `ShapeShaderResolver.ResolveOpaque` turns it into one `bool`. Its contract is one
  sentence — **`Auto` never changes how a level looks** — so it goes opaque only when every alpha
  it can *prove* resolves to 1: literal alpha, both ends of a `RandomMinMax`, a `ThemeRef` slot
  checked against **every reachable theme** (a `ThemeKeyframe` can switch mid-level and the pool is
  fixed for the object's lifetime), an **empty** colour track (empty = defaults = alpha 1, not
  "unknown"), and a fully opaque texture. Any non-empty **UV** track forces transparent, because
  `_BaseMap_ST` is overridden per instance and can sample a neighbouring cell's padding.
- **The verdict is stored, not recomputed.** `ShapeInstancesGroup.Shaders`
  (`ObjectId → bool`) holds it; `ResolveShader` is what an editor operation calls after touching
  colour/UV/texture/`ShaderType`, and it deliberately **updates only an existing entry** (a Prefab
  *template* object has no `LevelState` entry — only a placement's materialized copy does).
  Inframe objects have no `ShapeObject` to resolve from, so `AddInframe` takes the verdict as an
  argument (and the `ColliderId` beside it), defaulting to transparent — gizmos, selection outlines and marching ants all live on
  alpha. A caller passing `opaque: true` (the menu background) asserts what the resolver would
  otherwise have to prove: every alpha it draws with is 1. Nothing re-checks it.
- **Per-texture lookups all key off `TextureResourceId`**: `ResourceId2MaterialId` /
  `ResourceId2MaterialIdOpaque` (one batch material per render path, picked per object by
  `BuildInstancesJob.GetMaterialId`), `ResourceId2MeshId`,
  `ResourceId2DefaultUV`, `ResourceId2TextureOpaque`. The last one answers "yes" for a user image
  only when its format carries no alpha channel at all — content is still never scanned (that would
  be a CPU read of every user texture at load), so anything with an alpha channel is conservatively
  transparent and loses nothing but early-Z. **What changed is how often that verdict is "yes"**:
  `TextureDecoder` reads the FILE HEADER (33 bytes, no decode) and repacks an image whose container
  cannot be transparent into an alpha-less format, so an ordinary opaque PNG — which `LoadImage`
  always hands back as ARGB32 — now reaches this map as opaque instead of paying for blending
  forever. Keeping opacity here rather than in `GameResources` is what makes the verdict computable
  from `LevelState` alone, which is all a `LevelEditorOperation` ever sees.

`GamePlayer` owns what happens with the verdict (two entity pools, the partitioned index space, the
depth tie-break) — see its CLAUDE.md.

## Registries (`Services/Registries/`)

Registries are the in-memory id → live-engine-object lookup tables, separate from `LevelState`'s
per-object keyframe data:

- `ResourceRegistry` — generic `ResourceId → (uri, ResourceType, boxed object)` map; owned by
  `ResourceManager`, not meant to be used directly by anything else.
- `TextureRegistry` — `TextureResourceId ↔ BatchMaterialID` (the `Entities.Graphics`
  `EntitiesGraphicsSystem.RegisterMaterial` handle) + cached `Texture`/UV. One resource registers
  **a pair** of batch materials, one per template (`(Opaque, Transparent)`); `GetBatchMaterialID`
  without the `bool opaque` argument still answers the transparent one, so old call sites keep the
  behaviour they had. Both talk to ECS directly — this and `ShapeMeshRegistry` are the only two
  registries that do.
- `ShapeMeshRegistry` — `ShapeId → BatchMeshID`, the mesh half of what `TextureRegistry` does for
  materials: `RegisterGameDefined` walks `ShapePresetLibraryScriptable`'s entries and takes each
  one's own mesh (no index arithmetic — the mesh belongs to the entry), `RegisterUserDefined` builds
  one at load for a level's own `CompositeShape`. An unresolvable id draws **nothing** rather than
  falling back to a quad: every shape either has a mesh or is deliberately Null, and a substitute
  square would hide the bug behind plausible output.
- `FontRegistry`/`AudioRegistry` — plain bidirectional `FontResourceId ↔ UniTextFont` /
  `AudioResourceId ↔ AudioClip` maps, no ECS involvement.

`RegistryManager` is the DI-facing service wrapping all of them: `RegisterGameDefined`/
`UnregisterGameDefined` handle `GameResources`' built-in presets (loaded once, live for the whole
app session — see its own comment on why these bypass Addressables). `LoadUserDefined`/
`UnloadUserDefined` handle a level's full resource set on open/close. `AddUserTexture`/`RemoveUserTexture`
(+ Font/Audio variants) are the **incremental single-resource** counterparts used when the in-game
editor adds/removes one resource on an already-open level — callers must keep the level model's
persisted `LevelResources` lists in sync themselves (see the doc comment above `LoadUserDefined`);
`ShapeInstancesGroup.AddTexture`/`RemoveTexture` is the matching incremental counterpart on the
`LevelState` side (see `OpLevelAddTextureResource` in `GameEditor` for the full flow).

## Resource loading pipeline

`ResourceManager.Load(uri, ResourceUriType, ResourceType, context, token)` is the single entry
point for loading anything — it dispatches to `FileResourceLoader` or `WebResourceLoader` by
`ResourceUriType`, stores the loaded object in `ResourceRegistry` under a fresh `ResourceId`,
and returns that id (`ResourceId.Null` = load failed — always check before use).

**`LevelPath` resolves against `context.LevelBase`, a RESOLVED LOCATION rather than a folder name**,
and nothing prefixes `persistentDataPath` onto it any more. That is what lets one branch serve a
level in the player's folder, a level in somebody else's (workshop) and a level shipped inside the
build, whose base is a `jar:` URI on Android. The join is `ResourceUtils.CombineUri`, never
`Path.Combine`: that one discards its left argument when the right is rooted, so an authored uri of
`/music.mp3` used to escape the level folder, and prefixing a persistent path onto a `jar:` base is
dropped on Windows but NOT on Android. An unknown `ResourceUriType` is a MISSING RESOURCE - logged,
`ResourceId.Null` - rather than an exception thrown across a loading screen. `Unload(resourceId)`
is the only teardown path and routes back through the same loader + `ResourceUtils.DestroyResource`.
`RegistryManager` is the only caller that should ever touch `ResourceManager` directly — everything
else goes through `RegistryManager`'s typed `Get*`/`AddUser*`/`RemoveUser*` API.

**An image is the one resource kind with a PLAN behind it**, and `ResourceContext` is what carries
it: alongside the level's base location it now holds the player's `TexturesGraphicsSettings` (a LIVE
reference into `UserSettings`, so a settings change needs nothing pushed) and the one resource's
own `TextureAuthoring` — the author's six answers (`Kind`/`Alpha`/`Sampling`/`Compression`/`WrapU`/
`WrapV`) as one value — spliced in per resource by `RegistryManager.LoadResourceAsync`. Both loaders
that read a level's own files resolve that pair through `Utils/TextureLoadPlanner` and execute the
result through `Utils/TextureDecoder`. See the root CLAUDE.md, "Loading a level's images", for the
split the planner implements and the three measured Unity facts the decoder is written against.

**`LevelCacheService` is DEAD CODE and a deletion candidate** - it is not registered in `RootScope`,
`LevelLoaderService` does not hook it, and no `cache/` directory is created at runtime. It was the
host half of the SDK's level pool (`BH.SDK.Services.Cache`); it is kept in the tree only so the
session that builds the `.blob` format can read it before deleting it. Same for
`PathUtils.GetLevelCacheDirectoryInfo` and the SDK's `FileNames.CacheDirectory`. See
`Docs/Issues/MODEL_CODEGEN_HISTORY.md` and `LOADING_HISTORY.md` §10. **Do not wire it back up to make
something faster** - that is the format's job now.

`FileLoaderService` (JSON load/save via `SerializationService` + `WebRequestUtils`, `DebounceSave`
uses one process-wide shared `CancellationTokenSource` so overlapping debounced saves collapse into
one write) and `LevelLoaderService` (meta/level file read+write, level directory create/delete) sit
one layer above `ResourceManager`/`FileLoaderService` and are what `Services.*` screens actually call
for level open/save/delete — see their SDK-facing `Level`/`LevelMeta`/`LevelMetaInfo` return types.

**`LevelLoaderService` validates on the EDITOR path and not the player's**, and the `LevelValidation`
enum beside it is where that is said: `LoadLevel` defaults to `Skip`, `LoadLevelProtected` to
`Report`. Validation is for authors - on volcano it is ~850 ms of a ~3 s open - and on the playback
path its only consumer was twenty capped console lines that nothing acted on. Anything claiming it
runs on every level read predates that enum.

`LevelBackupService` is the third of that family and the odd one out: it writes the editor's
autosaves to `backups/<level id>/backup_level_<timestamp>.<level's own format>`, **outside** the
level's folder and outside `levels/` entirely. A backup carries the level alone (no metadata, no
resources), survives the level being deleted, and is read back by nobody — restoring one is a copy
plus a rename to `level.json`. **A backup of a PROTECTED level is protected**, under that level's own
passphrase, so it is `backup_level_<timestamp>.<format>.gpg` and `gpg -d` opens it; it went through
the plain path until 2026-09-02, which meant an author who put a password on a level got exactly the
content it was for accumulating in the clear beside it, on a timer. Restoring is still a byte copy,
so an encrypted backup restores as `level.*.gpg` and a plain one as `level.*` — the level ends up
protected or not according to the bytes, which is the only honest answer. Rotation is by COUNT
(`GameEditorSettings.Savings.MaxAutosaveFiles`), applied
after the write and best-effort, and it leans on the timestamp name sorting chronologically rather
than on file times, which a copied folder loses. `Services.GameEditor`'s `AutosaveService` owns the
policy (the timer, the dirty flag, the snapshot); this owns the files. See
`Docs/Issues/AUTOSAVE_HISTORY.md`.

**One (directory, base name) pair names exactly ONE file, and `SaveEnvelope` is what enforces it**:
after writing, it deletes the same base name under every *other* `SerializationType`'s extension.
Without that, converting a level to the binary format left `level.json` beside `level.blob`, and
`PathUtils.FindDataFile` resolves in a fixed order that puts `.json` first — so every edit after the
conversion went
to a file nothing ever read again. Every surviving mode has an extension of its own, so a
conversion always deletes; when two modes shared one (`Json` and the retired `JsonPretty`), the same
code overwrote instead. The deletion runs **after** the write, never before: a failed write
must not take the only copy with it. Which format a save uses is still the caller's argument —
`LevelMetaInfo.LevelFormat`/`MetaFormat` (what the files on disk *are*, resolved by extension at
load, carried over by `WithLevelFormat`/`WithMetaFormat`) for a level, and
`GameEditorSettings.Serialization.LevelMode`/`Serialization.ResourcesMode` (the author's
per-device preference) for a new level and a library export respectively. The clipboard has no such
setting: it carries TEXT, so a blob has no form to take there and there is only one JSON.
`Utils/SerializationModeUtils` is the display/index half every mode dropdown maps through — its
`Choices` order IS the mapping, since UI Toolkit dropdowns here bind by `index`.

## Other central services

- `PrefabMaterializer` — placing (or editing) a prefab instance writes real, permanent,
  positively-id'd copies of the referenced `Prefab` template's objects directly into the hosting
  scope's own `Objects` dictionary (a level's `GameLevel`, or another `Prefab`'s own template if the
  placement is nested), minted from that scope's own `IObjectIdCounter`. A materialized child is
  therefore an entirely ordinary object by the time a level loads — there is **no load-time
  resolution step** (`LevelStateBuilder` never calls this service). `MaterializePlacement`/
  `DestroyPlacement` are called by `GameEditor`'s `OpLevelObjectPrefabId` when a placement's
  `PrefabId` changes; `Resync` is called after any edit lands inside a prefab template (see
  `Services.GameEditor`'s `EditorExtensions` hook) and recursively propagates the change to every
  placement of that template anywhere in the level, including nested inside other prefab templates,
  up to `ResourceSettings.Prefabs_MaxInheritanceLevel`. `TryFindOwningPlacement(IObjectScope,
  ObjectId, out PrefabObject)` is the reverse lookup — given a materialized child's outer id, find
  which placement owns it; used by the in-game editor's "jump to owning placement" inspector action
  and, more importantly, by `GameEditor`'s `ModificationRecorder` to decide whether a direct edit on
  some object should become a per-instance override.
  - **`ApplyModifications` (private, but the reason per-instance overrides survive at all)**
    re-applies every `placement.Modifications` entry (`outerObj.Apply(modification)`) on top of the
    freshly-copied template objects at the end of *both* `MaterializePlacement` and each `Resync`ed
    placement — the pipeline is always "discard the copy, re-copy from template, re-apply
    overrides", never an in-place patch. Any new code path that rebuilds a placement's materialized
    subtree must end the same way or every override on that placement silently disappears. Entries
    whose template-inner id or outer id no longer resolves are skipped, and `Resync` additionally
    garbage-collects `Modifications` keyed on a template object that no longer exists — otherwise
    deleting an object from a template would strand an unreachable, never-cleaned-up override.
  - **Materialization is depth-checked** (`RefuseTooDeep` → `Utils/HierarchyMath.WouldExceedDepth`):
    a template's own internal nesting stacks onto the placement's depth, and nested templates stack
    again, so this is one of the two edits that can push a chain past `LevelRules.MaxObjectDepth`
    (reparenting is the other). Past that cap the runtime composes an object against a mid-chain
    ancestor instead of its root — drawn, but in the wrong place, with nothing thrown. A refused
    `MaterializePlacement` materializes **nothing**; a refused `ResyncPlacement` additionally
    **destroys** the copies it already had, since keeping them would keep rendering the shape being
    refused.
  - **`WouldCreateCycle(hostPrefabId, candidatePrefabId, level)`** is checked once per edge as it's
    added (`OpLevelObjectPrefabId`), not by re-validating the whole graph — the existing graph is
    assumed already acyclic. A level-hosted placement (`hostPrefabId == null`) can never create a
    prefab cycle; the transitive scan is bounded by `ResourceSettings.Prefabs_MaxInheritanceLevel`.
- `GameResourceMetaRegistry` — resolves a game-defined resource id to the `GameResourceMetaScriptable`
  covering it (linear scan over that family's list — the assets number in the tens, the ids they
  cover in the hundreds). **A miss is not an error**: colliders/themes/effects have no list at all,
  and even a covered family may hold ids that are the game's own work, so `TryGet` returning false
  means "nothing to credit" and no caller logs it. `GetAll(ResourceType)` backs the credits screen,
  which lists **every** licensing asset rather than only the ones a level uses: narrowing it would
  mean opening `level.json`, and `metadata.json` exists precisely so presenting a level costs
  nothing. Pairs with `Utils/LicensingDisplayUtils` (the display strings both the in-game editor
  and the level preview show).
- `LocalizationService` — the active language (`GeneralSettings.Language`, empty = follow the device)
  and `Resolve(IString)`. The resolution itself is a pure `Extensions/LevelStateValuesExtensions
  .ToStringItem(IString, languageCode)` with a real fallback chain — exact code, then the language
  without its region (`pt-BR` → `pt`), then `ValueRules.DefaultLanguageCode`, then the first authored
  entry, then empty. It never gives up on showing something: a level authored in one language and
  read in another is the ordinary case, and a blank line explains nothing. No event here —
  `GameData.OnSettingsChanged` already exists, and `Services.Root`'s `SettingsApplier` is what turns
  it into `SetLanguage` + `LevelState.Texts.RefreshLanguage`. `TextsGroup` holds a reference to this
  service, which is why `LevelState`'s constructor takes one.
  - The glyph-atlas warm-up sets that the old `FontCharacterCache` used to compute are now authored
    data: `LevelHints.FontCharacters` in the SDK, built by `BH.SDK.Services.FontCharacterService`,
    refreshed by the editor on save and by the `gen_font_cache` generator on demand. The runtime
    never recomputes them and treats an absent set as "warm nothing".
- `Services/Pools/BaseIdPool<TId>` subclasses (`InframeObjectIdPool`/`InframeEffectIdPool`) — issue/
  recycle the negative-range/Guid ids used by inframe objects (see "Inframe objects" above); `Get`/
  `Return` are the only entry points, never construct an inframe id by hand.

## Determinism: how a random value is resolved

Every `RandomMinMax[Step]`/`RandomRect[Step]`/`RandomCircle`/`Color*MinMax` in a level resolves to a
number **addressed by what the author typed**, not drawn from a stream. Nothing advances, so order,
threading and frame skipping change nothing:

```
value = HashRandom.Hash(seed, frame, layer, startFrame, track, channel)
```

- **`RandomSource`** (`Models/RandomSource.cs`) is the constant half — `Seed` plus the object's
  **effective** `Layer` (its own plus every ancestor's) and its span's `StartFrame` (`ForObject`), an
  audio track's `AudioLayer` plus its span start (`ForTrack`), or neither for level-global event
  tracks (`Global`). Deliberately **not** `ObjectId`: an id is invisible in the editor and unstable
  across copy/paste, so an author could never reproduce a roll by reproducing the layout. The
  effective layer is what an author reads an object's depth as, so two children of different parents
  differ even when both carry the same local number — and reparenting a subtree rerolls it, which is
  consistent with a reparent moving the whole thing in draw order. The trade-off is real and
  intended — two objects sharing an effective layer *and* a start frame draw the same numbers, which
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
  post-processing / audio / effect). **Append, never renumber** — a track id is part of what a level
  looks like. The effect band is the one exception, and a deliberate one: it is computed from
  `EffectGameStatic.Index_*` rather than restated, and those constants are grouped for readability
  and may be renumbered by the author (`Index_ParticleMesh` was inserted at 3, next to
  `Index_ParticleCount`, shifting everything after it). That reshuffles the random values of effect
  resource fields — and only those — in levels authored before the change.
- **Seed resolution has three tiers**, highest first: the launch override
  (`LevelPlayerInfo.Seed`, threaded through `LevelStateBuilder.AddLevel(..., seedOverride)`), the
  level's own `LevelSettings.Seed`, then a freshly generated number. `LevelRules.NullSeed` (0)
  means "not set" at both authored tiers and is the default everywhere, so an ordinary level still
  rerolls on every load. `SettingsGroup.Set`/`ResolveSeed` own that ladder, and both authored tiers
  are `LevelRules.AssertSeedInput`ed rather than clamped — folding an out-of-range number to 0 would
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
separate channels by argument position — hence the deleted `Utils/NoiseUtils.cs`.

## Conventions specific to this folder

- **Groups own `NativeCollections`, always `Allocator.Persistent`, always disposed in `Dispose()`**
  — see "Groups pattern" above. Never allocate a group's collections with `Allocator.Temp`/`TempJob`;
  they outlive single frames/jobs.
- **`*KeyState` vs `*State`**: a `KeyState` carries `frame`/`time`/`ease` (`IKeyframeState`) and lives
  in a `NativeListedHashMap` (one *list* per object, for animated fields); a plain `State` has no
  frame/time and lives in a `NativeHashMap` (one *value* per object/id, for non-animated config like
  `EffectCoreState` or `ScreenLimitState`). Don't reach for a `KeyState` where a `State` will do.
- **`StateValuesExtensions.Get*(in RandomKey)` is the ONLY resolver.** There is no second way to
  turn a tagged value into a number — see "Determinism" below for the key and where it comes from.
  `StateValuesEquatable` provides matching `EqualsXxx`/`GetHashCodeXxx<T>` — use these instead of
  hand-rolling equality for any `*State` used as a dictionary key or dirty-check.
  `EqualsColor4X4`/`GetHashCodeColor4X4` compare all four corners element-by-element — an 8-corner
  gradient rect that's visually identical but stored with two different valid `ColorType`
  encodings per corner (e.g. `Value` vs. a degenerate `RandomMinMax` with equal min/max) is
  correctly treated as unequal.
- **`*KeyState`/`*State` structs carry no `[StructLayout]` and no `ByteSize`** — the compiler lays
  them out. It used to be the norm here (`Size = ByteSize` plus a hand-maintained byte-accounting
  comment on every field), and the reason it isn't any more is that the constant is a second source
  of truth nothing checks: `ThemeKeyState` kept `ByteSize = 16` after `ThemeId` became a `Guid`,
  which C# ignores silently (an explicit size *below* the natural one is dropped) and Burst does not
  — it computed 25, the CLR reported 28, and every job in the project failed to compile with
  `BC0101`. Don't reintroduce either half; they are one thing, not two.
- **One struct is exempt, and only because something maps it at hardcoded offsets.** `ThemeMatrix`
  is `LayoutKind.Explicit` with real `[FieldOffset]`s, so its own size is load-bearing. An explicit
  layout anywhere is a claim that some *other* type depends on these exact bytes; if that isn't
  true, it doesn't belong. That is what emptied this list: `CurveState`/`GradientState` were removed
  outright rather than shrunk (the only thing depending on their bytes was `EffectProperties`, and a
  curve had no business being in a per-frame buffer), and `CurveKeyState`/`GradientColorKeyState`/
  `GradientAlphaKeyState` went with them — their whole reason for a hand-packed layout was being
  slotted four at a time at fixed offsets inside those two containers.
- **`ResourceId` (runtime, `Core.Models.Primitives`) is not the SDK's `TypedResourceId`
  (persisted).** `ResourceId` is a load-session-scoped cheap lookup key minted by `ResourceRegistry`,
  reset every app run; never serialize it or compare it across sessions. The `TextureResourceId`/
  `FontResourceId`/`AudioResourceId` (SDK, persisted) are what levels actually reference —
  `RegistryManager`'s `_textureId2Id`/`_fontId2Id`/`_audioId2Id` maps are the bridge between the two.
- **Effect/Audio `*State` structs mirror an external index table 1:1** — `EffectGameStatic.UserProperties`
  (VFX Graph exposed properties) and `AudioGameStatic.Properties` (`AudioMixerGroup` exposed
  parameters) are the ground truth for field order/naming in `Models/States/Effects/*` and
  `Models/States/Audio/*` respectively; if you add/reorder a field in one, the matching `Index_*`
  constant and `GamePlayer` job that pushes it to the mixer/VFX graph must move in lockstep.
- **`EffectShapeState` is a bag of GENERIC slots, deliberately shared between shape variants** —
  `value1`/`value2`/`arc`/`height`/`vector1`/`vector2` are relabelled per `EffectShapeType` (Circle's
  Radius, Cone's Top Radius and Torus's Radius Minor are one slot), and `height` carries a Cone's
  `Height` and a Circle's `Aspect` alike. So a new shape field costs **no** new `Index_*` while a
  free slot exists — which matters, because `RandomTracks.Effect` is computed from
  `EffectGameStatic.Index_*` and inserting one reshuffles the random draws of effect fields in every
  level authored before the change. What a shared slot does demand: its variants' SDK defaults must
  agree (the override mask compares one float against one default), the exposed VFX property gets a
  shape-neutral name (`ShapeArc`, `ShapeHeight`), and every branch of `EffectMath.GetEffectShape`
  writes it — a branch that forgets inherits whatever the previous shape left there.
- **Registries vs. Groups**: a Registry maps an id to a *live engine object/handle* (`Texture`,
  `AudioClip`, `BatchMaterialID`) loaded from outside the level model and rebuilt on load; a Group
  holds the level's own data. Don't put engine object references inside a Group's
  `NativeCollections` (those must stay `unmanaged`/Burst-compatible) — route through the appropriate
  Registry instead. **"Managed" is not the dividing line**: a group whose data no job reads may be
  managed (`TextsGroup`, `CurvesGroup`, which do hold `AnimationCurve`/`Gradient`). The line is
  *whose data it is* — if it belongs to the level, it belongs in `LevelState`.

## Files that punch above their size (read before extending)

- `LevelStateBuilder.cs` — the SDK `Level` → `LevelState` conversion map; read this first for "which
  SDK type feeds which `Core.Models.Groups.*` field", and to add support for a new object/data type.
- `LevelState.cs` — the root runtime struct; short, but its constructor/`Dispose` pairing is the
  template every Group and every future group addition must match exactly.
- `Extensions/StateValuesExtensions.cs` — the key-addressed resolver for every tagged value
  type (`Value`/`RandomMinMax[Step]`/`RandomCircle`); the one file that defines what "resolving a
  keyframe" actually means at runtime.
- `Extensions/StateValuesEquatable.cs` — generic `Equals`/`GetHashCode` for every tagged `*State`
  type; needed anywhere a `*State` is dirty-checked or used as a key (undo/redo diffing, inspector
  change detection).
- `Utils/ShapeShaderResolver.cs` — 100 lines deciding one `bool`, and every one of its branches is
  the "Auto never changes how a level looks" contract; read the comment block on top before adding
  a case, since the default for anything it hasn't been taught is deliberately transparent.
- `Utils/ShapeMeshUtils.cs` — the only converter between the authored indexed geometry, the render
  mesh, and the collision soup; the winding flip in here is what keeps every shape visible to a
  consumer that culls back faces (a plain `MeshRenderer`, a VFX mesh output).
- `Services/RegistryManager.cs` — resource lifecycle for every registry plus the incremental
  single-resource add/remove API the in-game editor's `LevelResourcesService` depends on; read the
  comment above `LoadUserDefined` before touching level-open/close resource flow.
- `Services/PrefabMaterializer.cs` — the edit-time prefab placement/sync engine (materialize, destroy,
  recursive resync, cycle check); read its own doc comment before extending.
- `Utils/EffectGameStatic.cs` / `Utils/AudioGameStatic.cs` — the shader-property-ID / mixer-parameter
  index tables that `Models/States/Effects/*` and `Models/States/Audio/*` must stay in lockstep with.
  **`EffectGameStatic` is main-thread only, and `Utils/EffectDefaults.cs` exists because of it**:
  reading one static field runs the whole declaring type's static constructor, and Burst executes
  that constructor at compile time — so the `Shader.PropertyToID` table failed EVERY job in
  `GamePlayer` with `BC1091`, naming a member the job never touched (`EffectMath` reads the value
  defaults from inside `BuildInstancesJob`). The `Index_*` constants stay put: a `const` is a
  literal and triggers no constructor. Nothing job-reachable may be added to `EffectGameStatic`,
  and nothing needing an engine handle may be added to `EffectDefaults`.
- **A static field a job reads must be `readonly`** - Burst refuses a mutable one outright
  (`BC1040`), and a `cctor` holding both kinds reports as mixing managed and unmanaged code
  (`BC1360`) while naming a line that looks innocent. `EffectState.Default` read three
  `*State.Default`s that had lost the keyword (`EffectConfigState`, `EffectCoreState`,
  `EffectForcesState`); every `Default` here is a constant in practice, so the keyword costs
  nothing and is what keeps it usable from a job.
- `Extensions/EffectStateValuesExtensions.cs` / `Extensions/PostProcessingStateValuesExtensions.cs` —
  the reverse (`*State` → SDK) converters the in-game editor's Effect/PostProcessing inspectors read
  from; mirror-image of `LevelStateValuesExtensions`, same "keep every field in lockstep" caveat.
